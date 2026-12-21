using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

partial class Island {
 class Accessory {
  public string Name,Id;
  public bool Connected;
  public uint Category;
 }
 List<Accessory> devices=new List<Accessory>();
 Accessory connectedNotice;
 Radio bluetoothRadio;
 bool scanningDevices,initializedDevices;
 string radioStatus="Checking Bluetooth…";
 const string ConnectedKey="System.Devices.Aep.IsConnected";

 static string DeviceKind(Accessory a){
  var n=a.Name.ToLowerInvariant();
  if(n.Contains("buds")||n.Contains("pods")||n.Contains("earphone"))return "Earbuds";
  if(n.Contains("speaker")||n.Contains("soundbar")||((a.Category>>2)&1023)==0x105)return "Speaker";
  if(n.Contains("mouse")||(a.Category&0xfc0)==0x580)return "Mouse";
  if(n.Contains("keyboard")||(a.Category&0xfc0)==0x540)return "Keyboard";
  if(n.Contains("head")||n.Contains("audio")||(a.Category&0x1f00)==0x400)return "Headphones";
  if(n.Contains("phone")||(a.Category&0x1f00)==0x200)return "Phone";
  return "Bluetooth";
 }
 Border DeviceArt(Accessory a){
  string path;
  switch(DeviceKind(a)){
   case "Earbuds":path="M10 7 C0 6 0 21 10 20 L10 31 Q10 36 15 33 L15 12 Q15 7 10 7 Z M30 7 C40 6 40 21 30 20 L30 31 Q30 36 25 33 L25 12 Q25 7 30 7 Z M6 12 L6 15 M34 12 L34 15";break;
   case "Speaker":path="M12 3 H28 Q32 3 32 7 V33 Q32 37 28 37 H12 Q8 37 8 33 V7 Q8 3 12 3 Z M17 11 A3 3 0 1 1 23 11 A3 3 0 1 1 17 11 M13 25 A7 7 0 1 1 27 25 A7 7 0 1 1 13 25";break;
   case "Mouse":path="M8 16 A12 12 0 0 1 32 16 V24 A12 12 0 0 1 8 24 Z M20 10 V16";break;
   case "Keyboard":path="M2 10 H38 V30 H2 Z M7 16 H10 M14 16 H17 M21 16 H24 M28 16 H32 M11 24 H29";break;
   case "Phone":path="M10 3 H30 V37 H10 Z M17 32 H23";break;
   case "Headphones":path="M5 25 V19 A15 15 0 0 1 35 19 V25 M5 21 H12 V34 H8 Q5 34 5 30 Z M35 21 H28 V34 H32 Q35 34 35 30 Z";break;
   default:path="M9 10 L30 29 L20 37 V3 L30 11 L9 30";break;
  }
  var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=accent,StrokeThickness=2.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=40,Height=40,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  return Tile(icon,17,soft,52,52);
 }
 StackPanel AccessoryRow(Accessory a){
  var r=Row();r.Margin=new Thickness(0,3,0,3);r.Children.Add(DeviceArt(a));Gap(r,14);
  var info=new StackPanel{Width=255,VerticalAlignment=VerticalAlignment.Center};
  info.Children.Add(T(a.Name,16,true));info.Children.Add(T((a.Connected?"Connected":"Paired")+"  ·  "+DeviceKind(a),12,false,a.Connected?accent:dim));
  r.Children.Add(info);
  if(a.Connected)r.Children.Add(T("●",15,true,accent));
  return r;
 }
 async void SwitchRadio(){
  var radio=bluetoothRadio;if(radio==null||scanningDevices)return;
  try{
   var next=radio.State==RadioState.On?RadioState.Off:RadioState.On;
   if(await Read(Radio.RequestAccessAsync())!=RadioAccessStatus.Allowed||await Read(radio.SetStateAsync(next))!=RadioAccessStatus.Allowed)throw new UnauthorizedAccessException();
   ScanDevices();
  }catch(Exception e){Error("Bluetooth switch",e);Process.Start("ms-settings:bluetooth");}
 }
 void BluetoothPanel(StackPanel p){
  var top=Row();p.Children.Add(top);
  var status=T(radioStatus,15,true,accent);status.Width=295;top.Children.Add(status);
  if(bluetoothRadio!=null)top.Children.Add(Click(bluetoothRadio.State==RadioState.On?"Turn off":"Turn on",SwitchRadio,108,"Change the Windows Bluetooth radio",true));
  var list=new StackPanel();
  foreach(var a in devices.OrderByDescending(d=>d.Connected).ThenBy(d=>d.Name))list.Children.Add(AccessoryRow(a));
  if(devices.Count==0)list.Children.Add(T("Use Windows to pair or connect a device.",14,false,dim));
  p.Children.Add(new ScrollViewer{Content=list,Height=183,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,10,0,8)});
  var actions=Row();p.Children.Add(actions);
  actions.Children.Add(Click("Pair or connect",()=>Process.Start("ms-settings:bluetooth"),158,"Open Windows Bluetooth settings",true));
  actions.Children.Add(Click("Audio output",()=>Process.Start("ms-settings:sound"),140));actions.Children.Add(Click("Refresh",ScanDevices,100));
  Option("Show connection pop-ups",s.BluetoothPopups,()=>{s.BluetoothPopups=!s.BluetoothPopups;initializedDevices=false;});
 }
 async void ScanDevices(){
  if(scanningDevices||locked||testing||(!s.BluetoothPopups&&page!="Bluetooth"))return;
  scanningDevices=true;
  try{
   var radios=await Read(Radio.GetRadiosAsync());
   bluetoothRadio=radios.FirstOrDefault(r=>r.Kind==RadioKind.Bluetooth);
   var found=new List<Accessory>();
   string classic=BluetoothDevice.GetDeviceSelectorFromPairingState(true);
   foreach(var query in new[]{classic,BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)}){
    var items=await Read(DeviceInformation.FindAllAsync(query,new[]{ConnectedKey},DeviceInformationKind.AssociationEndpoint));
    foreach(var item in items){
     object state;
     var a=new Accessory{Id=item.Id,Name=String.IsNullOrWhiteSpace(item.Name)?"Bluetooth device":Clean(item.Name),
      Connected=item.Properties.TryGetValue(ConnectedKey,out state)&&true.Equals(state)};
      var old=devices.FirstOrDefault(d=>d.Id==a.Id);if(old!=null)a.Category=old.Category;
     if(a.Connected && query==classic && (old==null||!old.Connected)){
      try{using(var device=await Read(BluetoothDevice.FromIdAsync(a.Id))){if(device!=null)a.Category=device.ClassOfDevice.RawValue;}}catch(Exception ex){Error("Device icon",ex);}
     }
     found.Add(a);
    }
   }
   var added=found.FirstOrDefault(a=>a.Connected&&!devices.Any(d=>d.Connected&&(d.Id==a.Id||d.Name==a.Name)));
   string status=bluetoothRadio==null?"Bluetooth radio unavailable":bluetoothRadio.State==RadioState.On?"Bluetooth on":"Bluetooth off";
   bool changed=radioStatus!=status||devices.Count!=found.Count||found.Any(a=>!devices.Any(d=>d.Id==a.Id&&d.Name==a.Name&&d.Connected==a.Connected));
   devices=found;radioStatus=status;
   if(changed&&page=="Bluetooth")ShowPage(page);
   if(initializedDevices&&added!=null&&s.BluetoothPopups&&!locked&&page=="idle"&&!held&&!drag&&!resize&&approvalWindow==IntPtr.Zero&&DateTime.Now>until){
    connectedNotice=added;until=DateTime.Now.AddSeconds(5);ShowPage("device");
   }
   initializedDevices=true;
  }catch(Exception e){
   if(radioStatus!="Bluetooth unavailable"){Error("Bluetooth",e);radioStatus="Bluetooth unavailable";devices.Clear();if(page=="Bluetooth")ShowPage(page);}
  }finally{scanningDevices=false;}
 }
 void SampleDevices(){
  radioStatus="Bluetooth on";
  connectedNotice=new Accessory{Name="Studio Buds",Connected=true};
  devices=new List<Accessory>{connectedNotice,new Accessory{Name="Living room speaker",Connected=true},new Accessory{Name="Travel headphones"}};
 }
}
