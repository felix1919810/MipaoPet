$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
& "$fx\csc.exe" /nologo /target:exe /optimize+ /out:build\Animate.exe @refs "/r:$fx\System.Xaml.dll" /resource:src\poses.png,poses.png /resource:src\feelings.png,feelings.png src\Whale.cs src\Rig.cs tools\Animate.cs
if($LASTEXITCODE){throw "csc: $LASTEXITCODE"}
& .\build\Animate.exe
if($LASTEXITCODE){throw "Render: $LASTEXITCODE"}
Get-ChildItem release\*.gif | Select Name, Length

