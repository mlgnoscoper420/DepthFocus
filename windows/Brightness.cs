using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;

[ComImport,Guid("C6E13360-30AC-11D0-A18C-00A0C9118956"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface VideoLevels {
 [PreserveSig]int GetRange(int id,out int min,out int max,out int step,out int def,out int caps);
 [PreserveSig]int Set(int id,int value,int mode);
 [PreserveSig]int Get(int id,out int value,out int mode);
}
partial class Studio {
 VideoLevels amp;
 TrackBar levels=new TrackBar{AutoSize=false,AccessibleName="Brightness",TickStyle=TickStyle.None};
 CheckBox localLight=new CheckBox{AutoSize=true,Text="Preview only"};
 Label lightValue,lightMessage,meterLabel;
 Button resetLevel;
 bool brightReady,brightDirty,brightQueued,brightChecking;
 int loLight,hiLight,stepLight,originalLight,originalMode,level,levelMode,lift,priorLevel,priorMode;
 int lightSamples,lightFailures;
 double refLight,lightTotal;
 DateTime dueLight,endLight,nextMeter;
 byte[] displayBuffer;
 byte[] PreviewLight(byte[] data){
  if(lift==0||!localLight.Checked)return data;
  if(displayBuffer==null||displayBuffer.Length!=data.Length)displayBuffer=new byte[data.Length];
  Native.df_preview(data,displayBuffer,data.Length,lift);
  return displayBuffer;
 }
 void AddBrightness(){
  var box=Add(this,new GroupBox{Text="Brightness"},463,596,439,145);
  Add(box,localLight,14,21,142,28);
  lightValue=Caption(box,"",166,20,147,28);
  resetLevel=Command(box,"Reset",328,17,96,ResetLevel);
  Add(box,levels,10,53,419,27);
  meterLabel=Caption(box,"",14,77,410,22);
  lightMessage=Caption(box,"",14,99,411,41);
  localLight.Click+=delegate{brightQueued=false;BrightnessUI();};
  levels.Scroll+=delegate{
   if(localLight.Checked){lift=levels.Value;DisplayLevel();return;}
   if(!brightReady||verifying||brightChecking||queued)return;
   savedManual=null;
   dueLight=DateTime.UtcNow.AddMilliseconds(260);brightQueued=true;
   lightValue.Text="Camera  "+SelectedLevel;
   lightMessage.Text="Release to test the camera setting.";
  };
 }
 int SelectedLevel{get{return loLight+levels.Value*stepLight;}}
 void DisplayLevel(){
  lightValue.Text=localLight.Checked?"Preview  "+lift.ToString("+0;-0;0"):brightReady?"Camera  "+level:"Unavailable";
 }
 void BrightnessUI(){
  if(lightValue==null)return;
  bool local=localLight.Checked;
  localLight.Enabled=active&&!brightChecking;
  levels.Enabled=resetLevel.Enabled=active&&(local||brightReady&&!verifying&&!queued&&!brightChecking);
  if(!brightQueued){
   levels.Minimum=local?-100:0;
   levels.Maximum=local?100:brightReady?(hiLight-loLight)/stepLight:1;
   levels.LargeChange=Math.Max(1,levels.Maximum/10);
   levels.Value=local?lift:brightReady?Math.Max(0,Math.Min(levels.Maximum,(level-loLight)/stepLight)):0;
   DisplayLevel();
  }
  if(!active)meterLabel.Text="Camera light    —";
  lightMessage.Text=!active?"Start tracking to adjust brightness.":local?"This slider changes the Depth Focus preview only. Calls and focus measurements stay unchanged.":!brightReady?"Camera brightness unavailable. Try Preview only.":brightChecking?"Checking the camera image…":"Camera setting for this session. Reset restores the original level.";
 }
 void StartBrightness(){
  amp=null;brightReady=brightDirty=brightQueued=brightChecking=false;
  lift=0;localLight.Checked=false;meterLabel.Text="Camera light    Waiting for video";
  try{
   int def,caps;
   if(demo){loLight=1;hiLight=64;stepLight=1;level=32;levelMode=2;}
   else{
    amp=filter as VideoLevels;
    if(amp==null||amp.GetRange(0,out loLight,out hiLight,out stepLight,out def,out caps)!=0||
       !Camera.Manual(loLight,hiLight,stepLight,caps)||amp.Get(0,out level,out levelMode)!=0||
       level<loLight||level>hiLight||(levelMode&3)==0)return;
   }
   originalLight=level;originalMode=levelMode;stepLight=Math.Max(1,stepLight);brightReady=true;
  }catch{brightReady=false;}finally{BrightnessUI();}
 }
 bool WriteLevel(int val,int mode){
  try{
   if(!demo){
    if(amp.Set(0,val,mode)!=0)return false;
    brightDirty=true;
    int check,flags;
    if(amp.Get(0,out check,out flags)!=0||(flags&mode)==0||((mode&1)==0&&check!=val))return false;
   }
   level=val;levelMode=mode;brightDirty=level!=originalLight||levelMode!=originalMode;return true;
  }catch{return false;}
 }
 bool RestoreBrightness(){
  brightChecking=brightQueued=false;lift=0;displayBuffer=null;
  return !brightDirty||WriteLevel(originalLight,originalMode);
 }
 void ResetLevel(){
  brightQueued=false;
  if(localLight.Checked){lift=0;BrightnessUI();return;}
  if(!RestoreBrightness()){lightMessage.Text="Could not restore camera brightness.";return;}
  PauseFocus();ExposureUI();
 }
 void UndoLevel(string reason){
  brightChecking=false;
  bool ok=WriteLevel(priorLevel,priorMode);
  PauseFocus();ExposureUI();
  lightMessage.Text=ok?reason+" Previous level restored.":"Could not restore camera brightness. Try Reset.";
 }
 void MeasureLevel(){
  var now=DateTime.UtcNow;
  if(now>=nextMeter){
   nextMeter=now.AddMilliseconds(300);
   meterLabel.Text="Camera light    "+Math.Round(brightness)+" / 255     "+(brightness<25?"Very dark":brightness<65?"Dim":brightness>225?"Very bright":"");
  }
  if(!brightChecking||now<lightSettled)return;
  lightSamples++;lightTotal+=brightness;
  lightFailures=UnsafeLight(refLight,brightness)?lightFailures+1:0;
 }
 void CheckLevel(DateTime now){
  if(brightQueued){
   if(levels.Capture||now<dueLight||verifying||queued)return;
   brightQueued=false;
   int targetLevel=SelectedLevel;
   if(targetLevel==level){BrightnessUI();return;}
   if(!demo&&!LiveVideo){BrightnessUI();lightMessage.Text="Enable webcam preview to verify camera brightness.";return;}
   priorLevel=level;priorMode=levelMode;refLight=brightness;
   if(!WriteLevel(targetLevel,2)){UndoLevel("Camera rejected the change.");return;}
   brightChecking=true;lightSamples=lightFailures=0;lightTotal=0;
   PauseFocus();endLight=lightSettled.AddSeconds(3);ExposureUI();return;
  }
  if(!brightChecking)return;
  if(lightFailures>=2||now>endLight){UndoLevel("Video too dark, clipped or missing.");return;}
  if(lightSamples<4||lightFailures!=0)return;
  double change=(lightTotal/lightSamples-refLight)*Math.Sign(level-priorLevel);
  if(change<1.25&&Math.Abs(level-priorLevel)>=Math.Max(2*stepLight,(hiLight-loLight)/20)){
   UndoLevel("No visible change. Try Preview only.");return;
  }
  brightChecking=false;ExposureUI();
  lightMessage.Text=change>=1.25?"Camera image changed. This level applies until tracking stops.":"Small adjustment. No clear image change measured.";
 }
 void TestLevels(){
  var p=new byte[]{0,52,255,255};localLight.Checked=true;lift=50;
  if(PreviewLight(p)[1]!=86||p[1]!=52)throw new Exception("Preview isolation");
  ResetLevel();localLight.Checked=false;BrightnessUI();
  for(int i=0;i<2;i++){
   levels.Value=44;brightQueued=true;brightness=52;CheckLevel(DateTime.UtcNow);
   if(!brightChecking||!PendingLight)throw new Exception("brightness settle");
   lightSettled=DateTime.MinValue;brightness=i==0?52:84;
   for(int f=0;f<4;f++)MeasureLevel();
   CheckLevel(DateTime.UtcNow);
   if(brightChecking||level!=(i==0?32:45))throw new Exception("hardware brightness");
  }
  levels.Value=50;brightQueued=true;CheckLevel(DateTime.UtcNow);endLight=DateTime.MinValue;CheckLevel(DateTime.UtcNow);
  if(level!=45||brightChecking)throw new Exception("Missing brightness frames");
  ResetLevel();if(brightDirty||level!=32)throw new Exception("brightness reset");
  lightSettled=DateTime.MinValue;
 }
}
