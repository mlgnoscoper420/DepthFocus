using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Studio { bool learning,saveFailed;
 int? anchor=null;int settledDistance;

 DateTime settledAt;
 double[] scores=new double[3];int scoreCount,recorded;
 int bestPosition;
 
 // Two well-separated readings can establish a useful slope even before a third seat is learned.
 int Needed{get{return Head&&!(curve.Count>=2&&curve.Last().Key-curve.First().Key>=400&&curve.First().Value!=curve.Last().Value)?3:2;}}
 bool depthDrive;
 bool KinectDriving{get{return active&&Head&&depthDrive&&valid&&Stable&&!CardActive&&!FaceVisible&&!PendingLight&&!lensError;}}
 int HeadPosition(){return curve.Reach(z,min,max,step);}
 void FollowDepth(DateTime now){
  if(!depthDrive){
   if(scanList!=null&&(curve.Count<2||curve.Values.Distinct().Count()<2))CancelScan();
   // Discard a probe without briefly moving back to its old starting distance.
   scanList=null;scoreCount=0;RestartSample();ClearPortrait();anchor=null;pendingMm=0;depthDrive=true;
  }
  if(curve.Count<2||learning&&curve.Values.Distinct().Count()<2){
   depthDrive=false;
   status.Text=tip.Text="Kinect sees your head. Two different lens positions are needed to predict focus.";
   return;
  }
  int targetLens=HeadPosition();
  if(refine.Checked&&MayDrive(targetLens))targetLens=TrustedLens(targetLens);
  bool drift=!anchor.HasValue||Math.Abs(z-settledDistance)>=45||Math.Abs(targetLens-current)>=Math.Max(step,(int)Math.Round((max-min)*.004));
  if(drift&&(current==targetLens||!anchor.HasValue||(now-lastWrite).TotalMilliseconds>=175)){
   if(current!=targetLens&&!Write(targetLens)){depthDrive=false;return;}
   anchor=targetLens;settledDistance=(int)z;
  }
  status.Text="Kinect focus  |  "+(z/1000).ToString("0.00")+" m  |  Lens "+current;
  tip.Text="Kinect head depth controls the lens. Eye checks resume when your face is visible.";
 }
 void EndDepthDrive(){
  if(!depthDrive)return;
  depthDrive=false;anchor=null;RestartSample();ClearPortrait();
 }
 bool Calibrated{get{return curve.Count>=Needed&&curve.Values.Distinct().Count()>1;}}

 void RestartSample(){holdMm=0;settledDistance=0;settledAt=DateTime.MinValue;}
 void StopMeter(){depthDrive=false;ClearPortrait();anchor=null;scanList=null;RestartSample();}
 void Guide(){
  if(!Head){tip.Text="Click a depth point. Hold the subject still at two distances.";return;}
  tip.Text=curve.Count==0?"Sit normally for a few seconds. Learning is automatic.":curve.Count==1?
  "First distance saved. Lean forward or back, then pause.":"Try a different distance and hold still for a few seconds.";
 }
 void CancelScan(){
  if(scanList!=null){scanList=null;if(active&&current!=searchBase)Write(searchBase);}
  holdMm=0;scoreCount=0;
 }

 bool passive,driveModel;
 bool Scan(bool near){
  if(DateTime.UtcNow<lightSettled||feed==null||(DateTime.UtcNow-lastImage).TotalMilliseconds>400)return false;
  if(scanList==null){
   phase=0;tried.Clear();scanEyes=near?null:eyes.At(front.box);scanBox=near?card:front.box;searchBase=current;scanIndex=0;scanBest=-1;scanWinner=current;scoreCount=0;
   closeScan=!near&&Head&&closeView&&Calibrated&&valid&&Stable&&!learning;
   roomWeight=RoomWeight(z,roomLevel);roomScan=!closeScan&&!near&&Head&&Calibrated&&valid&&Stable&&roomWeight>0;
   objectTrim=near&&Calibrated&&valid&&Stable&&ObjectReady;
   depthTrim=Head&&!near&&!roomScan&&Calibrated&&valid&&Stable&&!learning;
   contrastSearch=Head&&!roomScan&&(near||learning||depthTrim);
   passive=depthTrim&&driveModel&&!bypassModel&&MayDrive(HeadPosition())&&current==TrustedLens(HeadPosition());
   if(passive){scanList=new[]{current};usedModel=true;quickCheck=false;scanDepth=z;stablePeak=true;}
   else scanList=StartPlan(near);if(scanList.Length==0){scanList=null;return false;}
   recorded=scanFrame=rendered;return false;
  }
  if(Head&&!near&&(!FaceVisible||Math.Abs(front.box.Width-scanBox.Width)>scanBox.Width*.18)){CancelScan();return false;}
  double settle=FastStream?Math.Max(160,ShutterDelay()*2+60):Math.Max(245,ShutterDelay()*2+60);
  if((lastImage-lastWrite).TotalMilliseconds<settle&&!demo||rendered-scanFrame<3||recorded==rendered||double.IsNaN(imageScore))return false;
  recorded=rendered;roomSample[scoreCount]=roomScore;scores[scoreCount++]=imageScore;
  if(near&&phase!=4&&scoreCount==2&&Math.Abs(scores[0]-scores[1])<=.1*Math.Max(scores[0],scores[1]))scores[scoreCount++]=(scores[0]+scores[1])*.5;
  if(scoreCount<3)return false;
  Array.Sort(scores);scoreCount=0;double score=scores[1];
  if(depthTrim){
   stablePeak&=Math.Abs(z-scanDepth)<=15&&Math.Abs(Axis(xyz)-scanDepth)<=25&&
     Math.Abs(front.box.Width-scanBox.Width)<=scanBox.Width*.1;
   if(!passive&&phase!=4)measured[current]=score;
  }
  if(roomScan){Array.Sort(roomSample);roomRanks[scanIndex]=roomSample[1];faceRanks[scanIndex]=score;}
  if(tried.Count==0)baseScore=score;
  tried.Add(current);
  if(phase==4){
   if(scanIndex==0)baseScore=score;
   else if(!Confirmed(baseScore,score)){scanWinner=searchBase;scanBest=baseScore;}
   else scanBest=score;
  }else if(scanBest<0||score>scanBest*1.012+.02){scanBest=score;scanWinner=current;}
  scanIndex++;
  
  
  if(scanIndex>=scanList.Length){
   if(!passive&&!NextPass()&&phase!=4&&(contrastSearch?scanWinner!=searchBase:!near&&!roomScan&&Head&&Math.Abs(scanWinner-searchBase)>Math.Max(4,step))){
    phase=4;scanList=new[]{searchBase,scanWinner};scanIndex=0;
   }
  }
  if(scanIndex<scanList.Length){scanFrame=rendered;if(!Write(scanList[scanIndex]))scanList=null;return false;}
  
  if(roomScan)scanWinner=scanList[SelectRoom(faceRanks,roomRanks,scanList.Length,roomWeight)];
  scanList=null;
  if(scanBest<2)scanWinner=searchBase;
  bestPosition=scanWinner;
  if(current!=scanWinner&&!Write(scanWinner))return false;
  (near?itemWatch:portraitWatch).Start(current,!near&&eyes.At(front.box)!=null);
  return true;
 }
 void Learn(DateTime now){
  Guide();
  if(Head&&!FaceVisible)return;
  if(feed==null||(now-lastImage).TotalSeconds>.5){CancelScan();tip.Text="Waiting for webcam video.";return;}
  int d=Axis(xyz);
  if(curve.Count>0){
   var nearest=curve.OrderBy(a=>Math.Abs(a.Key-d)).First();
   if(Math.Abs(nearest.Key-d)<55){
    CancelScan();if(current!=nearest.Value)Write(nearest.Value);
    status.Text=curve.Count>=2&&curve.Values.Distinct().Count()==1?"Same focus at saved distances. Move 10-15 cm closer or farther and pause.":"Using saved position. Move at least 5.5 cm along the webcam view for another reading.";return;
   }
  }
  if(curve.Count>=6){tip.Text="Lens readings match. Holding focus. Clear points to recalibrate.";return;}
  if(holdMm==0||Math.Abs(d-holdMm)>40||Math.Abs(z-d)>42){
   CancelScan();holdMm=d;holdTime=now;
   status.Text="Waiting for steady distance.";return;
  }
  status.Text="Checking sharpness at "+(d/1000.0).ToString("0.00")+" m. Hold for a few seconds.";
  if((now-holdTime).TotalMilliseconds<550||!Scan(false))return;
  holdMm=0;
  if(scanBest<2.0){status.Text="Low detail. Check lighting.";return;}
  samples.Add(new[]{xyz[0],xyz[1],xyz[2],current,target.SelectedIndex});
  Persist();Guide();learning=!Calibrated;
  if(!learning){anchor=null;tip.Text="Calibration complete. Depth tracking is active.";}
 }
 void Follow(bool force){
  if(!active)return;
  if(PendingLight){status.Text="Waiting for exposure to settle.";return;}
  if(DateTime.UtcNow<retryLensAt)return;
  if(!valid||!Stable||CardActive&&!ObjectReady)resumeLens=null;
  if(resumeLens.HasValue){int v=resumeLens.Value;resumeLens=null;if(!Write(v))return;}
  if(!KeepManual())return;


  if(!valid||!Stable){
   if(Head){ResetPriority();if(CardActive&&!pinned)LeaveObject();}
   depthDrive=false;CancelScan();ClearPortrait();anchor=null;RestartSample();pendingMm=0;cardDone=false;objectMm=0;
   status.Text="Waiting for stable Kinect depth. Holding the lens.";
   tip.Text=!valid?"Keep your face in view or click an object in the webcam preview.":"Waiting for reliable Kinect depth.";
   return;
  }
  if(Head&&CardActive){EndDepthDrive();if(HandleCard())return;}
  DateTime now=DateTime.UtcNow;
  if(Head&&!FaceVisible){FollowDepth(now);return;}
  EndDepthDrive();
  if(learning){Learn(now);return;}
  bool closeNow=Head&&IsClose(z,closeView);
  if(closeNow!=closeView){
   CancelScan();ClearPortrait();closeView=closeNow;anchor=null;
  }
  if(refine.Checked&&Head&&settledAt==DateTime.MinValue&&(LostDetail(false)||ReviewDue(now))){
   bypassModel=true;reviewAt=DateTime.MaxValue;
   closeLockMm=0;settledDistance=(int)z;settledAt=now;
  }
  if(Head&&refine.Checked&&HoldPortrait(now))return;
  int basis=Head?HeadPosition():curve.At(z,min,max,step);
  bool trusted=!bypassModel&&MayDrive(basis);
  int predicted=trusted?TrustedLens(basis):basis;
  if(force||!anchor.HasValue||Math.Abs(predicted-anchor.Value)>=Math.Max(step,(int)Math.Round(4.0*(max-min)/1023.0))&&(scanList==null||Math.Abs(z-settledDistance)>25)){
   if(current!=predicted&&!force&&anchor.HasValue&&(now-lastWrite).TotalMilliseconds<175)return;
   scanList=null;
   if(current!=predicted&&!Write(predicted))return;
   if(!trusted||!anchor.HasValue||Math.Abs(z-settledDistance)>15||settledAt==DateTime.MinValue){settledDistance=(int)z;settledAt=now;}
   anchor=predicted;
  }
  status.Text=closeView?"Close-up | Tracking face distance. Room balancing is off.":"Tracking with Kinect depth. Lens control is manual.";
  tip.Text=Head?"Focus starts on you. Hold up an item or click it. Right-click to return to your face.":"Tracking the selected depth point.";
  if(!Head||!refine.Checked||!FaceVisible||(!FastStream&&DepthSeconds<(closeView?6:9))){
   if(scanList!=null)CancelScan();return;
  }
  // Reject a moving subject before comparing scores from different distances.
  if(Math.Abs(Axis(xyz)-z)>30||Math.Abs(z-settledDistance)>25){
   CancelScan();settledDistance=(int)z;settledAt=now;
  }
  if(settledAt==DateTime.MinValue||(now-settledAt).TotalSeconds<(FastStream?.32:.65))return;
  // Periodically compare a returning learned distance against calibration.
  if(scanList==null){
   if(trusted&&++modelReturns%6==0){bypassModel=true;trusted=false;predicted=basis;}
   driveModel=trusted;
  }
  if(scanList==null&&current!=predicted&&!Write(predicted))return;
  status.Text=closeView?(eyes.At(front.box)!=null?"Close-up | Checking detected eyes.":"Close-up | Checking face detail."):RoomWeight(z,roomLevel)>0?"Checking your face and room detail.":"Fine-tuning on your face.";
  if(Scan(false)){
   settledAt=DateTime.MinValue;
   if(!roomScan&&scanBest<2){settledDistance=(int)z;settledAt=now.AddSeconds(6);status.Text="Low detail. Holding the Kinect prediction until the next check."; }
   if(passive&&(!stablePeak||scanBest<5)){
    bypassModel=true;anchor=null;settledAt=now;return;
   }
   if(passive)portraitWatch.baseline=scanBest;
   if(depthTrim&&!passive)TrainPeak();
   if(depthTrim&&scanBest>=2){bypassModel=false;ScheduleReview(now,basis);}
   if(!passive&&!roomScan&&scanBest>=2&&stablePeak)ConfirmCalibration();
   if(!roomScan&&scanBest>=2){closeLens=current;closeLockMm=(int)z;driftSince=DateTime.MinValue;}
  }
 }
 void CheckLearning(){
  samples.Clear();RefreshPoints();ClearTarget();StartStop();
  if(!active||!learning||automatic)throw new Exception("manual learning");
  Restore();target.SelectedIndex=1;StartStop();
  if(!learning||curve.Count!=0||automatic)throw new Exception("mode isolation");
  Restore();target.SelectedIndex=0;
 }
}
