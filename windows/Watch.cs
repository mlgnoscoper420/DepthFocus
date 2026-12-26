using System;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.Win32;

[ComImport,Guid("39DC7F4A-B141-4719-813C-A7F46162A2B8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUsage {void Pid(out int id);void Streaming(out int active);}
[ComImport,Guid("3E8C4BE1-A8C2-4528-90DE-2851BDE5FEAD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDeviceReport {
 void Name([MarshalAs(UnmanagedType.LPWStr),Out]StringBuilder b,int size,out int n);
 void Link([MarshalAs(UnmanagedType.LPWStr),Out]StringBuilder b,int size,out int n);
 void Count(out int count);void Activity(int i,out IUsage use);
}
[ComImport,Guid("683F7A5E-4A19-43CD-B1A9-DBF4AB3F7777"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IReports {void Count(out int n);void Report(int i,out IDeviceReport report);}
[ComVisible(true),Guid("DE5072EE-DBE3-46DC-8A87-B6F631194751"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface INotifyUsage {[PreserveSig]int Notify(IReports reports);}
[ComImport,Guid("D0CEF145-B3F4-4340-A2E5-7A5080CA05CB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IWatcher {void Start();void Stop();}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public class Usage : INotifyUsage,IDisposable {
 [DllImport("mfplat.dll")]static extern int MFStartup(int ver,int flags);
 [DllImport("mfplat.dll")]static extern int MFShutdown();
 [DllImport("mfsensorgroup.dll")]static extern int MFCreateSensorActivityMonitor(INotifyUsage callback,out IWatcher monitor);
 IWatcher watcher;int own=Process.GetCurrentProcess().Id;
 volatile System.Collections.Generic.HashSet<string> activeLinks=new System.Collections.Generic.HashSet<string>();
 internal bool Active(Camera cam){return cam!=null&&activeLinks.Contains(Camera.Endpoint(cam.VideoId));}public volatile int calls;public volatile string message="Waiting";
 public Usage(){
  Marshal.ThrowExceptionForHR(MFStartup(0x20070,0));
  try{Marshal.ThrowExceptionForHR(MFCreateSensorActivityMonitor(this,out watcher));watcher.Start();}catch{Dispose();throw;}
 }
 public int Notify(IReports reports){
  try{
   int n;reports.Count(out n);var links=new System.Collections.Generic.HashSet<string>();int others=0,self=0;
   for(int i=0;i<n;i++){
    IDeviceReport r;reports.Report(i,out r);
    try{
     int len;var link=new StringBuilder(4096);r.Link(link,link.Capacity,out len);
     var endpoint=Camera.Endpoint(link.ToString());if(endpoint.Length==0)continue;
     int count;r.Count(out count);
     for(int j=0;j<count;j++){
      IUsage p;r.Activity(j,out p);
      try{int id,s;p.Pid(out id);p.Streaming(out s);if(s!=0){if(id==own)self++;else{others++;links.Add(endpoint);}}}
      finally{Marshal.ReleaseComObject(p);}
     }
    }finally{Marshal.ReleaseComObject(r);}
   }
   activeLinks=links;message="reports "+n+" external "+others+" own "+self;
  }catch(Exception e){activeLinks=new System.Collections.Generic.HashSet<string>();message="error "+e.HResult.ToString("X");}
  calls++;return 0;
 }
 public void Dispose(){if(watcher!=null){try{watcher.Stop();}catch{}Marshal.ReleaseComObject(watcher);watcher=null;}MFShutdown();}
}
partial class BackgroundFocus:Form{
 Usage usage; System.Threading.EventWaitHandle reopen=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\DepthFocusRustDeskOpen");
 Studio session;
 Timer timer=new Timer{Interval=250};
 NotifyIcon tray;
 Label state,detail;
 CheckBox enabled,login,autoObjects;
 Button open;
 DateTime since;bool last,manual,exit,blocked;
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Run",app="DepthFocusRust";
 string command="\""+Application.ExecutablePath+"\" --tray";
 public BackgroundFocus(string[] args){
  Text="Depth Focus 1.7.33 Rust";StartPosition=FormStartPosition.CenterScreen;Font=SystemFonts.MessageBoxFont;ClientSize=new Size(490,640);AutoScroll=true;AutoScrollMinSize=new Size(470,634);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
  state=new Label{Left=18,Top=17,Width=458,Height=29,Font=new Font(Font.FontFamily,12,FontStyle.Bold)};
  detail=new Label{Left=20,Top=51,Width=452,Height=55};
  enabled=new CheckBox{Left=20,Top=108,Width=456,Height=26,Text="Start tracking when this camera is in use",Checked=true};
  login=new CheckBox{Left=20,Top=140,Width=175,Height=26,Text="Start at sign-in"};
  open=new Button{Text="Open focus controls",Left=18,Top=455,Width=177,Height=33};
  var hide=new Button{Text="Hide to tray",Left=209,Top=455,Width=130,Height=33};
  var quit=new Button{Text="Exit",Left=354,Top=455,Width=115,Height=33};
  Controls.AddRange(new Control[]{state,detail,enabled,login,open,hide,quit,new Label{Text="Closing this window keeps Depth Focus in the notification area.",Left=20,Top=502,Width=457,Height=26}});
  string preference=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Sensitivity.SettingsFile),"automatic-objects.txt");
  autoObjects=new CheckBox{Left=198,Top=140,Width=275,Height=26,Text="Auto-focus on held objects",Checked=Sensitivity.Load(preference,1)==1};
  Controls.Add(autoObjects);
  autoObjects.CheckedChanged+=delegate{
   if(session!=null)session.SetAutoObjects(autoObjects.Checked);
   ShowSensitivity();
   if(!Sensitivity.Save(preference,autoObjects.Checked?1:0))readout.Text="Applied for this session. Could not save the preference.";
  };
  AddSensitivity();AddRoom();AddPicker();var menu=new ContextMenuStrip();
  menu.Items.Add("Depth Focus Rust settings",null,delegate{ShowMe();});
  menu.Items.Add("Open focus controls",null,delegate{OpenControls();});
  menu.Items.Add("Exit",null,delegate{Quit();});
  tray=new NotifyIcon{Text="Depth Focus Rust",Icon=SystemIcons.Application,ContextMenuStrip=menu,Visible=true};
  tray.DoubleClick+=delegate{ShowMe();};
  open.Click+=delegate{OpenControls();};hide.Click+=delegate{Hide();};quit.Click+=delegate{Quit();};
  try{using(var k=Registry.CurrentUser.OpenSubKey(key)){login.Checked=k!=null&&String.Equals(k.GetValue(app) as string,command,StringComparison.OrdinalIgnoreCase);}}catch{login.Enabled=false;}
  login.Click+=delegate{SetLogin(login.Checked);};
  enabled.CheckedChanged+=delegate{blocked=false;if(!enabled.Checked&&!manual)EndSession();};
  Shown+=delegate{
   
   timer.Tick+=delegate{UpdateState();};timer.Start();try{usage=new Usage();UpdateState();
    if(args.Contains("--tray"))Hide();}
   catch(Exception e){state.Text="Camera monitoring unavailable";detail.Text=e.Message;enabled.Enabled=false;}
  };
  Resize+=delegate{if(WindowState==FormWindowState.Minimized)Hide();};
  FormClosing+=delegate(object s,FormClosingEventArgs e){
   if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
   timer.Stop();reopen.Dispose();EndSession();tray.Visible=false;tray.Dispose();foreach(var icon in indicators)if(icon!=null)icon.Dispose();if(usage!=null)System.Threading.Tasks.Task.Run(()=>usage.Dispose());
  };
 }
 void SetLogin(bool on){
  try{using(var k=Registry.CurrentUser.CreateSubKey(key)){
    if(on)k.SetValue(app,command);else k.DeleteValue(app,false);
    login.Checked=String.Equals(k.GetValue(app) as string,command,StringComparison.OrdinalIgnoreCase);
   }}
  catch(Exception e){login.Checked=false;MessageBox.Show("Could not update sign-in preference. "+e.Message);}
 }
 void ShowMe(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Quit(){exit=true;Close();}
 void OpenControls(){if(session==null)BeginSession(true);if(session!=null){session.Show();session.WindowState=FormWindowState.Normal;session.Activate();}}
 void BeginSession(bool byHand){
  if(Selected==null)return;
  manual=byHand;
  session=new Studio(false);session.cameraId=Selected.Id;session.SetAutoObjects(autoObjects.Checked);session.SetSensitivity(level.Value);session.SetRoom(room.Value);
  if(!manual){session.Opacity=0;session.ShowInTaskbar=false;}
  session.FormClosed+=delegate{if(session!=null){blocked=usage!=null&&usage.Active(Selected);session=null;manual=false;}};
  session.Show();
  if(session!=null&&!manual){session.Hide();session.Opacity=1;session.ShowInTaskbar=true;}
 }
 void EndSession(){
  if(session==null)return;
  var old=session;session=null;manual=false;old.Close();
  if(!old.IsDisposed){session=old;OpenControls();}
 }
 void UpdateState(){
  if(reopen.WaitOne(0))ShowMe();var now=DateTime.UtcNow;if(now>=refreshDue&&!picker.DroppedDown)Reload();
  bool busy=usage!=null&&usage.Active(Selected);
  if(busy!=last){last=busy;since=now;if(!busy)blocked=false;}
  var age=(now-since).TotalMilliseconds;
  if(session==null&&busy&&enabled.Checked&&!blocked&&age>=450)BeginSession(false);
  if(session!=null&&!manual&&(!enabled.Checked||(!busy&&age>=1700)))EndSession();
  check.Enabled=Selected!=null&&session==null;
  state.Text=session!=null?session.TitleState:Selected==null?"Choose a camera":usage==null?"Manual mode":!enabled.Checked?"Automatic tracking paused":blocked?"Stopped for this session":busy?"Opening camera...":"Waiting for camera use";
  detail.Text=session!=null?session.StatusLine:Selected==null?"Select the camera you use for calls or recording.":usage==null?"Camera monitoring unavailable. Click Open manually.":usage.message.StartsWith("error")?"Windows camera activity unavailable. Restart Depth Focus.":"Open your webcam in a calling or recording app. Kinect measures distance. Webcam detail fine-tunes focus.";
  Indicator(session==null?(busy&&enabled.Checked&&!blocked?1:0):session.Light);
  var label="Depth Focus Rust | "+state.Text.Substring(0,Math.Min(35,state.Text.Length));
  if(tray.Text!=label)tray.Text=label;
  open.Text=session==null?"Open manually":"Show focus controls";
 }
}
partial class Studio {
 public string cameraId;
}
