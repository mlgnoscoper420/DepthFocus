using System;
using System.Drawing;
partial class Studio {
 byte[] scene,previousScene;
 DateTime sceneTime,nearUntil;
 void ObserveScene(byte[] pixels){
  var now=DateTime.UtcNow;
  if(scene==null||scene.Length!=pixels.Length){
   previousScene=null;scene=pixels;sceneTime=now;ClearEvidence();return;
  }
  if(NearObject)nearUntil=now.AddMilliseconds(480);
  if(previousScene==null&&(now-sceneTime).TotalMilliseconds>=260)previousScene=scene;
  if(CardActive||pinned||now<sceneFreeze)return;
  if((now-sceneTime).TotalSeconds<(palm.Confirmed?7:3.5)&&(now<nearUntil||FreshHand(pixels,640,pixels.Length/2560)||
     (proof>0||hits>0||smallHits>0||phoneHits>0)&&(now-proofTime).TotalMilliseconds<720))return;
  if((now-sceneTime).TotalMilliseconds>=650){previousScene=scene;scene=pixels;sceneTime=now;}
 }
 static bool Presented(byte[] a,byte[] background,int w,int h,Rectangle r,bool near=false,double evidence=1){
  if(background==null||background.Length!=a.Length||Math.Min(r.Width,r.Height)<w*(near?.092:.104))return false;
  int detailed=0,changed=0;
  for(int q=0;q<4;q++){
   int x0=r.Left+r.Width*(1+4*(q%2))/10,y0=r.Top+r.Height*(1+4*(q/2))/10;
   int n=0,edges=0,motion=0;
   for(int y=y0;y<y0+r.Height*.4;y+=2)for(int x=x0;x<x0+r.Width*.4;x+=2){
    int i=4*(y*w+x)+1;
    if(Math.Abs(a[i]-a[i+8])+Math.Abs(a[i]-a[i+w*8])>(near?15:34))edges++;
    if(Math.Abs(a[i]-background[i])>(near?19:27))motion++;
    n++;
   }
   if(edges>n*.075*evidence)detailed++;
   if(motion>n*.34*evidence)changed++;
  }
  return near?detailed>=2&&changed>=2:detailed>=3&&changed>=3;
 }
 void TestPresentation(){
  var bg=new byte[640*360*4];var shown=new byte[bg.Length];
  for(int y=0;y<360;y++)for(int x=0;x<640;x++){
   int k=(y*640+x)*4+1;
   bg[k]=shown[k]=(byte)(x>510?245:24);
   if(x>=64&&x<204&&y>=80&&y<272)shown[k]=(byte)(x<76||x>=192||y<92||y>=260?185:65+(x/5+y/7)%2*115);
  }
  var old=inhibit;inhibit=DateTime.MinValue;
  var previousBody=lastBody;var previousAnchor=anchor;
  ResetPriority();lastBody=DateTime.MinValue;anchor=current;
  scene=previousScene=bg;sceneTime=DateTime.UtcNow;sceneFreeze=sceneTime.AddSeconds(2);
  for(int i=0;i<5;i++){
   nextDetect=DateTime.MinValue;DetectObject(shown,640,360,Rectangle.Empty);
   if(CardActive||hits!=0||personReady)throw new Exception("Object before person");
  }
  var t=DateTime.UtcNow;lastBody=t;anchor=null;
  if(PersonFirst(t))throw new Exception("No lens target");
  anchor=current;
  if(PersonFirst(t))throw new Exception("No settling interval");
  personSince=t.AddSeconds(-2);scanList=new[]{current};
  if(PersonFirst(t))throw new Exception("Interrupted face scan");
  scanList=null;
  var stamp=front.seen;front.seen=DateTime.MinValue;
  if(!PersonFirst(t))throw new Exception("Kinect-only person missed");
  front.seen=stamp;
  for(int i=0;i<5;i++){
   nextDetect=DateTime.MinValue;DetectObject(bg,640,360,Rectangle.Empty);
   if(CardActive)throw new Exception("Backlight selected");
  }
  for(int i=0;i<6;i++){
   nextDetect=DateTime.MinValue;DetectObject(shown,640,360,Rectangle.Empty);
   if(CardActive||hits!=0)throw new Exception("Unattended card stole focus");
  }
  var handBox=new Rectangle(157,231,60,60);
  palm.Observe(handBox,DateTime.UtcNow.AddMilliseconds(-300));
  if(palm.Confirmed)throw new Exception("Single hand observation");
  palm.Observe(handBox,DateTime.UtcNow);
  if(Held(new Rectangle(430,90,90,110))||Held(handBox))throw new Exception("Distant target or palm selected");
  SetAutoObjects(false);personSince=DateTime.UtcNow.AddSeconds(-2);
  for(int i=0;i<6;i++){
   nextDetect=DateTime.MinValue;DetectObject(shown,640,360,Rectangle.Empty);
   if(CardActive||hits!=0)throw new Exception("Manual only mode");
  }
  SetAutoObjects(true);personSince=DateTime.UtcNow.AddSeconds(-2);
  lastBody=lastFrame=DateTime.UtcNow;
  for(int i=0;i<6;i++){
   nextDetect=DateTime.MinValue;DetectObject(shown,640,360,Rectangle.Empty);
  }
  if(!CardActive||!card.Contains(134,176))throw new Exception("Backlit handoff "+card+" hits "+hits+" "+valid+" "+Stable+" "+Calibrated);
  if(signature==null)throw new Exception("Missing acquisition template");
  // Keep the printed pattern in view but withdraw the hand.
  palm.Stop();palm=new Palm();
  nextDetect=DateTime.MinValue;lastCard=DateTime.UtcNow.AddSeconds(-1);
  lastGrip=DateTime.UtcNow.AddMilliseconds(-1400);
  var originalGrip=lastGrip;
  DetectObject(shown,640,360,Rectangle.Empty);
  if(!CardActive||lastGrip!=originalGrip||(DateTime.UtcNow-lastCard).TotalMilliseconds>300)throw new Exception("Hand dropout lost card or extended deadline");
  nextDetect=DateTime.MinValue;
  lastGrip=DateTime.UtcNow.AddMilliseconds(-GripLimit-1);
  DetectObject(shown,640,360,Rectangle.Empty);
  if(CardActive||personReady||personSince!=DateTime.MinValue)throw new Exception("Backlit release");
  palm.Stop();palm=new Palm();anchor=previousAnchor;lastBody=previousBody;
  sceneFreeze=nextDetect=DateTime.MinValue;inhibit=old;scene=previousScene=null;
 }
 void TestSmallRetention(byte[] bg,int w,int h){
  var item=new byte[bg.Length];var moved=new byte[bg.Length];
  for(int y=173;y<187;y++)for(int x=300;x<340;x++){
   int k=(y*w+x)*4+2;
   item[k]=(byte)(x<309?215:100);moved[k+32]=(byte)(item[k]-15);
  }
  card=new Rectangle(304,164,32,32);smallTarget=CardActive=true;
  CaptureSignature(item,w,h);
  if(!Follow(moved,bg,w,h)||Math.Abs(card.X-312)>2||Follow(bg,bg,w,h))throw new Exception("USB motion or removal");
  ResetCard();
 }
 void SceneTests(){
  int w=640,h=360;var bg=new byte[w*h*4];var a=new byte[bg.Length];var r=new Rectangle(250,84,140,192);
  for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++)a[4*(y*w+x)+1]=185;
  if(Presented(a,bg,w,h,r))throw new Exception("plain door");
  for(int y=96;y<261;y++)for(int x=262;x<378;x++)a[4*(y*w+x)+1]=(byte)(65+(x/5+y/7)%2*127);
  if(PrintRegion(a,bg,w,h,Rectangle.Empty,Rectangle.Empty).IsEmpty||!PrintRegion(a,a,w,h,Rectangle.Empty,Rectangle.Empty).IsEmpty)throw new Exception("printed region");var box=FindCard(a,w,h,Rectangle.Empty,false,bg);
  card=r;CaptureSignature(a,w,h);
  if(!Follow(a,bg,w,h)||Follow(bg,bg,w,h))throw new Exception("template retention or release");
  ResetCard();
  TestSmallRetention(bg,w,h);
  if(box.IsEmpty||!Presented(a,bg,w,h,box)||Presented(a,a,w,h,box))throw new Exception("new versus stationary card");
 }
}
