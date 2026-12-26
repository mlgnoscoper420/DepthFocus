using System;
using System.Linq;
using System.Runtime.InteropServices;

partial class Studio {
 [StructLayout(LayoutKind.Sequential)]
 struct Search {
  public int mode,low,high,increment,origin,phase,gap,limit,expansions,near;
 }
 [DllImport("DepthFocus.exe")]
 static extern int df_plan(ref Search state,int winner,double score,[In]int[] seen,int n,[Out]int[] output);
 Search planner;
 int trimLimit;
 int[] normalTrim;
 int[] Plan(){
  int[] seen=tried.ToArray(),output=new int[5];
  int n=df_plan(ref planner,scanWinner,scanBest,seen,seen.Length,output);
  phase=planner.phase;
  Array.Resize(ref output,n);return output;
 }
 int[] StartPlan(bool near){
  planner=new Search{mode=depthTrim?1:objectTrim?2:contrastSearch?3:roomScan?4:0,
   low=min,high=max,increment=step,origin=searchBase,near=near?1:0};
  normalTrim=Plan();trimLimit=planner.limit;quickCheck=false;
  return depthTrim?PlanTrim(normalTrim):normalTrim;
 }
 bool NextPass(){
  if(phase==4)return false;
  if(quickCheck){
   if(FinishLocalCheck())return false;
   var missing=normalTrim.Where(p=>!tried.Contains(p)).ToArray();
   if(missing.Length>0){scanList=missing;scanIndex=0;return true;}
  }
  var next=Plan();
  if(next.Length==0)return false;
  scanList=next;scanIndex=0;return true;
 }
}
