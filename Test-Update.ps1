param([Parameter(Mandatory=$true)][string]$Installer)
$ErrorActionPreference='Stop'
$path=(Resolve-Path -LiteralPath $Installer).Path
if([IO.Path]::GetFileName($path) -cnotmatch '^Halo-Island-Setup-(\d+\.\d+\.\d+)\.msi$'){throw 'Unexpected installer name'}
$version=$Matches[1]
$app=Join-Path (Split-Path $path) 'Halo.exe'
function Test-Package([string]$VersionTag,[string]$Package,[int]$Expected){
    $arguments='--verify-update '+$VersionTag+' "'+$Package+'" "'+$path+'.sig"'
    $p=Start-Process -FilePath $app -ArgumentList $arguments -PassThru -Wait -WindowStyle Hidden
    if($p.ExitCode -ne $Expected){throw "Unexpected verification result $($p.ExitCode) for $VersionTag"}
}
Test-Package $version $path 0
Test-Package '99.99.99' $path 1
$corrupt=[IO.Path]::GetTempFileName()
try{
    $bytes=[IO.File]::ReadAllBytes($path)
    $bytes[100]=$bytes[100] -bxor 1
    [IO.File]::WriteAllBytes($corrupt,$bytes)
    Test-Package $version $corrupt 1
}finally{[IO.File]::Delete($corrupt)}
Write-Output 'Verified release signature. Rejected changed version and modified installer.'
