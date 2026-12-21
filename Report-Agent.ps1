param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9_-]{1,40}$')][string]$Name,
    [Parameter(Mandatory=$true)][ValidateLength(1,100)][string]$Status,
    [ValidateRange(-1,100)][int]$Percent=-1,
    [ValidateRange(0,604800)][int]$SecondsLeft=0
)
$ErrorActionPreference='Stop'
$folder=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'HaloIsland\Agents'
[IO.Directory]::CreateDirectory($folder) | Out-Null
$path=Join-Path $folder ($Name+'.txt')
if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Choose a regular file.' }
$line=$Status -replace '[\r\n\t]',' '
if($Percent -ge 0 -or $SecondsLeft -gt 0){$line="Halo1`t$Percent`t$SecondsLeft`t$line"}
[IO.File]::WriteAllText($path,$line)
