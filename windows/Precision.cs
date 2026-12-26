using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
partial class Studio {
 Eyes eyes=new Eyes();
 PointF[] scanEyes;
 Rectangle scanBox;
 int phase;
 HashSet<int> tried=new HashSet<int>();
 double baseScore;
 static double Detail(byte[] a,int w,int h,Rectangle r,bool gray=false){
  return Native.df_detail(a,a.Length,w,h,r.X,r.Y,r.Width,r.Height,gray?1:0);
 }
 double MeasureDetail(Rectangle region,int w,int h){
  int scale=feed.detailW/w;
  Rectangle r=new Rectangle(region.X*scale,region.Y*scale,region.Width*scale,region.Height*scale);
  Func<Rectangle,double> score=q=>Detail(feed.DetailRegion(q),feed.detailW,feed.detailH,q,feed.native);
  if(CardActive||!Head){
   var core=r;core.Inflate(-r.Width/5,-r.Height/5);
   if(phone){
    int band=Math.Min(r.Width,r.Height)/6+8*scale;
    double border=score(new Rectangle(r.X,r.Y,r.Width,band))+score(new Rectangle(r.X,r.Bottom-band,r.Width,band))+
     score(new Rectangle(r.X,r.Y,band,r.Height))+score(new Rectangle(r.Right-band,r.Y,band,r.Height));
    return .16*border+.36*score(core);
   }
   return .55*score(r)+.45*score(core);
  }
  if(!front.Live)return 0;
  Rectangle f=front.box;
  int x=f.X*scale,y=f.Y*scale,s=f.Width*scale,t=f.Height*scale;
  var pair=scanList==null?eyes.At(f):scanEyes==null?null:eyes.At(f)??scanEyes;
  double eye=0;
  if(pair!=null){
   foreach(var p in pair)eye+=.5*score(new Rectangle(x+(int)(s*(p.X-.115)),y+(int)(t*(p.Y-.075)),(int)(s*.23),(int)(t*.15)));
  }else eye=score(new Rectangle(x+s/8,y+t/4,s*3/4,t/4));
  return .74*eye+.26*score(r);
 }
 static bool Confirmed(double original,double candidate){return Native.df_confirmed(original,candidate)!=0;}

