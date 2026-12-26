using System;
using System.Drawing;
partial class Studio{
 // Follow the moving print when one or more borders leave the image.
 static Rectangle PrintRegion(byte[] a,byte[] bg,int w,int h,Rectangle face,Rectangle last,double evidence=1){
  if(bg==null||bg.Length!=a.Length)return Rectangle.Empty;
  Rectangle best=Rectangle.Empty;double high=0;
  for(int y=34;y<h-34;y+=16)for(int x=34;x<w-34;x+=16){
   if(face.Contains(x,y))continue;
   int changed=0,texture=0,novel=0;
   for(int j=y-32;j<y+32;j+=4)for(int i=x-32;i<x+32;i+=4){
    int k=(j*w+i)*4+1;
    int v=Math.Abs(a[k]-a[k+12])+Math.Abs(a[k]-a[k+12*w]);
    int old=Math.Abs(bg[k]-bg[k+12])+Math.Abs(bg[k]-bg[k+12*w]);
    if(Math.Abs(a[k]-bg[k])>23)changed++;
    if(v>29){texture++;if(v>old+18)novel++;}
   }
   if(changed<112*evidence||texture<54*evidence||novel<39*evidence)continue;
   double rank=novel+texture*.38+changed*.12;
   if(last.Contains(x,y))rank+=52;
   if(rank>high){high=rank;best=new Rectangle(x-40,y-48,80,96);}
  }
  best.Intersect(new Rectangle(0,0,w,h));return best;
 }
}


