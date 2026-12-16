#Requires -Version 7
<#
.SYNOPSIS
    Smoke test of the whole app in Docker (ADR 0027, docs/plans/docker-compose.md section 5).

.DESCRIPTION
    Runs under its own compose project (planforge-smoke) on host ports 5434 (PostgreSQL), 8081 (web) and
    4001 (LiteLLM proxy), so it never touches the developer's containers, ports or data. LiteLLM keys are
    generated into a throwaway env file in the work folder (PLANFORGE_LITELLM_ENV_FILE); the developer's
    .env.litellm is never read. No provider is called: the model added to LiteLLM uses a dummy key. Always runs `down -v` at the end,
    also when a check fails. Needs Docker Desktop and curl.exe. Builds both images, so it takes minutes.
    Run it after changing a Dockerfile, the nginx template or compose.yaml. It is not part of `dotnet test`.
#>
[CmdletBinding()]
param(
    [int] $PostgresPort = 5434,
    [int] $WebPort = 8081,
    [int] $LiteLlmPort = 4001,
    [int] $DashboardPort = 18890,
    [int] $OtlpPort = 4319
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Resolve-Path (Join-Path $PSScriptRoot '..' '..')
$projectName = 'planforge-smoke'
# 127.0.0.1, not localhost: compose publishes on IPv4 loopback only, and localhost may resolve to ::1.
$baseUrl = "http://127.0.0.1:$WebPort"
$liteLlmUrl = "http://127.0.0.1:$LiteLlmPort"
$liteLlmDatabasePassword = 'litellm-dev-only'   # compose default of PLANFORGE_LITELLM_POSTGRES_PASSWORD
$oneMegabyte = 1MB
$maxFileBytes = 100 * 1MB                  # Ingestion:MaxFileBytes
$smallUploadBytes = 31 * $oneMegabyte      # above Kestrel's 30 MB default and nginx's 1 MB default
$tooLargeUploadBytes = $maxFileBytes + 1KB
$streamTimeoutSeconds = 60
$healthTimeoutSeconds = 120

$workFolder = Join-Path ([IO.Path]::GetTempPath()) "planforge-smoke-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $workFolder | Out-Null

$results = [System.Collections.Generic.List[object]]::new()

# Generated keys for this run only; the files live in the work folder and are deleted with it.
$masterKey = "sk-smoke-$([Guid]::NewGuid().ToString('N'))"
$validEnvFile = Join-Path $workFolder 'litellm.env'
$saltKey = "salt-$([Guid]::NewGuid().ToString('N'))"   # 37 characters, the rule is at least 32
Set-Content -Path $validEnvFile -Value "LITELLM_MASTER_KEY=$masterKey`nLITELLM_SALT_KEY=$saltKey"
# Weak or malformed keys, each with the one message setup must print and the key value it must never print.
function New-KeyEnvFile {
    param([string] $Name, [string] $Master, [string] $Salt)
    $path = Join-Path $workFolder "$Name.env"
    Set-Content -Path $path -Value "LITELLM_MASTER_KEY=$Master`nLITELLM_SALT_KEY=$Salt"
    $path
}
$randomText = { [Guid]::NewGuid().ToString('N') }   # 32 characters
$weakKeyCases = @(
    @{ Name = 'sk-1234'; Master = 'sk-1234'; Salt = $saltKey; Message = 'must be sk- followed by at least 32 characters'; Secret = 'sk-1234' }
    @{ Name = 'master 31 chars after sk-'; Master = "sk-$((& $randomText).Substring(1))"; Salt = $saltKey; Message = 'must be sk- followed by at least 32 characters' }
    @{ Name = 'master without sk-'; Master = "nosk$(& $randomText)$(& $randomText)"; Salt = $saltKey; Message = 'must start with sk-' }
    @{ Name = 'salt 31 chars'; Master = $masterKey; Salt = (& $randomText).Substring(1); Message = 'LITELLM_SALT_KEY must be at least 32 characters' }
)
foreach ($case in $weakKeyCases) {
    $case.File = New-KeyEnvFile ($case.Name -replace '\W', '-') $case.Master $case.Salt
    if (-not $case.ContainsKey('Secret')) { $case.Secret = if ($case.Name -eq 'salt 31 chars') { $case.Salt } else { $case.Master } }
}
$emptyKeyEnvFile = Join-Path $workFolder 'litellm-empty-key.env'
Set-Content -Path $emptyKeyEnvFile -Value "LITELLM_MASTER_KEY=`nLITELLM_SALT_KEY=$saltKey"
$missingEnvFile = Join-Path $workFolder 'does-not-exist.env'

function Compose {
    docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') @args
    if ($LASTEXITCODE -ne 0) { throw "docker compose $($args -join ' ') failed with exit code $LASTEXITCODE" }
}

function Invoke-Check {
    param([string] $Name, [scriptblock] $Body)
    try {
        & $Body
        $results.Add([pscustomobject]@{ Check = $Name; Result = 'PASS'; Detail = '' })
    }
    catch {
        $results.Add([pscustomobject]@{ Check = $Name; Result = 'FAIL'; Detail = $_.Exception.Message })
    }
}

function Assert-That {
    param([bool] $Condition, [string] $Message)
    if (-not $Condition) { throw $Message }
}

# Returns status code, content type and body of a request made with curl.exe.
function Invoke-Curl {
    param([string[]] $Arguments)
    $bodyFile = Join-Path $workFolder "response-$([Guid]::NewGuid().ToString('N')).txt"
    $meta = curl.exe --silent --show-error --output $bodyFile --write-out '%{http_code}|%{content_type}' @Arguments
    if ($LASTEXITCODE -ne 0) { throw "curl failed with exit code $LASTEXITCODE" }
    $code, $contentType = $meta -split '\|', 2
    [pscustomobject]@{
        Status      = [int]$code
        ContentType = $contentType
        Body        = Get-Content -Raw -Path $bodyFile
    }
}

function New-TextFile {
    param([string] $Path, [long] $Bytes)
    $line = [Text.Encoding]::ASCII.GetBytes(("The system shall let users sign in with a password.`n" * 20))
    $stream = [IO.File]::Create($Path)
    try {
        $written = 0L
        while ($written -lt $Bytes) {
            $count = [int][Math]::Min($line.Length, $Bytes - $written)
            $stream.Write($line, 0, $count)
            $written += $count
        }
    }
    finally { $stream.Dispose() }
}

function New-Project {
    $body = @{ name = "Smoke $([Guid]::NewGuid().ToString('N').Substring(0, 8))"; durationWeeks = 8 } | ConvertTo-Json
    $created = Invoke-Curl @('-X', 'POST', "$baseUrl/api/projects", '-H', 'Content-Type: application/json', '--data', $body)
    Assert-That ($created.Status -eq 201) "Create project returned $($created.Status): $($created.Body)"
    ($created.Body | ConvertFrom-Json).id
}

function Send-File {
    param([string] $ProjectId, [string] $Path, [string] $FileName)
    Invoke-Curl @('-X', 'POST', "$baseUrl/api/projects/$ProjectId/documents?fileName=$FileName",
        '-H', 'Content-Type: text/plain', '--data-binary', "@$Path")
}

# Runs a SQL statement as the app's admin role in the given database; returns the trimmed output.
function Invoke-Sql {
    param([string] $Database, [string] $Sql)
    (Compose exec -T postgres psql -U planforge -d $Database -tA -c $Sql | Out-String).Trim()
}

# Tries to start only the proxy with the given env file; returns the setup container log once compose has refused.
function Start-LiteLlmExpectingFailure {
    param([string] $EnvFile)
    $env:PLANFORGE_LITELLM_ENV_FILE = $EnvFile
    docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app up -d --wait litellm 2>&1 | Out-Null
    $exitCode = $LASTEXITCODE
    $env:PLANFORGE_LITELLM_ENV_FILE = $validEnvFile
    Assert-That ($exitCode -ne 0) 'compose started litellm although the keys are missing'
    docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app logs litellm-setup 2>&1 | Out-String
}

function Invoke-LiteLlm {
    param([string] $Path, [string] $Key, [string] $Json)
    $arguments = @('--location')
    if ($Key) { $arguments += @('-H', "Authorization: Bearer $Key") }
    if ($Json) { $arguments += @('-X', 'POST', '-H', 'Content-Type: application/json', '--data', $Json) }
    Invoke-Curl ($arguments + "$liteLlmUrl$Path")
}

function Wait-ServiceHealthy {
    param([string] $Service)
    $deadline = (Get-Date).AddSeconds($healthTimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $containerId = (docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app ps -q $Service)
        $status = docker inspect --format '{{.State.Health.Status}}' $containerId
        if ($status -eq 'healthy') { return }
        Start-Sleep -Seconds 2
    }
    throw "$Service did not become healthy within $healthTimeoutSeconds seconds"
}

$previousPostgresPort = $env:PLANFORGE_POSTGRES_PORT
$previousWebPort = $env:PLANFORGE_WEB_PORT
$previousLiteLlmPort = $env:PLANFORGE_LITELLM_PORT
$previousLiteLlmEnvFile = $env:PLANFORGE_LITELLM_ENV_FILE
$previousDashboardPort = $env:PLANFORGE_DASHBOARD_PORT
$previousOtlpPort = $env:PLANFORGE_OTLP_PORT
$dashboardUrl = "http://127.0.0.1:$DashboardPort"
$env:PLANFORGE_DASHBOARD_PORT = "$DashboardPort"
$env:PLANFORGE_OTLP_PORT = "$OtlpPort"
$env:PLANFORGE_POSTGRES_PORT = "$PostgresPort"
$env:PLANFORGE_WEB_PORT = "$WebPort"
$env:PLANFORGE_LITELLM_PORT = "$LiteLlmPort"
$env:PLANFORGE_LITELLM_ENV_FILE = $validEnvFile
$projectId = $null
$documentId = $null

try {
    Invoke-Check '1. compose files are valid, with and without the app profile' {
        Compose config --quiet
        Compose --profile app config --quiet
    }

    Invoke-Check '2. plain compose lists postgres and the trace dashboard; the app profile adds api, web and the LiteLLM services' {
        $plain = @(Compose config --services | Sort-Object)
        Assert-That (($plain -join ',') -eq 'aspire-dashboard,postgres')"Plain services: $($plain -join ', ')"
        $withApp = @(Compose --profile app config --services | Sort-Object)
        Assert-That (($withApp -join ',') -eq 'api,aspire-dashboard,litellm,litellm-setup,postgres,web') "App services: $($withApp -join ', ')"
    }

    Invoke-Check 'L5a. an existing volume gets a marker table before LiteLLM is ever started' {
        Compose up -d --wait
        Invoke-Sql 'planforge' 'CREATE TABLE smoke_marker (id int); INSERT INTO smoke_marker VALUES (1);' | Out-Null
    }

    Invoke-Check 'L4a. a missing LiteLLM env file stops setup with a clear message' {
        $log = Start-LiteLlmExpectingFailure $missingEnvFile
        Assert-That ($log -match 'LITELLM_MASTER_KEY is missing') "Setup log: $log"
    }

    Invoke-Check 'L4b. an empty master key stops setup with a clear message' {
        $log = Start-LiteLlmExpectingFailure $emptyKeyEnvFile
        Assert-That ($log -match 'LITELLM_MASTER_KEY is missing') "Setup log: $log"
    }

    foreach ($case in $weakKeyCases) {
        Invoke-Check "L4c. setup refuses a weak key ($($case.Name)) with a clear message and never logs the key" {
            $log = Start-LiteLlmExpectingFailure $case.File
            Assert-That ($log.Contains($case.Message)) "Setup log: $log"
            Assert-That (-not $log.Contains($case.Secret)) 'Setup log contains the key value'
        }
    }

    Invoke-Check '3. up --build --wait succeeds (health checks)' {
        Compose --profile app up -d --build --wait
    }

    Invoke-Check 'T1. the trace dashboard is up with no setup (A1) and the api is told where to send spans' {
        $ui = Invoke-Curl @('--location', "$dashboardUrl/")
        Assert-That ($ui.Status -eq 200) "GET dashboard returned $($ui.Status)"
        $endpoint = (Compose --profile app exec -T api printenv Telemetry__OtlpEndpoint | Out-String).Trim()
        Assert-That ($endpoint -eq 'http://aspire-dashboard:18889') "api Telemetry__OtlpEndpoint is '$endpoint'"
    }

    Invoke-Check 'T2. a stopped trace dashboard never breaks the api, and starting only the api starts it again' {
        Compose --profile app stop aspire-dashboard
        Wait-ServiceHealthy 'api'
        $members = Invoke-Curl @("$baseUrl/api/resource-pool/members")
        Assert-That ($members.Status -eq 200) "With the dashboard stopped, members returned $($members.Status)"

        Compose --profile app up -d --wait api
        $containerId = docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app ps -q aspire-dashboard
        Assert-That ([bool]$containerId) 'No running aspire-dashboard container after starting only the api'
        $running = docker inspect --format '{{.State.Running}}' $containerId
        Assert-That ($running -eq 'true') "aspire-dashboard running state is '$running'"
        $answered = $false
        $deadline = (Get-Date).AddSeconds($healthTimeoutSeconds)
        while (-not $answered -and (Get-Date) -lt $deadline) {
            # --location follows the dashboard's redirect to its start page; a refused connection while it starts is retried.
            $ui = curl.exe --silent --location --output NUL --write-out '%{http_code}' "$dashboardUrl/"
            $answered = $ui -eq '200'
            if (-not $answered) { Start-Sleep -Seconds 2 }
        }
        Assert-That $answered "The dashboard at $dashboardUrl did not answer 200 within $healthTimeoutSeconds seconds"
    }

    Invoke-Check 'L1. LiteLLM is healthy and its admin UI is reachable' {
        Wait-ServiceHealthy 'litellm'
        $ui = Invoke-LiteLlm '/ui'
        Assert-That ($ui.Status -eq 200 -and $ui.ContentType -like 'text/html*') "GET /ui returned $($ui.Status) $($ui.ContentType)"
    }

    Invoke-Check 'L5b. setup kept app data, created the litellm database owned by a least-privilege role that cannot read app tables' {
        Assert-That ((Invoke-Sql 'planforge' 'SELECT count(*) FROM smoke_marker') -eq '1') 'Marker row is gone'
        $databases = Invoke-Sql 'planforge' 'SELECT datname FROM pg_database'
        Assert-That ($databases -match 'planforge_demo') "Databases: $databases"
        $owner = Invoke-Sql 'planforge' "SELECT pg_get_userbyid(datdba) FROM pg_database WHERE datname = 'litellm'"
        Assert-That ($owner -eq 'litellm') "litellm database owner is '$owner'"
        $privileged = Invoke-Sql 'planforge' "SELECT rolsuper OR rolcreatedb FROM pg_roles WHERE rolname = 'litellm'"
        Assert-That ($privileged -eq 'f') 'litellm role is superuser or may create databases'
        $output = docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') exec -T -e "PGPASSWORD=$liteLlmDatabasePassword" postgres `
            psql -h 127.0.0.1 -U litellm -d planforge -c 'SELECT * FROM smoke_marker' 2>&1 | Out-String
        Assert-That ($LASTEXITCODE -ne 0 -and $output -match 'permission denied') "litellm role could read app tables: $output"
    }

    Invoke-Check 'L1b. the setup log of a valid start never contains a key value' {
        $log = docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app logs litellm-setup 2>&1 | Out-String
        Assert-That ($log.Contains('database litellm is ready')) "Setup log: $log"
        Assert-That (-not $log.Contains($masterKey) -and -not $log.Contains($saltKey)) 'Setup log contains a key value'
    }

    Invoke-Check 'L7. LiteLLM answers 401 without a key and with a wrong key' {
        $body = '{"model":"smoke-test-model","messages":[{"role":"user","content":"hi"}]}'
        $withoutKey = Invoke-LiteLlm '/v1/chat/completions' $null $body
        Assert-That ($withoutKey.Status -eq 401) "No key returned $($withoutKey.Status)"
        $wrongKey = Invoke-LiteLlm '/v1/chat/completions' 'sk-wrong-key' $body
        Assert-That ($wrongKey.Status -eq 401) "Wrong key returned $($wrongKey.Status)"
    }

    Invoke-Check 'L6. the api container reaches LiteLLM through the compose network' {
        $output = Compose --profile app exec -T api curl -fsS http://litellm:4000/health/liveliness | Out-String
        Assert-That ($output.Length -gt 0) 'Empty answer from http://litellm:4000/health/liveliness'
    }

    Invoke-Check '4. GET / serves the app shell and a client route falls back to index.html' {
        $root = Invoke-Curl @("$baseUrl/")
        Assert-That ($root.Status -eq 200 -and $root.Body.Contains('<rm-app-shell')) 'GET / has no <rm-app-shell'
        $route = Invoke-Curl @("$baseUrl/projects")
        Assert-That ($route.Status -eq 200 -and $route.Body.Contains('<rm-app-shell')) "GET /projects returned $($route.Status) without index.html"
        # The PDF preview's worker is a module; served as octet-stream (with nosniff) it never runs.
        $worker = Invoke-Curl @("$baseUrl/assets/pdfjs/pdf.worker.min.mjs")
        Assert-That ($worker.Status -eq 200 -and $worker.ContentType -like 'text/javascript*') "pdf.js worker returned $($worker.Status) $($worker.ContentType)"
    }

    Invoke-Check '5. the seeded sample team is served through the proxy' {
        $members = Invoke-Curl @("$baseUrl/api/resource-pool/members")
        Assert-That ($members.Status -eq 200) "Members returned $($members.Status)"
        Assert-That (@($members.Body | ConvertFrom-Json).Count -gt 0) 'No seeded team members'
    }

    Invoke-Check '6. progress events stream through nginx' {
        $script:projectId = New-Project
        $smallFile = Join-Path $workFolder 'small.md'
        Set-Content -Path $smallFile -Value "# Login`n`nUsers sign in with a password.`n"
        $upload = Send-File $script:projectId $smallFile 'small.md'
        Assert-That ($upload.Status -eq 202) "Upload returned $($upload.Status): $($upload.Body)"
        $script:documentId = ($upload.Body | ConvertFrom-Json).id
        $stream = curl.exe --silent --no-buffer --max-time $streamTimeoutSeconds `
            "$baseUrl/api/projects/$($script:projectId)/documents/$($script:documentId)/events"
        Assert-That ($LASTEXITCODE -ne 28) "Stream did not end within $streamTimeoutSeconds seconds (buffered or never completed)"
        Assert-That (($stream -join "`n") -match 'event: progress') "No progress event in: $($stream -join ' ')"
    }

    Invoke-Check '7a. a 31 MB upload is accepted (202)' {
        $bigFile = Join-Path $workFolder 'big.txt'
        New-TextFile $bigFile $smallUploadBytes
        $upload = Send-File (New-Project) $bigFile 'big.txt'
        Assert-That ($upload.Status -eq 202) "Upload returned $($upload.Status): $($upload.Body)"
    }

    Invoke-Check '7b. 100 MB + 1 KB is refused with 413 ProblemDetails from the API, not nginx HTML' {
        $hugeFile = Join-Path $workFolder 'huge.txt'
        New-TextFile $hugeFile $tooLargeUploadBytes
        $upload = Send-File (New-Project) $hugeFile 'huge.txt'
        Assert-That ($upload.Status -eq 413) "Upload returned $($upload.Status)"
        Assert-That ($upload.ContentType -like 'application/problem+json*') "Content type was '$($upload.ContentType)': $($upload.Body.Substring(0, [Math]::Min(200, $upload.Body.Length)))"
        Assert-That (-not ($upload.Body -match '<html')) 'Body is an HTML page'
    }

    Invoke-Check '8. after restarting the api the document is still Ready' {
        Assert-That ($null -ne $script:documentId) 'Check 6 created no document'
        Compose --profile app restart api
        Wait-ServiceHealthy 'api'
        $document = Invoke-Curl @("$baseUrl/api/projects/$($script:projectId)/documents/$($script:documentId)")
        Assert-That ($document.Status -eq 200) "Get document returned $($document.Status)"
        $status = ($document.Body | ConvertFrom-Json).status
        Assert-That ($status -eq 'Ready') "Status was $status"
    }

    Invoke-Check '9. api and web images, and the running litellm container, use a non-root user' {
        foreach ($service in 'api', 'web') {
            $image = "$projectName-$service"   # compose's default name for a built image
            $user = docker image inspect --format '{{.Config.User}}' $image
            Assert-That ($user -and $user -ne 'root' -and $user -ne '0') "$service image user is '$user'"
        }
        # litellm is a pulled image; compose sets its user, so inspect the container, and the real process user.
        $containerId = docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app ps -q litellm
        $configured = docker inspect --format '{{.Config.User}}' $containerId
        Assert-That ($configured -eq '65534:65534') "litellm container user is '$configured'"
        $effective = (Compose --profile app exec -T litellm id -u | Out-String).Trim()
        Assert-That ($effective -eq '65534') "litellm process runs as uid '$effective'"
    }

    Invoke-Check '10. without .env.llm the api starts and reports the language model as NotConfigured (ADR 0030)' {
        # The api reads .env.llm from the repository root; a developer's real key there would make this check meaningless, so it is not run then.
        Assert-That (-not (Test-Path (Join-Path $repositoryRoot '.env.llm'))) '.env.llm exists in the repository root; move it away so the check runs without a key (its content is never read)'
        $status = Invoke-Curl @("$baseUrl/api/integrations/llm-endpoints")
        Assert-That ($status.Status -eq 200) "GET llm-endpoints returned $($status.Status): $($status.Body)"
        $probe = ($status.Body | ConvertFrom-Json).probe
        Assert-That ($probe -eq 'NotConfigured') "Probe was '$probe'"
        $logs = docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app logs api 2>&1 | Out-String
        Assert-That ($logs.Contains('Llm:Endpoints:LiteLlm:ApiKey')) 'The api log has no warning naming Llm:Endpoints:LiteLlm:ApiKey'
    }

    Invoke-Check 'L2. a model and a virtual key survive down and up, and setup runs again without harm' {
        $model = '{"model_name":"smoke-test-model","litellm_params":{"model":"openai/smoke-test","api_key":"sk-dummy-never-used","api_base":"http://127.0.0.1:1"}}'
        $created = Invoke-LiteLlm '/model/new' $masterKey $model
        Assert-That ($created.Status -eq 200) "Add model returned $($created.Status): $($created.Body)"
        $generated = Invoke-LiteLlm '/key/generate' $masterKey '{"key_alias":"smoke-test-key"}'
        Assert-That ($generated.Status -eq 200) "Generate key returned $($generated.Status): $($generated.Body)"
        $virtualKey = ($generated.Body | ConvertFrom-Json).key

        Compose --profile app down
        Compose --profile app up -d --wait

        $info = Invoke-LiteLlm '/model/info' $masterKey
        Assert-That ($info.Status -eq 200 -and $info.Body.Contains('smoke-test-model')) 'Model is gone after restart'
        $models = Invoke-LiteLlm '/v1/models' $virtualKey
        Assert-That ($models.Status -eq 200) "Virtual key returned $($models.Status) after restart"
        Assert-That ((Invoke-Sql 'planforge' 'SELECT count(*) FROM smoke_marker') -eq '1') 'Marker row is gone after second setup'

        # AC6: the api reaches the proxy from inside the compose network, with the virtual key.
        $withKey = (Compose --profile app exec -T api curl -s -o /dev/null -w '%{http_code}' -H "Authorization: Bearer $virtualKey" http://litellm:4000/v1/models | Out-String).Trim()
        Assert-That ($withKey -eq '200') "api with the virtual key got $withKey from litellm"
        $noKey = (Compose --profile app exec -T api curl -s -o /dev/null -w '%{http_code}' http://litellm:4000/v1/models | Out-String).Trim()
        Assert-That ($noKey -eq '401') "api without a key got $noKey from litellm"
    }
}
finally {
    docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app down -v --remove-orphans | Out-Null
    Remove-Item -Recurse -Force -Path $workFolder -ErrorAction SilentlyContinue
    $env:PLANFORGE_POSTGRES_PORT = $previousPostgresPort
    $env:PLANFORGE_WEB_PORT = $previousWebPort
    $env:PLANFORGE_LITELLM_PORT = $previousLiteLlmPort
    $env:PLANFORGE_LITELLM_ENV_FILE = $previousLiteLlmEnvFile
    $env:PLANFORGE_DASHBOARD_PORT = $previousDashboardPort
    $env:PLANFORGE_OTLP_PORT = $previousOtlpPort
}

$results | Format-Table -AutoSize -Wrap
$results | Where-Object Result -eq 'FAIL' | ForEach-Object { Write-Host "FAILED: $($_.Check) -> $($_.Detail)" }
if ($results | Where-Object Result -eq 'FAIL') { exit 1 }
