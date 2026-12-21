using System;
using System.IO;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Web.Script.Serialization;

partial class Island {
 const string Repo="chanveer-singh/Halo-Island";
 const string Releases="https://github.com/"+Repo+"/releases";
 static readonly Version Current=typeof(Island).Assembly.GetName().Version;
 static readonly string InstallPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Halo Island","Halo.exe");
 static readonly string Stage=Path.Combine(home,"Updates");
 static string FileNameFor(Version v){return "Halo-Island-Setup-"+v+".msi";}
 static Version ParseVersion(string value){
  Version v;
  if(!Version.TryParse(value,out v)||v.Build<0||v.Revision!=-1||v.ToString()!=value)throw new InvalidDataException();
  return v;
 }
 static byte[] Download(string address,int limit){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var request=(HttpWebRequest)WebRequest.Create(address);
  request.UserAgent="Halo-Island/"+Current.ToString(3);
  request.Timeout=20000;request.ReadWriteTimeout=20000;
  request.MaximumAutomaticRedirections=4;
  using(var response=(HttpWebResponse)request.GetResponse())
  using(var stream=response.GetResponseStream())
  using(var data=new MemoryStream()){
   if(response.ResponseUri.Scheme!="https"||response.ContentLength>limit)throw new InvalidDataException();
   byte[] chunk=new byte[16384];int n;
   while((n=stream.Read(chunk,0,chunk.Length))>0){
    if(data.Length+n>limit)throw new InvalidDataException();
    data.Write(chunk,0,n);
   }
   return data.ToArray();
  }
 }
 static void VerifyPackage(Version v,byte[] bytes,byte[] signature){
  if(bytes.Length==0||bytes.Length>33554432||signature.Length!=384)throw new InvalidDataException();
  using(var key=new RSACryptoServiceProvider())
  using(var reader=new StreamReader(typeof(Island).Assembly.GetManifestResourceStream("UpdateKey.xml")))
  using(var message=new MemoryStream()){
   key.PersistKeyInCsp=false;
   key.FromXmlString(reader.ReadToEnd());
   var prefix=Encoding.UTF8.GetBytes(FileNameFor(v)+"\n");
   message.Write(prefix,0,prefix.Length);message.Write(bytes,0,bytes.Length);
   if(!key.VerifyData(message.ToArray(),"SHA256",signature))throw new CryptographicException();
  }
 }
 static Version FetchUpdate(bool verifyCurrent){
  var payload=Download("https://api.github.com/repos/"+Repo+"/releases/latest",1048576);
  var release=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(payload));
  string tag=(string)release["tag_name"];
  if(!tag.StartsWith("v")||(bool)release["draft"]||(bool)release["prerelease"])throw new InvalidDataException();
  var v=ParseVersion(tag.Substring(1));
  if(!verifyCurrent&&v<=Current)return null;
  string fileName=FileNameFor(v),digest=null;
  foreach(Dictionary<string,object> asset in (System.Collections.IEnumerable)release["assets"])
   if((string)asset["name"]==fileName)digest=(string)asset["digest"];
  if(String.IsNullOrEmpty(digest))throw new InvalidDataException();
  string url=Releases+"/download/"+tag+"/"+fileName;
  var signature=Download(url+".sig",384);
  var bytes=Download(url,33554432);
  using(var sha=SHA256.Create())
   if("sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=digest)throw new InvalidDataException();
  VerifyPackage(v,bytes,signature);
  if(!verifyCurrent){
   Directory.CreateDirectory(Stage);
   string path=Path.Combine(Stage,fileName);
   File.WriteAllBytes(path,bytes);File.WriteAllBytes(path+".sig",signature);
  }
  return v;
 }
 static int ApplyUpdate(string version,int pid){
  Version v=ParseVersion(version);
  if(v<=Current)return 2;
  try{using(var parent=Process.GetProcessById(pid)){if(!parent.WaitForExit(20000))return 3;}}
  catch(ArgumentException){}
  try{
   if(Version.Parse(FileVersionInfo.GetVersionInfo(InstallPath).FileVersion)>=v)return 4;
   string path=Path.Combine(Stage,FileNameFor(v));
   using(var guard=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    VerifyPackage(v,File.ReadAllBytes(path),File.ReadAllBytes(path+".sig"));
    bool login=File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Halo Island.lnk"));
    string args="/i \""+path+"\" /passive /norestart"+(login?"":" STARTLOGIN=\"\"");
    using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),args){UseShellExecute=false})){
     p.WaitForExit();if(p.ExitCode!=0&&p.ExitCode!=3010)throw new InvalidOperationException();
    }
   }
   return 0;
  }catch(Exception){File.WriteAllText(Path.Combine(Stage,"failed.txt"),version);return 1;}
  finally{if(File.Exists(InstallPath))Process.Start(InstallPath);}
 }
 static int UpdateCommand(string[] args){
  try{
   if(args[0]=="--verify-latest")return FetchUpdate(true)!=null?0:2;
   if(args[0]=="--verify-update"){
    VerifyPackage(ParseVersion(args[1]),File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]));return 0;
   }
   if(args[0]=="--apply-update")return ApplyUpdate(args[1],Int32.Parse(args[2]));
  }catch(Exception){return 1;}
  return 2;
 }
 bool checkingUpdate,autoPending;
 Version ready;
 string updateStatus="Ready to check GitHub";
 bool Installed(){return String.Equals(typeof(Island).Assembly.Location,InstallPath,StringComparison.OrdinalIgnoreCase);}
 void UpdatesPanel(StackPanel p){
  p.Children.Add(T("Halo Island    "+Current.ToString(3),20,true));
  p.Children.Add(T(updateStatus,13,false,accent));
  var row=Row();row.Margin=new System.Windows.Thickness(0,14,0,12);p.Children.Add(row);
  row.Children.Add(Click(ready==null?"Check now":"Restart & install",()=>{if(ready!=null)StartUpdate();else CheckUpdate(true);},162,"",true));
  row.Children.Add(Click("GitHub releases",()=>Process.Start(Releases),150));
  Option("Automatically download and install updates",s.AutoUpdate,()=>{s.AutoUpdate=!s.AutoUpdate;if(s.AutoUpdate)CheckUpdate(false);});
  body.Children.Add(T("Checks at launch and every 12 hours. Halo restarts after install.",12,false,dim));
 }
 void StartUpdate(){
  if(!Installed()||ready==null||testing||locked||checkingUpdate)return;
  if(approvalWindow!=IntPtr.Zero){updateStatus="Finish the pending approval first";ShowPage("Updates");return;}
  try{
   var worker=Path.Combine(Stage,"HaloUpdate.exe");
   File.Copy(InstallPath,worker,true);
   Process.Start(new ProcessStartInfo(worker,"--apply-update "+ready+" "+Process.GetCurrentProcess().Id){UseShellExecute=false});
   Close();
  }catch(Exception e){Error("Update",e);updateStatus="Could not start installer";if(page=="Updates")ShowPage(page);}
 }
 async void CheckUpdate(bool manual){
  if(checkingUpdate||testing||(!manual&&(!s.AutoUpdate||!Installed()||locked)))return;
  checkingUpdate=true;autoPending=false;ready=null;updateStatus="Checking GitHub…";if(page=="Updates")ShowPage(page);
  try{
   ready=await Task.Run(()=>FetchUpdate(false));
   updateStatus=ready==null?"You have the latest version":"Verified version "+ready+" • ready to install";
   if(!Installed()&&ready!=null){updateStatus="Install the MSI from GitHub to enable updates";ready=null;}
  }catch(Exception e){Error("Update",e);updateStatus="Check or verification failed. See Diagnostics.";}
  finally{checkingUpdate=false;if(page=="Updates")ShowPage(page);}
  autoPending=!manual&&s.AutoUpdate&&ready!=null;
 }
 void InstallWhenIdle(){
  if(autoPending&&s.AutoUpdate&&!locked&&page=="idle"&&!held&&!drag&&!resize&&approvalWindow==IntPtr.Zero&&DateTime.Now>until&&!IsMouseOver){
   autoPending=false;StartUpdate();
  }
 }
 void InitUpdates(){
  string failed=Path.Combine(Stage,"failed.txt");
  if(File.Exists(failed)){s.AutoUpdate=false;updateStatus="Previous install failed. Retry manually.";try{File.Delete(failed);}catch(IOException){}}
  CheckUpdate(false);Every(43200000,()=>CheckUpdate(false));Every(15000,InstallWhenIdle);
 }
}
