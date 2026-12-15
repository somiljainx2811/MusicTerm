<#
 MusicTerm: set up, build and (optionally) install on Windows 10/11.

   powershell -ExecutionPolicy Bypass -File scripts\windows-setup.ps1            build + test
   powershell -ExecutionPolicy Bypass -File scripts\windows-setup.ps1 -Install   ...and publish to %LOCALAPPDATA%\MusicTerm with a Start Menu shortcut
#>
param([switch]$Install)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

function Say($m) { Write-Host "`n==> $m" -ForegroundColor Cyan }

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Say 'Installing the .NET 9 SDK with winget'
    winget install --id Microsoft.DotNet.SDK.9 -e --accept-package-agreements --accept-source-agreements
    $env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path', 'User')
}

Say 'Building'
dotnet build MusicTerm.sln -c Release
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

Say 'Running the test suite'
dotnet run --project tests\MusicTerm.Tests -c Release
if ($LASTEXITCODE -ne 0) { throw 'tests failed' }

if ($Install) {
    $dest = Join-Path $env:LOCALAPPDATA 'MusicTerm\app'
    Say "Publishing to $dest"
    dotnet publish src\MusicTerm\MusicTerm.csproj -c Release -r win-x64 --self-contained false -o $dest
    if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'MusicTerm.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $sc = $shell.CreateShortcut($lnk)
    $sc.TargetPath = Join-Path $dest 'musicterm.exe'
    $sc.WorkingDirectory = $dest
    $sc.Save()
    Say "Installed. Start it from the Start menu (MusicTerm), or run $dest\musicterm.exe"
} else {
    Say 'Done. Run it with:  dotnet run --project src\MusicTerm -c Release'
}
