using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Media;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

partial class Island {
 class Entry {
  public Session Handle;
  public string Id,Title="",Artist="";
  public BitmapSource Art;
  public bool Running,Loading,Shuffle,CanShuffle,CanRepeat;
  public MediaPlaybackAutoRepeatMode Repeat;
  public double Position,Duration;
  public DateTime LastRead;
  public string Name {get{
   string name=Id.Split('!')[0].Split('_')[0];
   foreach(var known in new[]{"Spotify","Chrome","Firefox","Brave","VLC","YouTube","MusicBee","SoundCloud","Netflix","Opera","Tidal"})
    if(name.IndexOf(known,StringComparison.OrdinalIgnoreCase)>=0)return known;
   if(name.IndexOf("msedge",StringComparison.OrdinalIgnoreCase)>=0)return "Edge";
   if(name.IndexOf("ZuneMusic",StringComparison.OrdinalIgnoreCase)>=0)return "Media Player";
   return name;
  }}
 }
 List<Entry> deck=new List<Entry>();
 Entry chosen,visibleEntry;
 string deckError="";
 DateTime deckErrorUntil;
 static Entry Pick(List<Entry> entries,Entry pinned,Entry current){
  if(entries.Contains(pinned))return pinned;
  if(current!=null&&current.Running)return current;
  return entries.FirstOrDefault(x=>x.Running)??current??entries.FirstOrDefault();
 }
 void ReadDeck(){
  var result=new List<Entry>();
  var sessions=manager.GetSessions().ToList();
  var current=manager.GetCurrentSession();
  foreach(var h in sessions){
   try{
    string id=h.SourceAppUserModelId;
    var item=deck.FirstOrDefault(x=>x.Handle==h);
    if(item==null&&deck.Count(x=>x.Id==id)==1&&sessions.Count(x=>x.SourceAppUserModelId==id)==1)item=deck.First(x=>x.Id==id);
    if(item==null)item=new Entry{Id=id};
    item.Handle=h;
    var info=h.GetPlaybackInfo();
    if(info==null||info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed)continue;
    item.Running=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
    item.CanShuffle=info.Controls.IsShuffleEnabled;item.CanRepeat=info.Controls.IsRepeatEnabled;
    item.Shuffle=info.IsShuffleActive??false;item.Repeat=info.AutoRepeatMode??MediaPlaybackAutoRepeatMode.None;
    var line=h.GetTimelineProperties();
    item.Duration=line==null?0:Math.Max(0,line.EndTime.TotalSeconds);
    item.Position=line==null?0:Clamp(line.Position.TotalSeconds+(item.Running?Clamp((DateTimeOffset.Now-line.LastUpdatedTime).TotalSeconds,0,36000):0),0,item.Duration);
    result.Add(item);
   }catch(Exception ex){Error("Media session",ex);}
  }
  // Windows may reorder sessions when playback changes. Keep the carousel stable.
  deck=deck.Where(result.Contains).Concat(result.Where(x=>!deck.Contains(x))).ToList();
  if(!deck.Contains(chosen))chosen=null;
  var system=deck.FirstOrDefault(x=>x.Handle==current);
  var next=Pick(deck,chosen,system);
  if(chosen!=null&&!chosen.Running&&page!="player"&&page!="main"&&deck.Any(x=>x.Running)){
   chosen=null;next=Pick(deck,null,system);
  }
  ApplyEntry(next);
  foreach(var item in deck)if(item==next||page=="player"||page=="main")RefreshEntry(item);
 }
 async void RefreshEntry(Entry item){
  if(item.Loading||(DateTime.UtcNow-item.LastRead).TotalSeconds<2)return;
  item.Loading=true;item.LastRead=DateTime.UtcNow;
  try{
   var h=item.Handle;
   var info=await Read(h.TryGetMediaPropertiesAsync());
   if(!deck.Contains(item)||locked||item.Handle!=h||info==null)return;
   var name=FullTitle(info.Title);var author=Clean(info.Artist);
   if(item.Title!=name||item.Artist!=author||item.Art==null){
    item.Title=name;item.Artist=author;item.Art=null;
    if(item==visibleEntry)ApplyEntry(item);
    Update();
    var image=await Artwork(info.Thumbnail);
    if(item.Handle==h&&deck.Contains(item)&&!locked)item.Art=image;
   }
  }catch(Exception e){Error("Media information",e);}
  finally{item.Loading=false;if(deck.Contains(item)&&!locked){if(item==visibleEntry)ApplyEntry(item);Update();}}
 }
 void ApplyEntry(Entry item){
  visibleEntry=item;session=item==null?null:item.Handle;
  media=item==null?"No active session":item.Name;
  title=item==null?"":item.Title;by=item==null?"":item.Artist;art=item==null?null:item.Art;
  playing=item!=null&&item.Running;duration=item==null?0:item.Duration;elapsed=item==null?0:item.Position;
  allowShuffle=item!=null&&item.CanShuffle;allowRepeat=item!=null&&item.CanRepeat;
  shuffle=item!=null&&item.Shuffle;repeat=item==null?MediaPlaybackAutoRepeatMode.None:item.Repeat;
 }
 void SelectEntry(Entry item,int direction){
  if(!deck.Contains(item))return;
  chosen=item;ApplyEntry(item);Update();
  if(!testing)RefreshEntry(item);
  if(page=="player"&&SystemParameters.ClientAreaAnimation&&!testing){
   var motion=new TranslateTransform();playerCard.RenderTransform=motion;
   motion.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(direction*240,0,TimeSpan.FromMilliseconds(230)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  }
 }
 void Step(int direction){
  if(deck.Count<2)return;
  int i=deck.IndexOf(visibleEntry);
  SelectEntry(deck[(Math.Max(0,i)+direction+deck.Count)%deck.Count],direction);
 }
 void Cycle(){Step(1);}
 void DeckProblem(string text){
  deckError=text;deckErrorUntil=DateTime.UtcNow.AddSeconds(3);
  if(page=="player")playerSource.Text=text;
 }
 async void ToggleEntry(Entry item){
  if(!deck.Contains(item)||item.Handle==null)return;
  try{
   if(!await Read(item.Handle.TryTogglePlayPauseAsync()))DeckProblem("Play / pause unavailable");
   Poll();
  }catch(Exception e){Error("Session control",e);DeckProblem("Player unavailable");}
 }
 Grid playerCard;
 StackPanel deckRows;
 ScrollViewer deckScroll;
 TextBlock deckHeading;
 Border deckLeft,deckRight;
 string drawnDeck;
 TextBlock nowLabel;
 void WireDeck(Grid card){
  playerCard=card;
  Point start=new Point();
  card.MouseLeftButtonDown+=(o,e)=>{
   e.Handled=true;if(deck.Count<2)return;
   start=e.GetPosition(this);card.CaptureMouse();
   card.RenderTransform=new TranslateTransform();
  };
  card.MouseMove+=(o,e)=>{
   if(!card.IsMouseCaptured)return;
   double x=e.GetPosition(this).X-start.X;card.RenderTransform=new TranslateTransform(Clamp(x,-132,132),0);
  };
  card.LostMouseCapture+=delegate{card.RenderTransform=Transform.Identity;};
  card.MouseLeftButtonUp+=(o,e)=>{
   if(!card.IsMouseCaptured)return;
   double offset=e.GetPosition(this).X-start.X;card.ReleaseMouseCapture();
   if(Math.Abs(offset)>=36)Step(offset<0?1:-1);e.Handled=true;
  };
  card.MouseWheel+=(o,e)=>{if(deck.Count>1){Step(e.Delta<0?1:-1);e.Handled=true;}};
 }
 void BuildDeckList(){
  deckRows=new StackPanel();drawnDeck=null;
  deckScroll=new ScrollViewer{Width=286,Height=102,Content=deckRows,Margin=new Thickness(0,9,0,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  body.Children.Add(deckScroll);
 }
 void SyncDeck(){
  int count=deck.Count,index=deck.IndexOf(visibleEntry);
  bool multi=count>1;
  targetH=multi?Math.Min(area.Height,598):Math.Min(area.Height,488);
  deckHeading.Text=multi?"PLAYERS     "+(index+1)+" / "+count:"NOW PLAYING";
  deckLeft.Visibility=deckRight.Visibility=multi?Visibility.Visible:Visibility.Hidden;
  playerCard.Cursor=multi?Cursors.Hand:Cursors.Arrow;
  playerCard.ToolTip=multi?"Drag left or right, or scroll to switch players":null;
  deckScroll.Visibility=multi?Visibility.Visible:Visibility.Collapsed;
  if(DateTime.UtcNow<deckErrorUntil)playerSource.Text=deckError;
  if(!multi){drawnDeck=null;deckRows.Children.Clear();return;}
  var key=String.Join("|",deck.Select(x=>x.GetHashCode()+":"+x.Title+":"+x.Running+":"+x.Art))+"#"+index;
  if(key==drawnDeck)return;
  drawnDeck=key;
  double offset=deckScroll.VerticalOffset;
  deckRows.Children.Clear();
  foreach(var entry in deck){
   var item=entry;bool active=item==visibleEntry;
   var row=Row();var button=Tile(row,13,active?soft:Brushes.Transparent,264,48);
   button.Margin=new Thickness(0,1,0,1);deckRows.Children.Add(button);
   Gap(row,6);
   var source=new Grid{Width=34,Height=34,Background=B("#334869"),Clip=new RectangleGeometry(new Rect(0,0,34,34),9,9)};
   var note=T("♫",17,true,Brushes.White);note.HorizontalAlignment=HorizontalAlignment.Center;source.Children.Add(note);
   if(item.Art!=null)source.Children.Add(new Image{Source=item.Art,Stretch=Stretch.UniformToFill});
   row.Children.Add(source);Gap(row,9);
   var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Width=166};
   labels.Children.Add(T(item.Title==""?item.Name:item.Title,12,true,active?accent:fg));
   labels.Children.Add(T(item.Name+"  ·  "+(item.Running?"Playing":"Paused"),11,false,dim));row.Children.Add(labels);
   button.Cursor=Cursors.Hand;button.ToolTip=item.Title;
   button.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;SelectEntry(item,deck.IndexOf(item)<index?-1:1);};
   row.Children.Add(Round(item.Running?"\uE769":"\uE768",()=>ToggleEntry(item),36,(item.Running?"Pause ":"Play ")+item.Name));
  }
  if(index*50<offset)offset=index*50;
  if((index+1)*50>offset+102)offset=(index+1)*50-102;
  deckScroll.ScrollToVerticalOffset(offset);
 }
 void CheckDeck(){
  Entry a=new Entry{Id="Browser",Running=true},b=new Entry{Id="Browser",Running=true},c=new Entry{Id="Music"};
  deck=new List<Entry>{a,b,c};ApplyEntry(a);
  Step(1);if(chosen!=b||Pick(deck,chosen,a)!=b)throw new Exception("Same-app selection");
  Step(1);Step(1);if(chosen!=a)throw new Exception("Forward wrap");
  Step(-1);if(chosen!=c)throw new Exception("Reverse wrap");
  deck.Remove(c);if(Pick(deck,chosen,a)!=a)throw new Exception("Closed session fallback");
  deck.Clear();chosen=null;ApplyEntry(null);
 }
 void SampleDeck(){
  var artwork=new DrawingVisual();
  using(var d=artwork.RenderOpen()){
   d.DrawRectangle(new LinearGradientBrush(C("#393165"),C("#FF9553"),90),null,new Rect(0,0,320,320));
   d.DrawEllipse(B("#FFF0C3"),null,new Point(215,116),48,48);
   for(int j=0;j<4;j++){
    var geo=new StreamGeometry();
    using(var path=geo.Open()){
     path.BeginFigure(new Point(0,320),true,true);
     for(int x=0;x<=320;x++)path.LineTo(new Point(x,150+32*j+22*Math.Sin(x*.016+j*2)+6*Math.Sin(x*.052+j)),true,false);
     path.LineTo(new Point(320,320),true,false);
    }
    d.DrawGeometry(B(new[]{"#B05A78","#753C69","#41285B","#1E2244"}[j]),null,geo);
   }
  }
  var sample=new RenderTargetBitmap(320,320,96,96,PixelFormats.Pbgra32);sample.Render(artwork);art=sample;
  var first=new Entry{Id="Spotify",Title=title,Artist=by,Art=art,Running=true,CanShuffle=true,CanRepeat=true,Duration=duration,Position=elapsed};
  deck=new List<Entry>{first,new Entry{Id="Chrome",Title="The story of the cosmos",Running=true},new Entry{Id="Media Player",Title="Weekend mix"}};
  ApplyEntry(first);
 }
}
