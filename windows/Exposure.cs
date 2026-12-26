using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Studio {
 const int Shutter=4;
 int expMin,expMax,expStep,expCaps,expOriginal,expMode,expValue,expFlags;
 bool expReady,expChanged;
 string expFile;
 DateTime nextRead,lightSettled;
 TrackBar shutter=new TrackBar{AutoSize=false,AccessibleName="Exposure time",TickStyle=TickStyle.BottomRight};
 CheckBox expAuto=new CheckBox{Text="Auto",AutoSize=true};
 Label expTime,expNote;
 Button expReset,applyExtreme;
 void AddExposure(){
  AddBrightness();
  var box=Add(this,new GroupBox{Text="Exposure"},12,596,439,145);
  Add(box,expAuto,14,22,76,28);
  expTime=Caption(box,"",89,20,140,28);
  applyExtreme=Command(box,"Apply",235,17,78,delegate{if(queued)ChangeExposure(2,desired,true);});
  expReset=Command(box,"Reset",324,17,100,ResetExposure);
  Add(box,shutter,10,53,419,32);
  expNote=Caption(box,"",14,88,408,49);
  expAuto.Click+=delegate{
   if(expAuto.Checked)ChangeExposure(1,expDefault,true);
   else QueueExposure(expValue);
  };
  shutter.Scroll+=delegate{QueueExposure(expMin+shutter.Value*expStep);};
  ExposureUI();
 }
 static string Speed(int value){
  if(value< -24||value>10)return "Driver setting "+value;
  return (value<0?"1/"+(1<<(-value)):(1<<value).ToString())+" s   ("+value+")";
 }
 void ExposureUI(){
  if(expTime==null)return;
  BrightnessUI();
  expAuto.Enabled=active&&!brightChecking&&!brightQueued&&(!verifying||(expFlags&2)!=0)&&expReady&&(expCaps&3)==3;
  applyExtreme.Enabled=false;
  expReset.Enabled=expReady&&active&&!verifying&&!brightChecking&&!brightQueued;
  shutter.Enabled=expReady&&active&&!verifying&&!brightChecking&&!brightQueued;
  expAuto.Checked=expReady&&(expFlags&1)!=0;
  expTime.Text=expReady?Speed(expValue):"Unavailable";
  if(expReady)shutter.Value=Math.Max(0,Math.Min(shutter.Maximum,(expValue-expMin)/expStep));
  expNote.Text=verifying?"Checking exposure and video...":!expReady?"Manual exposure is unavailable on this camera.":!active?"Start tracking to change exposure.":"Choose a shutter speed and click Apply. Auto adapts to the light without changing lens focus.";
 }
 void StartExposure(){
  StartBrightness();
  savedManual=null;startupFrames=0;queued=verifying=false;brightness=0;expDefault=-7;expReady=false;expChanged=false;lightSettled=DateTime.MinValue;
  try{
   if(demo){expOriginal=-7;expMode=1;expMin=-13;expMax=-1;expStep=1;expCaps=3;}
   else{
    int def;
    if(lens.GetRange(Shutter,out expMin,out expMax,out expStep,out def,out expCaps)!=0||
       !Camera.Manual(expMin,expMax,expStep,expCaps)||lens.Get(Shutter,out expOriginal,out expMode)!=0||
       expOriginal<expMin||expOriginal>expMax||(expMode&3)==0)return;
    expDefault=def>=expMin&&def<=expMax?def:expOriginal;
    expFile=Path.ChangeExtension(file,"exposure.txt");
   }
   expStep=Math.Max(1,expStep);expFlags=expMode;expValue=expOriginal;
   shutter.Minimum=0;shutter.Maximum=(expMax-expMin)/expStep;
   shutter.TickFrequency=Math.Max(1,shutter.Maximum/16);
   shutter.SmallChange=shutter.LargeChange=1;expReady=true;
  }catch{expReady=false;}finally{ExposureUI();}
  if(!expReady||demo)return;
  try{
   if(!File.Exists(expFile))return;
   var setting=File.ReadAllText(expFile).Trim();int value;
   if(setting=="auto"&&(expCaps&1)!=0)ChangeExposure(1,expOriginal,false);
   else if(int.TryParse(setting,out value)&&!Extreme(value)&&value>=expMin&&value<=expMax&&(value-expMin)%expStep==0)savedManual=value;
  }catch{expNote.Text="Could not read saved exposure.";}
 }
 bool PendingLight { get { return brightChecking || verifying || DateTime.UtcNow<lightSettled; } }
 bool queued,verifying,wasLive,priorChanged;
 int? savedManual;
 int startupFrames;
 int desired,oldValue,oldFlags,expDefault,goodFrames,badFrames;
 double brightness,beforeLight;
 DateTime commitAt,deadline;
 string pendingSetting;
 bool Extreme(int v){return v< -8||v> -5;}
 void QueueExposure(int v){
  if(!active||!expReady||verifying||brightChecking)return;
  brightQueued=false;
  savedManual=null;desired=v;queued=true;
  commitAt=DateTime.UtcNow.AddMilliseconds(250);
  expAuto.Checked=false;expTime.Text=Speed(v);
  applyExtreme.Enabled=true;BrightnessUI();
  expNote.Text=Extreme(v)?"Caution. This speed may darken or slow the video. Apply to test, or select Auto to cancel.":"Pending manual shutter. Apply to test it. The previous exposure stays active until then.";
 }
 void SampleLight(byte[] pixels){
  if(pixels.Length==0)return;
  int n=0,sum=0;
  for(int i=0;i+2<pixels.Length;i+=508){sum+=(pixels[i]+2*pixels[i+1]+pixels[i+2])/4;n++;}
  if(n==0)return;
  brightness=(double)sum/n;
  MeasureLevel();
  if(savedManual.HasValue)startupFrames++;
  if(!verifying||DateTime.UtcNow<lightSettled)return;
  if((expFlags&2)!=0&&UnsafeLight(beforeLight,brightness)){badFrames++;goodFrames=0;}
  else{goodFrames++;badFrames=0;}
 }
 static bool UnsafeLight(double prior,double after){
  return (after<8&&prior>=8)||(prior>20&&after<Math.Max(12,Math.Min(38,prior*.32)))||(prior<230&&after>249);
 }
 void ReadExposure(){
  if(!active)return;
  var now=DateTime.UtcNow;
  if(!LiveVideo&&!demo)meterLabel.Text="Camera light    Waiting for video";
  CheckLevel(now);
  if(!expReady||brightChecking||brightQueued)return;
  if(savedManual.HasValue&&(startupFrames>=5&&LiveVideo)){ChangeExposure(2,savedManual.Value,false);return;}
  if(queued){
   if(shutter.Capture||now<commitAt)return;
   if(now>commitAt.AddSeconds(30)){queued=false;ExposureUI();}
   return;
  }
  if(verifying){
   if(now<lightSettled)return;
   if(badFrames>=2){RollbackLight();return;}
   if(!wasLive||goodFrames>=4||(expFlags&1)!=0){
    try{
     int v,m;
     if(demo||lens.Get(Shutter,out v,out m)==0&&(m&expFlags&3)!=0&&((expFlags&1)!=0||v==expValue)){
      verifying=false;ExposureUI();expNote.Text=(expFlags&1)!=0?"Auto exposure is on.":"Shutter confirmed. Select Auto to return to automatic exposure.";SaveExposure(pendingSetting);return;
     }
    }catch{}
   }
   if(now>=deadline)RollbackLight();
   return;
  }
  if(demo||now<nextRead||shutter.Capture)return;
  nextRead=now.AddSeconds(1);
  try{
   int v,m;if(lens.Get(Shutter,out v,out m)!=0)return;
   if(expFlags!=m||expValue!=v){expValue=v;expFlags=m;ExposureUI();}
  }catch{}
 }
 void SaveExposure(string setting){
  if(demo||setting==null)return;
  try{Directory.CreateDirectory(Path.GetDirectoryName(expFile));File.WriteAllText(expFile,setting);}
  catch{expNote.Text="Exposure changed for this session only. Could not save the setting.";}
 }
 bool SetExposure(int flags,int value){
  if((flags&1)!=0)value=expDefault;
  if(!demo&&lens.Set(Shutter,value,flags)!=0)return false;
  expValue=value;expFlags=flags;return true;
 }
 void PauseFocus(){
  if(scanList!=null)resumeLens=searchBase;
  StopMeter();scoreCount=0;cardDone=false;
  scene=previousScene=null;hits=0;nearUntil=DateTime.MinValue;
  lightSettled=DateTime.UtcNow.AddMilliseconds(Math.Max(500,ShutterDelay()*2));
  portraitWatch.Start(current,eyes.At(front.box)!=null);itemWatch.Start(current,false);
 }
 void RollbackLight(){
  verifying=false;
  bool ok=false;
  try{ok=SetExposure(oldFlags,oldValue);}catch{}
  expChanged=!ok||priorChanged;
  PauseFocus();ExposureUI();
  if(pendingSetting==null&&ok)SaveExposure("original");
  expNote.Text=ok?"Exposure reverted. Check video brightness and camera controls.":"Could not restore exposure. Try Auto or reconnect the camera.";
 }
 void ChangeExposure(int flags,int v,bool saveSetting){
  if(!active||!expReady||brightChecking)return;
  brightQueued=false;
  savedManual=null;queued=false;
  if(flags==2&&!demo&&(!LiveVideo||brightness<8)){
   ExposureUI();expNote.Text="Need a lit live image to test manual shutter safely. Use Auto or enable webcam preview.";return;
  }
  int value=expMin+Math.Max(0,Math.Min(shutter.Maximum,(int)Math.Round((v-expMin)/(double)expStep)))*expStep;
  string setting=saveSetting?(flags==1?"auto":value.ToString()):null;
  if(!verifying&&(expFlags&flags)!=0&&(flags==1||expValue==value)){ExposureUI();SaveExposure(setting);return;}
  if(!verifying){oldValue=expValue;oldFlags=expFlags;priorChanged=expChanged;beforeLight=brightness;wasLive=LiveVideo;}
  pendingSetting=setting;
  try{
   if(!SetExposure(flags,value)){RollbackLight();return;}
  }catch{RollbackLight();return;}
  expChanged=verifying=true;goodFrames=badFrames=0;
  PauseFocus();deadline=lightSettled.AddSeconds(2);
  ExposureUI();
 }
 bool RestoreExposure(){
  savedManual=null;queued=verifying=false;resumeLens=null;
  if(!expChanged)return true;
  if((expMode&expFlags&1)!=0){expChanged=false;return true;}
  try{
   if(!SetExposure(expMode,expOriginal))return false;
   expChanged=false;return true;
  }catch{return false;}
 }
 void ResetExposure(){
  if(!expReady)return;
  int? back=resumeLens;
  if(!RestoreExposure()){ExposureUI();expNote.Text="Could not restore the original shutter setting.";return;}
  resumeLens=back;PauseFocus();ExposureUI();SaveExposure("original");
 }
 double ShutterDelay(){
  return expReady&&(expFlags&2)!=0&&expValue>=-13&&expValue<=0?1000*Math.Pow(2,expValue):0;
 }
 void ExposureTests(){
  if(Speed(-7)!="1/128 s   (-7)")throw new Exception("shutter units");
  active=true;StartExposure();TestLevels();
  QueueExposure(-8);QueueExposure(-6);QueueExposure(-1);commitAt=DateTime.UtcNow.AddSeconds(-1);ReadExposure();
  if(expChanged||!queued)throw new Exception("unsafe drag");
  QueueExposure(-6);commitAt=DateTime.UtcNow.AddSeconds(-1);ReadExposure();
  if(verifying||!queued||expChanged)throw new Exception("Unconfirmed exposure");
  ChangeExposure(2,desired,true);
  if(!verifying||expValue!=-6)throw new Exception("release");
  wasLive=true;beforeLight=95;lightSettled=DateTime.MinValue;
  for(int i=0;i<3;i++)SampleLight(new byte[]{9,9,9,255});
  ReadExposure();if(expChanged||verifying||expFlags!=1)throw new Exception("black frame recovery");
  ChangeExposure(2,-7,true);wasLive=true;lightSettled=deadline=DateTime.MinValue;ReadExposure();
  if(expChanged||verifying||expFlags!=1)throw new Exception("missing frame recovery");
  ChangeExposure(2,-4,true);
  if(!expChanged||expValue!=-4||expFlags!=2||ShutterDelay()!=62.5)throw new Exception("exposure lock");
  ChangeExposure(1,-7,true);lightSettled=DateTime.MinValue;ReadExposure();
  if(expFlags!=1||verifying)throw new Exception("Auto recovery");
  ResetExposure();
  if(expChanged||expValue!=-7||expFlags!=1)throw new Exception("exposure restore");
  active=brightReady=expReady=false;lightSettled=DateTime.MinValue;ExposureUI();
 }
}
