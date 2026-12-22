using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

partial class Island {
 [StructLayout(LayoutKind.Sequential)]
 struct LastInput {public uint Size,Stamp;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
 static bool InputTime(out uint stamp){
  var info=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
  bool ok=GetLastInputInfo(ref info);stamp=info.Stamp;return ok;
 }
 static bool Due(uint now,uint stamp,int minutes){
  return minutes>0&&unchecked(now-stamp)>=(uint)minutes*60000u;
 }
 uint sleepStamp;
 Rect display,notchBefore;
 bool previewClock;
 string returnPage;
 StackPanel returnBody;
 double returnWidth,returnHeight;
 FlipLeaf[] digits;
 TextBlock dayLabel,meridian,awaySong,awayArtist,awayNote;
 Image awayCover;
 StackPanel awayMedia;
 Wave awayWave;
 long shownSecond;
 void CheckAway(){
  if(locked||drag||resize||submitting||openingAgent)return;
  uint input;if(!InputTime(out input))return;
  if(page=="saver"){
   if(!editingClock&&input!=sleepStamp)Wake();
   return;
  }
  if(s.ScreenSaver&&Due(unchecked((uint)Environment.TickCount),input,s.AwayMinutes))StartAway(input,false);
 }
 void StartAway(uint stamp,bool preview){
  notchBefore=new Rect(Left,Top,Width,Height);
  sleepStamp=stamp;previewClock=preview;held=true;
  returnPage=page;returnWidth=targetW;returnHeight=targetH;
  returnBody=!preview&&(page=="agents"||page=="equalizer"||page=="diagnostics"||page=="Screen saver")?body:null;
  ShowPage("saver");
  if(SystemParameters.ClientAreaAnimation&&!testing){
   var origin=new Rect(notchBefore.Left-display.Left,notchBefore.Top-display.Top,notchBefore.Width,notchBefore.Height);
   var reveal=new RectangleGeometry(origin);
   shell.Clip=reveal;
   var expand=new RectAnimation(origin,new Rect(0,0,display.Width,display.Height),TimeSpan.FromMilliseconds(640)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
   reveal.BeginAnimation(RectangleGeometry.RectProperty,expand);
   var fade=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(360)){BeginTime=TimeSpan.FromMilliseconds(65),FillBehavior=FillBehavior.Stop};
   body.Opacity=0;fade.Completed+=delegate{if(page=="saver")body.Opacity=1;};body.BeginAnimation(OpacityProperty,fade);
  }
 }
 void Wake(){
  if(page!="saver")return;
  inside=DateTime.MaxValue;
  if(returnBody!=null){
   LeaveFullScreen();page=returnPage;body=returnBody;shell.Child=body;targetW=returnWidth;targetH=returnHeight;returnBody=null;Update();Place();
  }else if(previewClock)Open(returnPage=="Appearance"?"Appearance":"Screen saver");else{held=false;ShowPage("idle");}
  previewClock=false;
 }
 void LeaveFullScreen(){
  ClearLayout();sky=null;
  shell.Clip=null;Theme();
  if(notchBefore.Width>0){Width=notchBefore.Width;Height=notchBefore.Height;Left=notchBefore.Left;Top=notchBefore.Top;}
 }
 void SaverOptions(StackPanel panel){
  var toggles=Row();panel.Children.Add(toggles);
  var label=T("Full-screen flip clock",14,true);label.Width=342;toggles.Children.Add(label);
  toggles.Children.Add(Click(s.ScreenSaver?"On":"Off",()=>{s.ScreenSaver=!s.ScreenSaver;Refresh();},78,"",s.ScreenSaver));
  var durationLabel=T("",14,true,accent);durationLabel.Margin=new Thickness(0,16,0,4);panel.Children.Add(durationLabel);
  Action update=()=>{durationLabel.Text="After "+s.AwayMinutes+(s.AwayMinutes==1?" minute":" minutes")+" of inactivity";};update();
  var adjust=new Slider{Minimum=1,Maximum=120,Value=s.AwayMinutes,TickFrequency=1,IsSnapToTickEnabled=true,Height=30};
  adjust.ValueChanged+=delegate{s.AwayMinutes=(int)Math.Round(adjust.Value);update();};panel.Children.Add(adjust);
  adjust.PreviewMouseLeftButtonUp+=delegate{Save();};adjust.LostKeyboardFocus+=delegate{Save();};
  var times=Row();panel.Children.Add(times);
  foreach(int n in new[]{1,5,10,15,30,60})times.Children.Add(Click(n+"m",()=>{adjust.Value=n;Save();},68));
  WeatherOptions(panel);
  panel.Children.Add(Click("Background & colors    ·    "+scenes[s.Scene],()=>{Save();Open("Appearance");},290,"Customize screen saver",true));
  var help=T("Move the mouse or press a key to return. Music can keep playing. Windows sleep and lock settings still apply.",13,false,dim);
  help.TextWrapping=TextWrapping.Wrap;help.Margin=new Thickness(0,16,0,12);panel.Children.Add(help);
  var preview=new Button{Content="Preview flip clock",Width=180,Height=34,Background=accent,Foreground=light?Brushes.White:B("#111727"),BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
  preview.Click+=delegate{Save();uint stamp;if(InputTime(out stamp))StartAway(stamp,true);};var controls=Row();panel.Children.Add(controls);controls.Children.Add(preview);Gap(controls,10);controls.Children.Add(Click("Clock size & position",EditClock,212,"Drag and resize in full screen",true));
 }
 void BuildSaver(){
  targetW=display.Width;targetH=display.Height;
  shell.Clip=null;shell.BorderThickness=new Thickness(0);shell.CornerRadius=new CornerRadius(0);
  shell.Background=new RadialGradientBrush(Tint(C(light?"#F5F8FF":"#191F34"),.1),Tint(C(light?"#CCD7EC":"#03040A"),.025)){RadiusX=.72,RadiusY=.82};
  Width=targetW;Height=targetH;Left=display.Left;Top=display.Top;
  body.Width=420;
  var header=Row();body.Children.Add(header);
  dayLabel=T("",14,true,dim);dayLabel.Width=231;header.Children.Add(dayLabel);skyReading=T("",11,true,dim);skyReading.Width=121;skyReading.TextAlignment=TextAlignment.Right;header.Children.Add(skyReading);
  meridian=T("",12,true,accent);meridian.Width=59;meridian.TextAlignment=TextAlignment.Right;header.Children.Add(meridian);
  var line=Row();line.Margin=new Thickness(0,12,0,0);body.Children.Add(line);
  digits=new FlipLeaf[4];
  for(int i=0;i<4;i++){
   if(i==2){
    var dots=new StackPanel{Width=23,VerticalAlignment=VerticalAlignment.Center};
    for(int k=0;k<2;k++)dots.Children.Add(new Border{Width=6,Height=6,Margin=new Thickness(0,6,0,6),Background=dim,CornerRadius=new CornerRadius(3)});
    line.Children.Add(dots);
   }else if(i>0)Gap(line,5);
   var leaf=new FlipLeaf(light,s.Accent==9?fg:accent){Width=64,Height=92,VerticalAlignment=VerticalAlignment.Center};
   digits[i]=leaf;line.Children.Add(leaf);
  }
  Gap(line,14);AddWeather(line);
  awayMedia=Row();awayMedia.Margin=new Thickness(0,18,0,0);body.Children.Add(awayMedia);
  var album=new Grid{Width=44,Height=44,Background=soft,Clip=new RectangleGeometry(new Rect(0,0,44,44),10,10)};
  awayNote=T("♫",22,true,accent);awayNote.HorizontalAlignment=HorizontalAlignment.Center;album.Children.Add(awayNote);
  awayCover=Pic(art,44);awayCover.Stretch=Stretch.UniformToFill;album.Children.Add(awayCover);awayMedia.Children.Add(album);
  Gap(awayMedia,12);var meta=new StackPanel{Width=186,VerticalAlignment=VerticalAlignment.Center};
  awaySong=T("",14,true);awayArtist=T("",12,false,dim);meta.Children.Add(TitleLane(awaySong,false));meta.Children.Add(awayArtist);awayMedia.Children.Add(meta);
  Gap(awayMedia,14);awayWave=new Wave{Width=154,Height=38,On=accent,Off=dim,Phase=phase,Level=s.Visualizer?level:0};
  awayMedia.Children.Add(awayWave);
  shownSecond=-1;
  shell.Child=null;
  var layers=new Grid();sky=new Sky();layers.Children.Add(sky);SetSky();
  var glass=new Border{Child=body,CornerRadius=new CornerRadius(23),Padding=new Thickness(21,16,16,19),
   Background=new SolidColorBrush(light?Color.FromArgb(192,249,252,255):Color.FromArgb(158,9,16,34)),
   BorderBrush=new SolidColorBrush(Color.FromArgb(52,255,255,255)),BorderThickness=new Thickness(.7)};
  AddClock(layers,glass);
  shell.Child=layers;
  SetClock(DateTime.Now);SyncSaver();
 }
 void SyncSaver(){
  awayMedia.Visibility=playing?Visibility.Visible:Visibility.Collapsed;
  if(!playing)return;
  awayNote.Visibility=art==null?Visibility.Visible:Visibility.Collapsed;
  awayCover.Source=art;awaySong.Text=title!=""?title:"Now playing";
  awayArtist.Text=by!=""?by:SourceTitle();
  awayWave.Fraction=duration>0?elapsed/duration:0;awayWave.InvalidateVisual();
 }
 void SetClock(DateTime now){
  long second=now.Ticks/TimeSpan.TicksPerMinute;
  if(second==shownSecond)return;
  bool animate=second==shownSecond+1&&SystemParameters.ClientAreaAnimation;
  shownSecond=second;PaintWeather();
  dayLabel.Text=now.ToString("dddd, MMMM d");
  meridian.Text=s.Twelve?now.ToString("tt",CultureInfo.InvariantCulture):"";
  string text=now.ToString(s.Twelve?"hhmm":"HHmm",CultureInfo.InvariantCulture);
  for(int i=0;i<4;i++)digits[i].SetDigit(text[i],animate);
 }
 void SaverTick(){
  if(sky!=null)sky.Frame();
  SetClock(DateTime.Now);
  foreach(var digit in digits)digit.Advance();
 }
}

class FlipLeaf:FrameworkElement {
 readonly Brush ink,upper,lower,crease,edge;
 readonly Stopwatch timer=new Stopwatch();
 char value,old;
 double phase=1;
 public FlipLeaf(bool light,Brush color){
  ink=color;
  upper=new SolidColorBrush(light?Color.FromRgb(235,240,250):Color.FromRgb(44,49,64));
  lower=new SolidColorBrush(light?Color.FromRgb(255,255,255):Color.FromRgb(34,39,53));
  crease=new SolidColorBrush(light?Color.FromRgb(175,185,202):Color.FromRgb(7,9,16));
  edge=new SolidColorBrush(Color.FromArgb(35,255,255,255));
 }
 public void SetDigit(char next,bool animate){
  if(next==value)return;
  old=value;value=next;phase=animate?0:1;
  if(animate)timer.Restart();else timer.Reset();
  InvalidateVisual();
 }
 public void Advance(){
  if(phase>=1)return;
  phase=Math.Min(1,timer.Elapsed.TotalMilliseconds/430);
  if(phase>=1)timer.Stop();InvalidateVisual();
 }
 void Half(DrawingContext d,char digit,bool top,double scale){
  if(scale<.002)return;
  var bounds=new Rect(0,0,Width,Height);
  d.PushTransform(new ScaleTransform(1,scale,0,Height/2));
  d.PushClip(new RectangleGeometry(new Rect(0,top?0:Height/2,Width,Height/2)));
  d.DrawRoundedRectangle(top?upper:lower,new Pen(edge,1),bounds,11,11);
  var glyph=new FormattedText(digit.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
   new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),Height*.83,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
  d.DrawText(glyph,new Point((Width-glyph.Width)/2,(Height-glyph.Height)/2-Height*.035));
  if(scale<1)d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)((1-scale)*145),0,0,0)),null,bounds,11,11);
  d.Pop();d.Pop();
 }
 protected override void OnRender(DrawingContext d){
  Half(d,value,true,1);Half(d,phase<1?old:value,false,1);
  if(phase<.5)Half(d,old,true,Math.Cos(phase*Math.PI));
  else if(phase<1)Half(d,value,false,-Math.Cos(phase*Math.PI));
  d.DrawRectangle(crease,null,new Rect(0,Height/2-1,Width,2));
  for(int k=0;k<2;k++)d.DrawRoundedRectangle(crease,null,new Rect(k==0?0:Width-4,Height/2-4,4,8),1,1);
 }
}
