using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Kinect;
partial class Studio {
 Rectangle card,prior;
 int hits,faceLens,focusSize,searchBase,scanIndex,scanWinner,scanFrame,holdMm;
 double scanBest,imageScore;
 int[] scanList;
 DateTime lastCard,handTime,holdTime,lastVerify;
 bool CardActive,cardDone;
 int handDistance;
 void CheckHands(Body b){
  foreach(var id in new[]{JointType.HandLeft,JointType.HandRight}){
   var j=b.Joints[id];var h=b.Joints[JointType.Head].Position;
   if(j.TrackingState!=TrackingState.Tracked||j.Position.Y<h.Y-.54||j.Position.Y>h.Y+.25)continue;
   var p=j.Position;int mm=Axis(new[]{(int)(p.X*1000),(int)(p.Y*1000),(int)(p.Z*1000)});
   if(mm>130&&mm<Axis(xyz)-55){UpdateDistance(mm);return;}
  }
 }
 bool Raised{get{return (DateTime.UtcNow-handTime).TotalSeconds<.55;}}
 void ResetCard(){ResetPriority();lastGrip=DateTime.MinValue;signature=null;visualTarget=false;ClearPhone();ResetSmall();objectMm=0;pinned=false;hits=0;card=prior=Rectangle.Empty;CardActive=false;cardDone=false;scanList=null;holdMm=0;lastCard=handTime=DateTime.MinValue;}
 // Look for four persistent, mostly straight contrast edges around a card.
 static Rectangle FindCard(byte[] a,int w,int h,Rectangle previous,bool raised,byte[] background=null,Func<Rectangle,bool> eligible=null){
  int W=w/2,H=h/2;
  if(W<80||H<70)return Rectangle.Empty;
  var col=new int[W*H];var row=new int[W*H];
  for(int j=1;j<H-1;j++)for(int i=1;i<W-1;i++){
   int k=j*W+i,p=(j*w+i)*8+1;
   col[k]=col[k-W]+(Math.Abs(a[p+8]-a[p-8])>32?1:0);
   row[k]=row[k-1]+(Math.Abs(a[p+w*8]-a[p-w*8])>32?1:0);
  }
  Rectangle best=Rectangle.Empty;double high=0;
  for(int sh=raised?23:32;sh<H*.89;sh+=Math.Max(2,sh/14))
  foreach(double shape in new[]{.72,1.40}){
   int sw=(int)(sh*shape);if(sw<22||sw>=W*.71)continue;
   int step=Math.Max(3,sh/16),pad=step+1;
   for(int top=pad+2;top+sh+pad<H-2;top+=step)
   for(int left=pad+2;left+sw+pad<W-2;left+=step){
    int l=0,r=0,t=0,b=0,baseIndex=top*W+left;
    for(int q=-pad;q<=pad;q++){
     int i=baseIndex+q,j=baseIndex+q*W;
     l=Math.Max(l,col[i+sh*W]-col[i]);r=Math.Max(r,col[i+sw+sh*W]-col[i+sw]);
     t=Math.Max(t,row[j+sw]-row[j]);b=Math.Max(b,row[j+sw+sh*W]-row[j+sh*W]);
    }
    if(Math.Min(l,r)<sh*.43||Math.Min(t,b)<sw*.43)continue;
    double strength=((double)(l+r)/sh+(double)(t+b)/sw)/4;
    if(strength<(raised?.60:.71))continue;
    var box=new Rectangle(left*2,top*2,sw*2,sh*2);
    if(eligible!=null&&!eligible(box))continue;
    if(background!=null&&!Presented(a,background,w,h,box,raised))continue;
    double rank=strength+.18*sh/H+(previous.IntersectsWith(box)?.09:0);
    if(rank>high){high=rank;best=box;}
   }
  }
  return best;
 }
 bool KeepManual(){
  if(demo)return true;
  if((DateTime.UtcNow-lastVerify).TotalMilliseconds<600)return true;
  lastVerify=DateTime.UtcNow;int v,m;
  try{if(lens.Get(6,out v,out m)!=0)throw new Exception();
   if((m&1)!=0||v!=current)return Write(current);
   lensError=false;
   return true;
  }catch{lensError=true;status.Text="Camera control unavailable. Check other camera apps.";return false;}
 }
}
partial class Studio {
 void CheckCard(){
  int w=640,h=360;
  var image=new byte[w*h*4];
  if(!FindCard(image,w,h,Rectangle.Empty,false).IsEmpty)throw new Exception("blank");
  for(int j=84;j<276;j++)for(int i=250;i<390;i++)image[(j*w+i)*4+1]=200;
  var rect=FindCard(image,w,h,Rectangle.Empty,false);
  if(!rect.Contains(320,180))throw new Exception("card");
 }
}


