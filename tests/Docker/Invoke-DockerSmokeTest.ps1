#Requires -Version 7
<#
.SYNOPSIS
    Smoke test of the whole app in Docker (ADR 0027, docs/plans/docker-compose.md section 5).

.DESCRIPTION
    Runs under its own compose project (reqmapper-smoke) on host ports 5434 (PostgreSQL) and 8081 (web),
    so it never touches the developer's containers, ports or data. Always runs `down -v` at the end,
    also when a check fails. Needs Docker Desktop and curl.exe. Builds both images, so it takes minutes.
    Run it after changing a Dockerfile, the nginx template or compose.yaml. It is not part of `dotnet test`.
#>
[CmdletBinding()]
param(
    [int] $PostgresPort = 5434,
    [int] $WebPort = 8081
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Resolve-Path (Join-Path $PSScriptRoot '..' '..')
$projectName = 'reqmapper-smoke'
# 127.0.0.1, not localhost: compose publishes on IPv4 loopback only, and localhost may resolve to ::1.
$baseUrl = "http://127.0.0.1:$WebPort"
$oneMegabyte = 1MB
$maxFileBytes = 100 * 1MB                  # Ingestion:MaxFileBytes
$smallUploadBytes = 31 * $oneMegabyte      # above Kestrel's 30 MB default and nginx's 1 MB default
$tooLargeUploadBytes = $maxFileBytes + 1KB
$streamTimeoutSeconds = 60
$healthTimeoutSeconds = 120

$workFolder = Join-Path ([IO.Path]::GetTempPath()) "reqmapper-smoke-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $workFolder | Out-Null

$results = [System.Collections.Generic.List[object]]::new()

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

$previousPostgresPort = $env:REQMAPPER_POSTGRES_PORT
$previousWebPort = $env:REQMAPPER_WEB_PORT
$env:REQMAPPER_POSTGRES_PORT = "$PostgresPort"
$env:REQMAPPER_WEB_PORT = "$WebPort"
$projectId = $null
$documentId = $null

try {
    Invoke-Check '1. compose files are valid, with and without the app profile' {
        Compose config --quiet
        Compose --profile app config --quiet
    }

    Invoke-Check '2. plain compose lists only postgres; the app profile adds api and web' {
        $plain = @(Compose config --services)
        Assert-That (($plain -join ',') -eq 'postgres') "Plain services: $($plain -join ', ')"
        $withApp = @(Compose --profile app config --services | Sort-Object)
        Assert-That (($withApp -join ',') -eq 'api,postgres,web') "App services: $($withApp -join ', ')"
    }

    Invoke-Check '3. up --build --wait succeeds (health checks)' {
        Compose --profile app up -d --build --wait
    }

    Invoke-Check '4. GET / serves the app shell and a client route falls back to index.html' {
        $root = Invoke-Curl @("$baseUrl/")
        Assert-That ($root.Status -eq 200 -and $root.Body.Contains('<rm-app-shell')) 'GET / has no <rm-app-shell'
        $route = Invoke-Curl @("$baseUrl/projects")
        Assert-That ($route.Status -eq 200 -and $route.Body.Contains('<rm-app-shell')) "GET /projects returned $($route.Status) without index.html"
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

    Invoke-Check '9. both images run as a non-root user' {
        foreach ($service in 'api', 'web') {
            $image = "$projectName-$service"   # compose's default name for a built image
            $user = docker image inspect --format '{{.Config.User}}' $image
            Assert-That ($user -and $user -ne 'root' -and $user -ne '0') "$service image user is '$user'"
        }
    }
}
finally {
    docker compose -p $projectName -f (Join-Path $repositoryRoot 'compose.yaml') --profile app down -v --remove-orphans | Out-Null
    Remove-Item -Recurse -Force -Path $workFolder -ErrorAction SilentlyContinue
    $env:REQMAPPER_POSTGRES_PORT = $previousPostgresPort
    $env:REQMAPPER_WEB_PORT = $previousWebPort
}

$results | Format-Table -AutoSize -Wrap
if ($results | Where-Object Result -eq 'FAIL') { exit 1 }
