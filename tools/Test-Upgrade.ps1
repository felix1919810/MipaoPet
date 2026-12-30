param([Parameter(Mandatory=$true)][string]$Previous)
$ErrorActionPreference='Stop'
$old=(Resolve-Path $Previous).Path
$root=Split-Path $PSScriptRoot -Parent
$current=Join-Path $root 'release\Mipao-Setup.exe'
$tag='v'+([version](Get-Item $current).VersionInfo.FileVersion).ToString(3)
$sig=[IO.File]::ReadAllBytes("$current.sig")
$work=Join-Path $root ('build\update-test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$prior=Join-Path $work 'Mipao.exe'
$backup=Join-Path $work 'Mipao.previous'
$stage=Join-Path $work 'next.tmp'
Copy-Item -LiteralPath $old -Destination $prior
Copy-Item -LiteralPath $current -Destination $stage
$orig=(Get-FileHash -LiteralPath $prior).Hash
if([version](Get-Item $prior).VersionInfo.FileVersion -ge [version](Get-Item $current).VersionInfo.FileVersion){throw 'Need an older version'}
$asm=[Reflection.Assembly]::LoadFrom($current)
$t=$asm.GetType('Mipao.Updater',$true)
$swap=$t.GetMethod('Swap',[Reflection.BindingFlags]'Static,NonPublic')
$check=$t.GetMethod('CheckFile',[Reflection.BindingFlags]'Static,NonPublic')
$replace=[Delegate]::CreateDelegate([Action[string,string,string,byte[]]],$swap)
$validate=[Delegate]::CreateDelegate([Action[string,string,byte[]]],$check)
function Reject([byte[]]$testSig){
    $blocked=$false
    try{$replace.Invoke($stage,$prior,$tag,$testSig)}
    catch{
        if($_.Exception.GetBaseException() -isnot [Security.Cryptography.CryptographicException]){throw}
        $blocked=$true
    }
    if(!$blocked -or (Test-Path $backup) -or (Get-FileHash $prior).Hash -ne $orig){throw 'Rejected package modified installation'}
}
$bad=$sig.Clone();$bad[0]=$bad[0] -bxor 1;Reject $bad
$validate.Invoke($stage,$tag,$sig)
$bytes=[IO.File]::ReadAllBytes($stage);$bytes[512]=$bytes[512] -bxor 1
[IO.File]::WriteAllBytes($stage,$bytes);Reject $sig
Copy-Item -LiteralPath $current -Destination $stage -Force
$replace.Invoke($stage,$prior,$tag,$sig)
if((Get-FileHash $backup).Hash -ne $orig -or (Get-FileHash $prior).Hash -ne (Get-FileHash $current).Hash){throw 'Wrong upgrade contents'}
Write-Host 'PASS: bad signature and changed bytes rejected; older file upgraded; previous version preserved.'
