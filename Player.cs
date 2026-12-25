using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Windows.Media;

partial class Island {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Devices{
  void EnumEndpoints(int flow,int state,out IntPtr devices);
  void GetDefaultAudioEndpoint(int flow,int role,out Endpoint endpoint);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoint{void Activate(ref Guid iid,int context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object obj);}
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface PeakMeter{void GetPeakValue(out float peak);}
 PeakMeter meter;
 DateTime nextBind;
 double level,phase;
 void ConnectMeter(){
  nextBind=DateTime.UtcNow.AddSeconds(15);
  if(meter!=null){Marshal.ReleaseComObject(meter);meter=null;}
  Devices devices=null;Endpoint endpoint=null;
  try{
   devices=(Devices)new DeviceEnumerator();devices.GetDefaultAudioEndpoint(0,1,out endpoint);
   Guid id=typeof(PeakMeter).GUID;object raw;endpoint.Activate(ref id,23,IntPtr.Zero,out raw);meter=(PeakMeter)raw;
   float test;meter.GetPeakValue(out test);
  }catch(Exception e){Error("Output meter",e);meter=null;}
  finally{if(endpoint!=null)Marshal.ReleaseComObject(endpoint);if(devices!=null)Marshal.ReleaseComObject(devices);}
 }
 void Visualize(){
  if(locked||!s.Visualizer)return;
  Wave current=page=="saver"?awayWave:page=="idle"&&songBlock.Visibility==Visibility.Visible?smallWave:page=="main"||page=="player"?wave:null;
  if(current==null||(!playing&&level<.005))return;
  if(DateTime.UtcNow>=nextBind)ConnectMeter();
  float peak=0;
  try{if(playing&&meter!=null)meter.GetPeakValue(out peak);}catch(Exception e){meter=null;Error("Peak",e);}
  double next=Math.Sqrt(Clamp(peak*2.2,0,1));
  level+=(next-level)*(next>level?.68:.18);
  phase+=.085+.14*level;
  current.Level=level;current.Phase=phase;current.InvalidateVisual();
 }
 StackPanel songBlock,agentBlock;
 TextBlock songName,singer,ending,playerSource;
 Wave smallWave;
 Border shuffleButton,repeatButton;
 bool shuffle,allowShuffle,allowRepeat;
 MediaPlaybackAutoRepeatMode repeat;
 bool extraSong;
 Grid songTile;
 Image songCover;
 TextBlock songNote;
 FrameworkElement TitleLane(TextBlock label,bool centered){
  var lane=new Canvas{Height=Math.Ceiling(label.FontSize*1.42),ClipToBounds=true};
  label.TextTrimming=TextTrimming.None;
  lane.Children.Add(label);
  var repeat=T("",label.FontSize,true,label.Foreground);
  repeat.TextTrimming=TextTrimming.None;repeat.Visibility=Visibility.Collapsed;lane.Children.Add(repeat);
  var shift=new TranslateTransform();label.RenderTransform=repeat.RenderTransform=shift;
  repeat.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=label});
  Action fit=()=>{
   shift.BeginAnimation(TranslateTransform.XProperty,null);shift.X=0;repeat.Visibility=Visibility.Collapsed;
   double overflow=label.ActualWidth-lane.ActualWidth;
   if(lane.ActualWidth<=0)return;
   if(overflow<=0){if(centered)shift.X=-overflow/2;return;}
   double distance=label.ActualWidth+38;
   Canvas.SetLeft(repeat,distance);repeat.Visibility=Visibility.Visible;
   double speed=label==awaySong?21:30;
   var glide=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames{RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever};
   glide.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0,TimeSpan.FromSeconds(1.6)));
   glide.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(-distance,TimeSpan.FromSeconds(1.6+distance/speed)));
   shift.BeginAnimation(TranslateTransform.XProperty,glide);
  };
  label.SizeChanged+=delegate{fit();};lane.SizeChanged+=delegate{fit();};
  lane.Unloaded+=delegate{shift.BeginAnimation(TranslateTransform.XProperty,null);};
  lane.Loaded+=delegate{fit();};
  return lane;
 }
 void BuildSong(StackPanel row){
  songTile=new Grid{Width=40,Height=40,Cursor=Cursors.Hand,Clip=new RectangleGeometry(new Rect(0,0,40,40),10,10),Background=new LinearGradientBrush(C("#6657A8"),C("#167E84"),45)};
  songNote=T("♫",21,true,Brushes.White);songNote.HorizontalAlignment=HorizontalAlignment.Center;
  songCover=Pic(art,40);songCover.Stretch=Stretch.UniformToFill;
  songTile.Children.Add(songNote);songTile.Children.Add(songCover);row.Children.Add(songTile);
  songTile.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Open("player");};
  songBlock=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,Cursor=Cursors.Hand};
  songName=T("",12,true);singer=T("",10,false,dim);
  songBlock.Children.Add(TitleLane(songName,false));songBlock.Children.Add(singer);
  smallWave=new Wave{Height=15,On=accent,Off=dim,Level=level,Phase=phase};songBlock.Children.Add(smallWave);
  songBlock.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Open("player");};
  row.Children.Add(songBlock);
 }
 void FitSong(bool show,bool together){
  extraSong=together;
  if(!resize)targetW=Math.Min(area.Width,s.Width+(extraSong?178:0));
  agentBlock.Visibility=show&&!together?Visibility.Collapsed:Visibility.Visible;
  songBlock.Visibility=show?Visibility.Visible:Visibility.Collapsed;
  songTile.Visibility=songBlock.Visibility;
  songTile.Margin=new Thickness(together?18:0,0,8,0);
  songCover.Source=art; songNote.Visibility=art==null?Visibility.Visible:Visibility.Collapsed;
  songName.Text=title;singer.Text=by!=""?by:SourceTitle();
  songBlock.ToolTip=title+"\n"+singer.Text+"  ·  Open player";
  songTile.ToolTip=songBlock.ToolTip;
  smallWave.Fraction=duration>0?elapsed/duration:0;
  smallWave.InvalidateVisual();IdleSize();
 }
 string SourceTitle(){return media.IndexOf("spotify",StringComparison.OrdinalIgnoreCase)>=0?"Spotify":media.Split('_')[0];}
 Border Round(string glyph,Action action,int size,string hint,bool primary=false){
  var b=Click(glyph,action,size,hint);b.Height=size;b.CornerRadius=new CornerRadius(size/2.0);
  Brush fill=primary?B(light?"#32476E":"#EDF4FF"):soft;
  b.Background=fill;b.MouseLeave+=delegate{b.Background=fill;};
  b.MouseEnter+=delegate{b.Background=primary?B(light?"#394F87":"#D4E6FF"):B("#36A6BFFF");};
  var t=(TextBlock)b.Child;t.FontSize=primary?21:17;if(primary)t.Foreground=light?Brushes.White:B("#101824");
  return b;
 }
 async void Mode(bool mix){
  if(session==null)return;
  try{
   var next=repeat==MediaPlaybackAutoRepeatMode.None?MediaPlaybackAutoRepeatMode.List:repeat==MediaPlaybackAutoRepeatMode.List?MediaPlaybackAutoRepeatMode.Track:MediaPlaybackAutoRepeatMode.None;
   bool ok=mix?await Read(session.TryChangeShuffleActiveAsync(!shuffle)):await Read(session.TryChangeAutoRepeatModeAsync(next));
   if(!ok)playerSource.Text="This player declined the change";else Poll();
  }catch(Exception ex){Error("Playback mode",ex);}
 }
 void Player(){
  var bar=Row();body.Children.Add(bar);
  bar.Children.Add(Click("\uE72B",()=>Open("main"),34,"Back to island"));
  deckLeft=Click("\uE76B",()=>Step(-1),36,"Previous player");bar.Children.Add(deckLeft);
  deckHeading=T("NOW PLAYING",11,true,dim);deckHeading.Width=142;deckHeading.TextAlignment=TextAlignment.Center;bar.Children.Add(deckHeading);
  deckRight=Click("\uE76C",Cycle,36,"Next player");bar.Children.Add(deckRight);
  bar.Children.Add(Click("\uE711",Collapse,34,"Close"));
  var card=new Grid{Width=282,Height=254,Margin=new Thickness(0,8,0,10),Background=new LinearGradientBrush(C("#41444B"),C("#202129"),90)};
  card.Clip=new RectangleGeometry(new Rect(0,0,282,254),28,28);var viewport=new Grid{Width=282,ClipToBounds=true};viewport.Children.Add(card);body.Children.Add(viewport);WireDeck(card);
  var note=new System.Windows.Shapes.Path{Stroke=Brushes.White,StrokeThickness=8,StrokeLineJoin=PenLineJoin.Round,StrokeEndLineCap=PenLineCap.Round,Data=Geometry.Parse("M 32,63 A 14,13 0 1 1 31.99,62.9 M 32,63 V 6 Q 61,7 61,33"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,0,44)};
  card.Children.Add(note);
  cover=new Image{Stretch=Stretch.UniformToFill,Width=282,Height=254};card.Children.Add(cover);
  var gradient=new LinearGradientBrush(C("#00040913"),C("#EB060911"),90);
  card.Children.Add(new Border{Background=gradient,Height=109,VerticalAlignment=VerticalAlignment.Bottom});
  var labels=new StackPanel{Width=248,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,15)};
  track=T("",16,true,Brushes.White);artist=T("",12,false,B("#E3E8F2"));track.TextAlignment=artist.TextAlignment=TextAlignment.Center;
  labels.Children.Add(TitleLane(track,true));labels.Children.Add(artist);card.Children.Add(labels);
  var mode=Row();body.Children.Add(mode);
  mode.Children.Add(Click("\uE767",Cycle,30,"Switch media source"));playerSource=T("",12,true,dim);playerSource.Width=160;mode.Children.Add(playerSource);var addSong=Click("+",OpenLists,40,"Add song to a local playlist",true);((TextBlock)addSong.Child).FontSize=20;mode.Children.Add(addSong);Gap(mode,4);
  mode.Children.Add(Click("EQ",()=>Open("equalizer"),48,"Equalizer",true));
  wave=new Wave{Height=38,Width=282,On=accent,Off=dim,Cursor=Cursors.Hand,Level=level,Phase=phase};body.Children.Add(wave);
  wave.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Seek((e.GetPosition(wave).X-7)/268);};
  var times=Row();body.Children.Add(times);time=T("",11,false,dim);ending=T("",11,false,dim);ending.TextAlignment=TextAlignment.Right;time.Width=ending.Width=139;times.Children.Add(time);times.Children.Add(ending);
  var keys=Row();keys.Margin=new Thickness(0,9,0,0);body.Children.Add(keys);
  shuffleButton=Round("\uE8B1",()=>Mode(true),36,"Shuffle");keys.Children.Add(shuffleButton);Gap(keys,11);
  keys.Children.Add(Round("\uE892",()=>Control(-1),48,"Previous"));Gap(keys,10);
  var pb=Round("\uE768",()=>Control(0),58,"Play or pause",true);keys.Children.Add(pb);play=(TextBlock)pb.Child;Gap(keys,10);
  keys.Children.Add(Round("\uE893",()=>Control(1),48,"Next"));Gap(keys,11);
  repeatButton=Round("\uE8EE",()=>Mode(false),36,"Repeat");keys.Children.Add(repeatButton);BuildDeckList();
 }
 void SyncPlayer(){
  time.Text=Stamp(elapsed);ending.Text=duration>0?Stamp(duration):"—";
  playerSource.Text=SourceTitle();SyncDeck();track.ToolTip=title;artist.ToolTip=by;
  shuffleButton.IsEnabled=allowShuffle;repeatButton.IsEnabled=allowRepeat;
  shuffleButton.Opacity=allowShuffle?1:.35;repeatButton.Opacity=allowRepeat?1:.35;
  ((TextBlock)shuffleButton.Child).Foreground=shuffle?accent:fg;
  var t=(TextBlock)repeatButton.Child;t.Foreground=repeat==MediaPlaybackAutoRepeatMode.None?fg:accent;t.Text=repeat==MediaPlaybackAutoRepeatMode.Track?"\uE8ED":"\uE8EE";
 }
}
class Wave:FrameworkElement {
 public Brush On,Off;public double Fraction,Level,Phase;
 static Brush Tint(Brush color,double alpha){var b=color.Clone();b.Opacity=alpha;b.Freeze();return b;}
 protected override void OnRender(DrawingContext d){
  double w=ActualWidth,h=ActualHeight;if(w<20||h<5)return;
  bool large=h>=30;double r=large?7:3,y=h-r-1,span=w-2*r;
  d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
  if(Level>.002){
   for(int k=0;k<3;k++){
    var geo=new StreamGeometry();
    using(var c=geo.Open()){
     c.BeginFigure(new Point(r,y),true,true);
     for(int i=0;i<=90;i++){
      double u=i/90.0,a=Math.Sin(Math.PI*u);
      double ripple=.45+.23*Math.Sin(u*12+Phase*(k==1?1:-1)+k*1.7)+.21*Math.Cos(u*(24+4*k)+Phase*1.25+k)+.09*Math.Sin(44*u-Phase);
      c.LineTo(new Point(r+u*span,y-(y-1)*Level*a*Math.Max(.07,ripple)),true,false);
     }
    }
    geo.Freeze();d.DrawGeometry(Tint(k==0?On:Off,k==0?.64:k==1?.48:.32),null,geo);
   }
  }
  double x=r+span*Math.Max(0,Math.Min(1,Fraction)),thick=large?3.5:2;
  d.DrawRoundedRectangle(Tint(Off,.42),null,new Rect(r,y-thick/2,span,thick),2,2);
  d.DrawRoundedRectangle(On,null,new Rect(r,y-thick/2,x-r,thick),2,2);
  d.DrawEllipse(large?On:Brushes.White,large?new Pen(Brushes.White,1.6):null,new Point(x,y),r-1,r-1);
 }
}
