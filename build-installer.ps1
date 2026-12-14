[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Compiler,
    [string]$DotNet = 'dotnet',
    [string]$PackageSource = ''
)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) { throw 'Укажите путь к makensis.exe из NSIS 3.11 или новее.' }
    $publishArguments = @('publish', '.', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-o', 'publish', '--nologo')
    if ($PackageSource) { $publishArguments += @('--source', $PackageSource) }
    & $DotNet @publishArguments
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать приложение.' }
    New-Item -ItemType Directory -Force 'dist' | Out-Null
    & $Compiler /INPUTCHARSET UTF8 /WX /V2 'installer.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать установщик.' }
    Get-Item -LiteralPath 'dist/ITWorkload-Player-Setup.exe' | Select-Object FullName, Length
}
finally { Pop-Location }

