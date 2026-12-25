using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Island {
 public class SavedSong{
  public string Title,Artist,Source;
  public bool Same(SavedSong other){
   return other!=null&&String.Equals(Title,other.Title,StringComparison.OrdinalIgnoreCase)&&String.Equals(Artist,other.Artist,StringComparison.OrdinalIgnoreCase);
  }
 }
 public class SongList{
  public string Name;
  public List<SavedSong> Songs=new List<SavedSong>();
  public bool Add(SavedSong song){
   if(song==null||String.IsNullOrWhiteSpace(song.Title)||Songs.Any(x=>x.Same(song)))return false;
   Songs.Insert(0,song);return true;
  }
 }
 List<SongList> library;
 SavedSong candidate;
 SongList currentList;
 string playlistMessage="";
 string LibraryPath(){return Path.Combine(home,"playlists.json");}
 JavaScriptSerializer LibraryJson(){return new JavaScriptSerializer{MaxJsonLength=8388608};}
 void ReadLibrary(){
  if(library!=null)return;
  var lists=File.Exists(LibraryPath())?LibraryJson().Deserialize<List<SongList>>(File.ReadAllText(LibraryPath())):new List<SongList>();
  if(lists==null||lists.Any(l=>l==null||String.IsNullOrWhiteSpace(l.Name)||l.Songs==null||l.Songs.Any(x=>x==null||String.IsNullOrWhiteSpace(x.Title))))throw new InvalidDataException();
  if(lists.Count==0)lists.Add(new SongList{Name="Favorites"});
  library=lists;currentList=library[0];
 }
 void WriteLibrary(){
  var path=LibraryPath();var tmp=path+".tmp";
  File.WriteAllText(tmp,LibraryJson().Serialize(library));
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
 void OpenLists(){
  candidate=String.IsNullOrWhiteSpace(title)?null:new SavedSong{Title=title,Artist=by,Source=SourceTitle()};
  playlistMessage=candidate==null?"Start a track to add it.":"Choose a playlist or type a new name.";
  Open("Playlists");Activate();
 }
 void ChangeLibrary(Action change,string message){
  try{change();WriteLibrary();playlistMessage=message;}
  catch(Exception e){Error("Playlist",e);library=null;currentList=null;playlistMessage="Could not save changes. See Diagnostics.";}
  ShowPage("Playlists");
 }
 void FindSong(SavedSong song,bool spotify){
  try{
   string query=(song.Title+" "+song.Artist).Trim();
   if(query.Length>400)query=query.Substring(0,400);
   string address=(spotify?"https://open.spotify.com/search/":"https://www.youtube.com/results?search_query=")+Uri.EscapeDataString(query);
   Process.Start(new ProcessStartInfo(address){UseShellExecute=true});
  }catch(Exception e){Error("Song search",e);playlistMessage="Could not open your browser.";ShowPage("Playlists");}
 }
 void PlaylistPanel(StackPanel panel){
  try{ReadLibrary();}catch(Exception e){Error("Playlist",e);panel.Children.Add(T("Cannot read playlists.json. Your file was left unchanged."));return;}
  panel.Children.Add(T(candidate==null?"Saved tracks":candidate.Title,16,true));
  panel.Children.Add(T(candidate==null?"On this PC":candidate.Artist+(candidate.Artist==""?"":"  ·  ")+candidate.Source,12,false,dim));
  var actions=Row();actions.Margin=new Thickness(0,12,0,7);panel.Children.Add(actions);
  var picker=new ComboBox{IsEditable=true,Width=275,Height=30,FontSize=14,ItemsSource=library.Select(l=>l.Name).ToList(),Text=currentList.Name};
  actions.Children.Add(picker);Gap(actions,9);
  Action add=()=>{
   string name=Clean(picker.Text).Trim();
   if(candidate==null||name==""||name.Length>56){playlistMessage=candidate==null?"No track selected.":"Use a name between 1 and 56 characters.";ShowPage("Playlists");return;}
   var list=library.FirstOrDefault(l=>String.Equals(l.Name,name,StringComparison.OrdinalIgnoreCase));
   if(list==null)list=new SongList{Name=name};
   if(list.Songs.Any(t=>t.Same(candidate))){currentList=list;playlistMessage="Already in "+list.Name;ShowPage("Playlists");return;}
   ChangeLibrary(()=>{if(!library.Contains(list))library.Add(list);currentList=list;list.Add(candidate);},"Added to "+list.Name);
  };
  picker.SelectionChanged+=delegate{
   if(picker.SelectedIndex<0||picker.SelectedIndex>=library.Count||currentList==library[picker.SelectedIndex])return;
   currentList=library[picker.SelectedIndex];playlistMessage="Choose Add track to save this song.";
   Dispatcher.BeginInvoke(new Action(()=>{if(page=="Playlists")ShowPage(page);}));
  };
  picker.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter&&!picker.IsDropDownOpen){e.Handled=true;add();}};
  var save=Click("+  Add track",add,135,"Add to the selected or new playlist",true);
  save.IsEnabled=candidate!=null;save.Opacity=candidate==null?.46:1;actions.Children.Add(save);
  panel.Children.Add(T(playlistMessage,12,false,accent));
  var header=T(currentList.Name+"  ·  "+currentList.Songs.Count,14,true);header.Margin=new Thickness(0,14,0,4);panel.Children.Add(header);
  var rows=new StackPanel();
  foreach(var entry in currentList.Songs){
   var song=entry;var r=Row();r.Margin=new Thickness(0,4,0,4);
   var labels=new StackPanel{Width=213,ToolTip=song.Title};
   labels.Children.Add(T(song.Title,13,true));labels.Children.Add(T(String.IsNullOrEmpty(song.Artist)?song.Source:song.Artist,11,false,dim));r.Children.Add(labels);
   r.Children.Add(Click("Spotify",()=>FindSong(song,true),74,"Search Spotify"));
   r.Children.Add(Click("YouTube",()=>FindSong(song,false),79,"Search YouTube"));
   r.Children.Add(Click("\uE711",()=>ChangeLibrary(()=>currentList.Songs.Remove(song),"Removed from "+currentList.Name),36,"Remove from this playlist"));
   rows.Children.Add(r);
  }
  if(rows.Children.Count==0)rows.Children.Add(T("No saved tracks yet.",13,false,dim));
  panel.Children.Add(new ScrollViewer{Content=rows,Height=182,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  panel.Children.Add(T("Saved locally. Spotify and YouTube open a search for the track.",12,false,dim));
 }
 void TestLists(){
  var test=new SongList{Name="Test"};
  var item=new SavedSong{Title="Example",Artist="Ocean",Source="Sample"};
  if(!test.Add(item)||test.Add(item)||test.Add(null))throw new Exception("Playlist duplicate check");
  var json=LibraryJson();
  var restored=json.Deserialize<List<SongList>>(json.Serialize(new[]{test}));
  if(!restored.Single().Songs.Single().Same(item))throw new Exception("Playlist round trip");
 }
}
