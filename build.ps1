$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$fx\csc.exe"
New-Item -ItemType Directory -Force build,release | Out-Null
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
  & $csc /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:src\manifest.xml /win32icon:build\Mipao.ico /resource:src\poses.png,poses.png /resource:src\feelings.png,feelings.png /resource:src\release-public.xml,release-public.xml /resource:src\Chat.xaml,Chat.xaml /resource:src\Uninstall.cmd,Uninstall.cmd /out:build\Mipao.exe @refs src\Features.cs src\Computer.cs src\Brain.cs src\Whale.cs src\Rig.cs src\Chat.cs src\Pet.cs src\Snip.cs src\Main.cs src\Checks.cs src\Companion.cs src\Updater.cs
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


