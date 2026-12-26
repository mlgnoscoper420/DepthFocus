using System;
using System.Collections.Generic;
using System.Linq;

partial class Studio {
 // Per-camera storage for the Rust model. No native handles or retained pins.
 sealed class PeakModel {
  readonly int[] bins=new int[401*3];
  public int Count {get;private set;}
  public void Clear(){Array.Clear(bins,0,bins.Length);Count=0;}
  public bool Observe(double mm,int index){
   int key=(int)Math.Round(mm/25);
   if(key<6||key>400||index<0)return false;
   bool empty=bins[3*key+2]==0;
   bool changed=Native.df_peak(bins,mm,index)>0;
   if(empty&&changed)Count++;
   return changed;
  }
  public int Trusted(double mm,int origin,int steps){return Native.df_trusted(bins,mm,origin,steps);}
  public int Predict(double mm){return Native.df_peak(bins,mm,-1);}
  public IEnumerable<string> Rows(){
   for(int i=6;i<=400;i++)if(bins[3*i+2]!=0)
    yield return string.Join(",",i*25,bins[3*i],bins[3*i+1],bins[3*i+2]);
  }
  public void Read(int[] v,int steps){
   if(v.Length!=4||v[0]<150||v[0]>10000||v[0]%25!=0||v[1]<0||v[1]>100L*steps||
      v[2]<0||v[2]>100L*steps||v[3]<1||v[3]>6)return;
   int i=v[0]/25*3;
   if(bins[i+2]==0)Count++;
   Array.Copy(v,1,bins,i,3);
  }
 }
 readonly PeakModel peaks=new PeakModel();
 readonly Dictionary<int,double> measured=new Dictionary<int,double>();
 int suggested;
 double scanDepth;
 bool quickCheck,usedModel,stablePeak;
 int[] PlanTrim(int[] normal){
  measured.Clear();scanDepth=z;stablePeak=true;quickCheck=usedModel=false;
  int index=peaks.Predict(z);
  if(index<0)return normal;
  suggested=min+index*step;
  if(Math.Abs(suggested-searchBase)>trimLimit)return normal;
  var local=new[]{searchBase,suggested,suggested-step,suggested+step}
   .Where(p=>p>=min&&p<=max&&Math.Abs(p-searchBase)<=trimLimit).Distinct().ToArray();
  quickCheck=true;return local;
 }
 bool ClearPeak(int lens,double score){
  if(score<5||measured.Count<2||!measured.ContainsKey(lens))return false;
  double runner=measured.Where(p=>p.Key!=lens).Max(p=>p.Value);
  return Math.Min(score,measured[lens])>runner*1.035+.05;
 }
 bool FinishLocalCheck(){
  quickCheck=false;
  if(scanWinner==suggested&&ClearPeak(suggested,scanBest)){
   usedModel=true;return true;
  }
  return false;
 }
 int TrustedLens(int basis){
  int index=peaks.Trusted(z,(basis-min)/step,(max-min)/step);
  return index<0?basis:min+step*index;
 }
 bool MayDrive(int basis){
  return Head&&refine.Checked&&!CardActive&&valid&&Stable&&!learning&&
   (closeView||RoomWeight(z,roomLevel)==0)&&Math.Abs(Axis(xyz)-z)<=25&&
   peaks.Trusted(z,(basis-min)/step,(max-min)/step)>=0;
 }
 DateTime reviewAt=DateTime.MaxValue;
 int reviewDelay=45,modelReturns;
 bool bypassModel;
 void ScheduleReview(DateTime now,int basis){
  if(MayDrive(basis)){reviewAt=DateTime.MaxValue;reviewDelay=45;return;}
  reviewAt=now.AddSeconds(reviewDelay);reviewDelay=Math.Min(300,reviewDelay*2);
 }
 bool ReviewDue(DateTime now){
  return closeLockMm>0&&now>=reviewAt&&FaceVisible&&LiveVideo&&Math.Abs(z-closeLockMm)<15&&
   Math.Abs(Axis(xyz)-z)<=20&&current==closeLens&&portraitWatch.baseline>=5;
 }
 void TrainPeak(){
  if(passive||!depthTrim||!stablePeak||!valid||!Stable||!FaceVisible||CardActive||
     Math.Abs(z-scanDepth)>15||Math.Abs(Axis(xyz)-scanDepth)>25||
     !ClearPeak(current,scanBest))return;
  if(current!=searchBase&&(phase!=4||!Confirmed(baseScore,scanBest)))return;
  if(!demo){int actual,flags;try{if(lens.Get(6,out actual,out flags)!=0||actual!=current||(flags&3)!=2)return;}catch{return;}}
  if(peaks.Observe(scanDepth,(current-min)/step))Persist();
 }
 void PeakTests(){
  var m=new PeakModel();
  m.Observe(800,12);m.Observe(801,12);
  if(m.Predict(800)!=-1)throw new Exception("Premature confidence");
  m.Observe(799,12);
  if(m.Predict(800)!=12||m.Predict(850)!=-1)throw new Exception("Depth isolation");
  m.Observe(800,22);
  if(m.Predict(800)!=-1)throw new Exception("Unstable model");
  for(int j=0;j<40;j++)m.Observe(800,15);
  if(m.Predict(800)!=15)throw new Exception("Model adaptation");
  m.Clear();m.Read(new[]{800,900000,0,4},51);
  if(m.Count!=0)throw new Exception("Invalid model");
  measured.Clear();measured[95]=10;measured[100]=10.1;
  if(ClearPeak(100,10.1)||ClearPeak(100,1))throw new Exception("Flat peak");
  measured[100]=25;scanWinner=suggested=100;scanBest=25;
  if(!FinishLocalCheck())throw new Exception("Missed peak");
  scanWinner=95;
  if(FinishLocalCheck())throw new Exception("Wrong suggestion");
  measured.Clear();usedModel=false;
 }
}
