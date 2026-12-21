using System;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;

partial class Island {
 static readonly string[] Once={"Approve once","Allow once","Allow this time","Accept once","Yes, allow once","Allow this command","Yes, proceed","Allow just once","Allow this request","Approve this command","Yes, allow this time","Yes, run once","Yes, proceed (y)","Approve","Allow"};
 static readonly string[] Refuse={"Deny","Decline","Reject","Deny once","Reject once","Decline once","No, deny","No, stop","No","Cancel","No, cancel","No, and tell Codex what to do differently"};
 class Prompt {
  public IntPtr Window;
  public int Pid;
  public string App,Text,Label,Key;
  public AutomationElement Button,Negative;
  public string NegativeLabel,Other;
  public bool Same(Prompt other){
   return other!=null&&Window==other.Window&&Pid==other.Pid&&App==other.App&&Text==other.Text&&Label==other.Label&&Key==other.Key&&NegativeLabel==other.NegativeLabel&&Other==other.Other;
  }
 }
 Prompt pending;
 Button reviewButton;
 TextBlock reviewNotice;
 int reviewVersion;
 bool submitting;
 static bool Usable(AutomationElement e){
  return e.Current.IsEnabled&&!e.Current.IsOffscreen&&!e.Current.BoundingRectangle.IsEmpty;
 }
 static Prompt ReadPrompt(IntPtr hwnd,string app,int pid,AutomationElement button){
  string label=button.Current.Name;
  object pattern;
  if(!Once.Contains(label,StringComparer.OrdinalIgnoreCase)||!Usable(button)||!button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))return null;
  var walker=TreeWalker.ControlViewWalker;
  var parent=button;
  for(int depth=0;depth<5;depth++){
   parent=walker.GetParent(parent);
   if(parent==null||parent.Current.ControlType==ControlType.Document||parent.Current.ProcessId!=button.Current.ProcessId)return null;
   if(parent.Current.ControlType==ControlType.Window&&depth>1)return null;
   var controls=parent.FindAll(TreeScope.Descendants,new OrCondition(
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))).Cast<AutomationElement>().ToArray();
   if(parent.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox))!=null)return null;
   if(controls.Length>55||controls.Any(x=>x.Current.ControlType==ControlType.Edit))return null;
   var buttons=controls.Where(x=>x.Current.ControlType==ControlType.Button&&Usable(x)).ToArray();
   if(buttons.Count(x=>Once.Contains(x.Current.Name,StringComparer.OrdinalIgnoreCase))!=1)return null;
   var decline=buttons.Where(x=>Refuse.Contains(x.Current.Name,StringComparer.OrdinalIgnoreCase)).ToArray();
   if(decline.Length==0)continue;
   var negative=decline.Length==1&&decline[0].TryGetCurrentPattern(InvokePattern.Pattern,out pattern)?decline[0]:null;
   var extra=buttons.Select(x=>x.Current.Name).Where(n=>n!=label&&!Refuse.Contains(n,StringComparer.OrdinalIgnoreCase)&&!String.IsNullOrWhiteSpace(n)&&n.Length<160&&
    !Regex.IsMatch(n,@"(?i)^(minimize|maximize|restore|close|help|menu|system menu|expand|collapse|copy|copy command)$")).Distinct().Take(6);

   var lines=controls.Where(x=>x.Current.ControlType==ControlType.Text&&!x.Current.IsOffscreen&&walker.GetParent(x).Current.ControlType!=ControlType.Button)
    .Select(x=>x.Current.Name).Where(t=>!String.IsNullOrWhiteSpace(t)).ToArray();
   string detail=String.Join("\n",lines);
   if(detail.Length<12)continue;
   if(detail.Length>5000||Regex.IsMatch(detail,@"[\u202a-\u202e\u2066-\u2069]")||
    !Regex.IsMatch(detail,@"(?i)\b(allow|approve|permission|run|execute|proceed|request|access|apply|write|edit|delete|create|modify|install)\b"))return null;
   if(!Regex.IsMatch(detail,@"(?i)\b(run|execute|access|write|edit|delete|create|modify|install|apply|read|open|update|download|send|move|change|connect|command)\b"))return null;
   if((label=="Allow"||label=="Approve")&&Regex.IsMatch(detail,@"(?i)\b(always|permanently|session|remember|all future|every time)\b"))return null;
   return new Prompt{Negative=negative,NegativeLabel=negative==null?null:negative.Current.Name,Other=String.Join("   ·   ",extra),Window=hwnd,App=app,Pid=pid,Label=label,Text=detail,Button=button,
    Key=String.Join(".",button.GetRuntimeId())+"/"+String.Join(".",parent.GetRuntimeId())+"/"+String.Join("|",buttons.Select(b=>b.Current.Name))};
  }
  return null;
 }
 static Prompt FindPrompt(IntPtr hwnd,string app,int pid){
  if(!IsWindowVisible(hwnd))return null;
  int owner;GetWindowThreadProcessId(hwnd,out owner);if(owner!=pid)return null;
  using(var p=Process.GetProcessById(pid)){if(p.ProcessName!=app)return null;}
  var root=AutomationElement.FromHandle(hwnd);
  var names=Once.Select(x=>(System.Windows.Automation.Condition)new PropertyCondition(AutomationElement.NameProperty,x,PropertyConditionFlags.IgnoreCase)).ToArray();
  var candidates=root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new OrCondition(names))).Cast<AutomationElement>().Where(Usable).ToArray();
  return candidates.Length==1?ReadPrompt(hwnd,app,pid,candidates[0]):null;
 }
 static bool InvokeChecked(Prompt saved,Func<bool> valid,bool deny=false){
  var live=FindPrompt(saved.Window,saved.App,saved.Pid);
  if(!saved.Same(live)||!Automation.Compare(saved.Button,live.Button))return false;
  var original=deny?saved.Negative:saved.Button;var chosen=deny?live.Negative:live.Button;
  if(chosen==null||original==null||!Automation.Compare(original,chosen))return false;
  var pattern=(InvokePattern)chosen.GetCurrentPattern(InvokePattern.Pattern);
  if(!valid()||!Usable(chosen)||chosen.Current.Name!=(deny?saved.NegativeLabel:saved.Label))return false;
  pattern.Invoke();return true;
 }
 void ReviewPanel(StackPanel p){
  bool mismatch=NoticeMismatch();
  var snapshot=mismatch?null:pending;
  var version=reviewVersion;
  var note=T(approvalWindow==IntPtr.Zero?"No visible approval request":approvalApp+"    ·    Review request",14,true,accent);
  p.Children.Add(note);reviewNotice=note;reviewButton=null;
  if(snapshot!=null&&snapshot.Window==approvalWindow){
   var text=T(snapshot.Text+(String.IsNullOrEmpty(snapshot.Other)?"":"\n\nMore in "+snapshot.App+"\n"+snapshot.Other),14);text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.None;
   var scroller=new ScrollViewer{Height=174,Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,9,0,9),Padding=new Thickness(10),Background=soft};
   p.Children.Add(scroller);
   p.Children.Add(T("Choose a response   ·   Other options open in the agent",12,false,dim));
   var row=Row();p.Children.Add(row);
   var send=new Button{Content=snapshot.Label,FontSize=14,FontWeight=FontWeights.SemiBold,Height=34,Width=142,Cursor=System.Windows.Input.Cursors.Hand,Background=accent,Foreground=B(light?"#FFFFFF":"#101621"),BorderThickness=new Thickness(0),IsDefault=false};
   reviewButton=send;
   var denyButton=new Button{Content=snapshot.NegativeLabel,ToolTip=snapshot.NegativeLabel,FontSize=13,Height=34,Width=112,Cursor=System.Windows.Input.Cursors.Hand,Background=soft,Foreground=fg,BorderThickness=new Thickness(0)};
   if(snapshot.NegativeLabel!=null&&snapshot.NegativeLabel.Length>16)denyButton.Content="Decline…";
   send.ToolTip=snapshot.Label;
   Func<bool,Task> respond=async deny=>{
    if(submitting||version!=reviewVersion||page!="review")return;
    if(!deny&&scroller.ScrollableHeight-scroller.VerticalOffset>2){note.Text="Scroll to the end before approving";return;}
    submitting=true;send.IsEnabled=denyButton.IsEnabled=false;note.Text="Checking the original request…";
    try{
     bool sent=await Task.Run(()=>InvokeChecked(snapshot,()=>Dispatcher.Invoke(new Func<bool>(()=>page=="review"&&version==reviewVersion&&!locked&&s.Approvals&&s.Alerts&&s.Agents&&approvalWindow==snapshot.Window&&snapshot.Same(pending)&&AgentProcess(snapshot.App))),deny));
     if(version!=reviewVersion)return;
     note.Text=sent?"Response sent to "+snapshot.App:"Request changed or closed. No response sent.";
     if(sent){pending=null;approvalWindow=IntPtr.Zero;until=DateTime.MinValue;}
    }catch(Exception e){Error("Approval",e);note.Text="Could not confirm. Check the agent before retrying.";}
    finally{submitting=false;}
   };
   send.Click+=async delegate{await respond(false);};denyButton.Click+=async delegate{await respond(true);};
   row.Children.Add(send);Gap(row,8);if(snapshot.Negative!=null)row.Children.Add(denyButton);
   row.Children.Add(Click("Open agent",FocusApproval,96));row.Children.Add(Click("Refresh",()=>Open("review"),68));
  }else{
   if(agentNotice!=""&&(approvalWindow==IntPtr.Zero||mismatch||String.Equals(agentNotice,approvalApp,StringComparison.OrdinalIgnoreCase))){
    note.Text=agentNotice;
    var excerpt=T(agentMessage,14);excerpt.TextWrapping=TextWrapping.Wrap;excerpt.TextTrimming=TextTrimming.None;
    p.Children.Add(new ScrollViewer{Height=100,Content=excerpt,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    p.Children.Add(T("Waiting for verified choices. Open the agent to respond there.",12,false,dim));
    string displayedAgent=agentNotice;
    noticeOpenAction=()=>OpenAgentWindow(displayedAgent,IntPtr.Zero);
    p.Children.Add(Click("Open "+displayedAgent,noticeOpenAction,180,"",true));
    p.Children.Add(Click("Check again",()=>{Approvals();Open("review");},112));return;
   }
   var detail=T(approvalWindow==IntPtr.Zero?"Keep the agent prompt visible. Halo checks for supported requests every few seconds.":"Halo could not verify the request details or a one-time choice. Review this one in the agent.",14,false,dim);
   detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new Thickness(0,16,0,16);p.Children.Add(detail);
   if(approvalWindow!=IntPtr.Zero)p.Children.Add(Click("Open agent",FocusApproval,135,"",true));
   p.Children.Add(Click("Refresh",()=>Open("review"),100));
  }
 }
 async Task<bool> CheckApprovalUI(){
  // Only exercise this process's own inert test window.
  var panel=new StackPanel();
  var prompt=new TextBlock{Text="Allow the test agent to read sample.txt?"};
  var yes=new Button{Content="Allow once"};int presses=0;yes.Click+=delegate{presses++;};
  panel.Children.Add(prompt);panel.Children.Add(yes);int declines=0;var reject=new Button{Content="Deny"};reject.Click+=delegate{declines++;};panel.Children.Add(reject);panel.Children.Add(new Button{Content="Allow for this session"});
  var fixture=new Window{Title="Halo local control check",Content=panel,WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=360,Height=210,ShowActivated=false,ShowInTaskbar=false,Opacity=.01};
  fixture.Show();fixture.UpdateLayout();
  try{
   var hwnd=new System.Windows.Interop.WindowInteropHelper(fixture).Handle;
   var proc=Process.GetCurrentProcess();
   Func<Prompt> read=()=>FindPrompt(hwnd,proc.ProcessName,proc.Id);
   await Task.Delay(350);
   var first=await Task.Run(read);
   if(first==null)throw new Exception("Approval fixture failed at initial read");
   prompt.Text="Allow the test agent to read changed.txt?";fixture.UpdateLayout();
   if(await Task.Run(()=>InvokeChecked(first,()=>true)))throw new Exception("Approval fixture failed at changed text");
   var second=await Task.Run(read);
   if(second==null||!await Task.Run(()=>InvokeChecked(second,()=>true)))throw new Exception("Approval fixture failed at once action");
   if(second.NegativeLabel!="Deny"||!await Task.Run(()=>InvokeChecked(second,()=>true,true)))throw new Exception("Approval fixture failed at deny action");
   await Task.Delay(450);yes.Content="Allow for this session";fixture.UpdateLayout();
   if(await Task.Run(read)!=null||presses!=1||declines!=1)throw new Exception("Approval fixture failed at action counts");
   pending=second;approvalApp="Sample agent";approvalWindow=hwnd;
   return true;
  }finally{fixture.Close();}
 }
}

