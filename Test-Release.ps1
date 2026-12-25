param([Parameter(Mandatory=$true)][string]$Installer)

$ErrorActionPreference='Stop'
$msi=(Resolve-Path -LiteralPath $Installer).Path
$bin=Split-Path -Parent $msi
$out=Join-Path $bin ("verification-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $out | Out-Null

# Administrative extraction leaves the user's registered installation alone.
$arguments="/a `"$msi`" /qn TARGETDIR=`"$out`" /l*v `"$out\extract.log`""
$extract=Start-Process msiexec.exe -ArgumentList $arguments -PassThru -Wait -WindowStyle Hidden
if($extract.ExitCode -ne 0){throw "Windows Installer returned $($extract.ExitCode). See $out\extract.log"}

foreach($name in 'Halo.exe','Welcome.txt','Report-Agent.ps1'){
    $original=Get-FileHash -LiteralPath (Join-Path $bin $name)
    $extracted=Get-FileHash -LiteralPath (Join-Path $out "Programs\$name")
    if($original.Hash -ne $extracted.Hash){throw "Installer mismatch for $name"}
}
$check=Start-Process -FilePath "$out\Programs\Halo.exe" -ArgumentList '--test' -WorkingDirectory $out -WindowStyle Hidden -PassThru -Wait
if($check.ExitCode -ne 0){throw "Self-test failed. Inspect $out\failure.txt"}
$lines=Get-Content -LiteralPath "$out\checks.txt"
foreach($label in 'Local playlists','Multiple media sessions','Clock editor bounds','Sun, moon and weather intelligence','Private defaults','Approval fixture','EQ sandbox apply and reset','Job progress','15-minute idle threshold and wake','Agent preview','Private fallback','Idle clock and banner transition'){
    if($lines -notcontains "$label`: True"){throw "Missing or failed check for $label"}
}
$lines
Write-Output "Verified installer. Previews saved to $out"
