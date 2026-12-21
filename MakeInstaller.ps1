param([string]$SigningThumbprint)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function Set-PublisherSignature([string]$Path){
 if(!$SigningThumbprint){return}
 $cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Thumbprint -eq $SigningThumbprint -and $_.HasPrivateKey } | Select-Object -First 1
 if(!$cert -or !$cert.Verify()){throw 'Trusted code signing certificate unavailable'}
 $result=Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
 if($result.Status -ne 'Valid' -or !$result.TimeStamperCertificate){throw "Publisher signature or timestamp failed for $Path"}
}
& .\build.ps1 -PublicBuild
if($LASTEXITCODE -ne 0){throw "Compile failed"}
Set-PublisherSignature "$PSScriptRoot\release\Halo.exe"
Copy-Item -LiteralPath .\Welcome.txt,.\Report-Agent.ps1 -Destination .\release
Set-Location release
$folder=$PWD.Path
$files=@('Halo.exe','Welcome.txt','Report-Agent.ps1')
@'
.OPTION EXPLICIT
.Set CabinetNameTemplate=Halo.cab
.Set DiskDirectoryTemplate=.
.Set Cabinet=on
.Set Compress=on
.Set CompressionType=MSZIP
.Set MaxDiskSize=0
.Set InfFileName=halo.inf
.Set RptFileName=halo.rpt
Halo.exe
Welcome.txt
Report-Agent.ps1
'@ | Set-Content bundle.ddf -Encoding ascii
& makecab /F bundle.ddf
if($LASTEXITCODE -ne 0){throw 'Cabinet failed'}
function Invoke-MsiMethod($o,$method,[object[]]$arguments=@()){
 $o.GetType().InvokeMember($method,'InvokeMethod',$null,$o,$arguments)
}
function Write-MsiTable([string]$name,[string]$cols,[string]$types,[string]$keys,[string[]]$rows){
 $all=@($cols,$types,"$name|$keys")+$rows
 $content=($all -join "`r`n").Replace('|',"`t").Replace('^','|')+"`r`n"
 [IO.File]::WriteAllText("$folder\$name.idt",$content,[Text.Encoding]::ASCII)
 try{Invoke-MsiMethod $database Import @($folder,"$name.idt")}catch{throw "$name - $_"}
}
$wi=New-Object -ComObject WindowsInstaller.Installer
$msi="$folder\Halo-Island-Setup-1.4.1.msi"
$database=Invoke-MsiMethod $wi OpenDatabase @($msi,[int]3)
$summary=$database.GetType().InvokeMember('SummaryInformation','GetProperty',$null,$database,@([int]20))
$props=@{2='Installation Database';3='Halo Island';4='Halo Island';5='Installer';7='Intel;1033';9=[guid]::NewGuid().ToString('B').ToUpperInvariant();14=500;15=10;18='Windows Installer';19=2}
foreach($id in $props.Keys){
 $summary.GetType().InvokeMember('Property','SetProperty',$null,$summary,@([int]$id,$props[$id]))
}
Invoke-MsiMethod $summary Persist
Write-MsiTable Property 'Property|Value' 's72|l0' Property @(
 'ProductName|Halo Island','ProductCode|{1E359350-328A-435C-98D6-8259B11DA438}','ProductVersion|1.4.1','ProductLanguage|1033','SecureCustomProperties|PREVHALO',
 'Manufacturer|Halo Island','UpgradeCode|{853B52A1-B47C-465A-A881-97BF25C0469D}','ARPNOMODIFY|1','DefaultUIFont|Normal','STARTLOGIN|1')
Write-MsiTable Directory 'Directory|Directory_Parent|DefaultDir' 's72|S72|l255' Directory @(
 'TARGETDIR||SourceDir','LocalAppDataFolder|TARGETDIR|.','LocalPrograms|LocalAppDataFolder|Programs','INSTALLDIR|LocalPrograms|HALOIS^Halo Island:.',
 'ProgramMenuFolder|TARGETDIR|.','StartupFolder|TARGETDIR|.','HALOMENU|ProgramMenuFolder|.','HALOLOGIN|StartupFolder|.')
