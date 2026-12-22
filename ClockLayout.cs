using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Island {
 Viewbox clockBox;
 Border toolsBar;
 TextBlock zoomLabel;
 bool editingClock,movingClock;
 double layoutX,layoutY,layoutSize;
 Point grip;
 void EditClock(){
  uint stamp;if(!InputTime(out stamp))return;
  Save();editingClock=true;
  StartAway(stamp,true);Activate();
 }
 void FinishLayout(bool save){
  if(!editingClock)return;
  if(save){s.ClockX=layoutX;s.ClockY=layoutY;s.ClockWidth=layoutSize;Save();}
  Wake();
 }
 static double ScaleClock(double width,double height,double size){
  return Math.Min(width*size/100,height*1.43);
 }
 void ArrangeClock(){
  if(clockBox==null||page!="saver")return;
  double width=ScaleClock(targetW,targetH,layoutSize);
  clockBox.Width=width;
  double h=clockBox.ActualHeight;
  if(clockBox.ActualWidth>0)h*=width/clockBox.ActualWidth;
  Canvas.SetLeft(clockBox,12+Math.Max(0,targetW-width-24)*layoutX);
  Canvas.SetTop(clockBox,12+Math.Max(0,targetH-h-24)*layoutY);
  if(toolsBar!=null&&!movingClock)toolsBar.VerticalAlignment=layoutY<.5?VerticalAlignment.Bottom:VerticalAlignment.Top;
  if(zoomLabel!=null)zoomLabel.Text=Math.Round(100*width/targetW)+"%";
 }
 void ResizeClock(double amount){
  layoutSize=Clamp(layoutSize+amount,20,Math.Min(82,143*targetH/targetW));ArrangeClock();
 }
 void AddClock(Grid layers,Border glass){
  layoutX=s.ClockX;layoutY=s.ClockY;layoutSize=s.ClockWidth;
  var stage=new Canvas{Background=Brushes.Transparent};layers.Children.Add(stage);
  clockBox=new Viewbox{Child=glass};
  clockBox.SizeChanged+=delegate{ArrangeClock();};
  stage.Children.Add(clockBox);
  ArrangeClock();
  if(!editingClock)return;
  layoutSize=Math.Min(layoutSize,143*targetH/targetW);
  clockBox.Cursor=Cursors.SizeAll;
  clockBox.MouseLeftButtonDown+=(o,e)=>{
   grip=e.GetPosition(clockBox);movingClock=clockBox.CaptureMouse();e.Handled=true;
  };
  clockBox.MouseMove+=(o,e)=>{
   if(!movingClock)return;
   var cursor=e.GetPosition(stage);
   layoutX=Clamp((cursor.X-grip.X-12)/Math.Max(1,targetW-clockBox.ActualWidth-24),0,1);
   layoutY=Clamp((cursor.Y-grip.Y-12)/Math.Max(1,targetH-clockBox.ActualHeight-24),0,1);
   ArrangeClock();
  };
  clockBox.MouseLeftButtonUp+=(o,e)=>{clockBox.ReleaseMouseCapture();e.Handled=true;};
  clockBox.LostMouseCapture+=delegate{movingClock=false;ArrangeClock();};
  layers.PreviewMouseWheel+=(o,e)=>{if(!movingClock)ResizeClock(e.Delta>0?2:-2);e.Handled=true;};
  var row=Row();
  row.Children.Add(T("  Drag clock  ·  Scroll to resize   ",13,true));
  row.Children.Add(Click("−",()=>ResizeClock(-3),36));
  zoomLabel=T("",13,true,accent);zoomLabel.Width=48;zoomLabel.TextAlignment=TextAlignment.Center;row.Children.Add(zoomLabel);
  row.Children.Add(Click("+",()=>ResizeClock(3),36));
  row.Children.Add(Click("Center",()=>{layoutX=layoutY=.5;ArrangeClock();},72));
  row.Children.Add(Click("Reset",()=>{layoutSize=36;layoutX=.5;layoutY=.88;ArrangeClock();},62));
  row.Children.Add(Click("Cancel",()=>FinishLayout(false),70));
  row.Children.Add(Click("Save",()=>FinishLayout(true),68,"Save position and size",true));
  toolsBar=new Border{Background=B(light?"#F7FAFF":"#101627"),CornerRadius=new CornerRadius(24),Padding=new Thickness(12,8,12,8),
   Child=new Viewbox{Child=row,StretchDirection=StretchDirection.DownOnly,MaxWidth=targetW-70},Margin=new Thickness(15),HorizontalAlignment=HorizontalAlignment.Center};
  layers.Children.Add(toolsBar);ArrangeClock();
 }
 void ClearLayout(){
  editingClock=movingClock=false;
  if(clockBox!=null&&clockBox.IsMouseCaptured)clockBox.ReleaseMouseCapture();
  clockBox=null;toolsBar=null;zoomLabel=null;
 }
 void CheckLayout(){
  if(!editingClock||clockBox==null)throw new Exception("Clock editor did not start");
  foreach(double corner in new[]{0.0,1.0}){
   layoutX=layoutY=corner;ResizeClock(corner==0?-100:100);shell.UpdateLayout();ArrangeClock();
   var left=Canvas.GetLeft(clockBox);var top=Canvas.GetTop(clockBox);
   if(left<0||top<0||left+clockBox.ActualWidth>targetW+1||top+clockBox.ActualHeight>targetH+1)throw new Exception("Clock outside screen");
  }
 }
}
