using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static class Sensitivity {
 public static string SettingsFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DepthFocus-Rust","sensitivity.txt"); } }
 public static int Load(string path,int fallback=50){
  int v;
  try{if(File.Exists(path)&&int.TryParse(File.ReadAllText(path),out v)&&v>=0&&v<=100)return v;}catch(IOException){}catch(UnauthorizedAccessException){}
  return fallback;
 }
 public static bool Save(string path,int value){
  try{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value.ToString());return true;}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 public static void Test(){
  string f=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".txt");
  try{
   if(Load(f)!=50||!Save(f,27)||Load(f)!=27)throw new Exception("sensitivity save");
   File.WriteAllText(f,"999");if(Load(f)!=50)throw new Exception("sensitivity bounds");
  }finally{if(File.Exists(f))File.Delete(f);}
 }
}
partial class BackgroundFocus {
 TrackBar level;
 Label readout;
 Timer saveDelay=new Timer{Interval=350};
 bool pending;
 void AddSensitivity(){
  var group=new GroupBox{Left=18,Top=174,Width=451,Height=130,Text="Object sensitivity"};
  level=new TrackBar{Left=7,Top=24,Width=350,Height=42,Minimum=0,Maximum=100,SmallChange=1,LargeChange=10,TickFrequency=10,AccessibleName="Object sensitivity",Value=Sensitivity.Load(Sensitivity.SettingsFile)};
  readout=new Label{Left=12,Top=92,Width=428,Height=28};
  var reset=new Button{Text="Reset",Left=360,Top=26,Width=78,Height=30};
  group.Controls.AddRange(new Control[]{level,readout,reset,
   new Label{Left=13,Top=65,Width=171,Height=24,Text="Favor face"},
   new Label{Left=180,Top=65,Width=168,Height=24,TextAlign=ContentAlignment.TopRight,Text="Pick up objects sooner"}});
  Controls.Add(group);
  level.ValueChanged+=delegate{ShowSensitivity();pending=true;saveDelay.Stop();saveDelay.Start();};
  reset.Click+=delegate{level.Value=50;};
  saveDelay.Tick+=delegate{SaveSensitivity();};
  FormClosed+=delegate{SaveSensitivity();saveDelay.Dispose();};
  ShowSensitivity();
 }
 void SaveSensitivity(){
  saveDelay.Stop();if(!pending)return;
  pending=!Sensitivity.Save(Sensitivity.SettingsFile,level.Value);
  if(pending)readout.Text=level.Value+" / 100   Applied, but could not save.";
 }
 void ShowSensitivity(){
  int v=level.Value;
  readout.Text=v+" / 100    "+(v==50?"Balanced (default)":v<50?"Requires stronger evidence before switching.":"Responds to fainter objects. May switch more often.");
  level.Enabled=autoObjects.Checked;
  if(!autoObjects.Checked)readout.Text="Face priority. Click an item in the preview to focus on it.";
  if(session!=null)session.SetSensitivity(v);
 }
}
partial class Studio {
 int sensitivity=50;
 double Evidence {get{return 1+(50-sensitivity)*.005;}}
 int SmallFrames {get{return sensitivity<20?5:sensitivity<40?4:sensitivity<75?3:2;}}
 int CardThreshold(bool near){
  if(sensitivity<20)return 9;
  if(sensitivity<40)return near?6:9;
  if(sensitivity>=75)return 4;
  return near?4:6;
 }
 public void SetSensitivity(int v){
  sensitivity=Math.Max(0,Math.Min(100,v));
  if(!CardActive){hits=0;prior=Rectangle.Empty;ResetSmall();}
 }
 void CheckSensitivity(){
  Sensitivity.Test();
  SetSensitivity(0);if(SmallFrames!=5||CardThreshold(true)!=9||Evidence!=1.25)throw new Exception("strict");
  SetSensitivity(100);if(SmallFrames!=2||CardThreshold(false)!=4||Evidence!=.75)throw new Exception("quick");
  SetSensitivity(50);if(SmallFrames!=3||CardThreshold(true)!=4||CardThreshold(false)!=6||Evidence!=1)throw new Exception("default");
 }
}