Write-MsiTable Component 'Component|ComponentId|Directory_|Attributes|Condition|KeyPath' 's72|S38|s72|i2|S255|S72' Component @(
 'HaloApp|{7FEF6FD2-8146-4B31-9980-5A6F74106B4D}|INSTALLDIR|4||HaloMarker',
 'HaloStart|{2C773317-A2DE-484C-A859-9D2B8F440933}|HALOLOGIN|4|STARTLOGIN|LoginMarker')
Write-MsiTable Registry 'Registry|Root|Key|Name|Value|Component_' 's72|i2|l255|L255|L0|s72' Registry @(
 'HaloMarker|1|Software\HaloIsland|InstallPath|[INSTALLDIR]|HaloApp',
 'LoginMarker|1|Software\HaloIsland|Startup|#1|HaloStart')
Write-MsiTable Feature 'Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes' 's38|S38|L64|L255|I2|i2|S72|i2' Feature @('Main||Halo Island||1|1|INSTALLDIR|0')
Write-MsiTable FeatureComponents 'Feature_|Component_' 's38|s72' 'Feature_|Component_' @('Main|HaloApp','Main|HaloStart')
Write-MsiTable File 'File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence' 's72|s72|l255|i4|S72|S20|I2|i4' File @(
 "Halo.exe|HaloApp|Halo.exe|$((Get-Item Halo.exe).Length)|1.4.1.0||512|1",
 "Welcome.txt|HaloApp|Welcome.txt|$((Get-Item Welcome.txt).Length)|||512|2",
 "Report-Agent.ps1|HaloApp|REPORT~1.PS1^Report-Agent.ps1|$((Get-Item Report-Agent.ps1).Length)|||512|3")
Write-MsiTable Media 'DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source' 'i2|i4|L64|S255|S32|S72' DiskId @('1|3||#Halo.cab||')
Write-MsiTable Shortcut 'Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir' 's72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72' Shortcut @(
 'StartLink|HALOMENU|HALOIS~1^Halo Island|HaloApp|[#Halo.exe]||Halo Island desktop companion||||1|INSTALLDIR',
 'LoginLink|HALOLOGIN|HALOIS~1^Halo Island|HaloStart|[#Halo.exe]||Halo Island desktop companion||||1|INSTALLDIR')
Write-MsiTable Signature 'Signature|FileName|MinVersion|MaxVersion|MinSize|MaxSize|MinDate|MaxDate|Languages' 's72|s255|S20|S20|I4|I4|I4|I4|S255' Signature @()
Write-MsiTable RegLocator 'Signature_|Root|Key|Name|Type' 's72|i2|s255|S255|I2' Signature_ @('BuildString|2|SOFTWARE\Microsoft\Windows NT\CurrentVersion|CurrentBuildNumber|2')
Write-MsiTable AppSearch 'Property|Signature_' 's72|s72' 'Property|Signature_' @('OSBUILD|BuildString')
Write-MsiTable LaunchCondition 'Condition|Description' 's255|l255' Condition @('Installed OR OSBUILD >= 17763|Halo Island needs Windows 10 build 17763 or later.')
Write-MsiTable Upgrade 'UpgradeCode|VersionMin|VersionMax|Language|Attributes|Remove|ActionProperty' 's38|S20|S20|S255|i4|S255|s72' 'UpgradeCode|VersionMin|VersionMax|Language|Attributes' @('{853B52A1-B47C-465A-A881-97BF25C0469D}||1.4.1||0||PREVHALO')
Write-MsiTable InstallExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' Action @(
 'FindRelatedProducts|NOT Installed|150','RemoveExistingProducts|PREVHALO|1510',
 'AppSearch||50','LaunchConditions||100','CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500',
 'ProcessComponents||1600','UnpublishFeatures||1800','RemoveRegistryValues||2600','RemoveShortcuts||3200','RemoveFiles||3500','RemoveFolders||3600',
 'InstallFiles||4000','CreateShortcuts||4500','WriteRegistryValues||5000','RegisterUser||6000','RegisterProduct||6100',
 'PublishFeatures||6300','PublishProduct||6400','InstallFinalize||6600')