partial class Studio {
 bool pinned;
 Point patchCenter;
 int[] patch;
 int lost;
 DateTime inhibit;
 Rectangle lastFace;
 void PickObject(object sender,System.Windows.Forms.MouseEventArgs e){

  if(!preview.Checked){
   if(active&&Head)return;
   clickX=e.X;clickY=e.Y;target.SelectedIndex=1;ClearTarget();return;
  }
  if(!Head||!active||view.Image==null)return;
  if(e.Button==System.Windows.Forms.MouseButtons.Right){
   LeaveObject();ResetSmall();hits=0;prior=Rectangle.Empty;scene=previousScene=null;nearUntil=DateTime.MinValue;inhibit=DateTime.UtcNow.AddSeconds(3);return;
  }
  if(!valid||!Stable||!Calibrated){status.Text="Wait for calibrated Kinect depth before selecting an object.";return;}
  int w=view.Image.Width,h=view.Image.Height;
  double scale=Math.Min(view.Width/(double)w,view.Height/(double)h);
  int px=(int)((e.X-(view.Width-w*scale)/2)/scale),py=(int)((e.Y-(view.Height-h*scale)/2)/scale);
  if(px<24||px>=w-24||py<24||py>=h-24)return;
  CancelScan();ClearPhone();ResetSmall();patchCenter=new Point(px,py);pinned=true;patch=null;lost=0;
  EnterObject(new Rectangle(px-24,py-24,48,48));cardDone=false;scanList=null;
 }
 static int PatchError(byte[] a,int w,int px,int py,int[] pattern){
  int sum=0,i=0;for(int dy=-18;dy<=18;dy+=4)for(int dx=-18;dx<=18;dx+=4)
   sum+=Math.Abs(a[((py+dy)*w+px+dx)*4+1]-pattern[i++]);
  return sum;
 }
 void TrackPatch(byte[] a,int w,int h){
  int px=patchCenter.X,py=patchCenter.Y;
  if(px<23||py<23||px>=w-23||py>=h-23){LeaveObject();return;}
  if(patch==null){
   patch=new int[100];int i=0;
   for(int dy=-18;dy<=18;dy+=4)for(int dx=-18;dx<=18;dx+=4)patch[i++]=a[((py+dy)*w+px+dx)*4+1];
  }
  int best=int.MaxValue;
  for(int dy=-24;dy<=24;dy+=2)for(int dx=-24;dx<=24;dx+=2){
   if(px+dx<24||py+dy<24||px+dx>=w-24||py+dy>=h-24)continue;
   int score=PatchError(a,w,px+dx,py+dy,patch)+3*(Math.Abs(dx)+Math.Abs(dy));
   if(score<best){best=score;patchCenter=new Point(px+dx,py+dy);}
  }
  if(best>3800){patchCenter=new Point(px,py);if(++lost>=6)LeaveObject();return;}
  lost=0;card=new Rectangle(patchCenter.X-24,patchCenter.Y-24,48,48);lastCard=DateTime.UtcNow;
 }
 void EnterObject(Rectangle box){
  if(!CardActive){
   lastGrip=palm.LastSeen;visualTarget=true;objectRetry=DateTime.MinValue;CancelScan();objectMm=0;faceLens=current;CardActive=true;cardDone=false;focusSize=box.Height;RestartSample();
  }
  if(!pinned&&!smallTarget&&!phone&&!card.IsEmpty&&Continuous(card,box)){
   // Internal print can alternate between tall and wide edge clusters.
   int size=Math.Max(box.Width,box.Height),old=Math.Max(card.Width,card.Height);
   if(Math.Abs(size-old)<old*.28){
    int x=(card.X+box.X+(box.Width-card.Width)/2)/2;
    int y=(card.Y+box.Y+(box.Height-card.Height)/2)/2;
    if(x>=0&&y>=0&&x+card.Width<=640&&y+card.Height<=(previousScene==null?360:previousScene.Length/2560))
     box=new Rectangle(x,y,card.Width,card.Height);
   }
  }
  if(scanList!=null&&!Continuous(scanBox,box)){CancelScan();objectSteady=DateTime.UtcNow;}
  if(Math.Abs(box.Height-focusSize)>focusSize*.34){focusSize=box.Height;cardDone=false;CancelScan();}
  card=box;lastCard=DateTime.UtcNow;
 }
 void LeaveObject(){
  if(!CardActive)return;
  int back=faceLens;
  sceneFreeze=DateTime.UtcNow.AddMilliseconds(650);
  inhibit=DateTime.UtcNow.AddMilliseconds(phone?1450:480);
  ResetCard();anchor=null;RestartSample();if(active&&valid&&Stable&&current!=back)Write(back);
 }
 // A second edge search is made on a small rotated copy to tolerate handheld tilt.
 static Rectangle TiltSearch(byte[] src,int w,int h,double angle, bool foreground){
  double c=Math.Cos(angle),s=Math.Sin(angle);int W=w/2,H=h/2;
  var buf=new byte[W*H*4];
  for(int j=0;j<H;j++)for(int i=0;i<W;i++){
   int dx=2*i-w/2,dy=2*j-h/2;
   int u=(int)(dx*c-dy*s+w/2),v=(int)(dx*s+dy*c+h/2);
   if(u>=0&&v>=0&&u<w&&v<h)buf[(j*W+i)*4+1]=src[(v*w+u)*4+1];
  }
  var r=FindCard(buf,W,H,Rectangle.Empty,foreground);
  if(r.IsEmpty)return r;
  int ox=r.Left*2+r.Width-w/2,oy=r.Top*2+r.Height-h/2;
  var result=new Rectangle((int)(ox*c-oy*s+w/2)-r.Width,(int)(ox*s+oy*c+h/2)-r.Height,r.Width*2,r.Height*2);
  result.Intersect(new Rectangle(0,0,w,h));return result;
 }
 static double Sharpness(byte[] a,int w,int h,Rectangle roi){
  double score=Detail(a,w,h,roi);
  return score*score;
 } 
 static bool OverlapsFace(Rectangle candidate,Rectangle face){
  var overlap=Rectangle.Intersect(candidate,face);
  return !overlap.IsEmpty&&overlap.Width*overlap.Height>.25*candidate.Width*candidate.Height;
 }
 void InspectCard(byte[] a,int w,int h,Bitmap image){
  if(Head){FindFace(a,w,h);if(front.Live&&!CardActive)eyes.Update(a,w,h,front.box,quiet);}
  var face=FaceBox(w,h);
  if(!face.IsEmpty)lastFace=face;
  if(pinned){ClearPhone();TrackPatch(a,w,h);}
  else if(Head)DetectObject(a,w,h,face);
  Rectangle roi=CardActive?card:face;
  if(roi.IsEmpty)roi=new Rectangle(w*3/8,h*3/8,w/4,h/4);
  if(phone)roi.Inflate(8,8);
  else if(CardActive&&!pinned)roi.Inflate(-roi.Width/10,-roi.Height/10);
  // Only compute high-resolution detail when a scan or lock monitor needs it.
  var watch=CardActive?itemWatch:portraitWatch;
  bool monitor=CardActive?cardDone:Head&&refine.Checked&&closeLockMm>0;
  bool scoreNeeded=scanList!=null||monitor&&DateTime.UtcNow>=watch.next;
  imageScore=valid&&Stable&&scoreNeeded?MeasureDetail(roi,w,h):double.NaN;
  if(roomScan&&scanList!=null&&!CardActive){
   
   roomScore=RoomDetail(a,w,h,front.box);
  }
  if(image==null||!Head||!CardActive&&face.IsEmpty)return;
  using(var g=Graphics.FromImage(image))using(var pen=new Pen(CardActive?Color.Gold:Color.LimeGreen,2)){
   g.DrawRectangle(pen,CardActive?card:face);
  }
 }
 int objectMm;
 DateTime objectSteady,objectRetry;
 bool HandleCard(){
  if(!CardActive)return false;
  var age=(DateTime.UtcNow-lastCard).TotalMilliseconds;
  if(age>(phone?650:680)||!pinned&&lastGrip!=DateTime.MinValue&&(DateTime.UtcNow-lastGrip).TotalMilliseconds>GripLimit){LeaveObject();return true;}
  if(!ObjectReady||!Calibrated||!valid||!Stable){
   CancelScan();objectMm=0;cardDone=false;
   if(!pinned)LeaveObject();
   status.Text="Waiting for a Kinect-tracked hand. Focus held.";return true;
  }
  int distanceHint=Raised?handDistance:objectMm>0?objectMm:(int)z;
  if(objectMm==0||Math.Abs(distanceHint-objectMm)>(cardDone?55:95)){
   CancelScan();objectMm=distanceHint;objectSteady=DateTime.UtcNow;cardDone=false;
   objectRetry=DateTime.MinValue;
  }
  if((DateTime.UtcNow-objectSteady).TotalMilliseconds<180){
   status.Text="Waiting for the object to settle.";return true;
  }
  if(age<300&&cardDone&&LostDetail(true))cardDone=false;
  if(Head&&DateTime.UtcNow<objectRetry){status.Text="Low object detail. Holding focus before retrying.";return true;}
  if(age<(phone?350:360)&&!cardDone){
   int prediction=curve.At(objectMm,min,max,step);
   if(scanList==null&&current!=prediction&&!Write(prediction))return true;
   cardDone=Scan(true);
   if(Head&&cardDone&&scanBest<2){if(!pinned){LeaveObject();return true;}cardDone=false;objectRetry=DateTime.UtcNow.AddSeconds(4);}
  }
  signal.Text=Raised?"Kinect foreground | "+objectMm+" mm":"Kinect + webcam detail";
  status.Text=cardDone?"Object focus locked. Right-click the preview to release.":"Checking object sharpness. Hold still briefly.";
  tip.Text="Yellow follows the object. Lower the object or right-click to return to your face.";return true;
 }
}

