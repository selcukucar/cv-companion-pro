param(
    [string]$WorkDirectory = (Join-Path $PSScriptRoot 'test-run'),
    [string]$PackageDirectory = (Join-Path $PSScriptRoot 'packages')
)

# Builds and runs every smoke test in its own portable folder, so no test touches real user data.
$ErrorActionPreference = 'Stop'
$work = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($WorkDirectory)
if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
$tests = 'ReleaseVerification', 'FeedbackSmoke', 'ReleasePdfSmoke', 'AccessibilitySmoke'
$failed = @()
foreach ($test in $tests) {
    $build = Join-Path $work "$test\app"
    $root = Join-Path $work "$test\output"
    New-Item -ItemType Directory -Force -Path $build, $root | Out-Null
    & (Join-Path $PSScriptRoot 'Build.ps1') -OutputDirectory $build -PackageDirectory $PackageDirectory -TestSource (Join-Path $PSScriptRoot "$test.cs")
    [IO.File]::WriteAllText((Join-Path $build 'portable.mode'), "portable`n")
    $exe = Join-Path $build 'ReleaseSmoke.exe'
    $stdout = Join-Path $work "$test\stdout.txt"
    $stderr = Join-Path $work "$test\stderr.txt"
    $run = Start-Process -FilePath $exe -ArgumentList "`"$root`"" -NoNewWindow -Wait -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $output = (Get-Content -LiteralPath $stdout, $stderr -ErrorAction SilentlyContinue) -join [Environment]::NewLine
    if ($run.ExitCode -eq 0) { Write-Host "PASS $test - $output" }
    else {
        Write-Host "FAIL $test (exit $($run.ExitCode))`n$output"
        $failed += $test
    }
}
if ($failed.Count -gt 0) { throw "Failed tests: $($failed -join ', ')" }
Write-Host 'All smoke tests passed.'