Write-MsiTable AdminExecuteSequence 'Action|Condition|Sequence' 's72|S255|I2' Action @('CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500','InstallAdminPackage||3900','InstallFiles||4000','InstallFinalize||6600')
Write-MsiTable AdminUISequence 'Action|Condition|Sequence' 's72|S255|I2' Action @('CostInitialize||800','FileCost||900','CostFinalize||1000','ExecuteAction||1300')
Write-MsiTable InstallUISequence 'Action|Condition|Sequence' 's72|S255|I2' Action @('AppSearch||50','LaunchConditions||100','CostInitialize||800','FileCost||900','Welcome|NOT Installed|950','CostFinalize||1000','ExecuteAction||1300','Done|NOT REMOVE|-1')
Write-MsiTable TextStyle 'TextStyle|FaceName|Size|Color|StyleBits' 's72|s32|i2|I4|I2' TextStyle @('Normal|Segoe UI|9||0','Headline|Segoe UI|17|6560000|1')
Write-MsiTable Dialog 'Dialog|HCentering|VCentering|Width|Height|Attributes|Title|Control_First|Control_Default|Control_Cancel' 's72|i2|i2|i2|i2|I4|L128|s50|S50|S50' Dialog @('Welcome|50|50|328|178|3|Halo Island Setup|Login|Install|Cancel','Done|50|50|328|150|3|Halo Island Setup|Finish|Finish|Finish')
Write-MsiTable CheckBox 'Property|Value' 's72|S64' Property @('STARTLOGIN|1')
Write-MsiTable Control 'Dialog_|Control|Type|X|Y|Width|Height|Attributes|Property|Text|Control_Next|Help' 's72|s50|s20|i2|i2|i2|i2|I4|S50|L0|S50|L50' 'Dialog_|Control' @(
 'Welcome|Title|Text|18|12|288|31|3||{&Headline}Halo Island||',
 'Welcome|Desc|Text|19|50|286|49|3||Music, notifications and agent progress in one desktop companion. Free for your Windows account. Optional agent and notification access starts off.||',
 'Welcome|Login|CheckBox|18|105|290|18|3|STARTLOGIN|Start Halo Island when I sign in|Install|',
 'Welcome|Install|PushButton|156|141|74|22|3||Install|Cancel|',
 'Welcome|Cancel|PushButton|238|141|72|22|3||Cancel|Login|',
 'Done|Title|Text|18|12|290|32|3||{&Headline}Halo Island is installed||',
 'Done|Desc|Text|19|50|284|44|3||Open Halo Island from the Start menu. Right-click the island for settings. To exit, use the system tray icon.||',
 'Done|Finish|PushButton|234|111|76|22|3||Finish|Finish|')
Write-MsiTable ControlEvent 'Dialog_|Control_|Event|Argument|Condition|Ordering' 's72|s50|s50|s255|S255|I2' 'Dialog_|Control_|Event|Argument|Condition' @('Welcome|Install|EndDialog|Return|1|1','Welcome|Cancel|EndDialog|Exit|1|1','Done|Finish|EndDialog|Return|1|1')
$view=Invoke-MsiMethod $database OpenView @('INSERT INTO `_Streams` (`Name`, `Data`) VALUES (?, ?)')
$rec=Invoke-MsiMethod $wi CreateRecord @([int]2)
$rec.GetType().InvokeMember('StringData','SetProperty',$null,$rec,@([int]1,'Halo.cab'))
Invoke-MsiMethod $rec SetStream @([int]2,"$folder\Halo.cab")
Invoke-MsiMethod $view Execute @($rec)
Invoke-MsiMethod $view Close
Invoke-MsiMethod $database Commit
foreach($obj in @($view,$rec,$summary,$database,$wi)){
 if([Runtime.InteropServices.Marshal]::IsComObject($obj)){
  [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($obj)
 }
}
Set-Location $PSScriptRoot
Set-PublisherSignature $msi
Get-Item $msi | Select-Object Name,Length
