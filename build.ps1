param([switch]$Preview)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$fx\csc.exe"
New-Item -ItemType Directory -Force build,release | Out-Null
$atlasHashes=@{
  'affection.png'='2B6FCC2EBEDD3F1B45C7F4C594F93B20C1ABF823D991D3FA80059955383D6938'
  'meal.png'='6E7E2012E020576FA184CC6F2FAE1E75E4C41C558E4C81FCA6A5F54FDF1CFDE7'
  'peek.png'='A51B1C7D8C2532AD93551D8486639A88CA49CEA1E1AE83DACBFF187A6A52B410'
}
foreach($name in $atlasHashes.Keys){
  $f=Get-Item -LiteralPath (Join-Path 'src' $name)
  if(($f.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-FileHash -LiteralPath $f.FullName).Hash -ne $atlasHashes[$name]){throw "Atlas changed: $name"}
}
$sheet = (Resolve-Path -LiteralPath 'src\poses.png').Path
if((Get-Item -LiteralPath $sheet).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid sprite path'}
if((Get-FileHash src\feelings.png).Hash -ne '2475D0FC9C7E9C609F6DA8E49D8439776E7C280CAB536A3D98CC41FDFC8509C3'){throw 'Expression atlas mismatch'}
$inputStream = [IO.File]::Open($sheet,'Open','Read','Read')
try {
  if((Get-FileHash -InputStream $inputStream -Algorithm SHA256).Hash -ne '08B5EC1EA185E154C8BBC04DD517697FB1096892BE7DEC66E279EC7E54445425'){throw 'Sprite source mismatch.'}
  $inputStream.Position=0
  Add-Type -AssemblyName System.Drawing
  $img=[Drawing.Bitmap]::FromStream($inputStream)
  $small=New-Object System.Drawing.Bitmap(128,128)
  $dc=[Drawing.Graphics]::FromImage($small)
  $dc.InterpolationMode='HighQualityBicubic'
  $dc.DrawImage($img,[Drawing.Rectangle]::new(0,0,128,128),[Drawing.Rectangle]::new(76,0,360,360),[Drawing.GraphicsUnit]::Pixel)
  $png=New-Object IO.MemoryStream
  $small.Save($png,[Drawing.Imaging.ImageFormat]::Png)
  $writer=New-Object IO.BinaryWriter([IO.File]::Create("$PSScriptRoot\build\Mipao.ico"))
  $writer.Write([byte[]]@(0,0,1,0,1,0,128,128,0,0,1,0,32,0))
  $writer.Write([int]$png.Length); $writer.Write([int]22); $writer.Write($png.ToArray())
  $writer.Dispose();$png.Dispose();$dc.Dispose();$small.Dispose();$img.Dispose()
  $refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
  $refs+=@('System','System.Core','System.Drawing','System.Xaml','System.Web.Extensions','System.Net.Http','System.IO.Compression','System.Windows.Forms','System.Security','Microsoft.CSharp','System.Xml') | ForEach-Object { "/r:$fx\$_.dll" }
  & $csc /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:src\manifest.xml /win32icon:build\Mipao.ico /resource:src\poses.png,poses.png /resource:src\feelings.png,feelings.png /resource:src\release-public.xml,release-public.xml /resource:src\Chat.xaml,Chat.xaml /resource:src\Uninstall.cmd,Uninstall.cmd /out:build\Mipao.exe @refs /resource:src\affection.png,affection.png /resource:src\meal.png,meal.png /resource:src\peek.png,peek.png src\Reels.cs src\Speech.cs src\Studio.cs src\Features.cs src\Computer.cs src\Brain.cs src\Billing.cs src\Whale.cs src\Rig.cs src\Chat.cs src\Pet.cs src\Snip.cs src\Main.cs src\Checks.cs src\Companion.cs src\Updater.cs
  if ($LASTEXITCODE) { throw "csc: $LASTEXITCODE" }
} finally {$inputStream.Dispose()}
Push-Location build
try {
  foreach($file in 'check-error.txt','preview.png','walls.png'){ if(Test-Path -LiteralPath $file){ Remove-Item -LiteralPath $file } }
  $p=Start-Process -FilePath "$PWD\Mipao.exe" -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
  if($p.ExitCode -ne 0 -or !(Test-Path preview.png) -or !(Test-Path walls.png)){
    if(Test-Path check-error.txt){Get-Content check-error.txt}
    throw "Check failed: $($p.ExitCode)"
  }
  Write-Host 'Local checks passed.'
}finally{Pop-Location}
if($Preview){
  $dir=Join-Path $PSScriptRoot 'build\preview-bubbles'
  New-Item -Path $dir -ItemType Directory -Force | Out-Null
  if((Get-Item $dir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Preview directory is a link'}
  foreach($name in 'Mipao.exe','Mipao-Studio.exe'){
    $target=Join-Path $dir $name
    Copy-Item -LiteralPath 'build\Mipao.exe' -Destination $target -Force
    if((Get-FileHash $target).Hash -ne (Get-FileHash 'build\Mipao.exe').Hash){throw 'Copy mismatch'}
  }
  Get-FileHash (Join-Path $dir '*.exe')|Format-List
  return
}
Copy-Item -LiteralPath 'build\Mipao.exe' -Destination 'release\Mipao-Setup.exe' -Force
Copy-Item -LiteralPath 'src\Uninstall.cmd' -Destination 'release\Uninstall.cmd' -Force
Copy-Item -LiteralPath 'build\preview.png' -Destination 'release\preview.png' -Force
Copy-Item -LiteralPath 'build\walls.png' -Destination 'release\walls.png' -Force
Copy-Item -LiteralPath 'build\moods.png' -Destination 'release\moods.png' -Force
if(Test-Path '使用说明.txt'){
  Copy-Item -LiteralPath '使用说明.txt' -Destination 'release\使用说明.txt' -Force
  Compress-Archive -LiteralPath 'release\Mipao-Setup.exe','release\使用说明.txt','release\Uninstall.cmd','release\preview.png' -DestinationPath 'release\Mipao-Windows.zip' -Force
}
Get-FileHash -LiteralPath build\Mipao.exe,release\Mipao-Setup.exe | Format-List


