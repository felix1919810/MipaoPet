param([switch]$Reels)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
& "$fx\csc.exe" /nologo /target:exe /optimize+ /out:build\Animate.exe @refs "/r:$fx\System.Xaml.dll" /resource:src\poses.png,poses.png /resource:src\feelings.png,feelings.png /resource:src\affection.png,affection.png /resource:src\meal.png,meal.png /resource:src\peek.png,peek.png src\Reels.cs src\Speech.cs src\Whale.cs src\Rig.cs tools\Animate.cs
if($LASTEXITCODE){throw "csc: $LASTEXITCODE"}
if($Reels){
  & .\build\Animate.exe --reels
  if($LASTEXITCODE){throw "Motion render: $LASTEXITCODE"}
  Get-Item 'build\preview-bubbles\Mipao-Motion.gif' | Select-Object FullName,Length
  return
}
& .\build\Animate.exe
if($LASTEXITCODE){throw "Render: $LASTEXITCODE"}
Get-ChildItem release\*.gif | Select Name, Length

