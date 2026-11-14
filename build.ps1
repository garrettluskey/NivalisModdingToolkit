param(
    [string]$GameDir = 'G:\SteamLibrary\steamapps\common\Nivalis Nights',
    [switch]$Deploy,
    [switch]$InstallHost,
    [switch]$VerifyMenu
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath (Join-Path $GameDir 'BepInEx\interop\Assembly-CSharp.dll'))) {
    throw 'Install BepInEx 6 Unity IL2CPP x64 and launch the game once to generate interop assemblies.'
}
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (!$dotnet) { $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
& $dotnet build (Join-Path $PSScriptRoot 'Module\NpcInspector.Module.csproj') -c Release "-p:GameDir=$GameDir" "-p:VerifyMenu=$VerifyMenu" --nologo
if ($LASTEXITCODE -ne 0) { throw 'NPC Inspector build failed.' }
if ($Deploy) {
    $hostPath = Join-Path $GameDir 'BepInEx\plugins\NpcInspector\NpcInspector.dll'
    $hostBuild = Join-Path $PSScriptRoot 'bin\Release\net6.0\NpcInspector.dll'
    $hostMatches = (Test-Path -LiteralPath $hostPath) -and ((Get-FileHash -LiteralPath $hostPath).Hash -eq (Get-FileHash -LiteralPath $hostBuild).Hash)
    if (!$hostMatches -and !$InstallHost) {
        throw 'Host missing or changed. Run with -Deploy -InstallHost, then restart the game. Module-only changes need only -Deploy.'
    }
    if (!$hostMatches) {
        New-Item -ItemType Directory -Path (Split-Path $hostPath) -Force | Out-Null
        Copy-Item -LiteralPath $hostBuild -Destination "$hostPath.tmp" -Force
        if (Test-Path -LiteralPath $hostPath) { [System.IO.File]::Replace("$hostPath.tmp", $hostPath, "$hostPath.previous") }
        else { [System.IO.File]::Move("$hostPath.tmp", $hostPath) }
        Write-Host 'Updated permanent host. Restart the game once to load it.'
    }
    $modulePath = Join-Path $GameDir 'BepInEx\NpcInspector\modules\NpcInspector.Module.dll'
    New-Item -ItemType Directory -Path (Split-Path $modulePath) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Module\bin\Release\net6.0\NpcInspector.Module.dll') -Destination "$modulePath.tmp" -Force
    if (Test-Path -LiteralPath $modulePath) { [System.IO.File]::Replace("$modulePath.tmp", $modulePath, "$modulePath.previous") }
    else { [System.IO.File]::Move("$modulePath.tmp", $modulePath) }
    Write-Host 'Published module. A running 0.2.0 host reloads it within one second; F7 forces a reload.'
}
