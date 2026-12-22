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
 static readonly string[] scenes={"Live","Sunny","Clouds","Rain","Stars","Snow","Mist","Normal","Dawn","Sunset","Wind","Midnight"};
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
  var views=new[]{"Hills","Lake","City","Dunes"};
  panel.Children.Add(T("Landscape",14,true));row=Row();panel.Children.Add(row);
  for(int i=0;i<4;i++){int index=i;row.Children.Add(Click(views[i],()=>{s.View=index;Refresh();},105,"",s.View==index));}
  row=Row();panel.Children.Add(row);
  row.Children.Add(Click("Smart haze   ·   "+(s.SmartSky?"On":"Off"),()=>{s.SmartSky=!s.SmartSky;Refresh();},154,"Estimate haze from local weather in Live mode",s.SmartSky));
  Gap(row,8);row.Children.Add(T("Live follows your city’s sky and wind.",12,false,dim));
  var hint=T("Normal uses a still background. Mist previews dense fog.",12,false,dim);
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
  footer.Children.Add(Click("Reset appearance",()=>{s.Scene=0;s.View=0;s.SmartSky=true;s.Speed=100;s.Strength=80;s.Accent=9;Refresh();},170));
 }
 static int SkyChoice(int code,bool day){
  if(code==45||code==48)return 6;
  if((code>=71&&code<=77)||code==85||code==86)return 5;
  if(code>=51)return 3;
  if(code==3)return 2;
  if(!day)return 4;
  return code==2?2:1;
 }
 void CheckSky(){
  var utc=new DateTime(2026,3,20,12,0,0,DateTimeKind.Utc);
  var noon=Daylight.At(utc,0,0);var morning=Daylight.At(utc.AddHours(-5),0,0);
  var evening=Daylight.At(utc.AddHours(5),0,0);
  if(noon.Sun.Altitude<85||morning.Sun.X>=noon.Sun.X||evening.Sun.X<=noon.Sun.X||
     Daylight.At(utc.AddHours(12),0,0).Sun.Altitude>-85||
     Math.Abs(morning.Moon.X-evening.Moon.X)<.1||
     Atmosphere.Haze(300,97,6,3)<.75||Atmosphere.Haze(18000,35,27,15)>.05)throw new Exception("Sky projection or haze failed");
 }
 void SetSky(){
  if(page!="saver"||sky==null)return;
  var f=forecast;
  bool live=s.Scene==0,known=f!=null&&f.Query==s.WeatherCity&&f.Coordinates;
  bool fresh=live&&f!=null&&f.Query==s.WeatherCity&&DateTime.UtcNow-f.Updated<TimeSpan.FromHours(1);
  var utc=DateTime.UtcNow;
  var planets=known?Daylight.At(utc,f.Latitude,f.Longitude):Daylight.At(utc,0,TimeZoneInfo.Local.GetUtcOffset(utc).TotalHours*15);
  double alt=planets.Sun.Altitude;
  int code=fresh?f.Code:0;
  int choice=live?SkyChoice(code,alt>=-.83):s.Scene;
  if(!live){
   alt=choice==4||choice==11?-32:choice==8||choice==9?4:38;
   planets.Sun=new Daylight.Body{Altitude=alt,X=choice==8?.11:.89};
   planets.Moon=new Daylight.Body{Altitude=alt<0?40:-40,X=choice==11?.12:.88};
   planets.Phase=choice==11?174:61;
  }
  double fog=choice==6?.92:fresh&&s.SmartSky?Atmosphere.Haze(f.Visibility,f.Humidity,f.Degrees,f.Wind):0;
  double wind=fresh?f.Wind:choice==10?38:7;
  double coverage=fresh?f.Cover/100:choice==1||choice==4?.06:choice==8||choice==9?.2:choice==11?0:.76;
  if(fresh&&f.Precip>.01&&choice!=5&&choice!=6)choice=3;
  double rain=choice==3?(fresh?Math.Min(1,.17+Math.Sqrt(Math.Max(0,f.Precip))*.55+(code>=95?.35:0)):.84):0;
  sky.Configure(choice,planets,s.View,coverage,wind,fresh?f.Bearing:270,fresh?f.Gust:wind*1.6,fog,rain,s.Speed/100,s.Strength/100,light);
 }
}

