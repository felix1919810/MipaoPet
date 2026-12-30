# Run after Sign.ps1. Simulated HTTP only; no network or installation.
$ErrorActionPreference='Stop'
$release=Join-Path (Split-Path $PSScriptRoot -Parent) 'release'
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $release 'Mipao-Setup.exe'))
Add-Type -AssemblyName System.Net.Http
Add-Type -ReferencedAssemblies System.dll,System.Core.dll,System.Net.Http.dll -Path (Join-Path $PSScriptRoot 'UpdateTestTransport.cs')
foreach($mode in 'direct','deny','html','timeout','badExe','badZip','badMeta','error'){
    [UpdateTestTransport]::Check($asm,$release,$mode)
}
