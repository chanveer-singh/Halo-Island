using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

partial class Island {
 static readonly string[] tones={"Mint","Iris","Apricot","Rose","Ocean","Citrus","Lilac","Cherry","Ice","Normal"};
 static readonly string[] bright={"#7FEDCC","#B8BFFF","#FFBB84","#FFA6D1","#62C5FF","#D8F47C","#D7AAFF","#FF918C","#94EEFF","#F5F7FF"};
 static readonly string[] deep={"#006E60","#4353A8","#974B1B","#A03773","#0065A3","#516B09","#743AAB","#AD2937","#006378","#262937"};
 static readonly string[] scenes={"Live","Sunny","Clouds","Rain","Stars","Snow","Mist","Normal"};
 Sky sky;
 static Color Blend(Color a,Color b,double k){
  return Color.FromRgb((byte)(a.R+(b.R-a.R)*k),(byte)(a.G+(b.G-a.G)*k),(byte)(a.B+(b.B-a.B)*k));
 }
 Color Tint(Color c,double strength){
  return s.Accent==9?c:Blend(c,C(light?deep[s.Accent]:bright[s.Accent]),strength);
 }
 void Palettes(StackPanel panel){
  var row=Row();
  for(int n=0;n<tones.Length;n++){
   int index=n;
   if(n%5==0){row=Row();panel.Children.Add(row);}
   var b=Click(tones[n],()=>{s.Accent=index;Refresh();},84,"Color theme",s.Accent==n);
   var t=(TextBlock)b.Child;t.Foreground=B(light?deep[n]:bright[n]);
   if(n==s.Accent){b.BorderBrush=t.Foreground;b.BorderThickness=new Thickness(1);}
   row.Children.Add(b);
  }
 }
 void SkyOptions(StackPanel panel){
  panel.Children.Add(T("Background",14,true));
  var row=Row();
  for(int n=0;n<scenes.Length;n++){
   int index=n;
   if(n%4==0){row=Row();panel.Children.Add(row);}
   row.Children.Add(Click(scenes[n],()=>{s.Scene=index;Refresh();},105,"",s.Scene==n));
  }
  var hint=T("Live follows the current weather and daylight. Normal uses a still background.",12,false,dim);
  hint.TextWrapping=TextWrapping.Wrap;panel.Children.Add(hint);
  Action<string,double,double,double,Action<double>> control=(name,low,high,value,store)=>{
   var l=T("",13,true);l.Margin=new Thickness(0,10,0,1);
   var slider=new Slider{Minimum=low,Maximum=high,Value=value,TickFrequency=10,IsSnapToTickEnabled=true,Height=24};
   Action update=()=>{l.Text=name+"    "+(slider.Value==0?"Still":slider.Value.ToString("0")+"%");};
   slider.ValueChanged+=delegate{store(slider.Value);update();};slider.PreviewMouseLeftButtonUp+=delegate{Save();};
   update();panel.Children.Add(l);panel.Children.Add(slider);
  };
  control("Motion speed",0,200,s.Speed,v=>s.Speed=v);
  control("Effect intensity",10,100,s.Strength,v=>s.Strength=v);
  var colors=T("Color theme",14,true);colors.Margin=new Thickness(0,12,0,4);panel.Children.Add(colors);
  Palettes(panel);
  var footer=Row();footer.Margin=new Thickness(0,15,0,0);panel.Children.Add(footer);
  var p=new Button{Content="Preview",Width=148,Height=33,Background=accent,Foreground=light?Brushes.White:B("#111727"),BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
  p.Click+=delegate{Save();uint stamp;if(InputTime(out stamp))StartAway(stamp,true);};footer.Children.Add(p);
  footer.Children.Add(Click("Reset appearance",()=>{s.Scene=0;s.Speed=100;s.Strength=80;s.Accent=9;Refresh();},170));
 }
 static int SkyChoice(int code,bool day){
  if(code==45||code==48)return 6;
  if((code>=71&&code<=77)||code==85||code==86)return 5;
  if(code>=51)return 3;
  if(code==3)return 2;
  if(!day)return 4;
  return code==2?2:1;
 }
 void SetSky(){
  if(page!="saver"||sky==null)return;
  bool fresh=forecast!=null&&forecast.Query==s.WeatherCity&&DateTime.UtcNow-forecast.Updated<TimeSpan.FromHours(1);
  bool day=fresh?forecast.Day:DateTime.Now.Hour>=6&&DateTime.Now.Hour<18;
  int code=fresh?forecast.Code:0;
  int choice=s.Scene==0?SkyChoice(code,day):s.Scene;
  sky.Configure(choice,s.Scene==0?!day:choice==4,s.Scene==0&&code==2,s.Speed/100,s.Strength/100,light);
 }
}

class Sky:FrameworkElement {
 struct Dot {public double x,y,z,a;}
 readonly Dot[] particles=new Dot[520];
 readonly Stopwatch clock=Stopwatch.StartNew();
 readonly ImageSource[] clouds=new ImageSource[4];
 DrawingGroup land;
 int mode=-1;bool night,partial,light;
 double speed,strength,t,last;
 Brush skyBrush,shade,halo,sun;
 readonly Brush[] stars=new Brush[16];
 readonly Pen[] drops=new Pen[8];
 static Color RGB(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 static SolidColorBrush Paint(Color c,double a){
  var b=new SolidColorBrush(c);b.Opacity=a;b.Freeze();return b;
 }
 static Brush Glow(Color c,double alpha){
  var end=c;end.A=0;
  var b=new RadialGradientBrush(c,end){Opacity=alpha};b.Freeze();return b;
 }
 public Sky(){
  IsHitTestVisible=false;ClipToBounds=true;
  var r=new Random(4729);
  for(int i=0;i<particles.Length;i++)particles[i]=new Dot{x=r.NextDouble(),y=r.NextDouble(),z=r.NextDouble(),a=r.NextDouble()*Math.PI*2};
  for(int i=0;i<stars.Length;i++)stars[i]=Paint(RGB("#EDFAFF"),(i+1)/16.0);
  for(int i=0;i<drops.Length;i++){drops[i]=new Pen(Paint(RGB("#CBEBFF"),.15+.056*i),.65+.13*i);drops[i].Freeze();}
 }
 static ImageSource Cloud(int seed,Color color){
  var cloud=new DrawingVisual();var r=new Random(seed);
  using(var d=cloud.RenderOpen()){
   d.PushTransform(new TranslateTransform(320,160));d.PushTransform(new ScaleTransform(200,200));
   var fog=Glow(color,.26);
   for(int i=0;i<75;i++){
    double x=r.NextDouble()*2-1,y=(r.NextDouble()-.5)*.18-.18*(1-x*x);
    double size=.14+r.NextDouble()*.24;
    d.DrawEllipse(fog,null,new Point(x,y),size*1.35,size*(.28+.6*(1-Math.Abs(x))));
   }
   d.Pop();d.Pop();
  }
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(640,260,96,96,PixelFormats.Pbgra32);
  bitmap.Render(cloud);bitmap.Freeze();return bitmap;
 }
 static DrawingGroup Landscape(bool night,bool sunny){
  var g=new DrawingGroup();
  using(var d=g.Open()){
   for(int layer=0;layer<4;layer++){
    var r=new Random(883+layer);var path=new StreamGeometry();
    using(var c=path.Open()){
     c.BeginFigure(new Point(0,770),true,true);double rough=0;
     for(int i=0;i<=1370;i+=3){
      rough=rough*.91+(r.NextDouble()-.5)*5;
      double y=595+layer*44+Math.Sin(i*.008+layer*3)*32+Math.Cos(i*.021+layer*2)*10+rough;
      y+=62*Math.Sin(i/1360.0*Math.PI);
      c.LineTo(new Point(i,y),true,false);
      if(layer==3&&r.NextDouble()>.4){
       double h=7+r.NextDouble()*28;
       c.LineTo(new Point(i+2,y-h),true,false);c.LineTo(new Point(i+5,y),true,false);
      }
     }
     c.LineTo(new Point(1370,800),true,false);
    }
    var col=night?new[]{"#263358","#182848","#101B34","#080F21"}:sunny?new[]{"#577C94","#395972","#28475C","#102E46"}:new[]{"#4B6179","#384C67","#1F304B","#111E34"};
    d.DrawGeometry(Paint(RGB(col[layer]),.82),null,path);
   }
  }
  g.Freeze();return g;
 }
 public void Configure(int scene,bool dark,bool wisps,double pace,double density,bool pale){
  if(scene==mode&&dark==night&&wisps==partial&&light==pale&&speed==pace&&strength==density)return;
  night=dark;mode=scene;partial=wisps;light=pale;speed=pace;strength=density;
  string[] pair=night?new[]{"#030822","#4052A2"}:mode==1?new[]{"#1762A2","#FFD8A0"}:mode==2?new[]{"#244874","#92CBE3"}:mode==3?new[]{"#101D36","#5A7C9A"}:mode==5?new[]{"#344D76","#C6DBE9"}:new[]{"#506680","#BDCACB"};
  skyBrush=new LinearGradientBrush(RGB(pair[0]),RGB(pair[1]),90);
  var veil=light?RGB("#F5F8FF"):RGB("#050B1F");
  shade=new RadialGradientBrush(veil,Color.FromArgb(0,veil.R,veil.G,veil.B)){RadiusX=.68,RadiusY=.62,Opacity=light?.95:night?.62:.82};
  sun=Paint(RGB(night?"#EDF6FF":"#FFF8CF"),.98);halo=Glow(RGB(night?"#9DDFFF":"#FFE390"),.85);
  land=Landscape(night,mode==1);
  if(mode!=7&&(mode!=4||partial))for(int i=0;i<4;i++)clouds[i]=Cloud(23+i,RGB(night?"#7284B4":mode==3?"#758FA8":"#FAFCFF"));
  InvalidateVisual();
 }
 public void Frame(){
  if(mode<1||mode==7||speed==0||!SystemParameters.ClientAreaAnimation)return;
  double now=clock.Elapsed.TotalSeconds;
  if(now-last<.038)return;
  last=now;t=now*speed;InvalidateVisual();
 }
 static double Wrap(double x){return x-Math.Floor(x);}
 protected override void OnRender(DrawingContext d){
  if(mode<1||mode==7||ActualWidth<=0||ActualHeight<=0)return;
  double w=ActualWidth,h=ActualHeight;
  d.PushOpacity(strength);d.DrawRectangle(skyBrush,null,new Rect(0,0,w,h));
  if(night){
   d.PushTransform(new RotateTransform(-28,w*.5,h*.5));d.DrawEllipse(Glow(RGB("#9666F0"),.32),null,new Point(w*.55,h*.49),w*.7,h*.3);d.Pop();
   int count=mode==4?510:100;
   for(int i=0;i<count;i++){
    Dot p=particles[i];double x=Wrap(p.x+t*.00045)*w,y=p.y*h*.88;
    double radius=.34+p.z*p.z*1.4;
    var b=stars[(int)(8+6.5*Math.Sin(t*(.7+p.z)+p.a))];
    d.DrawEllipse(b,null,new Point(x,y),radius,radius);
    if(i%27==0){d.DrawEllipse(b,null,new Point(x,y),.5,4);d.DrawEllipse(b,null,new Point(x,y),3,.5);}
   }
   double trail=Wrap(t/16+.12)*16;
   if(trail<1.1){double x=w*(.35+trail*.31),y=h*(.03+trail*.18);d.PushOpacity(Math.Sin(trail*Math.PI/1.1));d.DrawLine(drops[7],new Point(x-w*.09,y-h*.052),new Point(x,y));d.DrawEllipse(Brushes.White,null,new Point(x,y),2,2);d.Pop();}
  }
  if(mode==1||mode==4){
   var pos=new Point(w*.845,h*(.133+.007*Math.Sin(t*.24)));double r=Math.Min(w,h)*.053;
   d.DrawEllipse(halo,null,pos,r*5,r*5);
   if(!night){
    d.PushTransform(new RotateTransform(t*1.1,pos.X,pos.Y));
    for(int i=0;i<16;i++){
     d.PushTransform(new RotateTransform(i*22.5,pos.X,pos.Y));d.PushOpacity(.15);d.DrawEllipse(halo,null,new Point(pos.X+r*3,pos.Y),r*3,r*.25);d.Pop();d.Pop();
    }d.Pop();
   }
   d.DrawEllipse(sun,null,pos,r,r);
   if(night)d.DrawEllipse(Paint(RGB("#23315E"),.98),null,new Point(pos.X+r*.45,pos.Y-r*.29),r*.94,r*.94);
  }
  int layers=mode==4&&!partial?0:mode==1?5:mode==6?18:12;
  for(int i=0;i<layers;i++){
   var p=particles[i+21];double x=Wrap(p.x+t*(.002+.004*p.z))*1.9-.45;
   double y=mode==6?.26+.72*p.y:mode==1?.6+p.y*.3:p.y*.9;
   d.PushTransform(new TranslateTransform(x*w,y*h));d.PushTransform(new ScaleTransform(w*(.2+.19*p.z),h*(mode==6?.22:.47)));
   d.PushOpacity(mode==1?.48:night?.38:.72);d.DrawImage(clouds[i%4],new Rect(-1.6,-.8,3.2,1.3));d.Pop();d.Pop();d.Pop();
  }
  d.PushTransform(new ScaleTransform(w/1360,h/768));d.DrawDrawing(land);d.Pop();
  if(mode==3||mode==5){
   for(int i=0;i<(mode==3?425:245);i++){
    var p=particles[i];double y=Wrap(p.y+t*(mode==3?.69+p.z*.65:.032+p.z*.101))*(h+36)-18;
    double x=Wrap(p.x-y*.13/w+(mode==5?.018*Math.Sin(t*.7+p.a):0))*w;
    if(mode==3){double len=7+20*p.z;d.DrawLine(drops[(int)(p.z*8)],new Point(x,y),new Point(x-len*.13,y+len));}
    else{double rad=1+p.z*2.4;d.DrawEllipse(stars[5+(int)(p.z*11)],null,new Point(x,y),rad,rad);}
   }
  }
  d.DrawRectangle(shade,null,new Rect(0,0,w,h));d.Pop();
 }
}
