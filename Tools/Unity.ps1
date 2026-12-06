param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Configure', 'Validate', 'Test', 'Build')]
    [string]$Action,
    [string]$EditorPath
)

$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$versionText = Get-Content -LiteralPath (Join-Path $projectPath 'ProjectSettings\ProjectVersion.txt') -Raw
$editorVersion = [regex]::Match($versionText, 'm_EditorVersion: (\S+)').Groups[1].Value
if (-not $EditorPath) {
    $EditorPath = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
}
if (-not (Test-Path -LiteralPath $EditorPath)) {
    throw "Unity $editorVersion not found. Supply -EditorPath with the path to Unity.exe."
}
$lockPath = Join-Path $projectPath 'Temp\UnityLockfile'
if (Test-Path -LiteralPath $lockPath) {
    try {
        $lockStream = [IO.File]::Open($lockPath, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        $lockStream.Dispose()
    } catch [IO.IOException] {
        throw 'Close this project in Unity before running batch commands.'
    }
}

$logDirectory = Join-Path $projectPath 'Logs'
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$logPath = Join-Path $logDirectory "$($Action.ToLowerInvariant()).log"
$unityArguments = @('-batchmode', '-nographics', '-projectPath', ('"' + $projectPath + '"'), '-logFile', ('"' + $logPath + '"'))
if ($Action -eq 'Test') {
    $resultPath = Join-Path $logDirectory 'playmode-results.xml'
    # -quit is intentionally omitted: the test runner exits when finished.
    $unityArguments += @('-runTests', '-testPlatform', 'PlayMode', '-testFilter', 'GlistPrison.Tests', '-testResults', ('"' + $resultPath + '"'))
} else {
    $method = switch ($Action) {
        'Configure' { 'Configure' }
        'Validate' { 'Validate' }
        'Build' { 'BuildWindows' }
    }
    $unityArguments += @('-executeMethod', "GlistPrison.Editor.ProjectSetup.$method", '-quit')
}

$unityProcess = Start-Process -FilePath $EditorPath -ArgumentList $unityArguments -WorkingDirectory $projectPath -WindowStyle Hidden -Wait -PassThru
if ($unityProcess.ExitCode -ne 0) {
    throw "Unity $Action failed (exit $($unityProcess.ExitCode)). See $logPath"
}
if ($Action -eq 'Test') {
    if (-not (Test-Path -LiteralPath $resultPath)) {
        throw "Test results were not created. See $logPath"
    }
    [xml]$results = Get-Content -LiteralPath $resultPath -Raw
    if ([int]$results.'test-run'.total -lt 1 -or $results.'test-run'.result -ne 'Passed') {
        throw "Tests did not pass. See $resultPath"
    }
}
Write-Output "Unity $Action succeeded. Log: $logPath"
