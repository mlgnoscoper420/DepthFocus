using System;
using System.Drawing;

partial class Studio {
 bool closeView,closeScan;
 bool DeskPriority{get{return Head&&valid&&IsClose(z,closeView)&&FaceVisible;}}
 int closeLockMm,closeLens;
 DateTime driftSince;
 static bool IsClose(double mm,bool previous){
  return mm>0&&mm<=(previous?1320:1200);
 }
 void ClearPortrait(){
  reviewAt=DateTime.MaxValue;reviewDelay=45;bypassModel=driveModel=false;
  closeView=closeScan=false;closeLockMm=0;driftSince=DateTime.MinValue;
 }
 // The Windows face detector gives a face rectangle, not eye landmarks.
 // Score the estimated eye band more heavily. Suppress fine sensor noise
 // with a three-row/column gradient measured on luminance.
 static int Luma(byte[] p,int k){return (p[k]+2*p[k+1]+p[k+2])>>2;}
 static double FacialDetail(byte[] a,int w,int h,Rectangle face){
  var r=new Rectangle(face.X+face.Width/7,face.Y+face.Height/6,
   face.Width*5/7,face.Height*2/3);
  r.Intersect(new Rectangle(2,2,w-4,h-4));
  double sum=0,total=0;int stride=w*4;
  for(int y=r.Top;y<r.Bottom;y++){
   int weight=(y>=face.Y+face.Height/4&&y<face.Y+face.Height/2)?5:1;
   for(int x=r.Left;x<r.Right;x++){
    int k=y*stride+4*x;
    int tl=Luma(a,k-stride-4),tr=Luma(a,k-stride+4),bl=Luma(a,k+stride-4),br=Luma(a,k+stride+4);
    int gx=tr+br-tl-bl+2*(Luma(a,k+4)-Luma(a,k-4));
    int gy=bl+br-tl-tr+2*(Luma(a,k+stride)-Luma(a,k-stride));
    double energy=(gx*gx+gy*gy)/16.0;
    sum+=weight*Math.Min(6400,Math.Max(0,energy-36));total+=weight;
   }
  }
  return sum/Math.Max(1,total);
 }
 static int SelectPortrait(double[] face,double[] background,int count){
  int best=0;
  for(int i=1;i<count;i++)if(face[i]>face[best])best=i;
  if(face[best]<2)return 0;
  int choice=best;
  for(int i=0;i<count;i++){
   if(face[i]<face[best]*.98)continue;
   if(background[i]<background[choice]-.075)choice=i;
  }
  return choice;
 }
 bool HoldPortrait(DateTime now){
  if(closeLockMm==0)return false;
  double change=Math.Abs(z-closeLockMm);
  if(change<25)driftSince=DateTime.MinValue;
  else{
   if(driftSince==DateTime.MinValue)driftSince=now;
   if(change>=65||(now-driftSince).TotalMilliseconds>=220){
    reviewDelay=45;reviewAt=DateTime.MaxValue;closeLockMm=0;driftSince=DateTime.MinValue;anchor=null;return false;
   }
  }
  if(current!=closeLens)Write(closeLens);
  tip.Text="CPU model | "+peaks.Count+" distance bands learned. "+(passive?"Kinect prediction. Monitoring sharpness.":usedModel?"Prediction verified.":"Monitoring live sharpness.");
  if(active)status.Text=eyes.At(front.box)!=null?"Kinect | Monitoring eye detail. Focus held.":"Kinect | Face focus held.";
  return true;
 }
 void PortraitTests(){
  if(!IsClose(1200,false)||IsClose(1260,false)||!IsClose(1260,true)||IsClose(1321,true))throw new Exception("distance buffer");
  double[] f={100,99,90},b={4,3.8,1};
  if(SelectPortrait(f,b,3)!=1||SelectPortrait(new double[]{100,97,90},b,3)!=0||
     SelectPortrait(new double[]{0,0,0},b,3)!=0)throw new Exception("face priority");
  var frame=new Rectangle(0,0,100,100);
  var a=new byte[40000];var c=new byte[a.Length];
  for(int y=0;y<10;y++)for(int x=20;x<80;x++)for(int j=0;j<3;j++){
   byte value=(byte)((x/4%2)*130);
   a[4*((y+30)*100+x)+j]=c[4*((y+62)*100+x)+j]=value;
  }
  if(FacialDetail(a,100,100,frame)<3*FacialDetail(c,100,100,frame))throw new Exception("eye weighting");
  double old=z;closeLens=current;closeLockMm=1000;z=1030;var t=DateTime.UtcNow;
  if(!HoldPortrait(t))throw new Exception("jitter");
  z=1060;if(!HoldPortrait(t)||HoldPortrait(t.AddMilliseconds(375)))throw new Exception("sustained movement");
  z=old;ClearPortrait();
 }
}