 class MonitorLock {
  public DateTime next,allow;
  public double baseline;
  public int drops,position;
  public bool landmarks;
  public List<double> batch=new List<double>();
  public void Start(int value,bool hasEyes){
   position=value;landmarks=hasEyes;baseline=0;batch.Clear();drops=0;
   next=DateTime.UtcNow.AddMilliseconds(550);allow=next.AddSeconds(10);
  }
  public bool Soft(DateTime now,int value,bool hasEyes,double score){
   if(position!=value||landmarks!=hasEyes){Start(value,hasEyes);return false;}
   if(now<next)return false;
   batch.Add(score);if(batch.Count<5)return false;
   batch.Sort();double median=batch[2];batch.Clear();next=now.AddMilliseconds(850);
   if(baseline<1)baseline=median;
   drops=median<baseline*.72?drops+1:0;
   if(drops==0)baseline=.92*baseline+.08*median;
   if(drops<3||now<allow)return false;
   Start(value,hasEyes);return true;
  }
 }
 MonitorLock portraitWatch=new MonitorLock(),itemWatch=new MonitorLock();
 int checkedFrame=-1;
 bool LostDetail(bool item){
  if(double.IsNaN(imageScore)||rendered==checkedFrame||scanList!=null||(!item&&!FaceVisible)||(DateTime.UtcNow-lastImage).TotalMilliseconds>300)return false;
  checkedFrame=rendered;
  return (item?itemWatch:portraitWatch).Soft(DateTime.UtcNow,current,!item&&eyes.At(front.box)!=null,imageScore);
 }
 // Require two consistent, independently acquired locks before extending the profile.
 int pendingMm,pendingLens;
 void ConfirmCalibration(){
  if(phase!=4||scanWinner==searchBase||scanEyes==null||eyes.At(front.box)==null||!valid||!Stable||curve.Count>=14||
     scanBest<5||scanBest<baseScore*1.04||Math.Abs(Axis(xyz)-z)>25||
     current<=tried.Min()||current>=tried.Max()||curve.Keys.Any(k=>Math.Abs(k-z)<45))return;
  if(pendingMm>0&&Math.Abs(pendingMm-z)<22&&Math.Abs(pendingLens-current)<=Math.Max(3,step)){
   if(curve.Keys.All(k=>Math.Abs(k-Axis(xyz))>=40)){
    samples.Add(new[]{xyz[0],xyz[1],xyz[2],current,0});Persist();
   }
   pendingMm=0;
  }else{pendingMm=(int)z;pendingLens=current;}
 }
 void SimulateLens(bool near,int peak,bool transient){
  int savedMax=max,savedStep=step,savedCurrent=current;var savedFront=front;
  slider.Maximum=max=1023;step=1;current=425;feed=new Meter();front=new Finder{box=new Rectangle(100,80,100,100)};
  bool done=false;
  for(int i=0;i<300&&!done;i++){
   lastImage=front.seen=DateTime.UtcNow;lastWrite=DateTime.MinValue;rendered++;
   int targetLens=transient&&phase==4?425:peak;
   imageScore=peak<0?0:100.0/(1+Math.Pow((current-targetLens)/10.0,2));
   done=Scan(near);
  }
  if(!done||Math.Abs(current-(transient||peak<0?425:peak))>(near?5:2))throw new Exception("Lens search "+current);
  slider.Maximum=max=savedMax;step=savedStep;current=savedCurrent;front=savedFront;feed.Dispose();feed=null;rendered=0;phase=0;
  dirty=false;automatic=true;UpdateUI();
 }
 static void GrainTests(){
  var rng=new Random(692);
  var r=new Rectangle(0,0,128,80);
  var gray=new byte[128*80];var rgb=new byte[gray.Length*4];
  foreach(int amplitude in new[]{6,18,36,60}){
   for(int i=0;i<gray.Length;i++){
    gray[i]=(byte)(128+rng.Next(-amplitude,amplitude+1));
    for(int c=0;c<3;c++)rgb[i*4+c]=gray[i];
   }
   if(Detail(gray,128,80,r,true)>=2||Detail(rgb,128,80,r)>=2||
      Sharpness(rgb,128,80,r)>=4)throw new Exception("Grain mistaken for detail "+amplitude+" "+Detail(gray,128,80,r,true));
   for(int i=0;i<gray.Length;i++)gray[i]=(byte)(gray[i]+(i/8%2==0?60:-60));
   for(int i=0;i<gray.Length;i++)for(int c=0;c<3;c++)rgb[i*4+c]=gray[i];
   if(Sharpness(rgb,128,80,r)<25)throw new Exception("Room edges lost");
   if(Detail(gray,128,80,r,true)<5)throw new Exception("Lost edges in grain "+amplitude+" "+Detail(gray,128,80,r,true));
  }
 }
 static void GaussianTests(){
  var random=new Random(123);
  var pixels=new byte[128*80];
  for(int trial=0;trial<12;trial++){
   for(int i=0;i<pixels.Length;i++){
    double sample=Math.Sqrt(-2*Math.Log(1-random.NextDouble()))*Math.Cos(2*Math.PI*random.NextDouble());
    pixels[i]=(byte)Math.Max(0,Math.Min(255,128+sample*(trial+1)*2));
   }
   if(Detail(pixels,128,80,new Rectangle(0,0,128,80),true)>=2)throw new Exception("Gaussian noise");
  }
 }
 void PrecisionTests(){
  GaussianTests();
  GrainTests();
  Meter.TestNative();
  if(!ReduceRate(false,false,true,true,32)||ReduceRate(true,false,true,true,80)||
     ReduceRate(false,true,true,true,40)||ReduceRate(false,false,true,true,31))throw new Exception("adaptive mode");
  // Coarse step rounding is covered by the native planner tests.
  SimulateLens(false,448,false);SimulateLens(false,448,true);SimulateLens(true,508,false);SimulateLens(true,342,false);
  byte[] a=new byte[128*80*4],b=new byte[a.Length];
  for(int y=0;y<80;y++)for(int x=0;x<128;x++)for(int c=0;c<3;c++){
   int i=4*(128*y+x)+c;a[i]=(byte)(120+60*(x/4%2));b[i]=(byte)(150+25*Math.Sin(x*Math.PI/4));
  }
  var r=new Rectangle(0,0,128,80);
  var luma=new byte[128*80];
  for(int i=0;i<luma.Length;i++)luma[i]=a[i*4];
  if(Math.Abs(Detail(luma,128,80,r,true)-Detail(a,128,80,r))>.0001)throw new Exception("luma sharpness");
  if(Detail(a,128,80,r)<=Detail(b,128,80,r)||Detail(new byte[a.Length],128,80,r)!=0)throw new Exception("detail");
  if(Confirmed(10,10.1)||!Confirmed(10,11)||Confirmed(0,1))throw new Exception("confirmation");
  var watch=new MonitorLock();watch.Start(7,true);var time=DateTime.UtcNow;
  for(int i=1;i<=20;i++)if(watch.Soft(time.AddSeconds(i),7,true,100))throw new Exception("steady lock");
  bool lost=false;for(int i=21;i<=35;i++)lost|=watch.Soft(time.AddSeconds(i),7,true,50);
  if(!lost)throw new Exception("soft lock");
 }
}









