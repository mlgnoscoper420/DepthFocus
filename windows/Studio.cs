using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using Microsoft.Kinect;

[assembly: System.Reflection.AssemblyVersion("1.7.33")]
[assembly: System.Reflection.AssemblyFileVersion("1.7.33.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.7.33")]
class Curve : SortedDictionary<int,int> {
 int[] entries=new int[0];
 public void Prepare(){entries=this.SelectMany(kv=>new[]{kv.Key,kv.Value}).ToArray();}
 public int At(double z,int min,int max,int step){
  if(entries.Length<4)throw new InvalidOperationException();
  return Native.df_lens(z,min,max,step,entries,entries.Length);
 }
 public int Reach(double z,int min,int max,int step){return Native.df_reach(z,min,max,step,entries,entries.Length);}
 public static int Sample(ushort[] pixels,int x,int y){
  return Native.df_depth(pixels,pixels.Length,x,y);
 }
}

partial class Studio : Form {
 ComboBox cameras=new ComboBox(),target=new ComboBox();
 ToolStripStatusLabel status;Label distance,info,value,signal,tip;
 Button run,save,reset,restore;
 TrackBar slider=new TrackBar();ListView points=new ListView();
 PictureBox view=new PictureBox();Bitmap map=new Bitmap(512,424,PixelFormat.Format32bppRgb);
 int[] rgb=new int[512*424],palette=new int[65536];ushort[] depth=new ushort[512*424];
 KinectSensor sensor;DepthFrameReader dr;BodyFrameReader br;Body[] bodies;
 Timer timer=new Timer{Interval=65};
 DateTime lastFrame,lastBody,lastWrite;
 ulong person;int x=256,y=212,clickX=256,clickY=212;double z;
 Curve curve=new Curve(); object filter;Lens lens;
 int min,max,step,original,mode,current;bool active,dirty,ready,valid,demo;
 string file;
 public static void RunSession(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool test=args.Contains("--test");
  if(!test&&!args.Contains("--diagnose")){
   bool first;using(var one=new System.Threading.Mutex(true,@"Local\DepthFocusRustDeskV3",out first)){
    if(!first){if(!args.Contains("--tray")){try{using(var show=System.Threading.EventWaitHandle.OpenExisting(@"Local\DepthFocusRustDeskOpen"))show.Set();}catch{MessageBox.Show("Open Depth Focus from its notification area icon.");}}return;}
    using(var control=new BackgroundFocus(args))Application.Run(control);
   }return;
  }
  using(var app=new Studio(test)){
   if(args.Contains("--diagnose"))app.Shown+=delegate{var wait=new Timer{Interval=4500};wait.Tick+=delegate{wait.Stop();File.WriteAllLines("diagnosis.txt",new[]{app.cameras.Text,app.info.Text,app.signal.Text});app.Close();};wait.Start();};
   if(test)app.Shown+=delegate{app.BeginInvoke(new Action(app.Check));};
   Application.Run(app);
  }
 }
 static T Add<T>(Control parent,T c,int x,int y,int w,int h) where T:Control{
  c.SetBounds(x,y,w,h);c.TabIndex=parent.Controls.Count;parent.Controls.Add(c);return c;
 }
 static Label Caption(Control parent,string text,int x,int y,int w,int h){
  return Add(parent,new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
 }
 static Button Command(Control parent,string text,int x,int y,int w,Action action){
  var button=Add(parent,new Button{Text=text,UseVisualStyleBackColor=true},x,y,w,30);
  button.Click+=delegate{action();};return button;
 }
 static void Drop(Control parent,ComboBox box,int x,int y,int w){
  box.DropDownStyle=ComboBoxStyle.DropDownList;Add(parent,box,x,y,w,24);
 }
 public Studio(bool test){
  demo=test;Text="Depth Focus 1.7.33 Rust | Camera controls";Font=SystemFonts.MessageBoxFont;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(914,777);AutoScroll=true;
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  SuspendLayout();
  var depthBox=Add(this,new GroupBox{Text="Camera view"},12,8,540,584);
  signal=Caption(depthBox,"Connecting to Kinect v2...",14,19,375,24);Add(depthBox,preview,389,20,130,24);preview.Checked=!demo;preview.CheckedChanged+=delegate{if(active&&Head){if(!preview.Checked){var old=view.Image;view.Image=map;if(old!=null&&old!=map)old.Dispose();}}else BeginPreview();};
  view.SizeMode=PictureBoxSizeMode.Zoom;view.BackColor=Color.Black;view.Image=map;view.Cursor=Cursors.Cross;Add(depthBox,view,14,48,512,424);
  view.Paint+=Overlay;view.MouseClick+=PickObject;
  Caption(depthBox,"Tracking mode",14,483,108,24);
  Drop(depthBox,target,128,484,225);
  target.Items.AddRange(new object[]{"Kinect + Custom AF","Focus at selected point"});target.SelectedIndex=0;
  target.SelectedIndexChanged+=delegate{ChangeMode();};
  setup=Command(depthBox,"Camera placement...",365,480,161,Placement);
  distance=Caption(depthBox,"—",14,519,106,48);distance.Font=new Font(Font.FontFamily,15,FontStyle.Bold);
  tracking=Caption(depthBox,"Webcam focus distance",128,517,398,52);
  var webcam=Add(this,new GroupBox{Text="Webcam"},564,8,338,125);
  Drop(webcam,cameras,14,26,222);Command(webcam,"Retry",244,22,80,delegate{Connect();if(ready)StartStop();});
  info=Caption(webcam,"",14,54,310,64);
  var lensBox=Add(this,new GroupBox{Text="Lens position"},564,143,338,117);
  Caption(lensBox,"Focus",14,22,68,22);
  value=Caption(lensBox,"—",76,22,248,22);value.TextAlign=ContentAlignment.MiddleRight;
  slider.AccessibleName="Lens position";slider.AutoSize=false;slider.TickStyle=TickStyle.None;
  Add(lensBox,slider,7,45,324,30);slider.Scroll+=delegate{Write(slider.Value);};
  hold=Command(lensBox,"Lock focus",14,76,150,LockLens);restore=Command(lensBox,"Restore lens",177,76,147,delegate{Restore();});
  var cal=Add(this,new GroupBox{Text="Local calibration (numbers only)"},564,270,338,235);
  points.View=View.Details;points.HeaderStyle=ColumnHeaderStyle.Nonclickable;points.FullRowSelect=true;points.MultiSelect=false;
  points.Columns.Add("Position",111);points.Columns.Add("Distance",96,HorizontalAlignment.Right);points.Columns.Add("Focus",76,HorizontalAlignment.Right);
  Add(cal,points,14,23,310,95);
  tip=Caption(cal,"Sit normally and save when sharp.",14,121,310,63);
  save=Command(cal,"Save point",14,191,150,SavePoint);
  reset=Command(cal,"Clear all...",174,191,150,ClearPoints);
  Add(this,refine,578,513,310,26);
  run=Command(this,"Start autofocus",578,549,310,StartStop);run.Height=36;
  AddExposure();
  var strip=new StatusStrip{SizingGrip=false};status=new ToolStripStatusLabel{Spring=true,TextAlign=ContentAlignment.MiddleLeft};
  strip.Items.Add(status);Controls.Add(strip);
  ResumeLayout(true);

  for(int i=500;i<=4500;i++){
   double t=Math.Sqrt((i-500)/4000.0);palette[i]=Color.FromArgb((int)(85-69*t),(int)(238-213*t),(int)(207-154*t)).ToArgb();
  }
  timer.Tick+=delegate{ShowFrame();TickFrame();ReadExposure();
   int interval=FastStream&&active&&scanList!=null?34:65;
   if(timer.Interval!=interval)timer.Interval=interval;
  };
  Shown+=delegate{Connect();if(!demo&&ready&&!Environment.GetCommandLineArgs().Contains("--diagnose"))StartStop();};
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(!Restore()&&!disconnected&&MessageBox.Show("Could not restore camera settings. Close anyway?","Depth Focus",MessageBoxButtons.YesNo)!=DialogResult.Yes){e.Cancel=true;return;}timer.Stop();Release();CloseKinect();};
  cameras.SelectedIndexChanged+=delegate{OpenLens();};
 }
 void CloseKinect(){fastDepth=false;fastCount=0;goodSince=DateTime.MinValue;lastFrame=DateTime.MinValue;
  if(seat!=null){seat.Dispose();seat=null;}depthSeen=DateTime.MinValue;if(dr!=null)dr.Dispose();if(br!=null)br.Dispose();if(sensor!=null)sensor.Close();sensor=null;dr=null;br=null;
 }
 public bool disconnected;
 void Connect(){
  if(!Restore())return;
  Release();CloseKinect();if(!demo)timer.Start();ClearTarget();Array.Clear(depth,0,depth.Length);DrawDepth();lastFrame=DateTime.MinValue;
  cameras.Items.Clear();status.Text="Click Start autofocus to learn your seating positions automatically.";
  if(demo){cameras.Items.Add("Test camera");cameras.SelectedIndex=0;return;}
  try{
   var list=Camera.Choices();
   int index=Camera.Pick(list,cameraId,c=>File.Exists(c.Profile));
   if(index>=0){cameras.Items.Add(list[index]);cameras.SelectedIndex=0;}
   else{info.Text="No webcam found. Connect a camera and retry.";UpdateUI();}
  }catch(Exception ex){info.Text=ex.Message;UpdateUI();}
 }
 void Release(){StopPreview();amp=null;brightReady=false;expReady=false;ExposureUI();
  lensError=false;saveFailed=false;ready=false;lens=null;if(filter!=null)Marshal.ReleaseComObject(filter);filter=null;peaks.Clear();samples.Clear();curve.Clear();file=null;RefreshPoints();
 }
 void OpenLens(){
  Release();if(cameras.SelectedIndex<0)return;
  try{
   if(demo){min=0;max=255;step=5;original=100;mode=1;}
   else{
    var cam=(Camera)cameras.SelectedItem;filter=cam.Open();lens=filter as Lens;int caps;
    Camera.Range(lens,out min,out max,out step,out caps);
    if(lens.Get(6,out original,out mode)!=0||original<min||original>max)throw new InvalidOperationException("Cannot read original focus. Close other camera apps and retry.");
    step=Math.Max(1,step);
    pendingMm=0;file=cam.Profile;LoadProfile();}
   automatic=(mode&1)!=0;ready=true;current=original;slider.Minimum=min;slider.Maximum=max;slider.SmallChange=step;slider.LargeChange=step*5;
   info.Text=String.Format("Manual focus range    {0} to {1}\nOriginal setting    {2}",min,max,(mode&1)!=0?"Automatic":"Manual");
  }catch(UnauthorizedAccessException){info.Text="Camera access denied. Check Windows camera privacy settings for desktop apps, close other camera apps and retry.";}
  catch(Exception ex){info.Text=ex.Message;}
  RefreshPoints();UpdateUI();if(!ready){status.Text=info.Text;return;}BeginPreview();
 }
 int? resumeLens;
 int lensFailures;
 DateTime retryLensAt;
 bool Write(int v){
  if(active&&(PendingLight||DateTime.UtcNow<retryLensAt)){resumeLens=v;return false;}
  v=min+Math.Max(0,Math.Min((max-min)/step,(int)Math.Round((v-min)/(double)step)))*step;
  try{
   if(!demo){if(lens.Set(6,v,2)!=0)throw new Exception();dirty=true;int check,flags;if(lens.Get(6,out check,out flags)!=0||(flags&1)!=0)throw new Exception();}
   lensFailures=0;retryLensAt=DateTime.MinValue;lensError=false;automatic=false;current=v;dirty=true;lastWrite=DateTime.UtcNow;UpdateUI();return true;
  }catch{
   lensError=true;
   if(active&&++lensFailures<=3){
    resumeLens=scanList!=null?searchBase:current;
    StopMeter();cardDone=false;retryLensAt=DateTime.UtcNow.AddMilliseconds(450*lensFailures);
    status.Text="Camera busy. Retrying manual focus.";return false;
   }
   if(active){CloseKinect();RestoreExposure();RestoreBrightness();}
   active=false;StopMeter();ExposureUI();status.Text="Camera rejected manual focus. Close competing camera apps and retry.";UpdateUI();return false;}
 }
 bool Restore(){if(active){CloseKinect();ClearTarget();}scene=previousScene=null;nearUntil=DateTime.MinValue;ResetCard();learning=false;RestartSample();StopMeter();
  active=false;
  try{
   bool lightOk=RestoreExposure() & RestoreBrightness();ExposureUI();
   if(dirty&&!demo&&lens.Set(6,original,mode)!=0)throw new Exception();
   if(!lightOk)throw new Exception();
   automatic=(mode&1)!=0;dirty=false;current=original;status.Text="Original webcam focus restored.";UpdateUI();return true;
  }catch{status.Text="Could not restore camera controls. Reconnect the webcam or restore it in camera settings.";UpdateUI();return false;}
 }
 void StartStop(){
  if(active){Restore();ClearTarget();return;}
  if(!ready)return;
  if(!Write(current))return;OpenDepth();if(Head)preview.Checked=true;learning=!Calibrated;
  active=true;StartExposure();
  if(learning){
   RestartSample();
   active=true;Guide();status.Text="Learning your focus settings. No need to click Save.";
   if(!preview.Checked)preview.Checked=true;
   UpdateUI();return;
  }
  active=true;Follow(true);if(active){tip.Text=Head&&refine.Checked?"Starting webcam face detection...":"Tracking with calibrated depth.";}UpdateUI();
 }
 bool automatic;
 CheckBox refine=new CheckBox{Checked=true,Text="CPU learning and webcam fine-tuning"};
 void UpdateUI(){
  hold.Enabled=ready&&!active&&automatic;preview.Enabled=(!active||Head);setup.Enabled=ready&&!active;target.Enabled=!active;refine.Enabled=!active&&Head;
  if(!active)Instructions();if(saveFailed)status.Text="Using calibration in memory. Could not save it to disk.";
  tracking.Text=(CardActive?"Object tracking":valid?"Distance along webcam view":"Manual lens control")+"\n"+(CardActive?"Right-click to return to face":(valid?"Kinect "+(xyz[2]/1000.0).ToString("0.00")+" m   |   ":"")+(KinectDriving?"Kinect focus":FaceVisible?"Webcam face detected":Head&&valid?"Kinect head detected":"Webcam face unavailable"));
  cameras.Enabled=cameras.Items.Count>1&&!dirty&&!active;slider.Enabled=ready&&!active;restore.Enabled=dirty||active;
  save.Enabled=ready&&valid&&!active;reset.Enabled=ready&&!active&&(curve.Count>0||Head&&peaks.Count>0);
  run.Enabled=active||ready;
  run.Text=active?"Stop and restore":"Start autofocus";
  value.Text=ready?(automatic?"Auto":current.ToString()):"—";if(ready)slider.Value=Math.Max(min,Math.Min(max,current));
  distance.Text=CardActive?"Object":valid?(z/1000).ToString("0.00")+" m":"—";
 }
 void ClearTarget(){ResetPriority();anchor=null;valid=false;person=0;lastBody=DateTime.MinValue;z=0;UpdateUI();}
 void Measure(int mm){
  valid=mm>=150&&mm<=10000;
  if(!valid)z=0;
  else if(z==0||Math.Abs(z-mm)>400)z=mm;
  else if(Math.Abs(z-mm)>12)z+=.32*(mm-z);
 }
 void DrawDepth(){
  for(int i=0;i<depth.Length;i++)rgb[i]=palette[depth[i]];
  var data=map.LockBits(new Rectangle(0,0,512,424),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
  try{Marshal.Copy(rgb,0,data.Scan0,rgb.Length);}finally{map.UnlockBits(data);}
 }
 void Overlay(object sender,PaintEventArgs e){
  if(preview.Checked)return;var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  if(!valid&&target.SelectedIndex==0){g.DrawString("No reliable target yet",Font,Brushes.White,155,200);return;}
  using(var p=new Pen(valid?Color.White:Color.Orange,2)){
   g.DrawEllipse(Pens.Black,x-18,y-18,36,36);g.DrawEllipse(p,x-16,y-16,32,32);
   g.DrawLine(p,x-6,y,x+6,y);g.DrawLine(p,x,y-6,x,y+6);
  }
 }
 void Check(){
  try{
   if(!ready)throw new Exception("init");ExposureTests();Meter.JpegTest();Camera.Tests();CheckCard();ExtraTests();signal.Text="No reliable target yet";using(var screen=new Bitmap(Width,Height)){DrawToBitmap(screen,new Rectangle(0,0,Width,Height));screen.Save("initial.png");}
   Placement();if(cameras.Text!="Test camera"||target.Text!="Kinect + Custom AF")throw new Exception("Selections");for(int i=0;i<depth.Length;i++)depth[i]=(ushort)(i%5==0?0:800);
   if(Curve.Sample(depth,200,200)!=800)throw new Exception("median");
   if(Axis(new[]{100,0,1000})<=Axis(new[]{0,0,1000}))throw new Exception("side");
   placement=new int[6];
   foreach(int mm in new[]{1200,800,2000}){xyz=new[]{0,0,mm};z=0;Measure(mm);Write(mm==1200?95:mm==800?160:40);SavePoint();}
   if(curve.Count!=3)throw new Exception("profile");
   target.SelectedIndex=1;if(curve.Count!=0)throw new Exception("object profile");
   target.SelectedIndex=0;if(curve.Count!=3)throw new Exception("head profile");
   file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".txt");
   try{for(int i=0;i<3;i++)peaks.Observe(1200,19);WriteProfile();WriteProfile();peaks.Clear();
    if(File.ReadAllLines(file).Length!=5||File.ReadAllText(file).Any(c=>!"0123456789,-\r\n".Contains(c)))throw new Exception("Non-numeric calibration data");
    LoadProfile();RefreshPoints();if(peaks.Predict(1200)!=19||curve.Count!=3||curve[1200]!=95||placement[0]!=0)throw new Exception("reload");}finally{peaks.Clear();File.Delete(file);}
   placement[3]=30;placement[4]=30;placement[1]=9;
   if(Axis(new[]{0,0,1000})!=750)throw new Exception("pitch and yaw");
   placement=new int[6];
   if(curve.At(500,min,max,step)!=160||curve.At(3000,min,max,step)!=40)throw new Exception("bounds");
   Measure(1200);lastFrame=DateTime.UtcNow;goodSince=lastFrame.AddMilliseconds(-4999);StartStop();if(automatic||Stable)throw new Exception("guard");goodSince=lastFrame.AddSeconds(-5);lastWrite=DateTime.MinValue;Follow(false);if(current!=95||!active)throw new Exception("interpolation "+current);
   KinectFocusTests();
   Measure(0);Follow(false);if(automatic)throw new Exception("fallback");Measure(1200);Follow(false);if(automatic||current!=95)throw new Exception("resume");
   Measure(1200);xyz[2]=1200;signal.Text="Kinect v2    |    Test";UpdateUI();if(points.Items.Count!=3||points.Items[1].SubItems[2].Text!="160")throw new Exception("Calibration table");
   using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("layout.png");}
   lastFrame=DateTime.UtcNow.AddMilliseconds(-600);MarkDepth(DateTime.UtcNow);Follow(false);if(Stable||automatic)throw new Exception("restart");
   StartStop();if(current!=100||dirty||active)throw new Exception("restore");
   LockLens();if(automatic)throw new Exception("lock");Restore();PeakTests();target.SelectedIndex=0;CheckLearning();Environment.ExitCode=0;
  }catch(Exception e){File.WriteAllText("failed.txt",e.ToString());Environment.ExitCode=1;}
  Close();
 }
}
