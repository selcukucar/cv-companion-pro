param(
    [Parameter(Mandatory=$true)][string]$InnoCompiler,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$outputFolder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputFolder -Force | Out-Null
$stage = Join-Path $PSScriptRoot ('release-stage-' + [Guid]::NewGuid().ToString('N'))
$build = Join-Path $stage 'app'
$portable = Join-Path $stage 'portable'
& (Join-Path $PSScriptRoot 'Build.ps1') -OutputDirectory $build
$assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $build 'OzgecmisAsistani.exe')).Version
# File names keep three parts (2026.12.0) for the update checker; people see 2026.12.
$version = $assemblyVersion.ToString(3)
$displayVersion = if ($assemblyVersion.Build -gt 0) { $version } else { $assemblyVersion.ToString(2) }

# Inno Setup reads a script without a byte order mark in the system code page, which would garble "Selçuk Uçar".
$installer = Join-Path $PSScriptRoot 'installer.iss'
$bytes = [IO.File]::ReadAllBytes($installer)
if (!($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)) { throw 'installer.iss must be saved as UTF-8 with a byte order mark.' }

& $InnoCompiler "/DBuildDir=$build" "/DOutputDir=$outputFolder" "/DAppVersion=$version" "/DAppDisplayVersion=$displayVersion" $installer
if ($LASTEXITCODE -ne 0) { throw "Kurulum paketi derlenemedi ($LASTEXITCODE)." }

New-Item -ItemType Directory -Path $portable -Force | Out-Null
Get-ChildItem -LiteralPath $build | Copy-Item -Destination $portable -Recurse
[IO.File]::WriteAllText((Join-Path $portable 'portable.mode'), "portable\n")
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $portable
$runtimeLink = "[InternetShortcut]`r`nURL=https://dotnet.microsoft.com/download/dotnet-framework/net48`r`n"
[IO.File]::WriteAllText((Join-Path $portable 'Microsoft .NET Framework 4.8.url'), $runtimeLink, [Text.Encoding]::ASCII)
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath (Join-Path $outputFolder "OzgecmisAsistani-$version-portable.zip") -Force