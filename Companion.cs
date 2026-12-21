using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Island {
 class Job {
  public string Name,Title;
  public int Percent=-1;
  public DateTime Start,End;
  public bool Estimate;
  public string Info(){
   var now=DateTime.UtcNow;
   if(Percent==100)return "100% · Done";
   var left=(End-now).TotalSeconds;
   var prefix=Percent>=0?Percent+"% · ":"";
   if(left>0)return prefix+"~"+Span(left)+" left";
   if(Start!=default(DateTime))return prefix+Span((now-Start).TotalSeconds)+" elapsed";
   return Percent>=0?Percent+"%":"In progress";
  }
  static string Span(double n){n=Math.Max(0,n);return n<60?Math.Ceiling(n)+"s":n<3600?(int)(n/60)+"m "+(int)(n%60)+"s":(int)(n/3600)+"h "+(int)(n/60%60)+"m";}
 }
 static Job Report(string name,string line,DateTime when){
  var j=new Job{Name=name,Title=Clean(line)};
  var fields=line.Split('\t');int pct,seconds;
  if(fields.Length==4&&fields[0]=="Halo1"&&int.TryParse(fields[1],out pct)&&int.TryParse(fields[2],out seconds)){
   j.Title=Clean(fields[3]);if(pct>=0&&pct<=100)j.Percent=pct;
   if(seconds>0&&seconds<604801)j.End=when.AddSeconds(seconds);
  }
  return j;
 }
 List<Job> jobs=new List<Job>();
 class Trace {
  public long Offset;
  public DateTime Start,Last;
  public List<double> Samples=new List<double>();
  public string Stage;
  public void Read(string prefix){
   int msg=prefix.IndexOf("\"type\":\"event_msg\",\"payload\":{\"type\":\"",StringComparison.Ordinal);
   if(msg<0||msg>100||!prefix.StartsWith("{\"timestamp\":\""))return;
   DateTimeOffset stamp;
   var fields=prefix.Split('"');
   if(fields.Length<4||!DateTimeOffset.TryParse(fields[3],out stamp))return;
   var t=stamp.UtcDateTime;
   var payload=prefix.Substring(msg).Split('"');
   if(payload.Length<10)return;
   var type=payload[9];
   if(type=="task_started"){Start=t;Stage="Getting started";}
   if(type=="task_complete"||type=="turn_aborted"||type=="task_aborted"){
    var seconds=(t-Start).TotalSeconds;
    if(type=="task_complete"&&seconds>3&&seconds<7200){
     Samples.Add(seconds);
     if(Samples.Count>7)Samples.RemoveAt(0);
    }
    Start=default(DateTime);Stage="Done";
   }
   if(type=="item_completed"){
    if(prefix.Contains("\"item\":{\"type\":\"CommandExecution\""))Stage="Running checks";
    else if(prefix.Contains("\"item\":{\"type\":\"FileChange\""))Stage="Editing files";
    else if(prefix.Contains("\"item\":{\"type\":\"ImageView\""))Stage="Reviewing visuals";
    else if(prefix.Contains("\"item\":{\"type\":\"AgentMessage\""))Stage="Preparing update";
    else if(prefix.Contains("\"item\":{\"type\":\"Reasoning\""))Stage="Thinking";
   }
   Last=t;
  }
  public Job Current(){
   if(Start==default(DateTime)||DateTime.UtcNow-Last>TimeSpan.FromMinutes(12))return null;
   var j=new Job{Name="Codex",Title=Stage,Start=Start};
   var recent=Samples.Skip(Math.Max(0,Samples.Count-7)).OrderBy(x=>x).ToArray();
   if(recent.Length>=3){
    double typical=recent[recent.Length/2];
    j.Estimate=true;j.End=Start.AddSeconds(typical);
   }
   return j;
  }
 }
 Dictionary<string,Trace> traces=new Dictionary<string,Trace>();
 void CodexJobs(List<Job> output){
  var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex","sessions");
  foreach(var day in new[]{DateTime.Today,DateTime.Today.AddDays(-1)}){
   string dir=Path.Combine(root,day.ToString("yyyy/MM/dd",System.Globalization.CultureInfo.InvariantCulture));
   if(!Directory.Exists(dir))continue;
   foreach(var fileInfo in new DirectoryInfo(dir).EnumerateFiles("rollout-*.jsonl").OrderByDescending(f=>f.LastWriteTimeUtc).Take(12)){
    if((fileInfo.Attributes&FileAttributes.ReparsePoint)!=0)continue;
    Trace tr;
    if(!traces.TryGetValue(fileInfo.FullName,out tr)||tr.Offset>fileInfo.Length)traces[fileInfo.FullName]=tr=new Trace();
    if(fileInfo.Length!=tr.Offset){
     using(var stream=new FileStream(fileInfo.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
      long from=Math.Max(tr.Offset,stream.Length-8388608);
      stream.Position=from;
      byte[] buffer=new byte[32768];
      int count;long pos=from;int used=0;byte[] head=new byte[384];
      while((count=stream.Read(buffer,0,buffer.Length))>0){
       for(int i=0;i<count;i++){
        pos++;
        if(buffer[i]==10){
         if(used>90&&head[0]==123)tr.Read(System.Text.Encoding.UTF8.GetString(head,0,used));
         used=0;tr.Offset=pos;
        }else if(used<head.Length)head[used++]=buffer[i];
       }
      }
     }
    }
    var current=tr.Current();if(current!=null)output.Add(current);
   }
  }
 }
 List<BitmapSource>[] frames=new List<BitmapSource>[9];
 void MakeCompanion(){
  for(int r=0;r<9;r++){
   frames[r]=new List<BitmapSource>();
   for(int i=0;i<8;i++){
    var v=new DrawingVisual();
    using(var d=v.RenderOpen()){
     double t=i*Math.PI/4,hop=Math.Sin(t),x=r==1?2:r==2?-2:0;
     double y=3*hop-(r==4?8*Math.Abs(hop):0);
     var rim=new Pen(B("#192D47"),2.5);var mint=B("#7CF0CE");var dark=B("#132039");
     var shellBrush=new LinearGradientBrush(C("#F3FFFF"),C("#95BAD9"),78);
     d.DrawEllipse(B("#34212C47"),null,new Point(48,87),24,4);
     for(int side=-1;side<=1;side+=2){
      double stride=(r==1||r==2||r==7)?side*8*hop:0;
      d.DrawEllipse(mint,rim,new Point(48+side*13+stride,79+y-Math.Abs(stride)/2),9,6);
      d.DrawEllipse(shellBrush,rim,new Point(48+side*32,60+y+(r==3&&side==1?-20+hop*8:0)),7,9);
     }
     d.DrawRoundedRectangle(shellBrush,rim,new Rect(25,45+y,46,29),13,13);
     d.DrawLine(rim,new Point(48,22+y),new Point(48+hop*4,12+y));
     d.DrawEllipse(r==5?Brushes.Coral:mint,rim,new Point(48+hop*4,11+y),5,5);
     d.DrawRoundedRectangle(shellBrush,rim,new Rect(14,18+y,68,43),19,19);
     d.DrawRoundedRectangle(dark,null,new Rect(20+x,24+y,56,31),14,14);
     for(int side=-1;side<=1;side+=2){
      d.DrawEllipse(r==5?Brushes.Coral:r==8?Brushes.Gold:mint,null,new Point(48+side*11+x*2,39+y),4,i==6||r==6?1.5:7);
     }
    }
    var f=new RenderTargetBitmap(96,96,96,96,PixelFormats.Pbgra32);f.Render(v);f.Freeze();frames[r].Add(f);
   }
  }
  pet=frames[0][0];
 }
 void LoadFrames(){
  try{
   using(var stream=File.OpenRead(Path.Combine(hermes,@"pets\shinchan\spritesheet.webp"))){
    var sheet=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    if(sheet.PixelWidth!=1536||sheet.PixelHeight!=1872)return;
    var pixels=new FormatConvertedBitmap(sheet,PixelFormats.Bgra32,null,0);pixels.Freeze();
    var bytes=new byte[192*208*4];
    for(int r=0;r<9;r++){
     frames[r]=new List<BitmapSource>();
     for(int i=0;i<8;i++){
      var rect=new Int32Rect(i*192,r*208,192,208);
      pixels.CopyPixels(rect,bytes,192*4,0);
      int solid=0;for(int k=3;k<bytes.Length;k+=16)if(bytes[k]>32)solid++;
      if(solid<30)continue;
      var frame=new CroppedBitmap(pixels,rect);frame.Freeze();frames[r].Add(frame);
     }
    }
   }
  }catch(Exception e){Error("Pet frames",e);}
 }
 TextBlock caption;
 Grid petLane;
 StackPanel clockRow,activityRow;
 TextBlock idleTime,idleDate;
 bool clockOnly;
 Image agentIcon;
 bool AgentBusy {get{return s.Agents&&(approvalWindow!=IntPtr.Zero||jobs.Any(j=>j.Percent!=100&&!Regex.IsMatch(j.Title,@"^(idle|done|finished|completed|stopped|offline)\b",RegexOptions.IgnoreCase)));}}
 Border rail,fill;
 TranslateTransform walk=new TranslateTransform();
 int motion,frameNumber,peek=-1;
 DateTime peekUntil;
 void Animate(){
  if(locked||page!="idle"||!s.AutoPet||petLane.Visibility!=Visibility.Visible)return;
  int step=frameNumber++%100;
  int row=motion;
  if(step<20)row=1;
  else if(step>=50&&step<70)row=2;
  else if(motion==0&&step>=78&&step<94)row=3;
  walk.X=step<20?step:step<50?20:step<70?70-step:0;
  var f=frames[row];if(f!=null&&f.Count>0)miniPet.Source=f[frameNumber%f.Count];
 }
 void IdleSize(){
  badge.Width=44+(s.Seconds?20:0)+(s.Twelve?23:0);
  bool song=songBlock.Visibility==Visibility.Visible;
  bool showPet=AgentBusy&&(extraSong||!song||targetW>=222);
  petLane.Visibility=showPet?Visibility.Visible:Visibility.Collapsed;
  double available=targetW-28-(showPet?68:0)-(extraSong?178:song?48:0);
  badge.Visibility=available<badge.Width+94?Visibility.Collapsed:Visibility.Visible;
  double w=available-(badge.Visibility==Visibility.Visible?badge.Width:0);
  songBlock.Width=extraSong?112:Math.Max(65,w);
  mini.Width=caption.Width=rail.Width=Math.Max(65,w);
 }
 void Compact(){
  clockRow=Row();body.Children.Add(clockRow);
  idleTime=T("",13,true);idleTime.TextAlignment=TextAlignment.Center;clockRow.Children.Add(idleTime);
  clockRow.Children.Add(new Border{Background=dim,Opacity=.5,Width=1,Height=12,Margin=new Thickness(10,0,10,0)});
  idleDate=T("",12,false,dim);clockRow.Children.Add(idleDate);
  var row=activityRow=Row();body.Children.Add(row);
  var lane=petLane=new Grid{Width=64,Height=46,ClipToBounds=true,Margin=new Thickness(0,0,4,0)};
  miniPet=Pic(pet,43);miniPet.HorizontalAlignment=HorizontalAlignment.Left;miniPet.RenderTransform=walk;
  lane.Children.Add(miniPet);row.Children.Add(lane);
  var col=agentBlock=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  mini=T("",12,true);caption=T("",11,false,dim);col.Children.Add(mini);col.Children.Add(caption);
  fill=Tile(null,2,accent,1,3);fill.HorizontalAlignment=HorizontalAlignment.Left;
  rail=Tile(fill,2,soft,1,3);rail.Margin=new Thickness(0,4,0,0);col.Children.Add(rail);
  row.Children.Add(col);BuildSong(row);Gap(row,9);badge=T("",13,true);badge.TextAlignment=TextAlignment.Right;row.Children.Add(badge);IdleSize();
 }
 void Peek(){
  peek=DateTime.Now<peekUntil?(peek+1)%Math.Max(1,active.Count):0;
  peekUntil=DateTime.Now.AddSeconds(12);until=DateTime.MinValue;
  if(page!="idle")Collapse();
  inside=DateTime.MaxValue;Scan();CompactStatus();
 }
 void CompactStatus(){
  if(page!="idle")return;
  badge.Text=Clock();motion=0;
  bool cycle=DateTime.Now<peekUntil&&peek>=0;
  clockOnly=!playing&&!AgentBusy&&!cycle&&DateTime.Now>=until&&approvalWindow==IntPtr.Zero;
  clockRow.Visibility=clockOnly?Visibility.Visible:Visibility.Collapsed;
  activityRow.Visibility=clockOnly?Visibility.Collapsed:Visibility.Visible;
  targetH=clockOnly?34:56;
  if(clockOnly){
   extraSong=false;idleTime.Text=badge.Text;
   idleTime.Width=40+(s.Seconds?20:0)+(s.Twelve?25:0);
   idleDate.Text=DateTime.Now.ToString("ddd, MMM d");
   clockRow.Measure(new Size(double.PositiveInfinity,34));
   targetW=Math.Min(area.Width,Math.Ceiling(clockRow.DesiredSize.Width)+30);
   return;
  }
  double frac=0;string line,sub;
  if(approvalWindow!=IntPtr.Zero&&pending!=null&&!cycle&&!NoticeMismatch()){
   line=approvalApp+" · Review request";sub=pending.Label+(pending.NegativeLabel==null?"":" / "+pending.NegativeLabel);motion=8;
  }else if(DateTime.Now<until){
   line=source;sub=message;motion=8;
  }else if(approvalWindow!=IntPtr.Zero&&!cycle){
   line=approvalApp+" · Approval";sub="Click to review";motion=8;
  }else if(jobs.Count>0&&(!cycle||peek<jobs.Count)){
   var j=jobs[cycle?peek%jobs.Count:0];line=j.Title;sub=j.Name+" · "+j.Info();
   if(j.Percent>=0)frac=j.Percent/100.0;
   else if(j.Estimate&&j.End>DateTime.UtcNow)frac=Clamp((DateTime.UtcNow-j.Start).TotalSeconds/(j.End-j.Start).TotalSeconds,0,.99);
   motion=j.Percent==100?4:Regex.IsMatch(line,"failed|error",RegexOptions.IgnoreCase)?5:Regex.IsMatch(line,"waiting|approval",RegexOptions.IgnoreCase)?6:7;
  }else if(cycle){
   line=active.Count==0?"No agents detected":active[peek%active.Count];
   sub=active.Count==0?"Standing by":"Running · "+(1+peek%active.Count)+" of "+active.Count;motion=3;
  }else{
   line=title!=""?title:"Halo Island";sub=title!=""?(by!=""?by:"Media"):(active.Count>0?active.Count+" agents online":"Standing by");
   if(duration>0)frac=Clamp(elapsed/duration,0,1);
  }
  bool showSong=playing&&title!=""&&!cycle&&DateTime.Now>=until&&approvalWindow==IntPtr.Zero;
  FitSong(showSong,showSong&&jobs.Count>0);
  mini.Text=line;caption.Text=sub;mini.ToolTip=line+"\n"+sub;caption.ToolTip=mini.ToolTip;
  rail.Visibility=frac>0?Visibility.Visible:Visibility.Collapsed;
  fill.Width=Math.Max(1,rail.Width*frac);
 }
}
