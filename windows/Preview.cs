using Microsoft.Kinect;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Runtime.InteropServices.WindowsRuntime;
partial class Meter {
 Windows.Storage.Streams.IBuffer pixelBuffer;
 public byte[] detail;public int detailW,detailH;
}
partial class Studio {

 CheckBox preview=new CheckBox{Text="Webcam preview",AutoSize=true};
 Meter feed;int feedId,rendered;
 DateTime lastImage,goodSince;
 Button hold;
 string feedMessage="Opening webcam...";
 void StopPreview(){fastDepth=false;fastCount=0;reconnectAt=DateTime.MaxValue;rendered=0;quiet=hadNear=false;burstUntil=DateTime.MinValue;nearUntil=DateTime.MinValue;scene=previousScene=null;front=new Finder();palm.Stop();palm=new Palm();faceAt=DateTime.MinValue;eyes.Stop();eyes=new Eyes();ResetCard();
  feedId++;if(feed!=null){feed.Dispose();feed=null;}
  var prev=view.Image;view.Image=null;if(prev!=null&&prev!=map)prev.Dispose();
 }
 bool compatibility;
 DateTime reconnectAt=DateTime.MaxValue;
 int failures;
 void RetryStream(){
  if(active){CancelScan();if(CardActive)LeaveObject();RestartSample();anchor=null;ClearPortrait();}
  StopPreview();
  failures=Math.Min(failures+1,5);
  reconnectAt=DateTime.UtcNow.AddMilliseconds(failures==1?400:Math.Min(15000,500*(1<<failures)));
  feedMessage="Waiting for shared video. Retrying automatically.";
 }
 async void BeginPreview(bool allowNative=true){
  compatibility=!allowNative;
  StopPreview();if(!preview.Checked&&!(active&&Head)){view.Image=map;return;}
  if(demo||cameras.SelectedIndex<0)return;
  feedMessage="Opening webcam...";lastImage=DateTime.MinValue;int id=feedId;
  var m=new Meter();
  try{await m.Open((Camera)cameras.SelectedItem,allowNative);
   if(id==feedId){feed=m;m=null;lastImage=DateTime.UtcNow;}
  }catch(Exception){if(id==feedId)RetryStream();}
  finally{if(m!=null)m.Dispose();}
 }
 // Depth, lens control and camera activity continue at their normal rates.
 // Throttle only the webcam readback when there is no focus work to do.
 DateTime burstUntil;
 bool hadNear,quiet;
 bool PreviewVisible{get{return preview.Checked&&Visible&&WindowState!=FormWindowState.Minimized;}}
 static bool ReduceRate(bool visible,bool rapid,bool running,bool faceMode,int frames){
  return !visible&&!rapid&&running&&faceMode&&frames>=32;
 }
 bool NeedFrame(DateTime now){
  bool near=NearObject;
  if(near&&!hadNear)burstUntil=now.AddMilliseconds(950);
  hadNear=near;
  bool rapid=proof>0||phoneHits>0||FastStream&&settledAt!=DateTime.MinValue&&(now-settledAt).TotalMilliseconds<550||scanList!=null||pinned||CardActive||smallHits>0||hits>0||now<burstUntil;
  quiet=ReduceRate(PreviewVisible,rapid,active,Head,rendered);
  int interval=quiet?(closeLockMm>0&&!near&&!PendingLight?380:285):0;
  return (now-lastImage).TotalMilliseconds>=interval;
 }
 void ShowFrame(){
  if(!preview.Checked&&!(active&&Head))return;
  if(feed==null&&active&&DateTime.UtcNow>=reconnectAt){BeginPreview(!compatibility);return;}
  if(feed!=null){
   try{
    if(!NeedFrame(DateTime.UtcNow))return;
    var bytes=feed.ReadPixels();
    if(bytes!=null){
     bool show=PreviewVisible;
     var image=show?Meter.Display(PreviewLight(bytes),feed.smallHeight):null;
     try{
      if(active)SampleLight(bytes);
      if(active&&!PendingLight)InspectCard(bytes,640,feed.smallHeight,image);
      if(show){var prev=view.Image;view.Image=image;image=null;if(prev!=null&&prev!=map)prev.Dispose();}
     }finally{if(image!=null)image.Dispose();}
     lastImage=DateTime.UtcNow;rendered++;if(rendered>=8)failures=0;feedMessage="Live webcam preview";
    }else if((DateTime.UtcNow-lastImage).TotalSeconds>2){RetryStream();}
   }catch{RetryStream();}
  }
  if(feed==null)signal.Text=feedMessage;
 }
 void OpenDepth(){
  if(demo||sensor!=null)return;
  try{
   sensor=KinectSensor.GetDefault();sensor.Open();dr=sensor.DepthFrameSource.OpenReader();try{seat=new SeatSensor(sensor);}catch{seat=null;}try{br=sensor.BodyFrameSource.OpenReader();bodies=new Body[sensor.BodyFrameSource.BodyCount];}catch{br=null;}
   signal.Text="Waiting for Kinect v2...";
  }catch{signal.Text="Kinect unavailable. Check USB and power, then retry.";}
 }
 void ChangeMode(){
  ClearTarget();goodSince=DateTime.MinValue;
  OpenDepth();preview.Checked=Head;
  status.Text="Click Start autofocus to learn distances with Kinect.";
  RefreshPoints();UpdateUI();
 }
 void LockLens(){
  int p=current,m=1;
  if(!demo&&lens.Get(6,out p,out m)!=0){status.Text="Cannot read lens position.";return;}
  if(Write(p))status.Text="Focus locked. Use the slider to adjust or turn autofocus back on.";
 }
 void MarkDepth(DateTime now){
  if(goodSince==DateTime.MinValue||(now-lastFrame).TotalMilliseconds>500){goodSince=now;fastCount=0;fastDepth=false;}
  lastFrame=now;
 }
 double DepthSeconds{get{return goodSince==DateTime.MinValue?0:Math.Max(0,(lastFrame-goodSince).TotalSeconds);}}
 bool FastStream{get{return feed!=null&&feed.mjpeg;}}
 bool fastDepth;int fastCount;DateTime lastFast;
 bool Stable{get{return (DepthSeconds>=5||FastStream&&fastDepth&&DepthSeconds>=.9)&&(DateTime.UtcNow-lastFrame).TotalMilliseconds<=500;}}
}
