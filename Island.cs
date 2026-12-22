using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Windows.Media.Control;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Forms=System.Windows.Forms;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Path=System.IO.Path;
class Settings {
 public bool AutoUpdate=true,BluetoothPopups=true;
 public bool ScreenSaver=true;
 public int AwayMinutes=15;
 public string WeatherCity="";
 public bool Fahrenheit=false;
 public bool CompanionLayout=false,Activity=false;
 public bool Seconds=false,Twelve=false,AutoPet=true,Shortcut=true,Approvals=false;
 public int[] Gains=new int[5];
 public double ClockWidth=36,ClockX=.5,ClockY=.88; public int Scene=0,View=0; public bool SmartSky=true;
 public double Speed=100,Strength=80;
 public int Accent=0,DisplaySeconds=6;
 public string Screen="";
 public double Width=238,X=.5,Y=0;
 public string Theme="Device",Names="Hermes, Codex, Claude, Cursor, Gemini, Copilot, Ollama, OpenCode, Aider, Goose, Windsurf, OpenClaw";
 public bool AgentPreviews=false,Visualizer=true;
 public bool Glass=true,Alerts=false,Private=true,Hover=true,Agents=false;
}
partial class Island:Window {
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HaloIsland");
 static string file=Path.Combine(home,"preferences.json"), inbox=Path.Combine(home,"Agents");
 static JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16384};
 static List<string> log=new List<string>();
 static void Error(string part,Exception ex){lock(log){log.Insert(0,DateTime.Now.ToString("T")+"   "+part+"   "+ex.GetType().Name+"   "+ex.HResult.ToString("X"));if(log.Count>40)log.RemoveAt(40);}}
 Settings s=new Settings();
 Forms.NotifyIcon tray;
 Border shell=new Border();
 StackPanel body;
 TextBlock unread,clock,track,artist,time,agents,mini,play,status,stats,badge;
 Image cover;
 BitmapSource pet,art;
 string title="",by="",agentLine="",message="",source="Windows",access="Visible banners",media="Waiting",page="idle";
 bool light,held,drag,resize,playing,busy,scanning,locked,testing;
 double targetW,targetH,startW,startX,startY,origLeft,origTop,scale=1,elapsed,duration;
 DateTime until,away,inside,lastMedia;
 Rect area;
 Session session;
 GlobalSystemMediaTransportControlsSessionManager manager;
 List<string> active=new List<string>();
 string selected="";
 Wave wave;

 IntPtr handle;
 bool hotkey;
 Border avatar;
 Image miniPet;
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 IntPtr KeyHook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
 if(msg==0x312&&w.ToInt32()==71&&!locked){handled=true;Peek();}return IntPtr.Zero;}
 void Bind(){
 if(hotkey)UnregisterHotKey(handle,71);
 hotkey=s.Shortcut&&RegisterHotKey(handle,71,0x4003,0x48);
 }
 string Clock(){return DateTime.Now.ToString((s.Twelve?"h":"HH")+":mm"+(s.Seconds?":ss":"")+(s.Twelve?" tt":""));}
 bool AgentProcess(string name){return s.Names.Split(',').Any(v=>v.Trim().Length>0&&(String.Equals(v.Trim(),name,StringComparison.OrdinalIgnoreCase)||String.Equals(v.Trim()+"-agent",name,StringComparison.OrdinalIgnoreCase)));}
 IntPtr approvalWindow;
 string approvalApp="";
 bool readingApprovals;
 async void Approvals(){
 if(!s.Agents||!s.Alerts||!s.Approvals||locked||readingApprovals)return;
 readingApprovals=true;
 try{
 Prompt candidate=null;string found="";IntPtr target=IntPtr.Zero;
 await Task.Run(()=>{
 EnumWindows((hwnd,arg)=>{
 if(!IsWindowVisible(hwnd)||hwnd==handle)return true;
 try{
 int id;GetWindowThreadProcessId(hwnd,out id);
 using(var proc=Process.GetProcessById(id)){
 if(!AgentProcess(proc.ProcessName)||proc.SessionId!=currentSession)return true;
 var root=AutomationElement.FromHandle(hwnd);
 var labels=Once.Concat(new[]{"Allow for this session"});
 var conditions=labels.Select(x=>(System.Windows.Automation.Condition)new PropertyCondition(AutomationElement.NameProperty,x,PropertyConditionFlags.IgnoreCase)).ToArray();
 var button=root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new OrCondition(conditions)));
 if(button!=null&&!button.Current.IsOffscreen&&button.Current.IsEnabled){found=proc.ProcessName;target=hwnd;candidate=FindPrompt(hwnd,found,id);return false;}
 }}catch(Exception){return true;}return true;},IntPtr.Zero);});
 if(locked||!s.Approvals||!s.Agents||!s.Alerts)return;
 bool fresh=target!=IntPtr.Zero&&(approvalWindow!=target||(candidate!=null&&!candidate.Same(pending)));
 bool changed=fresh||target!=approvalWindow||(pending!=null&&candidate==null);
 approvalWindow=target;approvalApp=found;pending=candidate;
 if(changed&&!submitting&&page=="main")ShowPage(page);
 if(changed&&!submitting&&page=="review"&&reviewButton==null&&candidate!=null){ShowPage("review");}
 else if(changed&&!submitting&&page=="review"){
  reviewVersion++;
  if(reviewButton!=null)reviewButton.IsEnabled=false;
  if(reviewNotice!=null)reviewNotice.Text="Request changed or closed. Refresh to review.";
 }
 if(fresh)Notify(found+" · Approval requested",candidate!=null?"Click for response options":"Review the request in "+found);
 }catch(Exception e){Error("Approvals",e);}finally{readingApprovals=false;}
 }
 void FocusApproval(){OpenAgentWindow(approvalApp,approvalWindow);}
 readonly List<string> recent=new List<string>();
 int toastCount=-1;
 void Connect(){
 try{var l=UserNotificationListener.Current;
 var a=l.GetAccessStatus();if(a==UserNotificationListenerAccessStatus.Allowed){listener=l;access="Windows notifications";}else access="Visible banners · "+a;}
 catch(Exception e){Error("Listener",e);access="Visible banners only";}
 }
 static string apo=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"EqualizerAPO","config");
 static string baseEq=Path.Combine(apo,"config.txt"),extraEq=Path.Combine(apo,"HaloIsland.txt");
 static int[] hz={60,250,1000,4000,12000};
 static string Curve(int[] gains){
 int peak=Math.Max(0,gains.Max());
 return "# Halo Island EQ\r\nPreamp: -"+peak+" dB\r\nGraphicEQ: "+String.Join("; ",hz.Select((f,i)=>f+" "+gains[i]))+"\r\n";}
 void ApplyEq(int[] gains,TextBlock result){
 try{
 if(!File.Exists(baseEq))throw new FileNotFoundException();
 string config=File.ReadAllText(baseEq);
 if(File.Exists(extraEq)&&!File.ReadAllText(extraEq).StartsWith("# Halo Island EQ"))throw new IOException();
 if(!config.Contains("Include: HaloIsland.txt")&&!File.Exists(baseEq+".before-halo"))File.Copy(baseEq,baseEq+".before-halo");
 File.WriteAllText(extraEq,Curve(gains),Encoding.ASCII);
 if(!config.Contains("Include: HaloIsland.txt"))File.AppendAllText(baseEq,"\r\n# Halo Island adjustments\r\nInclude: HaloIsland.txt\r\n",Encoding.ASCII);
 s.Gains=gains;Save();
 result.Text="Applied  ·  "+Math.Max(0,gains.Max())+" dB of headroom";
 }catch(Exception e){Error("Equalizer",e);result.Text="Could not apply. Check Equalizer APO and Diagnostics.";}
 }
 void Equalizer(StackPanel p){
 var info=T(File.Exists(baseEq)?"Equalizer APO    /    Adjust your current tuning":"Equalizer APO config unavailable",13,true,accent);p.Children.Add(info);
 var row=Row();p.Children.Add(row);var sliders=new List<Slider>();
 for(int i=0;i<5;i++){
 var col=new StackPanel{Width=84};row.Children.Add(col);
 var value=T(s.Gains[i]+" dB",12,true);value.HorizontalAlignment=HorizontalAlignment.Center;col.Children.Add(value);
 var band=new Slider{Orientation=Orientation.Vertical,Minimum=-9,Maximum=9,TickFrequency=1,IsSnapToTickEnabled=true,Height=110,Value=s.Gains[i],HorizontalAlignment=HorizontalAlignment.Center};
 band.ValueChanged+=delegate{value.Text=band.Value.ToString("+0;-0;0")+" dB";info.Text="Preview settings  ·  Select Apply to hear changes";};col.Children.Add(band);sliders.Add(band);
 var label=T(new[]{"60 Hz","250 Hz","1 kHz","4 kHz","12 kHz"}[i],12,false,dim);label.HorizontalAlignment=HorizontalAlignment.Center;col.Children.Add(label);
 }
 var presets=Row();p.Children.Add(presets);
 Action<int[]> set=g=>{for(int i=0;i<5;i++)sliders[i].Value=g[i];};
 presets.Children.Add(Click("Original",()=>set(new int[5]),95));presets.Children.Add(Click("Bass",()=>set(new[]{3,1,0,-1,0}),80));presets.Children.Add(Click("Voice",()=>set(new[]{-3,-1,2,3,0}),80));presets.Children.Add(Click("Bright",()=>set(new[]{0,-1,0,2,3}),80));
 presets.Children.Add(Click("Apply",()=>ApplyEq(sliders.Select(b=>(int)b.Value).ToArray(),info),80,"Save adjustments",true));
 p.Children.Add(T("Original + Apply restores your base sound. Changes affect APO devices.",12,false,dim));
 }

 static double Clamp(double v,double min,double max){return Math.Max(min,Math.Min(v,max));}
 static string Clean(string t){return new string((t??"").Where(c=>!char.IsControl(c)).Take(140).ToArray()).Trim();}
 static Color C(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 Brush B(string hex){return new SolidColorBrush(C(hex));}
 Brush fg{get{return B(light?"#14192A":"#F7F9FF");}}
 Brush dim{get{return B(light?"#535E73":"#B3BED6");}}
 Brush accent{get{return B((light?deep:bright)[s.Accent]);}}
 Brush soft{get{return B(light?"#120F1A38":"#17FFFFFF");}}
 TextBlock T(string text,double size=13,bool strong=false,Brush color=null){
 return new TextBlock{Text=text,Foreground=color??fg,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 Border Tile(UIElement child,double radius,Brush fill,double w=0,double h=0){
 var b=new Border{Child=child,CornerRadius=new CornerRadius(radius),Background=fill,VerticalAlignment=VerticalAlignment.Center};if(w>0)b.Width=w;if(h>0)b.Height=h;return b;}
 Border Click(string label,Action action,double w=32,string tip="",bool chosen=false){
 var t=T(label,13,true,chosen?accent:fg);t.HorizontalAlignment=HorizontalAlignment.Center;
 if(label.Length==1 && label[0]>=0xe000)t.FontFamily=new FontFamily("Segoe MDL2 Assets");
 var b=Tile(t,15,chosen?soft:Brushes.Transparent,w,30);b.Cursor=Cursors.Hand;if(tip!="")b.ToolTip=tip;
 b.MouseEnter+=delegate{b.Background=soft;};b.MouseLeave+=delegate{b.Background=chosen?soft:Brushes.Transparent;};
 b.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;action();};return b;}
 void Gap(Panel p,double w){p.Children.Add(new Border{Width=w});}
 void Line(Panel p){p.Children.Add(new Border{Background=soft,Width=1,Height=68,Margin=new Thickness(13,0,13,0)});}
 Image Pic(BitmapSource src,double size){return new Image{Source=src,Width=size,Height=size,Stretch=Stretch.Uniform};}
 void Theme(){
 light=s.Theme=="Light"||(s.Theme=="Device"&&Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))!=0);
 var a=C(light?"#F9FCFF":"#141925");var z=C(light?"#DFE8F5":"#050710");
 a=Tint(a,light?.065:.095);z=Tint(z,.028);
 if(s.Glass){a.A=241;z.A=223;}
 shell.Background=new LinearGradientBrush(a,z,76);shell.BorderBrush=B(light?"#DBFFFFFF":"#44CDE1FF");shell.BorderThickness=new Thickness(1);
 }
 void Place(){
 if(page=="saver"){Left=display.Left;Top=display.Top;return;}
 Left=area.Left+(area.Width-Width)*s.X;Top=area.Top+(area.Height-Height)*s.Y;
 double r=page=="idle"?18:24;
 shell.CornerRadius=new CornerRadius(s.Y<=.001?5:r,s.Y<=.001?5:r,s.Y>=.999?5:r,s.Y>=.999?5:r);
 }
 void ShowPage(string name){
 if(page=="saver"&&name!="saver")LeaveFullScreen();
 reviewVersion++;page=name;Theme();body=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 shell.Child=body;targetW= Math.Min(area.Width,name=="idle"?s.Width:name=="player"?330:name=="main"?786:name=="alert"?430:490);
 targetH=name=="idle"?56:name=="player"?488:name=="main"?136:name=="alert"?80:name=="settings"?548:name=="alerts"?480:name=="review"?398:350;
 if(name=="Screen saver")targetH=510;if(name=="Appearance")targetH=622;
 if(name=="settings")targetH=626; if(name=="Bluetooth")targetH=408; if(name=="device"){targetH=84;targetW=390;}
 if(name=="saver"){BuildSaver();}
 else if(name=="idle"){Compact();
 }else if(name=="device"){body.Children.Add(AccessoryRow(connectedNotice));}else if(name=="alert"){
 var p=new StackPanel{Width=382};p.Children.Add(T(source,12,true,accent));p.Children.Add(T(message,15,true));body.Children.Add(p);
 }else if(name=="main") MainPanel();else if(name=="player")Player();else Utility();
 Update();Place();
 }
 void MainPanel(){
 var top=Row();body.Children.Add(top);
 top.Children.Add(Click("Now",()=>Cycle(),56,"Switch media session",true));
 top.Children.Add(Click("Agents",()=>Open("agents"),70));var alertsButton=Click("Alerts",()=>Open("alerts"),58);unread=(TextBlock)alertsButton.Child;top.Children.Add(alertsButton);
 top.Children.Add(Click("Equalizer",()=>Open("equalizer"),94));top.Children.Add(Click(approvalWindow!=IntPtr.Zero?"Review request":"Approvals",()=>Open("review"),130,"Review a pending request",approvalWindow!=IntPtr.Zero));top.Children.Add(Click("Player",()=>Open("player"),74));top.Children.Add(Click("Devices",()=>Open("Bluetooth"),76));top.Children.Add(Click(held?"Unpin":"Pin",()=>{held=!held;ShowPage("main");},60,"Keep expanded",held));
 top.Children.Add(Click("\uE713",()=>Open("settings"),36,"Settings"));
 top.Children.Add(Click("\uE70D",Collapse,34,"Collapse"));
 var row=Row();body.Children.Add(row);
 var album=new Grid{Width=74,Height=74,Background=new LinearGradientBrush(C("#5553A8"),C("#167E84"),45)};
 album.Cursor=Cursors.Hand;album.ToolTip="Open player";album.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Open("player");};
 album.Clip=new RectangleGeometry(new Rect(0,0,74,74),15,15);
 var note=T("♫",32,true,Brushes.White);note.HorizontalAlignment=HorizontalAlignment.Center;album.Children.Add(note);
 cover=Pic(art,74);cover.Stretch=Stretch.UniformToFill;album.Children.Add(cover);row.Children.Add(album);Gap(row,12);
 var music=new StackPanel{Width=204};row.Children.Add(music);track=T("",15,true);artist=T("",12,false,dim);music.Children.Add(TitleLane(track,false));music.Children.Add(artist);
 var keys=Row();music.Children.Add(keys);
 keys.Children.Add(Click("\uE892",()=>Control(-1),33,"Previous"));
 var pb=Click("\uE768",()=>Control(0),38,"Play or pause",true);play=(TextBlock)pb.Child;keys.Children.Add(pb);
 keys.Children.Add(Click("\uE893",()=>Control(1),33,"Next"));Gap(keys,6);time=T("",11,false,dim);keys.Children.Add(time);
 wave=new Wave{Width=204,Height=18,Level=level,Phase=phase,Cursor=Cursors.Hand,On=accent,Off=dim};music.Children.Add(wave);
 wave.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Seek(e.GetPosition(wave).X/204);};
 Line(row);var cal=new StackPanel{Width=196};row.Children.Add(cal);
 var days=Row();cal.Children.Add(days);
 for(int i=-3;i<=3;i++){
 var date=DateTime.Today.AddDays(i);var d=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
 var wd=T(date.ToString("ddd",System.Globalization.CultureInfo.InvariantCulture).Substring(0,1),10,false,dim);wd.HorizontalAlignment=HorizontalAlignment.Center;d.Children.Add(wd);
 var n=T(date.Day.ToString(),13,true,i==0?accent:fg);n.HorizontalAlignment=HorizontalAlignment.Center;d.Children.Add(n);days.Children.Add(Tile(d,11,i==0?soft:Brushes.Transparent,28,38));}
 clock=T("",20,true);clock.HorizontalAlignment=HorizontalAlignment.Center;cal.Children.Add(clock);
 Line(row);var sys=new StackPanel{Width=136};row.Children.Add(sys);sys.Children.Add(T("SYSTEM",10,true,dim));stats=T("",12,true);sys.Children.Add(stats);
 agents=T("",12,true,accent);sys.Children.Add(agents);
 avatar=Tile(pet!=null?(UIElement)Pic(pet,56):T("  ☿",24,true,accent),30,soft,60,60);
 avatar.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Open("agents");};avatar.Cursor=Cursors.Hand;avatar.ToolTip="Hermes · agents";row.Children.Add(avatar);
 if(area.Width<786){shell.Child=null;shell.Child=new Viewbox{Child=body,Width=area.Width-18};}
 }
 void Open(string name){held=true;ShowPage(name);if(name=="Bluetooth")ScanDevices();}
 void Collapse(){held=false;Save();until=DateTime.MinValue;inside=DateTime.MaxValue;ShowPage("idle");}
 void Save(){if(testing)return;try{Directory.CreateDirectory(home);File.WriteAllText(file,json.Serialize(s));}catch(Exception ex){Error("Save",ex);}}
 void Refresh(){Save();ShowPage(page);}
 void Option(string label,bool value,Action toggle){
 var r=Row();var t=T(label,14);t.Width=360;r.Children.Add(t);r.Children.Add(Click(value?"On":"Off",()=>{toggle();Refresh();},66,"",value));body.Children.Add(r);}
 void Utility(){
 var head=Row();body.Children.Add(head);head.Children.Add(Click("\uE72B",()=>{if(page=="Appearance"){Save();Open("Screen saver");return;}if(page=="Screen saver"){Save();Open("settings");return;}held=false;ShowPage("main");},36,"Back"));
 var h=T("  "+char.ToUpper(page[0])+page.Substring(1),18,true);h.Width=350;head.Children.Add(h);head.Children.Add(Click("\uE711",Collapse));
 var p=new StackPanel{Width=426,Margin=new Thickness(0,10,0,0)};body.Children.Add(p);
 if(page=="Bluetooth"){BluetoothPanel(p);}else if(page=="Updates"){UpdatesPanel(p);}else if(page=="Appearance"){SkyOptions(p);}else if(page=="Screen saver"){SaverOptions(p);}else if(page=="review"){ReviewPanel(p);}else if(page=="equalizer"){Equalizer(p);
 }else if(page=="settings"){
 var themes=Row();p.Children.Add(themes);foreach(var theme in new[]{"Device","Dark","Light"})themes.Children.Add(Click(theme,()=>{s.Theme=theme;Refresh();},108,"",theme==s.Theme));
 themes.Children.Add(Click("Screen saver",()=>{Save();Open("Screen saver");},102,"Flip clock and inactivity timer",true));
 Palettes(p);
 var dock=Row();p.Children.Add(dock);
 foreach(var pos in new[]{"↖","↑","↗","↙","↓","↘"}){int index=dock.Children.Count;dock.Children.Add(Click(pos,()=>{s.X=index%3*.5;s.Y=index/3;Refresh();},66,"Dock to edge"));}
 var lab=T("Resting width   "+s.Width.ToString("0")+" px",12,false,dim);p.Children.Add(lab);
 var slider=new Slider{Minimum=164,Maximum=480,Value=s.Width,Height=26};slider.ValueChanged+=delegate{s.Width=slider.Value;lab.Text="Resting width   "+s.Width.ToString("0")+" px";};slider.MouseLeftButtonUp+=delegate{Save();};p.Children.Add(slider);
 Option("12-hour clock",s.Twelve,()=>s.Twelve=!s.Twelve);
 Option("Show seconds",s.Seconds,()=>s.Seconds=!s.Seconds);
 Option("Live audio visualizer",s.Visualizer,()=>{s.Visualizer=!s.Visualizer;level=0;});
 Option("Glass transparency",s.Glass,()=>s.Glass=!s.Glass);
 Option("Expand on hover",s.Hover,()=>s.Hover=!s.Hover);
 Option("Codex task activity and time estimates",s.Activity,()=>{s.Activity=!s.Activity;jobs.Clear();});
 Option("Agent detection",s.Agents,()=>{s.Agents=!s.Agents;approvalWindow=IntPtr.Zero;active.Clear();jobs.Clear();agentLine="";});
 Option("Notification banners",s.Alerts,()=>{s.Alerts=!s.Alerts;agentNotice=agentMessage=message="";recent.Clear();seen=null;approvalWindow=IntPtr.Zero;if(s.Alerts)Connect();else listener=null;});
 Option("Hide non-agent notification text",s.Private,()=>{s.Private=!s.Private;message="";recent.Clear();});
 var extra=Row();body.Children.Add(extra);extra.Children.Add(Click("Bluetooth",()=>Open("Bluetooth"),205));extra.Children.Add(Click("Updates",()=>Open("Updates"),205));var bottom=Row();body.Children.Add(bottom);bottom.Children.Add(Click("Agents",()=>Open("agents"),88));bottom.Children.Add(Click("Diagnostics",()=>Open("diagnostics"),125));bottom.Children.Add(Click("Alerts",()=>Open("alerts"),90));bottom.Children.Add(Click("Exit island",Close,108));
 body.Children.Add(T("Drag a blank area to move  ·  Drag the resting edges to resize",12,false,dim));
 }else if(page=="agents"){
 var petRow=Row();p.Children.Add(petRow);agentIcon=Pic(pet,42);petRow.Children.Add(agentIcon);Gap(petRow,10);petRow.Children.Add(T(hotkey?"Ctrl + Alt + H  ·  Cycle agents":s.Shortcut?"Shortcut unavailable":"Agent help",13,true,accent));
 if(File.Exists(Path.Combine(hermes,@"bin\hermes.exe")))petRow.Children.Add(Click("Open Hermes",()=>{
 try{Process.Start(new ProcessStartInfo(Path.Combine(hermes,@"bin\hermes.exe")){WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),UseShellExecute=true});Collapse();}
 catch(Exception e){Error("Hermes",e);status.Text="Hermes launch failed";}},112,"Start Hermes in a terminal",true));
 if(approvalWindow!=IntPtr.Zero)petRow.Children.Add(Click("Review",()=>Open("review"),90,"Review request",true));
 status=T("",14,true,accent);status.TextWrapping=TextWrapping.Wrap;p.Children.Add(new ScrollViewer{Height=58,Content=status,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 p.Children.Add(T("Process names, separated by commas",12,false,dim));
 var names=new TextBox{Text=s.Names,Height=54,TextWrapping=TextWrapping.Wrap,MaxLength=512,Padding=new Thickness(5)};p.Children.Add(names);
 var r=Row();p.Children.Add(r);r.Children.Add(Click("Save names",()=>{s.Names=names.Text;Refresh();},116,"",true));r.Children.Add(Click("Open status folder",()=>Process.Start("explorer.exe",inbox),165));
 Option("Animate resting pet",s.AutoPet,()=>{s.AutoPet=!s.AutoPet;walk.X=0;});
 Option("Ctrl + Alt + H to cycle agents",s.Shortcut,()=>{s.Shortcut=!s.Shortcut;Bind();});
 }else if(page=="alerts"){
 p.Children.Add(T(s.Alerts?access:"Notifications off",16,true,accent));
 var history=new StackPanel();foreach(string line in recent)history.Children.Add(T(line,13));if(recent.Count==0)history.Children.Add(T("No recent notifications",13,false,dim));
 p.Children.Add(new ScrollViewer{Height=122,Content=history,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 if(listener==null)p.Children.Add(Click("Request Windows access",RequestAccess,200,"",true));
 if(approvalWindow!=IntPtr.Zero||agentNotice!="")p.Children.Add(Click("Review "+(approvalWindow!=IntPtr.Zero?approvalApp:agentNotice),()=>Open("review"),240,"",true));
 var length=Row();p.Children.Add(length);length.Children.Add(T("Banner duration   ",12,false,dim));foreach(int n in new[]{3,6,10,20})length.Children.Add(Click(n+"s",()=>{s.DisplaySeconds=n;Refresh();},60,"",s.DisplaySeconds==n));
 p.Children.Add(Click("Preview banner",()=>{if(s.Alerts){held=false;Notify("Halo","Your island is ready");}},160));
 p.Children.Add(Click("Clear history",()=>{agentNotice=agentMessage=message="";recent.Clear();ShowPage(page);},150));
 Option("Show agent notification text",s.AgentPreviews,()=>{s.AgentPreviews=!s.AgentPreviews;recent.Clear();agentNotice=agentMessage=message="";until=DateTime.MinValue;});
 Option("Detect visible agent approval buttons",s.Approvals,()=>{s.Approvals=!s.Approvals;approvalWindow=IntPtr.Zero;});
 }else{
 p.Children.Add(T("Media   "+media,13,true,accent));p.Children.Add(T("Notifications   "+access,13));p.Children.Add(T("No message or track history on disk",12,false,dim));
 var query=new TextBox{Padding=new Thickness(4),MaxLength=70};p.Children.Add(T("Filter errors by component or code",12,false,dim));p.Children.Add(query);
 var errors=T("",12);errors.Height=112;p.Children.Add(errors);
 Action filter=()=>{lock(log){errors.Text=String.Join("\n",log.Where(x=>x.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0).Take(6));if(errors.Text=="")errors.Text="No matching errors";}};query.TextChanged+=delegate{filter();};filter();
 p.Children.Add(Click("Retry media",()=>{manager=null;Poll();},120,"",true));
 }
 }
 static async Task<T> Read<T>(Windows.Foundation.IAsyncOperation<T> op){
 for(int i=0;op.Status==Windows.Foundation.AsyncStatus.Started;i++){if(i>=160){op.Cancel();throw new TimeoutException();}await Task.Delay(25);}
 return op.GetResults();}
 static BitmapSource Decode(Stream stream){
 var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=160;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();return bmp;}
 async Task<BitmapSource> Artwork(Windows.Storage.Streams.IRandomAccessStreamReference thumb){
 if(thumb==null)return null;
 using(var stream=await Read(thumb.OpenReadAsync())){
 if(stream.Size>5000000)return null;
 using(var reader=new Windows.Storage.Streams.DataReader(stream)){
 uint len=await Read(reader.LoadAsync((uint)stream.Size));byte[] bytes=new byte[len];reader.ReadBytes(bytes);return Decode(new MemoryStream(bytes));}}}
 static string FullTitle(string text){return new string((text??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();}
 async void Poll(){
 if(busy||locked)return;busy=true;
 try{
 if(manager==null)manager=await Read(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
 var previousSource=session==null?null:session.SourceAppUserModelId;
 var sessions=manager.GetSessions();session=sessions.FirstOrDefault(x=>x.SourceAppUserModelId==selected)??manager.GetCurrentSession();
 if(session!=null&&session.SourceAppUserModelId!=previousSource){lastMedia=DateTime.MinValue;title=by="";art=null;}
 if(session==null){allowShuffle=allowRepeat=false;media="No active session";title=by="";art=null;playing=false;elapsed=duration=0;return;}
 media=session.SourceAppUserModelId.Split('!')[0];var infoNow=session.GetPlaybackInfo();
 allowShuffle=infoNow.Controls.IsShuffleEnabled;allowRepeat=infoNow.Controls.IsRepeatEnabled;shuffle=infoNow.IsShuffleActive??false;repeat=infoNow.AutoRepeatMode??Windows.Media.MediaPlaybackAutoRepeatMode.None;
 playing=infoNow.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
 var line=session.GetTimelineProperties();duration=line.EndTime.TotalSeconds;elapsed=line.Position.TotalSeconds;
 if(playing)elapsed+=Clamp((DateTimeOffset.Now-line.LastUpdatedTime).TotalSeconds,0,36000);
 elapsed=Clamp(elapsed,0,Math.Max(0,duration));
 if((DateTime.Now-lastMedia).TotalSeconds>=2){
 lastMedia=DateTime.Now;var info=await Read(session.TryGetMediaPropertiesAsync());
 if(title!=FullTitle(info.Title)||by!=Clean(info.Artist)||art==null){
  title=FullTitle(info.Title);by=Clean(info.Artist);art=null;
  try{art=await Artwork(info.Thumbnail);}catch(Exception ex){Error("Album cover",ex);}
 }
 }
 }catch(Exception e){Error("Media",e);media="Unavailable";manager=null;session=null;playing=allowShuffle=allowRepeat=false;title=by="";elapsed=duration=0;art=null;}
 finally{busy=false;Update();}
 }
 void Cycle(){try{if(manager==null)return;var list=manager.GetSessions().Select(x=>x.SourceAppUserModelId).ToList();if(list.Count==0)return;
 int i=session==null?-1:list.IndexOf(session.SourceAppUserModelId);selected=list[(i+1)%list.Count];lastMedia=DateTime.MinValue;title="";art=null;Poll();}catch(Exception e){Error("Sessions",e);}}
 async void Control(int n){try{if(session==null){Process.Start("spotify:");return;}
 if(!await Read(n==0?session.TryTogglePlayPauseAsync():n<0?session.TrySkipPreviousAsync():session.TrySkipNextAsync()))media="Control declined";lastMedia=DateTime.MinValue;Poll();}catch(Exception e){Error("Playback",e);}}
 async void Seek(double v){try{if(session!=null&&duration>0&&session.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled)await Read(session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(duration*Clamp(v,0,1)).Ticks));}catch(Exception e){Error("Seek",e);}}
 static string Stamp(double n){return ((int)n/60)+":"+((int)n%60).ToString("00");}
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 long prevIdle,prevTotal;int cpu;
 void Update(){
 if(page=="saver"){SyncSaver();return;}
 CompactStatus();
 if(page=="main")avatar.Visibility=AgentBusy?Visibility.Visible:Visibility.Collapsed;
 if(page=="agents")agentIcon.Visibility=AgentBusy?Visibility.Visible:Visibility.Collapsed;
 if(page=="agents")status.Text=s.Agents?(active.Count==0?"No matching agents running":String.Join("    ·    ",active)):"Detection off";
 if(page!="main"&&page!="player")return;
 track.Text=title!=""?title:session==null?"Play on Spotify":"Now playing";
 artist.Text=by!=""?by:session==null?"Start a Windows media app":media;
 cover.Source=art;time.Text=duration>0?Stamp(elapsed)+" / "+Stamp(duration):"— : —";play.Text=playing?"\uE769":"\uE768";
 wave.Fraction=duration>0?elapsed/duration:0;wave.InvalidateVisual();
 if(page=="player"){SyncPlayer();return;}
 clock.Text=DateTime.Now.ToString("MMM d   ")+Clock();agents.Text=s.Agents?(active.Count==0?"No agents":agentLine):"Agents off";agents.ToolTip=String.Join("\n",active);
 long idle,k,u;if(GetSystemTimes(out idle,out k,out u)&&k+u>prevTotal){cpu=(int)Clamp(100-100.0*(idle-prevIdle)/(k+u-prevTotal),0,100);prevIdle=idle;prevTotal=k+u;}
 var power=Forms.SystemInformation.PowerStatus.BatteryLifePercent;
 stats.Text="CPU  "+cpu+"%"+(power<=1?"   ·   "+(int)(power*100)+"% 🔋":"   ·   AC");
 }
 List<string> ScanAgents(string names,List<Job> reports,bool activity){
 var wanted=names.Split(',').Select(n=>n.Trim()).Where(n=>n!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 foreach(var proc in Process.GetProcesses())using(proc){try{if(proc.SessionId==currentSession)found.Add(proc.ProcessName);}catch(InvalidOperationException){}}
 var results=wanted.Where(n=>found.Contains(n)||found.Contains(n+"-agent")).ToList();
 string pidfile=Path.Combine(hermes,"gateway.pid");int pid;
 if(File.Exists(pidfile)&&new FileInfo(pidfile).Length<4096&&int.TryParse(System.Text.RegularExpressions.Regex.Match(File.ReadAllText(pidfile),@"(?:^\s*|""pid""\s*:\s*)(\d+)").Groups[1].Value,out pid)){
 try{using(var p=Process.GetProcessById(pid))if(p.SessionId==currentSession&&(p.ProcessName.StartsWith("python")||p.ProcessName.StartsWith("hermes"))&&!results.Contains("Hermes"))results.Add("Hermes");}catch(ArgumentException){}}
 foreach(string f in Directory.EnumerateFiles(inbox,"*.txt").Take(32).OrderByDescending(f=>File.GetLastWriteTimeUtc(f))){
 var item=new FileInfo(f);if(item.Length>512||(item.Attributes&FileAttributes.ReparsePoint)!=0||DateTime.UtcNow-item.LastWriteTimeUtc>TimeSpan.FromMinutes(2))continue;
 var name=Clean(Path.GetFileNameWithoutExtension(f));reports.Add(Report(name,File.ReadAllText(f),item.LastWriteTimeUtc));}
 if(activity&&results.Contains("Codex")&&!reports.Any(j=>j.Name.Equals("Codex",StringComparison.OrdinalIgnoreCase)))try{CodexJobs(reports);}catch(Exception ex){Error("Task activity",ex);}
 foreach(var r in reports)results.RemoveAll(n=>String.Equals(n,r.Name,StringComparison.OrdinalIgnoreCase));
 results.InsertRange(0,reports.Select(j=>j.Name+" · "+j.Title));
 return results;}
 int currentSession=Process.GetCurrentProcess().SessionId;
 string hermes=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData","Local","hermes");
 async void Scan(){if(scanning||locked||!s.Agents)return;scanning=true;
 try{var freshJobs=new List<Job>();bool enabled=s.Activity;var list=await Task.Run(()=>ScanAgents(s.Names,freshJobs,enabled));if(!s.Agents||enabled!=s.Activity||locked)return;
 jobs=freshJobs;
 if(firstScan&&s.Alerts){var change=list.Except(active).FirstOrDefault(n=>n.Contains(" · "));if(change!=null&&change.IndexOf("approval",StringComparison.OrdinalIgnoreCase)>=0)Notify(change.IndexOf("approval",StringComparison.OrdinalIgnoreCase)>=0?change.Split('·')[0].Trim()+" · Approval requested":"Agent update",change);}
 firstScan=true;active=list;agentLine=list.Count==0?"":list[0]+(list.Count>1?"  +"+(list.Count-1):"");Update();}
 catch(Exception e){Error("Agents",e);}finally{scanning=false;}}
 bool firstScan;
 string agentNotice="",agentMessage="";
 string AgentName(string app){
  if(!s.Agents||String.IsNullOrWhiteSpace(app))return "";
  var name=s.Names.Split(',').Select(t=>t.Trim()).FirstOrDefault(t=>t.Length>=2&&System.Text.RegularExpressions.Regex.IsMatch(app,@"(?i)(?:^|[\s._!-])"+System.Text.RegularExpressions.Regex.Escape(t)+@"(?:$|[\s._!-])"));
  return name??"";
 }
 bool AgentBanner(){return page=="idle"&&DateTime.Now<until&&agentNotice!=""&&AgentName(source)==agentNotice;}
 bool NoticeMismatch(){return DateTime.Now<until&&agentNotice!=""&&AgentName(source)==agentNotice&&!String.Equals(agentNotice,approvalApp,StringComparison.OrdinalIgnoreCase);}
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
 const string CodexFamily="OpenAI.Codex_2p2nqsd0c76g0";
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetPackageFamilyName(IntPtr process,ref uint size,StringBuilder family);
 static bool CodexHost(Process process){
  if(!process.ProcessName.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase))return false;
  IntPtr h=OpenProcess(0x1000,false,process.Id);
  if(h==IntPtr.Zero)return false;
  try{uint size=256;var family=new StringBuilder((int)size);
   return GetPackageFamilyName(h,ref size,family)==0&&family.ToString().Equals(CodexFamily,StringComparison.OrdinalIgnoreCase);
  }finally{CloseHandle(h);}
 }
 bool MatchesAgent(IntPtr hwnd,string name){
  if(hwnd==IntPtr.Zero||!IsWindowVisible(hwnd))return false;
  int pid;GetWindowThreadProcessId(hwnd,out pid);
  try{using(var p=Process.GetProcessById(pid)){
   return p.SessionId==currentSession&&(p.ProcessName.Equals(name,StringComparison.OrdinalIgnoreCase)||
    (name.Equals("Codex",StringComparison.OrdinalIgnoreCase)&&CodexHost(p)));
  }}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
 }
 IntPtr FindAgentWindow(string name){
  IntPtr best=IntPtr.Zero;
  EnumWindows((hwnd,arg)=>{
   try{
    if(!MatchesAgent(hwnd,name))return true;
    int pid;GetWindowThreadProcessId(hwnd,out pid);
    using(var p=Process.GetProcessById(pid)){
     if(p.MainWindowHandle==hwnd){best=hwnd;return false;}
    }
   }catch(Exception ex){Error("Find agent",ex);}
   return true;
  },IntPtr.Zero);
  return best;
 }
 bool openingAgent;
 Action noticeOpenAction;
 async Task<bool> ActivateAgent(string name,IntPtr preferred){
  if(String.IsNullOrWhiteSpace(name)||locked)return false;
  IntPtr hwnd=MatchesAgent(preferred,name)?preferred:FindAgentWindow(name);
  if(hwnd!=IntPtr.Zero){
   if(IsIconic(hwnd)){
    ShowWindowAsync(hwnd,9);
    for(int i=0;i<12&&IsIconic(hwnd);i++)await Task.Delay(35);
   }
   if(!locked&&MatchesAgent(hwnd,name)){
    SetForegroundWindow(hwnd);
    await Task.Delay(130);
    if(MatchesAgent(GetForegroundWindow(),name)&&!IsIconic(GetForegroundWindow()))return true;
   }
  }
  if(locked||!name.Equals("Codex",StringComparison.OrdinalIgnoreCase))return false;
  Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
    @"shell:AppsFolder\"+CodexFamily+"!App"){UseShellExecute=true});
  for(int i=0;i<40&&!locked;i++){
   await Task.Delay(125);
   if(MatchesAgent(GetForegroundWindow(),name)&&!IsIconic(GetForegroundWindow()))return true;
  }
  return false;
 }
 async void OpenAgentWindow(string name,IntPtr preferred){
  if(openingAgent||locked)return;openingAgent=true;
  var label=reviewNotice;
  if(label!=null)label.Text="Opening "+name+"…";
  try{
   if(await ActivateAgent(name,preferred)){if(page=="review"&&label==reviewNotice)Collapse();return;}
  }catch(Exception ex){Error("Open agent",ex);}
  finally{openingAgent=false;}
  if(label!=null)label.Text="Could not bring "+name+" forward. Try its taskbar icon.";
 }
 void Notify(string app,string bodyText){if(!s.Alerts||locked)return;if(page=="device")Collapse();source=Clean(app);
 var name=AgentName(source);
 message=name!=""?(s.AgentPreviews?Clean(bodyText):"Agent update · Click to review"):(s.Private?"New notification":Clean(bodyText));
 if(name!=""){
  if(String.IsNullOrWhiteSpace(message))message="Click to view agent options";
  agentNotice=name;agentMessage=message;peekUntil=DateTime.MinValue;
 if(!testing)Approvals();
 }
 recent.Insert(0,DateTime.Now.ToString("HH:mm")+"   "+source+"   "+message);if(recent.Count>30)recent.RemoveAt(30);
 if(page=="alerts"&&held)ShowPage("alerts");
 if(page=="main"&&held&&unread!=null){unread.Text="Alerts •";unread.Foreground=accent;}
 if(!held&&!drag&&!resize){until=DateTime.Now.AddSeconds(s.DisplaySeconds);if(page=="alerts")ShowPage("idle");CompactStatus();}
 if(page=="review"&&reviewButton==null&&name!="")ShowPage("review");}
 UserNotificationListener listener;
 async void RequestAccess(){try{var l=UserNotificationListener.Current;if(await Read(l.RequestAccessAsync())==UserNotificationListenerAccessStatus.Allowed){listener=l;access="Windows notifications";seen=null;}else access="Access declined · visible banners only";}
 catch(Exception e){Error("Listener",e);access="Visible banners only · package required";}if(page=="alerts")ShowPage(page);}
 HashSet<uint> seen;
 bool checking;
 delegate bool EnumProc(IntPtr hwnd,IntPtr arg);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc callback,IntPtr arg);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
 string Banner(bool hide){
 string result="";EnumWindows((hwnd,arg)=>{
 if(!IsWindowVisible(hwnd))return true;int id;GetWindowThreadProcessId(hwnd,out id);
 try{using(var p=Process.GetProcessById(id)){if(!String.Equals(p.ProcessName,"ShellExperienceHost",StringComparison.OrdinalIgnoreCase)&&!String.Equals(p.ProcessName,"ShellHost",StringComparison.OrdinalIgnoreCase))return true;}
 var root=AutomationElement.FromHandle(hwnd);
 var toast=root.FindFirst(TreeScope.Subtree,new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"ToastView"),new PropertyCondition(AutomationElement.ClassNameProperty,"ToastView"),new PropertyCondition(AutomationElement.AutomationIdProperty,"ToastContent")));
 if(toast==null||toast.Current.IsOffscreen)return true;
 result="Windows";if(!hide)result=String.Join("   ",toast.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)).Cast<AutomationElement>().Select(t=>t.Current.Name).Take(4));
 return false;}catch(Exception){return true;}},IntPtr.Zero);return result;}
 string previous="";
 async void CheckAlerts(){if(checking||locked||!s.Alerts)return;checking=true;
 try{if(listener!=null){
 var list=await Read(listener.GetNotificationsAsync(NotificationKinds.Toast));toastCount=list.Count;var ids=new HashSet<uint>(list.Select(x=>x.Id));
 if(seen!=null)foreach(var n in list.Where(x=>!seen.Contains(x.Id)).OrderBy(x=>x.CreationTime)){
 try{
 var bind=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
 var app=n.AppInfo==null?"Windows":n.AppInfo.DisplayInfo.DisplayName;
 var agent=AgentName(app);if(agent==""&&n.AppInfo!=null)agent=AgentName(n.AppInfo.AppUserModelId);
 Notify(agent==""?app:agent,bind==null||(agent==""?s.Private:!s.AgentPreviews)?"":String.Join("  ",bind.GetTextElements().Select(x=>x.Text).Where(x=>x!=agent)));}
 catch(Exception ex){Error("Toast",ex);Notify("Windows","New notification");}}
 seen=ids;
 }else{string next=await Task.Run(()=>Banner(s.Private));if(next!=""&&previous!=next)Notify("Windows",next);previous=next;}}
 catch(Exception e){Error("Notifications",e);listener=null;access="Visible banners";}finally{checking=false;}}
 void MonitorArea(Forms.Screen screen){
 var bounds=screen.Bounds;display=new Rect(bounds.Left/scale,bounds.Top/scale,bounds.Width/scale,bounds.Height/scale);
 s.Screen=screen.DeviceName;var rect=screen.WorkingArea;area=new Rect(rect.Left/scale,rect.Top/scale,rect.Width/scale,rect.Height/scale);
 }
 void MouseDownIsland(object sender,MouseButtonEventArgs e){
 if(page=="saver"){e.Handled=true;if(!editingClock)Wake();return;}
 if(page=="Screen saver"||page=="Appearance")return;
 if(e.Handled||e.OriginalSource is TextBox||page=="review"||page=="agents"||page=="diagnostics"||page=="Bluetooth"||page=="Updates"||page=="settings")return;
 var pt=Forms.Cursor.Position;startX=pt.X;startY=pt.Y;startW=s.Width;origLeft=Left;origTop=Top;
 double x=e.GetPosition(this).X;resize=page=="idle"&&!clockOnly&&(x<12||x>Width-12);drag=!resize;CaptureMouse();e.Handled=true;
 }
 void MoveIsland(object sender,MouseEventArgs e){
 double x=e.GetPosition(this).X;
 if(!drag&&!resize){Cursor=page=="idle"&&!clockOnly&&(x<12||x>Width-12)?Cursors.SizeWE:Cursors.Arrow;return;}
 var pt=Forms.Cursor.Position;double dx=(pt.X-startX)/scale,dy=(pt.Y-startY)/scale;
 if(resize){s.Width=Clamp(startW+dx*(startX/scale<origLeft+12?-1:1),164,480);targetW=s.Width+(extraSong?178:0);Width=targetW;IdleSize();Place();return;}
 MonitorArea(Forms.Screen.FromPoint(pt));s.X=Clamp((origLeft+dx-area.Left)/Math.Max(1,area.Width-Width),0,1);
 s.Y=Clamp((origTop+dy-area.Top)/Math.Max(1,area.Height-Height),0,1);Place();
 }
 void UpIsland(object sender,MouseEventArgs e){
 if(!drag&&!resize)return;var pt=Forms.Cursor.Position;bool tap=drag&&Math.Abs(pt.X-startX)+Math.Abs(pt.Y-startY)<5;
 drag=resize=false;ReleaseMouseCapture();Save();if(tap&&page=="idle"&&(AgentBanner()||approvalWindow!=IntPtr.Zero&&DateTime.Now>=peekUntil))Open("review");else if(tap&&page=="device")Open("Bluetooth");else if(tap&&(page=="idle"||page=="alert"))Open("main");
 }
 void Tick(){
 if(drag||resize||locked)return;
 if(page=="saver")SaverTick();
 if(page=="idle"&&IsMouseOver&&s.Hover&&(DateTime.Now-inside).TotalMilliseconds>390){if(AgentBanner()||approvalWindow!=IntPtr.Zero)Open("review");else ShowPage("main");}
 if((page=="alert"||page=="device")&&DateTime.Now>until){if(IsMouseOver&&s.Hover)ShowPage("main");else Collapse();}
 if(page=="main"&&!held&&!IsMouseOver&&(DateTime.Now-away).TotalMilliseconds>650)Collapse();
 if(Width!=targetW||Height!=targetH){
 double rate=page=="saver"?.18:.31;
 Width=Math.Abs(targetW-Width)<1?targetW:Width+(targetW-Width)*rate;Height=Math.Abs(targetH-Height)<1?targetH:Height+(targetH-Height)*rate;Place();}
 }
 void Every(int ms,Action action){var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};timer.Tick+=delegate{action();};timer.Start();}
 void Init(){
 scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
 MonitorArea(Forms.Screen.AllScreens.FirstOrDefault(a=>a.DeviceName==s.Screen)??Forms.Screen.PrimaryScreen);
 Width=s.Width;Height=56;ShowPage("idle");
 handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
 System.Windows.Interop.HwndSource.FromHwnd(handle).AddHook(KeyHook);Bind();if(s.Alerts)Connect();
 if(testing){Test();return;}
 InitUpdates();ScanDevices();Every(6000,ScanDevices);Every(125,CheckAway);
 Every(30000,()=>{if(!locked&&page=="saver")RefreshWeather();});
 try{File.WriteAllText(Path.Combine(home,"startup.txt"),"Process "+Process.GetCurrentProcess().Id+" · Ctrl+Alt+H registered: "+hotkey+" · Animation rows: "+frames.Count(f=>f!=null&&f.Count>0));}catch(Exception ex){Error("Startup check",ex);}
 var openSignal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\HaloIslandShow");
 Every(400,()=>{if(openSignal.WaitOne(0)&&!locked){Open("main");Activate();}});
 tray=new Forms.NotifyIcon{Text="Halo Island",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath)??System.Drawing.SystemIcons.Application,Visible=true};
 var menu=new Forms.ContextMenuStrip();menu.Items.Add("Settings",null,delegate{Open("settings");Activate();});menu.Items.Add("Top center",null,delegate{MonitorArea(Forms.Screen.PrimaryScreen);s.X=.5;s.Y=0;Collapse();Save();});menu.Items.Add("Exit Halo",null,delegate{Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Open("main");};
 SystemEvents.SessionSwitch+=(o,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(e.Reason==SessionSwitchReason.SessionLock){locked=true;agentNotice=agentMessage="";pending=null;approvalWindow=IntPtr.Zero;message="";recent.Clear();Hide();}if(e.Reason==SessionSwitchReason.SessionUnlock){locked=false;seen=null;Collapse();Show();}}));
 SystemEvents.DisplaySettingsChanged+=delegate{Dispatcher.BeginInvoke(new Action(()=>{MonitorArea(Forms.Screen.AllScreens.FirstOrDefault(a=>a.DeviceName==s.Screen)??Forms.Screen.PrimaryScreen);ShowPage(page);}));};
 SystemEvents.UserPreferenceChanged+=delegate{Dispatcher.BeginInvoke(new Action(()=>{if(s.Theme=="Device")ShowPage(page);}));};
 Every(30000,()=>{if(listener==null&&s.Alerts)Connect();});Every(125,Animate);Every(33,Visualize);Every(1000,CompactStatus);Every(3500,Approvals);Every(25,Tick);Every(1000,Poll);Every(2200,Scan);Every(1300,CheckAlerts);Scan();Poll();
 }
 async void Test(){
 try{
 Scan();Poll();CheckAlerts();
 await Task.Delay(500);
 for(int n=0;n<50&&(scanning||busy||checking);n++)await Task.Delay(100);
 ConnectMeter();var result=new List<string>{"Audio output meter: "+(meter!=null),"Hotkey: "+hotkey,"Listener: "+access,"Toast enumeration: "+(toastCount>=0),"EQ available: "+File.Exists(baseEq),"Agents detected: "+active.Count,"Hermes detected: "+active.Contains("Hermes"),"Pet: "+(pet!=null),"Media manager: "+(manager!=null),"Session: "+(session!=null),"Banner scan complete: "+!checking};
 var testFolder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"HaloCheck-"+Guid.NewGuid().ToString("N"))).FullName;
 var realBase=baseEq;var realExtra=extraEq;
 baseEq=Path.Combine(testFolder,"config.txt");extraEq=Path.Combine(testFolder,"HaloIsland.txt");File.WriteAllText(baseEq,"# test");
 ApplyEq(new[]{3,0,-2,0,1},T(""));ApplyEq(new int[5],T(""));
 bool eqOK=File.ReadAllText(baseEq+".before-halo")=="# test"&&File.ReadAllText(extraEq)==Curve(new int[5])&&File.ReadAllLines(baseEq).Count(x=>x=="Include: HaloIsland.txt")==1;
 result.Add("EQ sandbox apply and reset: "+eqOK);
 File.Delete(extraEq);File.Delete(baseEq+".before-halo");File.Delete(baseEq);Directory.Delete(testFolder);baseEq=realBase;extraEq=realExtra;
 result.Add("Approval fixture: "+await CheckApprovalUI());
 result.Add("Private defaults: "+(!s.Agents&&!s.Approvals&&!s.Activity&&!s.Alerts&&!s.AgentPreviews));
 bool oldPrivate=s.Private,oldPreview=s.AgentPreviews;s.Private=true;s.AgentPreviews=true;s.Agents=s.Alerts=true;
 Notify("Codex","Check the test changes");result.Add("Agent preview: "+(message=="Check the test changes"));Notify("Windows","Test notification");result.Add("Private fallback: "+(message=="New notification"));s.Private=oldPrivate;s.AgentPreviews=oldPreview;agentNotice=agentMessage="";
 result.Add("Sprite frames: "+String.Join(",",frames.Select(f=>f==null?0:f.Count)));
 result.Add("Active Codex task: "+jobs.Any(j=>j.Name=="Codex"));
 var sample=Report("Builder","Halo1\t62\t82\tRunning tests",DateTime.UtcNow);
 result.Add("Job progress: "+(sample.Percent==62&&sample.Info().Contains("left")));
 if(Environment.GetCommandLineArgs().Contains("--check-codex")){
  pending=null;approvalWindow=IntPtr.Zero;
  Notify("Codex","Test notification");Open("review");Activate();
  result.Add("Codex package window found: "+(FindAgentWindow("Codex")!=IntPtr.Zero));
  if(noticeOpenAction==null)throw new Exception("Missing Open Codex control");
  noticeOpenAction();
  for(int i=0;i<70&&openingAgent;i++)await Task.Delay(100);
  result.Add("Open Codex focused desktop app: "+(page=="idle"&&MatchesAgent(GetForegroundWindow(),"Codex")));
 }
 playing=false;title="Paused song";jobs.Clear();approvalWindow=IntPtr.Zero;until=DateTime.MinValue;
 ShowPage("idle");
 if(!clockOnly||targetH!=34||activityRow.Visibility!=Visibility.Collapsed)throw new Exception("Paused music should show only the clock");
 Notify("Windows","Clock test");if(clockOnly||targetH!=56)throw new Exception("Notification did not restore activity layout");
 until=DateTime.MinValue;CompactStatus();if(!clockOnly)throw new Exception("Clock did not return");
 result.Add("Idle clock and banner transition: True");
 var testCity=Environment.GetCommandLineArgs().FirstOrDefault(x=>x.StartsWith("--test-weather="));
 if(testCity!=null){
  s.WeatherCity=testCity.Substring(15);
  try{forecast=await Task.Run(()=>Lookup(s.WeatherCity));result.Add("Weather check: "+forecast.City);}
  catch(Exception ex){result.Add("Weather check failed: "+ex.Message);}
 }else{
  s.WeatherCity="Sample";
  forecast=new Forecast{City="Sample city",Query=s.WeatherCity,Summary="Partly cloudy",Code=2,Day=true,Degrees=19,Updated=DateTime.UtcNow};
 }
 uint stamp;
 if(!InputTime(out stamp)||Due(899999,0,15)||!Due(900000,0,15)||!Due(59999,uint.MaxValue,1))throw new Exception("Idle timer check failed");
 StartAway(unchecked(stamp-1),false);CheckAway();
 if(page!="idle")throw new Exception("Wake failed");
 StartAway(stamp,true);
 if(Width!=display.Width||Height!=display.Height||Left!=display.Left||Top!=display.Top||digits.Length!=4||shell.BorderThickness.Left!=0)throw new Exception("Full screen clock layout failed");
 result.Add("Full screen with weather: "+display.Width+" x "+display.Height);
 SetClock(DateTime.Today.AddHours(9).AddMinutes(59).AddSeconds(59));
 SetClock(DateTime.Today.AddHours(10));SaverTick();Wake();
 if(page!="Screen saver"||shell.Clip!=null||Width==display.Width)throw new Exception("Screen saver preview failed");
 held=false;
 result.Add("15-minute idle threshold and wake: True"); editingClock=true;StartAway(0,true);CheckLayout();FinishLayout(false);
 if(s.ClockWidth!=36||s.ClockX!=.5||s.ClockY!=.88)throw new Exception("Clock cancel changed settings");
 editingClock=true;StartAway(0,true);layoutSize=29;layoutX=.1;layoutY=.9;FinishLayout(true);
 if(s.ClockWidth!=29||s.ClockX!=.1||s.ClockY!=.9)throw new Exception("Clock save failed");
 s.ClockWidth=36;s.ClockX=.5;s.ClockY=.88;held=false;result.Add("Clock editor bounds: True");
 CheckSky();result.Add("Sun, moon and weather intelligence: True");if(SkyChoice(0,true)!=1||SkyChoice(0,false)!=4||SkyChoice(3,true)!=2||SkyChoice(63,false)!=3||SkyChoice(73,true)!=5||SkyChoice(45,true)!=6)throw new Exception("Weather scene selection failed");
 result.Add("Live scenes: True   Color themes: "+tones.Length);
 lock(log)result.AddRange(log);
 File.WriteAllLines("checks.txt",result);
 recent.Clear();message="";source="Windows";title="";by="";art=null;session=null;duration=elapsed=0;playing=false;active.Clear();agentLine="";jobs.Clear();jobs.Add(sample);approvalWindow=IntPtr.Zero;until=DateTime.MinValue;frameNumber=9;
 }catch(Exception ex){File.WriteAllText("failure.txt",ex.ToString());Environment.Exit(1);}
 SampleDevices();try{foreach(var name in new[]{"idle","main","Bluetooth","device","Updates","review","agents","equalizer","settings","diagnostics","alerts","alert","duet","song","player","saver","Screen saver","Appearance","clock","silent","Stars","Rain","Sunny","Snow","Clouds","Mist","Normal","Dawn","Sunset","Wind","Midnight","Layout"}){
 bool sceneTest=Array.IndexOf(scenes,name)>0;
 if(sceneTest){s.View=name=="Dawn"||name=="Stars"?1:name=="Sunset"||name=="Rain"?2:name=="Wind"||name=="Midnight"?3:0;s.Scene=Array.IndexOf(scenes,name);playing=true;title=FullTitle("Velvet Horizon — Juniper Lane · Extended studio version   "+new string('a',105)+" · End");s.Speed=100;s.Strength=80;}
 if(name=="clock"){playing=false;approvalWindow=IntPtr.Zero;jobs.Clear();until=DateTime.MinValue;}
 if(name=="review")approvalWindow=pending==null?IntPtr.Zero:pending.Window;if(name=="duet"||name=="song"||name=="player"){approvalWindow=IntPtr.Zero;title="Velvet Horizon";by="Juniper Lane";media="Spotify";playing=true;level=.95;phase=4.2;elapsed=158;duration=232;allowShuffle=allowRepeat=true;if(name!="duet")jobs.Clear();}
 if(name=="duet"||name=="song"){
  using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath))
   art=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
 }
 if(name=="Layout"){editingClock=true;s.Scene=8;s.View=1;s.ClockX=.05;s.ClockY=.94;s.ClockWidth=29;}
 ShowPage(sceneTest||name=="Layout"||name=="silent"?"saver":name=="duet"||name=="song"||name=="clock"?"idle":name);Animate();Width=targetW;Height=targetH;shell.Measure(new Size(Width,Height));shell.Arrange(new Rect(0,0,Width,Height));shell.UpdateLayout();
 if(sceneTest&&(!awaySong.Text.EndsWith("End")||!awaySong.RenderTransform.HasAnimatedProperties))throw new Exception("Long title animation failed");
 if(page=="saver"&&(awayMedia.Visibility==Visibility.Visible)!=playing)throw new Exception("Idle player visibility failed");
 if(name=="song"&&(petLane.Visibility!=Visibility.Collapsed||songCover.Source==null||songTile.Visibility!=Visibility.Visible))throw new Exception("Song-only layout failed");
 if(name=="duet"&&(petLane.Visibility!=Visibility.Visible||songCover.Source==null||songTile.Visibility!=Visibility.Visible))throw new Exception("Job and music layout failed");
 if(name=="song"){var original=art;art=null;CompactStatus();if(songNote.Visibility!=Visibility.Visible||songCover.Source!=null)throw new Exception("Artwork fallback failed");art=original;CompactStatus();shell.UpdateLayout();}
 var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);bmp.Render(shell);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create("test-"+name+".png"))enc.Save(f);}
 Console.WriteLine("UI passed");Environment.Exit(0);}catch(Exception e){File.WriteAllText("failure.txt",e.ToString());Environment.Exit(1);}}
 Island(bool test){
 testing=test;
 if(testing){home=Path.Combine(Environment.CurrentDirectory,"test-profile");file=Path.Combine(home,"preferences.json");inbox=Path.Combine(home,"Agents");hermes=Path.Combine(home,"no-pet");}
 try{Directory.CreateDirectory(inbox);if(!testing&&File.Exists(file))s=json.Deserialize<Settings>(File.ReadAllText(file))??new Settings();}catch(Exception ex){Error("Preferences",ex);}
 if(s.Names==null)s.Names="";
 if(s.Gains==null||s.Gains.Length!=5||s.Gains.Any(g=>g>9||g< -9))s.Gains=new int[5];
 s.AwayMinutes=(int)Clamp(s.AwayMinutes,1,120);
 s.WeatherCity=Clean(s.WeatherCity);
 s.ClockWidth=Clamp(s.ClockWidth,20,82);s.ClockX=Clamp(s.ClockX,0,1);s.ClockY=Clamp(s.ClockY,0,1);s.View=(int)Clamp(s.View,0,3);s.Scene=(int)Clamp(s.Scene,0,scenes.Length-1);s.Speed=Clamp(s.Speed,0,200);s.Strength=Clamp(s.Strength,10,100);
 s.Accent=(int)Clamp(s.Accent,0,tones.Length-1);s.DisplaySeconds=(int)Clamp(s.DisplaySeconds,3,20);
 if(!s.CompanionLayout){s.CompanionLayout=true;s.AutoPet=true;if(s.Width==238)s.Width=312;}
 s.Width=Clamp(s.Width,164,480);s.X=Clamp(s.X,0,1);s.Y=Clamp(s.Y,0,1);
 string thumbnail=Path.Combine(hermes,@"pets\.thumbs\shinchan.png");
 try{if(File.Exists(thumbnail))using(var f=File.OpenRead(thumbnail))pet=Decode(f);}catch(Exception e){Error("Pet",e);}
 if(pet!=null)LoadFrames();else MakeCompanion();
 Title="Halo Island";Width=s.Width;Height=56;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;Topmost=true;ShowInTaskbar=false;ShowActivated=false;FontFamily=new FontFamily("Segoe UI");Content=shell;shell.ClipToBounds=true;
 Loaded+=delegate{Init();};Closed+=delegate{if(hotkey)UnregisterHotKey(handle,71);if(tray!=null)tray.Dispose();if(!testing)Save();};
 MouseEnter+=delegate{inside=DateTime.Now;};MouseLeave+=delegate{away=DateTime.Now;};MouseLeftButtonDown+=MouseDownIsland;MouseMove+=MoveIsland;MouseLeftButtonUp+=UpIsland;
 MouseRightButtonUp+=delegate{if(editingClock){FinishLayout(false);return;}Open("settings");Activate();};KeyDown+=(o,e)=>{if(editingClock&&(e.Key==Key.Escape||e.Key==Key.Enter)){FinishLayout(e.Key==Key.Enter);e.Handled=true;return;}if(e.Key==Key.Escape)Collapse();};
 }
 [STAThread]static void Main(string[] args){
 if(args.Length>0&&(args[0]=="--verify-update"||args[0]=="--verify-latest"||args[0]=="--apply-update")){Environment.ExitCode=UpdateCommand(args);return;}bool test=args.Contains("--test"),first;
 using(var mutex=new System.Threading.Mutex(true,@"Local\HaloIslandDesktop"+(test?"Test":""),out first)){
 if(!first){if(!test)try{using(var ev=System.Threading.EventWaitHandle.OpenExisting(@"Local\HaloIslandShow"))ev.Set();}catch(Exception){}return;}
 try{var app=new Application();app.DispatcherUnhandledException+=(o,e)=>{Error("UI",e.Exception);e.Handled=!test&&log.Count<10;};app.Run(new Island(test));}
 catch(Exception e){if(test)File.WriteAllText("failure.txt",e.ToString());else MessageBox.Show("Halo could not continue. "+e.GetType().Name+" "+e.HResult.ToString("X"));Environment.ExitCode=1;}}}
}

