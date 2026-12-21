param([Parameter(Mandatory=$true)][string]$Installer)
$ErrorActionPreference='Stop'
$path=(Resolve-Path -LiteralPath $Installer).Path
$name=[IO.Path]::GetFileName($path)
if($name -cnotmatch '^Halo-Island-Setup-(\d+\.\d+\.\d+)\.msi$'){throw 'Unexpected installer name'}
$version=$Matches[1]
$p=New-Object Security.Cryptography.CspParameters 24
$p.KeyContainerName='HaloIsland.Release.v1'
$p.Flags='UseExistingKey'
$key=New-Object Security.Cryptography.RSACryptoServiceProvider $p
try{
    if($key.ToXmlString($false) -cne (Get-Content "$PSScriptRoot\UpdateKey.xml" -Raw).Trim()){throw 'Release key mismatch'}
    [byte[]]$payload=[Text.Encoding]::UTF8.GetBytes($name+[char]10)+[IO.File]::ReadAllBytes($path)
    $sig=$key.SignData($payload,'SHA256')
    if(!$key.VerifyData($payload,'SHA256',$sig)){throw 'Signature verification failed'}
    [IO.File]::WriteAllBytes("$path.sig",$sig)
}finally{$key.Dispose()}
