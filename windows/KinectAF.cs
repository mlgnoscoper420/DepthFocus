using System;
using System.Drawing;
using System.Linq;

partial class Studio {
 bool depthTrim,objectTrim,contrastSearch;

 void KinectFocusTests(){
  // Three saved distances are loaded. At 1200 mm the prediction is 95.
  if(!Head||current!=95||!Stable||learning)throw new Exception("Kinect startup");
  xyz[2]=1200;var oldFront=front;front=new Finder{box=new Rectangle(120,100,104,110)};
  feed=new Meter();goodSince=DateTime.UtcNow.AddSeconds(-12);
  lastImage=lastFrame=front.seen=DateTime.UtcNow;Follow(false);
  settledAt=DateTime.UtcNow.AddSeconds(-2);
  peaks.Clear();
  for(int i=0;i<100&&closeLockMm==0;i++){
   lastFrame=lastImage=front.seen=DateTime.UtcNow;rendered++;
   imageScore=current==100?30:10;
   Follow(false);
   if(Math.Abs(current-95)>5)throw new Exception("Escaped depth window");
  }
  if(!depthTrim||phase!=4||current!=100||closeLockMm!=1200)throw new Exception("Kinect refinement "+current+" "+status.Text+" "+phase+" "+depthTrim+" "+Axis(xyz)+" "+z+" "+settledDistance+" "+settledAt+" "+lightSettled+" "+refine.Checked+" "+scanBest);
  if(peaks.Count!=1||peaks.Predict(1200)!=-1)throw new Exception("First observation");
  portraitWatch.baseline=30;
  if(ReviewDue(DateTime.UtcNow)||!ReviewDue(DateTime.UtcNow.AddSeconds(46)))throw new Exception("Review timing");
  // Repeat real scan logic until the model takes the short route.
  for(int pass=0;pass<3;pass++){
   closeLockMm=0;settledAt=DateTime.UtcNow.AddSeconds(-2);
   for(int i=0;i<100&&closeLockMm==0;i++){
    lastFrame=lastImage=front.seen=DateTime.UtcNow;rendered++;
    imageScore=current==100?30:10;Follow(false);
   }
   if(closeLockMm==0||current!=100||usedModel!=(pass==2))throw new Exception("Model verification "+pass);
  }
  // Trusted reacquisition must not probe, write to the lens or train on its own prediction.
  var rows=string.Join(";",peaks.Rows());
  var writes=lastWrite;
  closeLockMm=0;settledAt=DateTime.UtcNow.AddSeconds(-2);
  for(int i=0;i<20&&closeLockMm==0;i++){
   lastFrame=lastImage=front.seen=DateTime.UtcNow;rendered++;imageScore=30;Follow(false);
   if(current!=100||lastWrite!=writes)throw new Exception("Unnecessary lens movement");
  }
  if(!passive||closeLockMm!=1200||rows!=string.Join(";",peaks.Rows())||reviewAt!=DateTime.MaxValue)
   throw new Exception("Passive verification "+passive+" "+closeLockMm+" "+rows+" "+reviewAt+" "+status.Text+" "+MayDrive(95)+" "+driveModel);
  // A dim or blurred passive measurement must request a real comparison.
  closeLockMm=0;settledAt=DateTime.UtcNow.AddSeconds(-2);
  for(int i=0;i<20&&!bypassModel;i++){
   lastFrame=lastImage=front.seen=DateTime.UtcNow;rendered++;imageScore=3;Follow(false);
  }
  if(!bypassModel||closeLockMm!=0||rows!=string.Join(";",peaks.Rows()))throw new Exception("Soft prediction accepted");
  // Lose the webcam mid-lock and follow real measured distances with no webcam frames.
  var savedCurve=curve;var oldMax=max;var oldStep=step;var savedRender=rendered;
  curve=new Curve{{1001,437},{1677,427}};curve.Prepare();
  max=slider.Maximum=1023;step=1;
  front=new Finder();rendered=0;lastImage=DateTime.MinValue;
  if(!Calibrated)throw new Exception("Two-distance profile");
  int prev=1000;
  foreach(int mm in new[]{1600,1700,1800}){
   xyz[2]=mm;z=mm;lastFrame=DateTime.UtcNow;lastWrite=DateTime.MinValue;
   Follow(false);
   if(!KinectDriving||current>=prev||current<420||current>435||scanList!=null||ConfirmedLock||NeedsVideo||!TitleState.Contains("Kinect focus"))throw new Exception("Depth handoff "+mm+" "+current+" "+TitleState);
   prev=current;
  }
  Measure(0);Follow(false);
  if(KinectDriving||current!=prev)throw new Exception("Hold on depth dropout");
  xyz[2]=990;Measure(990);lastFrame=DateTime.UtcNow;Follow(false);
  if(current!=437||!KinectDriving)throw new Exception("Near return");
  curve=savedCurve;step=oldStep;max=slider.Maximum=oldMax;rendered=savedRender;
  front=new Finder{box=new Rectangle(120,100,104,110)};
  xyz[2]=1200;z=1200;lastFrame=lastImage=front.seen=DateTime.UtcNow;lastWrite=DateTime.MinValue;
  Follow(false);
  if(depthDrive||current!=100||!FaceVisible)throw new Exception("Face return "+current);
  // A face remains visible while Kinect depth drops out.
  Measure(0);Follow(false);
  if(current!=100||scanList!=null||closeLockMm!=0)throw new Exception("Depth loss");
  xyz[2]=800;Measure(800);lastWrite=DateTime.MinValue;Follow(false);
  if(current!=160)throw new Exception("Depth reacquisition");
  settledAt=DateTime.UtcNow.AddSeconds(-2);
  for(int i=0;i<12&&current==160;i++){
   rendered++;lastFrame=lastImage=front.seen=DateTime.UtcNow;Follow(false);
  }
  if(current==160||scanList==null)throw new Exception("Expected a lens probe");
  Measure(0);Follow(false);
  if(current!=160||scanList!=null)throw new Exception("Depth loss during probe");
  if(peaks.Count!=1)throw new Exception("Learned from cancelled scan");
  xyz[2]=1200;Measure(1200);lastFrame=DateTime.UtcNow;
  TestPresentation();
  EnterObject(new Rectangle(80,80,60,60));pinned=true;handTime=DateTime.MinValue;
  Follow(false);
  if(!ObjectReady||scanList!=null||current!=160||cardDone)throw new Exception("Object settle without hand");
  objectSteady=DateTime.UtcNow.AddSeconds(-1);Follow(false);
  if(scanList==null||!objectTrim)throw new Exception("Visual object fallback");
  handDistance=800;handTime=DateTime.UtcNow;Follow(false);
  objectSteady=DateTime.UtcNow.AddSeconds(-1);Follow(false);
  if(!objectTrim||scanList==null||searchBase!=160)throw new Exception("Object depth prediction");
  Measure(0);Follow(false);
  if(scanList!=null||cardDone||peaks.Count!=1)throw new Exception("Kinect object dropout");
  ResetCard();
  peaks.Clear();front=oldFront;feed.Dispose();feed=null;rendered=0;
  xyz[2]=1200;Measure(1200);lastWrite=DateTime.MinValue;Follow(false);
 }
}
