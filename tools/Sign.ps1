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
  Write-Host "$tag signed $hash"
}finally{$rsa.Dispose()}