partial class Studio {
 void ExtraTests(){PhoneTests();
  var model=new Palm();try{model.Detect(new byte[640*360*4],640,360);}finally{model.Stop();}
  if(Continuous(new Rectangle(20,20,36,36),new Rectangle(100,20,36,36)))throw new Exception("target jump");
  var savedInhibit=inhibit;CardActive=phone=true;faceLens=current;LeaveObject();
  if(inhibit<=DateTime.UtcNow.AddMilliseconds(1200)||phone||CardActive)throw new Exception("phone release guard");
  inhibit=savedInhibit;
  var testBox=new Rectangle(100,100,80,100);
  if(!OverlapsFace(testBox,testBox)||OverlapsFace(testBox,new Rectangle(200,100,80,100)))throw new Exception("face overlap");
  PrecisionTests();PortraitTests();RoomTests();CheckSensitivity();SceneTests();SmallTests();FrameTests();
  var a=new byte[640*360*4];
  for(int y=80;y<290;y++)for(int x=240;x<390;x++)a[(y*640+x)*4+1]=(byte)((x+y)%2==0?190:110);
  if(Sharpness(a,640,360,new Rectangle(260,120,90,90))>0)throw new Exception("pixel checker aliasing");
  var pat=new int[100];for(int i=0;i<100;i++)pat[i]=190;
  if(PatchError(a,640,320,180,pat)!=0)throw new Exception("patch");
  int old=current;valid=true;lastFrame=DateTime.UtcNow;goodSince=lastFrame.AddSeconds(-10);active=true;automatic=false;EnterObject(new Rectangle(250,100,120,168));
  if(!CardActive)throw new Exception("handoff");current=55;LeaveObject();
  if(CardActive||current!=old||automatic)throw new Exception("return");
  previousScene=new byte[a.Length];
  SetSensitivity(0);
  for(int j=0;j<4;j++)CheckSmall(a,640,360,Rectangle.Empty,true,previousScene);
  if(CardActive)throw new Exception("strict mode switched early");
  CheckSmall(a,640,360,Rectangle.Empty,true,previousScene);
  if(!CardActive)throw new Exception("strict mode missed");
  LeaveObject();SetSensitivity(100);
  CheckSmall(a,640,360,Rectangle.Empty,true,previousScene);
  if(CardActive)throw new Exception("single frame lock");
  CheckSmall(a,640,360,Rectangle.Empty,true,previousScene);
  if(!CardActive)throw new Exception("quick mode missed");
  LeaveObject();SetSensitivity(50);
  for(int j=0;j<3;j++)CheckSmall(a,640,360,Rectangle.Empty,true,previousScene);
  if(!smallTarget||!CardActive)throw new Exception("automatic small object");
  current=55;nearUntil=DateTime.UtcNow.AddSeconds(-2);
  CheckSmall(a,640,360,Rectangle.Empty,false,previousScene);
  if(!CardActive||current!=55)throw new Exception("brief sensor dropout");
  lastFrame=DateTime.UtcNow; // Simulate a current depth frame at release even on slow test machines.
  CheckSmall(previousScene,640,360,Rectangle.Empty,false,previousScene);
  if(CardActive||smallTarget||current!=old||automatic)throw new Exception("small release");
  goodSince=lastFrame=DateTime.MinValue;
  Restore();
 }
}