class Sky:FrameworkElement {
 struct Dot {public double x,y,z,a;}
 readonly Dot[] particles=new Dot[520];
 readonly Stopwatch clock=Stopwatch.StartNew();
 readonly ImageSource[] clouds=new ImageSource[4];
 DrawingGroup land;
 int mode=-1;bool night,light;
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
   var fog=Glow(color,.34);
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
 static double Unit(double x){return Math.Max(0,Math.Min(1,x));}
 static Color Mix(Color a,Color b,double t){
  t=Unit(t);return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
 }
 static DrawingGroup Horizon(int view,bool dark,bool clear){
  if(view==0)return Landscape(dark,clear);
  var g=new DrawingGroup();var rnd=new Random(913);
  using(var d=g.Open()){
   if(view==2){
    for(int layer=0;layer<3;layer++){
     var b=Paint(RGB(dark?new[]{"#25304D","#161E38","#090E21"}[layer]:new[]{"#695F80","#363D5B","#16233D"}[layer]),.94);
     var window=Paint(RGB(dark?"#FFDB94":"#FFDBC0"),dark?.85:.42);
     for(int x=-3;x<1360;){
      int width=rnd.Next(22,77),y=rnd.Next(572,690)+layer*36;
      if(x>330&&x<1040)y+=44;
      d.DrawRectangle(b,null,new Rect(x,y,width,810-y));
      if(rnd.Next(4)==1)d.DrawRectangle(b,null,new Rect(x+width*.4,y-17,3,18));
      for(int u=x+5;u<x+width-5;u+=9)for(int v=y+9;v<768;v+=12)
       if(rnd.NextDouble()<(dark?.31:.13))d.DrawRectangle(window,null,new Rect(u,v,4,6));
      x+=width+rnd.Next(0,4);
     }
    }
   }else{
    for(int layer=0;layer<4;layer++){
     var path=new StreamGeometry();
     using(var c=path.Open()){
      c.BeginFigure(new Point(0,780),true,true);
      for(int x=0;x<=1360;x+=4){
       double y=600+layer*39+Math.Sin(x*.005+layer*2.2)*38+Math.Cos(x*.009+layer)*10;
       if(view==1)y+=rnd.NextDouble()*6-60*Math.Pow(Math.Cos(x*Math.PI/1360),4);
       c.LineTo(new Point(x,y),true,false);
      }
      c.LineTo(new Point(1360,780),true,false);
     }
     var colors=dark?new[]{"#364673","#202F51","#19253F","#0B152E"}:view==1?new[]{"#678699","#486B86","#244761","#102941"}:new[]{"#DEAD7D","#BB7756","#884347","#4D2A42"};
     d.DrawGeometry(Paint(RGB(colors[layer]),.96),null,path);
    }
   }
  }
  g.Freeze();return g;
 }
 Daylight orbit;
 int view=-1;
 double cover,wind,windX,windY,gust,fog,rain,darkness,dusk;
 Brush moon,moonShade,water,mist,reflection;
 Geometry phaseShape;
 static StreamGeometry LunarShape(double phase){
  var g=new StreamGeometry();double k=Math.Cos(phase*Math.PI/180),sign=phase<=180?1:-1;
  using(var c=g.Open()){
   c.BeginFigure(new Point(0,-1),true,true);
   for(int i=0;i<=60;i++){double a=i*Math.PI/60;c.LineTo(new Point(sign*Math.Sin(a),-Math.Cos(a)),true,false);}
   for(int i=60;i>=0;i--){double a=i*Math.PI/60;c.LineTo(new Point(sign*k*Math.Sin(a),-Math.Cos(a)),true,false);}
  }
  g.Freeze();return g;
 }
 public void Configure(int scene,Daylight bodies,int landscape,double cloudsFraction,double velocity,double bearing,double peak,double haze,double wet,double pace,double density,bool pale){
  double altitude=bodies.Sun.Altitude;
  bool dark=altitude< -4;
  bool rebuild=mode!=scene||dark!=night||view!=landscape;
  night=dark;mode=scene;light=pale;speed=pace;strength=density;view=landscape;orbit=bodies;
  cover=Unit(cloudsFraction);fog=Unit(haze);rain=Unit(wet);
  wind=Math.Min(90,Math.Max(0,velocity));gust=Math.Min(50,Math.Max(0,peak-wind));
  windX=-Math.Sin(bearing*Math.PI/180);windY=Math.Cos(bearing*Math.PI/180);
  darkness=Unit((5-altitude)/14);
  dusk=Unit(1-Math.Abs(altitude-1)/12)*(1-.64*cover);
  double grey=Unit(cover*.72+rain*.48+fog*.46);
  Color top=Mix(Mix(RGB("#116CCA"),RGB("#495F78"),grey),RGB("#030823"),darkness);
  Color mid=Mix(Mix(RGB("#67C5FF"),RGB("#98A9B9"),grey),RGB("#1B2961"),darkness);
  Color low=Mix(Mix(RGB("#FFEDCC"),RGB("#CDDAE2"),grey),RGB("#465398"),darkness);
  top=Mix(top,RGB("#463684"),dusk);mid=Mix(mid,RGB("#F47B87"),dusk);low=Mix(low,RGB("#FFC267"),dusk);
  var backdrop=new LinearGradientBrush(top,low,90);
  backdrop.GradientStops.Add(new GradientStop(mid,.48));skyBrush=backdrop;
  var veil=light?RGB("#F5F8FF"):RGB("#050B1F");
  shade=new RadialGradientBrush(veil,Color.FromArgb(0,veil.R,veil.G,veil.B)){RadiusX=.44,RadiusY=.39,Opacity=light?.48:night?.36:.42};
  sun=Paint(RGB("#FFF6D6"),1);halo=Glow(RGB("#FFDA89"),.88);
  moon=Paint(RGB("#F1F6FF"),1);moonShade=Paint(RGB("#505E89"),.64);phaseShape=LunarShape(orbit.Phase);
  mist=Paint(Mix(mid,low,.45),.6);
  water=new LinearGradientBrush(Mix(low,mid,.56),Mix(top,RGB("#08192E"),.62),90);
  reflection=Paint(RGB(altitude<0?"#C2E1FF":"#FFE7B2"),.43);
  if(rebuild){
   land=Horizon(view,night,mode==1);
   if(mode!=7)for(int i=0;i<4;i++)clouds[i]=Cloud(23+i,RGB(night?"#697EA9":mode==3?"#77899C":"#FFF9F1"));
  }
  InvalidateVisual();
 }
 public void Frame(){
  if(mode<1||mode==7||speed==0||!SystemParameters.ClientAreaAnimation)return;
  double now=clock.Elapsed.TotalSeconds;
  if(now-last<.038)return;
  last=now;t=now*speed;InvalidateVisual();
 }
 static double Wrap(double x){return x-Math.Floor(x);}
 void DrawBody(DrawingContext d,Daylight.Body body,bool lunar,double w,double h){
  if(body.Altitude<-.84)return;
  double visible=Unit(1-cover*cover*.89-fog*.65-rain*.55)*(lunar?(.35+.65*darkness):1);
  if(visible<.02)return;
  double arc=Math.Sqrt(Unit(1-Math.Pow((body.X-.5)/.421,2)));
  double y=.786-.69*Math.Pow(Unit((body.Altitude+1)/91),.39);
  y-=Math.Min(.21,Math.Max(0,y-.11))*arc*Unit(body.Altitude/16);
  var p=new Point(body.X*w,y*h);double r=Math.Min(w,h)*(lunar?.046:.056);
  d.PushOpacity(visible);
  if(lunar){
   d.DrawEllipse(Glow(RGB("#B4D6FF"),.22*(1-Math.Cos(orbit.Phase*Math.PI/180))),null,p,4*r,4*r);
   d.DrawEllipse(moonShade,null,p,r,r);
   d.PushTransform(new TranslateTransform(p.X,p.Y));d.PushTransform(new ScaleTransform(r,r));
   d.DrawGeometry(moon,null,phaseShape);d.Pop();d.Pop();
  }else{
   d.DrawEllipse(halo,null,p,r*6,r*6);
   d.DrawEllipse(sun,null,p,r,r);
  }
  d.Pop();
 }
 protected override void OnRender(DrawingContext d){
  if(mode<1||mode==7||ActualWidth<=0||ActualHeight<=0)return;
  double w=ActualWidth,h=ActualHeight;
  d.PushOpacity(strength);d.DrawRectangle(skyBrush,null,new Rect(0,0,w,h));
  if(darkness>.05&&cover<.96){
   d.PushOpacity(darkness*(1-cover)*(1-fog));
   d.PushTransform(new RotateTransform(-28,w*.5,h*.5));d.DrawEllipse(Glow(RGB("#9666F0"),.3),null,new Point(w*.55,h*.49),w*.7,h*.3);d.Pop();
   for(int i=0;i<500;i++){
    Dot p=particles[i];double x=Wrap(p.x+t*.00012)*w,y=p.y*h*.88;
    double radius=.34+p.z*p.z*1.4;
    var b=stars[(int)(8+6.5*Math.Sin(t*(.7+p.z)+p.a))];
    d.DrawEllipse(b,null,new Point(x,y),radius,radius);
    if(i%27==0){d.DrawEllipse(b,null,new Point(x,y),.5,4);d.DrawEllipse(b,null,new Point(x,y),3,.5);}
   }
   d.Pop();
  }
  DrawBody(d,orbit.Moon,true,w,h);DrawBody(d,orbit.Sun,false,w,h);
  double travel=(wind*t+.4*gust*(t-Math.Sin(t*.52)/.52))*.00055;
  double side=windX*(wind+.5*gust*(1-Math.Cos(t*.52)));
  int layers=(int)Math.Round(16*cover);
  for(int i=0;i<layers;i++){
   var p=particles[i+21];double drift=travel*(.5+p.z);
   double x=Wrap(p.x+drift*windX)*2.1-.55;
   double y=.04+Wrap(p.y+drift*.4*windY)*.7;
   d.PushTransform(new TranslateTransform(x*w,y*h));d.PushTransform(new ScaleTransform(w*(.2+.19*p.z),h*.42));
   d.PushOpacity((.26+.57*cover)*(night?.65:1));d.DrawImage(clouds[i%4],new Rect(-1.6,-.8,3.2,1.3));d.Pop();d.Pop();d.Pop();
  }
  d.PushTransform(new ScaleTransform(w/1360,h/768));d.DrawDrawing(land);d.Pop();
  if(view==1){
   d.DrawRectangle(water,null,new Rect(0,h*.824,w,h*.176));
   var body=orbit.Sun.Altitude>=0?orbit.Sun:orbit.Moon;
   if(body.Altitude>0){
    d.PushOpacity((1-cover)*(1-fog));
    for(int i=0;i<98;i++){
     var p=particles[i];double x=(body.X+(p.x-.5)*(.03+.16*p.y)+.009*Math.Sin(p.a+t))*w;
     d.DrawRoundedRectangle(reflection,null,new Rect(x,h*(.826+.173*p.y),w*.026*p.z,1.6),1,1);
    }
    d.Pop();
   }
  }
  if(fog>.04){
   d.PushOpacity(fog);d.DrawRectangle(mist,null,new Rect(0,0,w,h));
   for(int i=0;i<14;i++){
    var p=particles[i+40];double x=Wrap(p.x+t*.003+travel*windX*.48)*2-.5;
    d.DrawImage(clouds[i%4],new Rect((x-.75)*w,(.43+.58*p.y)*h,w*1.5,h*.26));
   }
   d.Pop();
  }
  if(wind>=20){
   d.PushOpacity(Unit((wind-18)/32)*.46);
   for(int i=0;i<40;i++){
    var p=particles[i];double x=Wrap(p.x+travel*windX*3)*w,y=h*(.12+.86*p.y)+8*Math.Sin(t+p.a);
    d.DrawLine(drops[4],new Point(x,y),new Point(x-w*.075*p.z*windX,y+3*Math.Sin(t+p.a)));
   }
   d.Pop();
  }
  if(mode==3||mode==5){
   double slant=Math.Max(-.85,Math.Min(.85,side*.018));
   for(int i=0;i<(mode==3?60+450*rain:245);i++){
    var p=particles[i];double y=Wrap(p.y+t*(mode==3?.69+p.z*.65:.032+p.z*.101))*(h+36)-18;
    double x=Wrap(p.x+travel*windX+y*slant/w+(mode==5?.018*Math.Sin(t*.7+p.a):0))*w;
    if(mode==3){double len=7+20*p.z;d.DrawLine(drops[(int)(p.z*8)],new Point(x,y),new Point(x+len*slant,y+len));}
    else{double rad=1+p.z*2.4;d.DrawEllipse(stars[5+(int)(p.z*11)],null,new Point(x,y),rad,rad);}
   }
  }
  d.DrawRectangle(shade,null,new Rect(0,0,w,h));d.Pop();
 }
}
