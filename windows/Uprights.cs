using System;
using System.Drawing;

partial class Studio {
 // Compare against a copy in which structural edges are unchanged. Do not
 // modify the preview, the sharpness measurements, or the stored reference.
 static byte[] IgnoreUprights(byte[] a,byte[] bg,int w,int h){
  if(bg==null||bg.Length!=a.Length||h<120)return bg;
  byte[] result=null;
  int rows=(h+5)/6;
  var edges=new byte[w*rows];
  for(int y=0;y<h;y+=6)for(int x=3;x<w-3;x++){
   int k=4*(y*w+x);
   if(Delta(a,k-12,a,k+12)>30||Delta(bg,k-12,bg,k+12)>30)
    edges[(y/6)*w+x]=1;
  }
  // Test near-vertical lines at different camera tilts. Require support
  // well above and below an ordinary held pencil, allowing gaps for a hand.
  for(int slope=-10;slope<=10;slope++){
   var offset=new int[rows];
   for(int r=0;r<rows;r++)offset[r]=r*w+(r*6-h/2)*slope/40;
   int margin=h*Math.Abs(slope)/80+4;
   for(int x=margin;x<w-margin;x+=2){
    int votes=0,upper=0,lower=0;
    for(int r=0;r<rows;r++){
     int i=offset[r]+x;
     if((edges[i-2]|edges[i]|edges[i+2])==0)continue;
     votes++;if(r<rows/5)upper++;if(r>=rows-rows/5)lower++;
    }
    if(votes<rows*.68||upper<rows*.08||lower<rows*.08)continue;
    if(result==null)result=(byte[])bg.Clone();
    for(int y=0;y<h;y++){
     int u=x+(y-h/2)*slope/40;
     int left=Math.Max(0,u-8),right=Math.Min(w,u+9);
     int k=(y*w+left)*4;
     Buffer.BlockCopy(a,k,result,k,(right-left)*4);
    }
    x+=4;
   }
  }
  return result??bg;
 }
 static void FrameTests(){
  int w=640,h=360;
  var zone=new Rectangle(265,125,110,110);
  var empty=Rectangle.Empty;
  foreach(int slope in new[]{0,-7,5,10}){
   var a=new byte[w*h*4];var bg=new byte[a.Length];
   for(int y=0;y<h;y++){
    int center=320+(y-180)*slope/40;
    for(int x=center-4;x<=center+4;x++){
     int i=(y*w+x)*4;
     a[i]=a[i+1]=a[i+2]=190;
    }
   }
   if(slope==0&&SmallObject(a,bg,w,h,empty,empty,true,zone).IsEmpty)throw new Exception("invalid frame fixture");
   foreach(int shift in new[]{0,3}){
    if(shift>0)for(int i=shift*4;i<a.Length;i++)bg[i]=(byte)(a[i-shift*4]/3);
    var reference=IgnoreUprights(a,bg,w,h);
    foreach(double sensitivityFactor in new[]{.75,1,1.25})if(!SmallObject(a,reference,w,h,empty,empty,true,zone,sensitivityFactor).IsEmpty||
       !NewDetail(a,reference,w,h,empty,zone,sensitivityFactor).IsEmpty||
       !PrintRegion(a,reference,w,h,empty,empty,sensitivityFactor).IsEmpty||
       Presented(a,reference,w,h,zone,true,sensitivityFactor))throw new Exception("door trim "+slope);
   }
  }
 }
}

