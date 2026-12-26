using System;
using System.Drawing;
using Microsoft.Kinect;
partial class Studio {
 SeatSensor seat;
 Finder front=new Finder();
 DateTime lastWeb,depthSeen;
 string source="Waiting";
 int seatHits,bodyHits,depthFrames;
 bool FromColor{get{return seat!=null&&seat.Fresh;}}
 bool NearObject{get{return Raised||(FromColor&&seat.nearer);}}
 bool FaceVisible{get{return front.Live&&(DateTime.UtcNow-lastImage).TotalMilliseconds<650;}}
 Rectangle FaceBox(int w,int h){
  if(!FaceVisible)return Rectangle.Empty;
  var r=front.box;
  return new Rectangle(r.X+r.Width/5,r.Y+r.Height/6,r.Width*3/5,r.Height*3/5);
 }
 void FindFace(byte[] a,int w,int h){
  if(front.busy||(DateTime.UtcNow-lastWeb).TotalMilliseconds<185)return;
  lastWeb=DateTime.UtcNow;
  var green=new byte[w*h];
  if(!front.Live&&brightness>0&&brightness<80&&front.scans%2==1){
   var lift=new byte[256];
   for(int i=0;i<256;i++)lift[i]=(byte)Math.Sqrt(i*255.0);
   for(int i=0;i<green.Length;i++)green[i]=lift[a[i*4+1]];
  }else for(int i=0;i<green.Length;i++)green[i]=a[i*4+1];
  front.Read(green,w,h);
 }
 void SeatFrame(DateTime now){
  if(seat!=null){
   int before=seat.poseChanges;seat.Read(depth);
   if(before!=seat.poseChanges&&!pinned){
    ResetPriority();
    if(CardActive)LeaveObject();
    ClearPhone();hits=0;prior=Rectangle.Empty;ResetSmall();nearUntil=handTime=DateTime.MinValue;
    scene=previousScene=null;sceneTime=DateTime.MinValue;
   }
  }
  Body b=null;
  if(br!=null)try{
   using(var frame=br.AcquireLatestFrame()){
    if(frame!=null){
     frame.GetAndRefreshBodyData(bodies);
     foreach(var q in bodies)if(q!=null&&q.IsTracked&&q.Joints[JointType.Head].TrackingState==TrackingState.Tracked){
      if(b==null||q.TrackingId==person)b=q;
     }
    }
   }
  }catch{}
  if(FromColor){
   if(seat.measured!=depthSeen){
    depthSeen=seat.measured;x=seat.x;y=seat.y;
    Project(sensor.CoordinateMapper.MapDepthPointToCameraSpace(new DepthSpacePoint{X=x,Y=y},(ushort)seat.z));
    if(valid){
     if(FastStream&&Calibrated&&!learning){
      fastCount=(now-lastFast).TotalMilliseconds<440?fastCount+1:1;lastFast=now;
      if(fastCount>=3)fastDepth=true;
     }
     lastBody=now;seatHits++;source="Kinect face depth";}
   }
  }else if(b!=null&&(seat==null||seat.face.count<2)){
   var p=b.Joints[JointType.Head].Position;
   var pt=sensor.CoordinateMapper.MapCameraPointToDepthSpace(p);
   if(pt.X>=0&&pt.X<512&&pt.Y>=0&&pt.Y<424){
    x=(int)pt.X;y=(int)pt.Y;
    int mm=Curve.Sample(depth,x,y);
    if(mm>=500&&Math.Abs(p.Z*1000-mm)<225){
     Project(sensor.CoordinateMapper.MapDepthPointToCameraSpace(new DepthSpacePoint{X=x,Y=y},(ushort)mm));
     if(valid){lastBody=now;bodyHits++;source="Kinect body depth";}
    }
   }
  }
  if(b!=null){person=b.TrackingId;if(valid)CheckHands(b);}
  if(valid&&FromColor&&seat.nearer&&seat.foregroundIndex>=0&&(now-handTime).TotalMilliseconds>190){
   int i=seat.foregroundIndex;
   if(depth[i]>=500&&depth[i]<seat.z-85){
    var fg=sensor.CoordinateMapper.MapDepthPointToCameraSpace(new DepthSpacePoint{X=i%512,Y=i/512},depth[i]);
    UpdateDistance(Axis(new[]{(int)(fg.X*1000),(int)(fg.Y*1000),(int)(fg.Z*1000)}));
   }
  }
 }
 void TickFrame(){

  var now=DateTime.UtcNow;
  if(dr!=null){
   try{
    using(var f=dr.AcquireLatestFrame()){
     if(f!=null){
      f.CopyFrameDataToArray(depth);MarkDepth(now);depthFrames++;
      if(!preview.Checked)DrawDepth();
      if(Head)SeatFrame(now);
      else{
       x=clickX;y=clickY;int mm=Curve.Sample(depth,x,y);
       if(mm==0)Measure(0);else Project(sensor.CoordinateMapper.MapDepthPointToCameraSpace(new DepthSpacePoint{X=x,Y=y},(ushort)mm));
       source="Kinect point depth";
      }
     }
    }
   }catch{goodSince=DateTime.MinValue;Measure(0);}
  }
  if((now-lastFrame).TotalMilliseconds>500){goodSince=DateTime.MinValue;Measure(0);}
  if(Head&&(now-lastBody).TotalMilliseconds>490)Measure(0);
  if(!valid)source=FaceVisible?"Webcam face":goodSince==DateTime.MinValue?"Depth unavailable":"No target";
  signal.Text=valid?source+"   |   "+(xyz[2]/1000.0).ToString("0.00")+" m at sensor":source;
  if(!active){UpdateUI();return;}
  try{Follow(false);}catch(Exception){CancelScan();status.Text="Holding manual focus. Click Retry to reopen the camera.";}
  if(NeedsVideo)status.Text=feedMessage;
  UpdateUI();if(!preview.Checked)view.Invalidate();
 }
}
