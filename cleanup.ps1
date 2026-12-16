<#
.SYNOPSIS
    IDE-independent C# cleanup: format, apply safe style/analyzer fixes, then verify and build.

.DESCRIPTION
    Fix steps use only 'warn' severity, so 'suggestion' rules are never applied. Fixes that
    delete code (IDE0051 unused private member, IDE0052 unread private member, IDE0060 unused
    parameter) are excluded from BOTH the style and the analyzers step (code-style analyzers
    also run in the analyzers step); they still surface in verification and the build.
    dotnet format works from the solution's projects and skips generated code (including
    Persistence/Migrations) and bin/obj. --include-generated is never passed.

.PARAMETER Solution
    Solution to clean up. Defaults to PlanForge.slnx next to this script.

.PARAMETER VerifyOnly
    Skip the fix steps and only run verification and the build.
#>
[CmdletBinding()]
param(
    [string] $Solution = (Join-Path $PSScriptRoot 'PlanForge.slnx'),
    [switch] $VerifyOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Fixes for these diagnostics delete code, so the fix steps never apply them.
$codeDeletingDiagnostics = @('IDE0051', 'IDE0052', 'IDE0060')

function Invoke-Step {
    param(
        [Parameter(Mandatory)] [string] $Title,
        [Parameter(Mandatory)] [string[]] $Arguments
    )

    Write-Host ''
    Write-Host "==> $Title" -ForegroundColor Cyan
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        Write-Host "FAILED: $Title (exit code $LASTEXITCODE)" -ForegroundColor Red
        exit $LASTEXITCODE
    }
}

if (-not (Test-Path -LiteralPath $Solution -PathType Leaf)) {
    Write-Host "Solution not found: $Solution" -ForegroundColor Red
    exit 1
}
$Solution = (Resolve-Path -LiteralPath $Solution).Path

if (-not $VerifyOnly) {
    Invoke-Step 'dotnet format whitespace' @('format', 'whitespace', $Solution)
    Invoke-Step 'dotnet format style (warn, no code-deleting fixes)' (
        @('format', 'style', $Solution, '--severity', 'warn', '--exclude-diagnostics') + $codeDeletingDiagnostics)
    Invoke-Step 'dotnet format analyzers (warn, no code-deleting fixes)' (
        @('format', 'analyzers', $Solution, '--severity', 'warn', '--exclude-diagnostics') + $codeDeletingDiagnostics)
}

Invoke-Step 'Verify: dotnet format --verify-no-changes' @(
    'format', $Solution, '--verify-no-changes', '--severity', 'warn')
Invoke-Step 'Build' @('build', $Solution)

Write-Host ''
Write-Host 'Cleanup succeeded: formatted, verified and built.' -ForegroundColor Green
