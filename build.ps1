param([switch]$PublicBuild)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('PresentationFramework','PresentationCore','WindowsBase','UIAutomationClient','UIAutomationTypes') | ForEach-Object {"/r:$f\WPF\$_.dll"}
$refs+=@('System.Runtime','System.Runtime.WindowsRuntime','System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.ObjectModel','System.Collections','System.Threading.Tasks','System.Runtime.InteropServices.WindowsRuntime') | ForEach-Object {"/r:$f\$_.dll"}
$refs+=@('Foundation','Media','Storage','UI','ApplicationModel','System','Data','Graphics','Devices','Networking','Security') | ForEach-Object {"/r:$env:windir\System32\WinMetadata\Windows.$_.winmd"}
if($PublicBuild){
 New-Item -ItemType Directory -Force -Path release | Out-Null
 & "$f\csc.exe" /nologo /target:winexe /optimize+ /win32icon:Halo.ico /out:release\Halo.exe @refs Island.cs Approvals.cs Companion.cs Player.cs MediaDeck.cs Playlists.cs ScreenSaver.cs Weather.cs Sky.cs Daylight.cs ClockLayout.cs Version.cs /resource:images\Terrain.png,Terrain.png /resource:images\Atmosphere.png,Atmosphere.png Bluetooth.cs Updates.cs /resource:UpdateKey.xml,UpdateKey.xml
}else{
 & "$f\csc.exe" /nologo /target:winexe /optimize+ /win32icon:Halo.ico /out:Halo.exe @refs Island.cs Approvals.cs Companion.cs Player.cs MediaDeck.cs Playlists.cs ScreenSaver.cs Weather.cs Sky.cs Daylight.cs ClockLayout.cs Version.cs /resource:images\Terrain.png,Terrain.png /resource:images\Atmosphere.png,Atmosphere.png Bluetooth.cs Updates.cs /resource:UpdateKey.xml,UpdateKey.xml
}
exit $LASTEXITCODE
