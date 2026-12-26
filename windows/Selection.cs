using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;

partial class Camera {
 public string device,display;
 public string Id {get{return Hash(path);}}
 public static string Hash(string s){
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s))).Replace("-","").Substring(0,20);
 }
 public static string Strip(string s){
  const string prefix="@device:pnp:";
  return s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)?s.Substring(prefix.Length):s;
 }
 public string VideoId {get{return String.IsNullOrWhiteSpace(device)?Strip(path):device;}}
 // Windows may report different interface class GUIDs for one physical endpoint.
 // Keep the complete bus, hardware, interface number AND instance, including serial.
 public static string Endpoint(string s){
  if(String.IsNullOrWhiteSpace(s))return "";
  s=Strip(s.TrimEnd('\0')).ToUpperInvariant();
  int i=s.IndexOf("#{",StringComparison.Ordinal);
  return i>0&&s.StartsWith(@"\\?\")?s.Substring(0,i):s;
 }
 public static List<Camera> Choices(){
  var list=List().Where(c=>c.name.IndexOf("Kinect",StringComparison.OrdinalIgnoreCase)<0).OrderBy(c=>c.name).ThenBy(c=>c.Id).ToList();
  foreach(var c in list)if(list.Count(x=>String.Equals(x.name,c.name,StringComparison.OrdinalIgnoreCase))>1)c.display=c.name+"  ["+c.Id.Substring(0,6)+"]";
  return list;
 }
 public static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DepthFocus-Rust");}}
 public string Profile {get{return Path.Combine(Folder,Id+".3d.txt");}}
 public static int Pick(List<Camera> choices,string saved,Func<Camera,bool> known){
  if(!String.IsNullOrEmpty(saved))return choices.FindIndex(c=>c.Id==saved);
  if(choices.Count==1)return 0;
  var prior=choices.Where(known).ToList();
  return prior.Count==1?choices.IndexOf(prior[0]):-1;
 }
 public static bool Manual(int low,int high,int increment,int flags){
  return (flags&2)!=0&&high>low&&(long)high-low<=int.MaxValue/8&&Math.Max(1,increment)<=(long)high-low;
 }
 public static void Range(Lens lens,out int min,out int max,out int step,out int caps){
  int def;
  if(lens==null||lens.GetRange(6,out min,out max,out step,out def,out caps)!=0||!Manual(min,max,step,caps))
   throw new InvalidOperationException("No manual focus reported. Check the driver or use a camera with manual lens control.");
  step=Math.Max(1,step);
 }
 public string Check(){
  object obj=null;
  try{
   obj=Open();int lo,hi,inc,caps,v,flags;
   var lens=obj as Lens;Range(lens,out lo,out hi,out inc,out caps);
   if(lens.Get(6,out v,out flags)!=0)return "Cannot read focus. Close other camera apps and retry.";
   return "Manual focus "+lo+" to "+hi+"   |   Step "+inc+((caps&1)!=0?"   |   Native AF":"");
  }catch(InvalidOperationException e){return e.Message;}
  catch{return "Cannot access lens. Check permissions or close other camera apps.";}
  finally{if(obj!=null)Marshal.ReleaseComObject(obj);}
 }
 public static void Tests(){
  var a=new Camera{name="USB",path=@"@device:pnp:\\?\usb#vid_a&pid_b&mi_00#one#{abc}\global"};
  var b=new Camera{name="USB",path=a.path.Replace("one","two")};
  var list=new List<Camera>{b,a};
  if(Endpoint(a.VideoId)!=Endpoint(@"\\?\USB#VID_A&PID_B&MI_00#ONE#{other}")||Endpoint(a.VideoId)==Endpoint(b.VideoId)||
     a.Profile==b.Profile||Pick(list,a.Id,x=>false)!=1||Pick(list,"missing",x=>true)!=-1||
     Pick(list,null,x=>true)!=-1||Pick(list,null,x=>x==a)!=1||Pick(new List<Camera>{b},a.Id,x=>true)!=-1||
     !Manual(-50,100,5,2)||Manual(0,255,5,1)||Manual(5,5,1,3))throw new Exception("camera selection");
 }
}

partial class BackgroundFocus {
 ComboBox picker;
 Button refresh,check;
 Label capability;
 string saved;
 bool filling;
 DateTime refreshDue=DateTime.MaxValue;
 Camera Selected {get{return picker.SelectedItem as Camera;}}
 string SelectionFile {get{return Path.Combine(Camera.Folder,"camera.txt");}}
 void AddPicker(){
  foreach(Control c in Controls)c.Top+=103;
  var group=new GroupBox{Left=18,Top=9,Width=451,Height=103,Text="Camera"};
  picker=new ComboBox{Left=12,Top=24,Width=253,DropDownWidth=420,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Camera to focus"};
  refresh=new Button{Left=273,Top=21,Width=79,Height=32,Text="Refresh"};
  check=new Button{Left=358,Top=21,Width=81,Height=32,Text="Check"};
  capability=new Label{Left=12,Top=58,Width=428,Height=42};
  group.Controls.AddRange(new Control[]{picker,refresh,check,capability});Controls.Add(group);
  picker.SelectedIndexChanged+=delegate{if(!filling)Choose();};
  refresh.Click+=delegate{Reload();};
  check.Click+=delegate{if(Selected!=null&&session==null)capability.Text=Selected.Check();};
  try{if(File.Exists(SelectionFile))saved=File.ReadAllText(SelectionFile).Trim();}catch{saved="unreadable";}
  Reload();
 }
 void Reload(){
  refreshDue=DateTime.MaxValue;
  try{
   var list=Camera.Choices();
   int index=Camera.Pick(list,saved,c=>File.Exists(c.Profile));
   if(session!=null&&index>=0&&session.cameraId==list[index].Id){
    filling=true;picker.Items.Clear();picker.Items.AddRange(list.ToArray());picker.SelectedIndex=index;return;
   }
   if(session!=null){session.disconnected=true;EndSession();}
   if(session!=null)return;
   filling=true;picker.Items.Clear();picker.Items.AddRange(list.ToArray());picker.SelectedIndex=index;
   Choose();
  }catch{capability.Text="Cannot list cameras. Connect a camera and click Refresh.";}
  finally{filling=false;}
 }
 void Choose(){
  if(session!=null)EndSession();
  if(session!=null){
   filling=true;picker.SelectedIndex=picker.Items.Cast<Camera>().ToList().FindIndex(c=>c.Id==session.cameraId);filling=false;return;
  }
  blocked=last=false;since=DateTime.UtcNow;
  var cam=Selected;
  check.Enabled=open.Enabled=cam!=null;
  capability.Text=cam==null?(String.IsNullOrEmpty(saved)?"Select a camera or connect one and click Refresh.":"Saved camera disconnected. Reconnect it or choose another."):"Check reads the lens range without changing focus.";
  if(cam==null||cam.Id==saved)return;
  saved=cam.Id;
  try{Directory.CreateDirectory(Camera.Folder);File.WriteAllText(SelectionFile,saved);}
  catch{capability.Text="Selection works for this session only. Could not save it.";}
 }
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==0x219&&m.WParam.ToInt64()==7)refreshDue=DateTime.UtcNow.AddMilliseconds(900);
 }
}


