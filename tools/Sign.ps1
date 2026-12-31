param([switch]$Init)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$pub=Join-Path $root 'src\release-public.xml'
$csp=[Security.Cryptography.CspParameters]::new(24)
$csp.KeyContainerName='MipaoPet-felix1919810-release-1'
$csp.Flags=[Security.Cryptography.CspProviderFlags]::UseNonExportableKey
if(!$Init){$csp.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey}
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
try{
  if($Init){
    if(Test-Path $pub){throw 'Refusing to overwrite release trust anchor'}
    [IO.File]::WriteAllText($pub,$rsa.ToXmlString($false),[Text.Encoding]::ASCII)
    return
  }
  if([IO.File]::ReadAllText($pub) -cne $rsa.ToXmlString($false)){throw 'Wrong signing identity'}
  $file=Join-Path $root 'release\Mipao-Setup.exe'
  $v=[version](Get-Item $file).VersionInfo.FileVersion
  if($v.Revision -ne 0){throw 'Use a 3-part semantic version with revision 0'}
  $tag="v$($v.ToString(3))"
  $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
  $msg=[Text.Encoding]::ASCII.GetBytes("felix1919810/MipaoPet|$tag|Mipao-Setup.exe|$hash")
  $sig=$rsa.SignData($msg,'SHA256')
  if(!$rsa.VerifyData($msg,'SHA256',$sig)){throw 'Signature failed'}
  [IO.File]::WriteAllBytes("$file.sig",$sig)
  $descriptor=$tag+'|'+$hash+'|'+[Convert]::ToBase64String($sig)
  [IO.File]::WriteAllText((Join-Path $root 'release\Mipao-update.txt'),$descriptor,[Text.Encoding]::ASCII)
  $archive=Join-Path $root 'release\Mipao-Windows.zip'
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  Add-Type -AssemblyName System.IO.Compression
  # Allow the app to validate the enclosed executable offline. Sign the final ZIP afterwards.
  $container=[IO.Compression.ZipFile]::Open($archive,[IO.Compression.ZipArchiveMode]::Update)
  try{
    $prior=$container.GetEntry('Mipao-update.txt')
    if($prior){$prior.Delete()}
    $meta=$container.CreateEntry('Mipao-update.txt')
    $out=$meta.Open()
    try{$bytes=[Text.Encoding]::ASCII.GetBytes($descriptor);$out.Write($bytes,0,$bytes.Length)}finally{$out.Dispose()}
  }finally{$container.Dispose()}
  $z=[IO.Compression.ZipFile]::OpenRead($archive)
  try{
    $entries=@($z.Entries | Where-Object FullName -ceq 'Mipao-Setup.exe')
    if($entries.Count -ne 1){throw 'Expected one root-level installer'}
    $stream=$entries[0].Open()
    try{if((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $hash){throw 'Stale ZIP'}}finally{$stream.Dispose()}
    $zipHash=(Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
  }finally{$z.Dispose()}
  $zipMsg=[Text.Encoding]::ASCII.GetBytes("felix1919810/MipaoPet|$tag|Mipao-Windows.zip|$zipHash")
  $zipSig=$rsa.SignData($zipMsg,'SHA256')
  if(!$rsa.VerifyData($zipMsg,'SHA256',$zipSig)){throw 'ZIP signature failed'}
  $zipDescriptor=$descriptor+'|'+$zipHash+'|'+[Convert]::ToBase64String($zipSig)
  [IO.File]::WriteAllText((Join-Path $root 'release\Mipao-zip.txt'),$zipDescriptor,[Text.Encoding]::ASCII)
  Write-Host "$tag signed $hash"
}finally{$rsa.Dispose()}
