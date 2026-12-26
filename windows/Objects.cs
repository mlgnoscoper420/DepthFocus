using System;
using System.Drawing;
partial class Studio{
 DateTime nextDetect,proofTime,sceneFreeze,faceAt;
 Rectangle detailBox,rememberFace;
 int proof;
 bool visualTarget;
 const int GripLimit=2200;
 DateTime lastGrip;
 bool automaticObjects=true;
 public void SetAutoObjects(bool on){
  automaticObjects=on;
  if(!on&&CardActive&&!pinned)LeaveObject();
  ResetPriority();
 }

 // Every automatic target needs a spatially related, repeatedly detected
 // hand. A nearer depth sample alone cannot identify a webcam region.
 bool Held(Rectangle box){
  Rectangle hand=palm.Area;
  if(!palm.Confirmed||box.IsEmpty||hand.IsEmpty)return false;
  var center=new Point(box.X+box.Width/2,box.Y+box.Height/2);
  if(hand.Contains(center))return false;
  var reach=hand;int margin=Math.Max(22,hand.Width*3/4);
  reach.Inflate(margin,margin);
  if(!reach.IntersectsWith(box))return false;
  if((DateTime.UtcNow-faceAt).TotalMilliseconds<2400&&OverlapsFace(box,rememberFace))return false;
  return true;
 }
 bool FreshHand(byte[] pixels,int w,int h){
  var r=palm.Area;
  if(r.IsEmpty||previousScene==null||pixels.Length!=previousScene.Length)return false;
  r.Intersect(new Rectangle(0,0,w,h));
  int total=0,change=0;
  for(int y=r.Top;y<r.Bottom;y+=3)for(int x=r.Left;x<r.Right;x+=3){
   int i=(y*w+x)*4;total++;
   if(Delta(pixels,i,previousScene,i)>14)change++;
  }
  return total>12&&change>total*.22;
 }
 byte[] boosted,boostedScene,referenceSource;
 int boostAmount;
 bool ObjectReady{get{return Raised||visualTarget;}}
 void ClearEvidence(){
  proof=0;detailBox=Rectangle.Empty;phoneHits=hits=smallHits=0;
  phonePrior=prior=smallPrior=Rectangle.Empty;proofTime=DateTime.MinValue;
 }
 void UpdateDistance(int distance){
  if(distance<130||distance>=Axis(xyz)-55)return;
  handDistance=Raised&&Math.Abs(handDistance-distance)<125?(3*handDistance+distance)/4:distance;
  handTime=DateTime.UtcNow;
 }
 // Sample new edge energy before running the more expensive shape checks.
 Rectangle DetailCandidate(byte[] a,byte[] bg,int h,Rectangle exclude,bool near){
  var output=new int[4];
  var args=new[]{exclude.X,exclude.Y,exclude.Width,exclude.Height,detailBox.X+18,detailBox.Y+18,
   (int)Math.Round(20*Evidence),near?1:0};
  if(Native.df_object(a,bg,a.Length,h,args,output)==0)return Rectangle.Empty;
  return new Rectangle(output[0],output[1],output[2],output[3]);
 }
 // Wait for a lens position selected from fresh Kinect head depth.
 DateTime personSince;
 bool personReady;
 void ResetPriority(){
  personReady=false;personSince=DateTime.MinValue;ClearEvidence();
 }
 bool PersonFirst(DateTime now){
  if(!Head||!active||!valid||!Stable||learning||!Calibrated||
     (now-lastBody).TotalMilliseconds>490||lensError||automatic||PendingLight){
   ResetPriority();return false;
  }
  if(CardActive)return true;
  bool portrait=closeLockMm>0&&current==closeLens;
  bool positioned=portrait||anchor.HasValue&&current==anchor.Value;
  // Once the first focus has settled, a periodic eye check must not
  // prevent a confirmed presentation. EnterObject cancels the face probe.
  if(personReady)return true;
  if(scanList!=null||!positioned){ClearEvidence();return false;}
  if(personSince==DateTime.MinValue)personSince=now;
  if(!personReady)personReady=(now-personSince).TotalMilliseconds>=(portrait?450:1200);
  return personReady;
 }
 void DetectObject(byte[] pixels,int w,int h,Rectangle face){
  var now=DateTime.UtcNow;
  if(w!=640||h<160||h>640)return;
  if(FaceVisible){faceAt=now;rememberFace=front.box;}
  if(!CardActive&&(now-proofTime).TotalMilliseconds>720)ClearEvidence();
  ObserveScene(pixels);
  bool readyForObjects=PersonFirst(now);
  // Locate hands during initial focusing so the item isn't learned as room.
  if(!automaticObjects||now<inhibit)return;
  if(!demo&&valid&&Calibrated&&!learning)
   palm.Update(pixels,w,h,CardActive||proof>0||NearObject||!palm.Area.IsEmpty&&FreshHand(pixels,w,h));
  if(!readyForObjects)return;
  if(now<nextDetect||previousScene==null)return;
  bool hand=FreshHand(pixels,w,h);
  if(!CardActive&&(!palm.Confirmed||!hand)){
   ClearEvidence();return;
  }
  bool hint=Raised||hand;
  nextDetect=now.AddMilliseconds(hint||CardActive||proof>0?84:245);
  var exclude=(now-faceAt).TotalMilliseconds<2600?rememberFace:face;
  if(!exclude.IsEmpty){exclude.Inflate(exclude.Width/5,exclude.Height/5);exclude.Y-=exclude.Height/8;}
  var a=pixels;var bg=previousScene;
  if(referenceSource!=bg){
   referenceSource=bg;boostAmount=brightness>0&&brightness<105?60:0;
   if(boostAmount!=0){
    if(boostedScene==null||boostedScene.Length!=bg.Length){boostedScene=new byte[bg.Length];boosted=new byte[bg.Length];}
    Native.df_preview(bg,boostedScene,bg.Length,boostAmount);
   }
  }
  if(boostAmount!=0){Native.df_preview(pixels,boosted,pixels.Length,boostAmount);a=boosted;bg=boostedScene;}
  if(CardActive){
   bool grip=Held(card);
   if(grip)lastGrip=palm.LastSeen;
   if((now-lastGrip).TotalMilliseconds>GripLimit){LeaveObject();return;}
   // During a hand dropout, only the original template can refresh the
   // target. Never run a new shape search or refresh the hand deadline.
   if(Follow(a,bg,w,h)||!grip)return;
  }
  try{SearchHeld(a,bg,w,h,hand,hint,exclude,now);}
  finally{
   if(CardActive&&(signature==null||sampleBox.Size!=card.Size))CaptureSignature(a,w,h);
  }
 }
 void SearchHeld(byte[] a,byte[] bg,int w,int h,bool hand,bool hint,Rectangle exclude,DateTime now){
  var detail=hint?DetailCandidate(a,bg,h,exclude,hint):Rectangle.Empty;
  if(!detail.IsEmpty){
   var nearby=detailBox;nearby.Inflate(15,15);
   proof=!detailBox.IsEmpty&&nearby.IntersectsWith(detail)&&(now-proofTime).TotalMilliseconds<=600?Math.Min(10,proof+1):1;
   detailBox=detail;proofTime=now;
  }
  var reference=IgnoreUprights(a,bg,w,h);
  if(!CardActive&&hand&&Raised&&phoneHits==0&&hits==0){
   var zone=HandZone(palm.Area);
   var compact=ShortItem(a,reference,w,h,zone,FaceVisible?front.box:Rectangle.Empty,smallPrior);
   if(!compact.IsEmpty){
    CheckSmall(a,w,h,FaceVisible?front.box:Rectangle.Empty,true,reference,detail,true,compact);
    if(smallHits>0)return;
   }
  }
  if(!CheckPhone(a,reference,w,h,hint)){
   if(!CardActive||!smallTarget){
    var box=FindCard(a,w,h,prior,hint,reference,Held);
    if(!box.IsEmpty&&!Presented(a,reference,w,h,box,hint||CardActive,Evidence))box=Rectangle.Empty;
    if(box.IsEmpty&&hint&&smallHits==0){
     double tilt=(rendered%4==0?1:-1)*(rendered%8<4?.12:.24);
     box=TiltSearch(a,w,h,tilt,true);
    }
    bool ok=!box.IsEmpty&&(!CardActive||Continuous(card,box))&&Presented(a,reference,w,h,box,hint||CardActive,Evidence);
    if(!ok&&hand&&Raised&&proof>=3&&smallHits==0){
     box=PrintRegion(a,reference,w,h,exclude,CardActive?card:prior,Evidence);
     ok=!box.IsEmpty&&detail.IntersectsWith(box)&&HandZone(palm.Area).IntersectsWith(box);
    }
    if(ok&&!Held(box))ok=false;
    if(ok&&CardActive&&!Continuous(card,box))ok=false;
    if(ok&&!CardActive&&OverlapsFace(box,exclude)&&(!hand||!HandZone(palm.Area).IntersectsWith(box)))ok=false;
    if(ok){
     hits=Continuous(prior,box)&&Math.Abs(prior.Height-box.Height)<box.Height*.45?Math.Min(hits+3,12):2;
     prior=box;proofTime=now;
     if(hits>=Math.Max(8,CardThreshold(hint))||CardActive)EnterObject(box);
     return;
    }else hits=Math.Max(0,hits-2);
   }
   if((!CardActive||smallTarget)&&(hint||smallTarget)){
    CheckSmall(a,w,h,hand&&!FaceVisible?Rectangle.Empty:exclude,true,reference,detail,hand||Raised);
   }
  }
 }
 // Track an immutable template on the detector image. Mean subtraction
 // tolerates changes in exposure. Require contrast and a changed background.
 int[] signature;
 Rectangle sampleBox;
 int templateChannel;
 void CaptureSignature(byte[] a,int w,int h){
  if(card.Width<24||card.Height<24||card.Left<0||card.Top<0||card.Right>w||card.Bottom>h)return;
  int dx=card.Width/12,dy=card.Height/12;
  int cx=card.X+card.Width/2,cy=card.Y+card.Height/2;
  sampleBox=card;signature=new int[121];
  int best=-1;var values=new int[121];
  foreach(int channel in new[]{1,0,2}){
   int n=0,sum=0,squares=0;
   for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++){
    int v=a[((cy+j*dy)*w+cx+i*dx)*4+channel];
    values[n++]=v;sum+=v;squares+=v*v;
   }
   int variance=n*squares-sum*sum;
   if(variance>best){best=variance;templateChannel=channel;Array.Copy(values,signature,n);}
  }
 }
 bool Follow(byte[] a,byte[] bg,int w,int h){
  if(card.Width<24||card.Height<24)return false;
  int dx=Math.Max(2,card.Width/12),dy=Math.Max(2,card.Height/12);
  int cx=card.X+card.Width/2,cy=card.Y+card.Height/2;
  if(signature==null||sampleBox.Size!=card.Size){
   if(Held(card))CaptureSignature(a,w,h);
   return false;
  }
  double high=.76;Point move=Point.Empty;
  for(int y=-18;y<=18;y+=2)for(int x=-18;x<=18;x+=2){
   if(card.Left+x<0||card.Top+y<0||card.Right+x>w||card.Bottom+y>h)continue;
   int n=0,s=0,t=0,ss=0,tt=0,st=0,fresh=0;
   for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++){
    int p=((cy+y+j*dy)*w+cx+x+i*dx)*4+templateChannel;
    int u=a[p],v=signature[n++];s+=u;t+=v;ss+=u*u;tt+=v*v;st+=u*v;
    if(Math.Abs(u-bg[p])>20)fresh++;
   }
   if(fresh<16||ss*n-s*s<n*n*80||tt*n-t*t<n*n*80)continue;
   double score=(st*n-s*t)/Math.Sqrt((double)(ss*n-s*s)*(tt*n-t*t))-.002*(Math.Abs(x)+Math.Abs(y));
   if(score>high){high=score;move=new Point(x,y);}
  }
  if(high<=.76)return false;
  var next=card;next.Offset(move);
  if(!Held(next)&&(!Continuous(sampleBox,next)||((DateTime.UtcNow-faceAt).TotalMilliseconds<1200&&OverlapsFace(next,rememberFace))))return false;
  if(Held(next))sampleBox=next;
  EnterObject(next);
  if(phone){phonePrior=next;phoneSeen=lastCard;}
  if(smallTarget)smallPrior=next;else prior=next;
  return true;
 }
}
