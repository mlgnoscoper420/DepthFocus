using System;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.Kinect;

partial class Studio {
 int[] placement={30,9,0,20,45,0};
 readonly int[] defaults={30,9,0,20,45,0};
 string[] postures={"Normal","Forward","Back"};
 readonly int[] low={-96,-60,-60,-75,-85,-60},high={96,60,60,75,85,60};
 List<int[]> samples=new List<int[]>();
 Button setup;
 Label tracking;
 int[] xyz=new int[3];
 bool Head {get{return target.SelectedIndex==0;}}
 int Axis(int[] v){return Native.df_axis(v[0],v[1],v[2],placement);}
 void Project(CameraSpacePoint p){
  xyz=new int[]{(int)Math.Round(p.X*1000),(int)Math.Round(p.Y*1000),(int)Math.Round(p.Z*1000)};
  Measure(xyz[2]>=500&&xyz[2]<=4500?Axis(xyz):0);
 }
 void Placement(){
  using(var f=new Form{Text="Camera placement",ShowInTaskbar=false,Font=Font,ClientSize=new Size(512,437),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var fields=new NumericUpDown[6];
   string[] names={"Webcam left of Kinect (inches)","Webcam below Kinect (inches)","Webcam closer to chair (inches)","Kinect tilt down (degrees)","Webcam aimed toward your right (degrees)","Webcam aimed up (degrees)"};
   f.Controls.Add(new Label{Text="From your seat facing the main monitor. Use negative values for the opposite direction. Angles start at straight ahead.",Left=20,Top=15,Width=470,Height=50});
   for(int j=0;j<6;j++){
    f.Controls.Add(new Label{Text=names[j],Left=20,Top=73+41*j,Width=367,Height=30});
    fields[j]=new NumericUpDown{Left=395,Top=70+41*j,Width=90,Minimum=low[j],Maximum=high[j],Value=placement[j]};
    f.Controls.Add(fields[j]);
   }
   f.Controls.Add(new Label{Left=20,Top=321,Width=470,Height=55,Text="Edits recalculate the saved 3D points. If you physically move either camera, clear the points and calibrate again."});
   var ok=new Button{Text="OK",UseVisualStyleBackColor=true,Left=278,Top=382,Width=100,Height=30,DialogResult=DialogResult.OK};
   var cancel=new Button{Text="Cancel",UseVisualStyleBackColor=true,Left=385,Top=382,Width=100,Height=30,DialogResult=DialogResult.Cancel};
   f.Controls.Add(ok);f.Controls.Add(cancel);f.AcceptButton=ok;f.CancelButton=cancel;
   if(demo)f.Shown+=delegate{f.BeginInvoke(new Action(delegate{using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save("placement.png");}f.DialogResult=DialogResult.Cancel;}));};
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   pendingMm=0;var prev=placement;placement=fields.Select(a=>(int)a.Value).ToArray();
   if(samples.Any(a=>Axis(a)<150)||samples.GroupBy(a=>a[4]).Any(g=>g.Select(Axis).Distinct().Count()!=g.Count())){
    placement=prev;status.Text="Those settings put a point behind the camera or overlap two positions. Check angles.";return;
   }
   if(!prev.SequenceEqual(placement))peaks.Clear();
   ClearTarget();Persist();UpdateUI();
  }
 }
 void LoadProfile(){
  peaks.Clear();samples.Clear();placement=(int[])defaults.Clone();
  if(!File.Exists(file))return;
  foreach(string line in File.ReadAllLines(file)){
   int[] v;
   try{v=line.Split(',').Select(int.Parse).ToArray();}catch{continue;}
   if(v.Length==4)peaks.Read(v,(max-min)/step);
   if(v.Length==6&&Enumerable.Range(0,6).All(i=>v[i]>=low[i]&&v[i]<=high[i]))placement=v;
   if(v.Length==5&&Math.Abs((long)v[0])<=6000&&Math.Abs((long)v[1])<=6000&&v[2]>=500&&v[2]<=4500&&v[3]>=min&&v[3]<=max&&v[4]>=0&&v[4]<=1&&Axis(v)>=150)samples.Add(v);
  }
 }
 void RefreshPoints(){
  points.Items.Clear();curve.Clear();int n=0;
  foreach(var a in samples.Where(a=>a[4]==target.SelectedIndex)){
   int d=Axis(a);curve[d]=a[3];
   string title=(Head?"Seat ":"Spot ")+(n+1);
   points.Items.Add(new ListViewItem(new[]{title,(d/1000.0).ToString("0.00")+" m",a[3].ToString()}));n++;
  }
  curve.Prepare();
  if(!active)Instructions();
 }
 void Instructions(){
  if(tip==null)return;
  save.Text="Save point";
  tip.Text=Calibrated?"Calibration ready. Start autofocus to use your saved distances.":"Click Start autofocus to learn distances automatically. Save point is optional.";
 }
 // Only typed integer placement and lens samples cross the storage boundary.
 void WriteProfile(){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(temp,new[]{string.Join(",",placement)}.Concat(samples.Select(a=>string.Join(",",a))).Concat(peaks.Rows()));
   if(File.Exists(file))File.Replace(temp,file,null);
   else File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void Persist(){
  RefreshPoints();if(demo)return;
  try{
   saveFailed=false;
   WriteProfile();
  }catch{saveFailed=true;status.Text="Could not save the profile to Local AppData. Changes are in memory only.";}
 }
 void SavePoint(){
  if(!valid||!ready||active)return;
  int d=Axis(xyz);
  if(Math.Abs(z-d)>30||curve.Keys.Any(k=>Math.Abs(k-d)<35)){status.Text="Hold still at a new distance, at least 3.5 cm from saved points along the webcam view.";return;}
  if((!dirty||automatic)&&!demo){int m,v;if(lens.Get(6,out v,out m)!=0){status.Text="Could not read the lens position.";return;}current=v;}


  samples.Add(new[]{xyz[0],xyz[1],xyz[2],current,target.SelectedIndex});
  status.Text="Position saved. Let the lens settle before the next reading.";
  if(dirty&&(mode&1)!=0)Restore();
  Persist();UpdateUI();
  if(curve.Count>=(Head?3:2)&&curve.Values.Distinct().Count()<2)status.Text="All focus values match. Adjust the slider at another distance and save again.";
 }
 void ClearPoints(){
  if(MessageBox.Show("Clear saved positions and learned focus estimates for this mode?","Depth Focus",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  pendingMm=0;if(Head)peaks.Clear();samples.RemoveAll(a=>a[4]==target.SelectedIndex);Persist();UpdateUI();
 }
}








