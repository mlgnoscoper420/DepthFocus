using System;
using System.Drawing;
partial class Studio {
 bool phone;
 int phoneHits;
 Rectangle phonePrior;
 DateTime phoneSeen;
 void ClearPhone(){phone=false;phoneHits=0;phonePrior=Rectangle.Empty;}
 // A blank phone screen may have no interior texture. Require new outlines
 // on both long sides, at least one end, and a changed interior.
 static Rectangle PhoneBox(byte[] a,byte[] bg,int w,int h,Rectangle face,Rectangle prior,bool near,double evidence){
  if(bg==null||bg.Length!=a.Length||w<160||h<120)return Rectangle.Empty;
  int W=w/4,H=h/4,N=W*H;
  int[] vertical=new int[N],horizontal=new int[N],change=new int[N];
  for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){
   int k=(y*w+x)*16,i=y*W+x;
   int gx=Delta(a,k-16,a,k+16),gy=Delta(a,k-16*w,a,k+16*w);
   vertical[i]=vertical[i-W]+(gx>22*evidence&&gx>Delta(bg,k-16,bg,k+16)+10?1:0);
   horizontal[i]=horizontal[i-1]+(gy>22*evidence&&gy>Delta(bg,k-16*w,bg,k+16*w)+10?1:0);
   change[i]=change[i-1]+change[i-W]-change[i-W-1]+(Delta(a,k,bg,k)>24*evidence?1:0);
  }
  Rectangle best=Rectangle.Empty;double high=0;
  for(int length=22;length<Math.Max(W,H)*.89;length+=Math.Max(2,length/10))
  foreach(double ratio in new[]{.44,.55})
  for(int orientation=0;orientation<2;orientation++){
   if(length<30)continue;
   int width=(int)Math.Round(length*ratio);
   if(width<16)continue;
   int dx=orientation==0?width:length,dy=orientation==0?length:width;
   int step=Math.Max(2,width/8),pad=step+1;
   for(int top=pad+1;top+dy+pad<H-1;top+=step)
   for(int left=pad+1;left+dx+pad<W-1;left+=step){
    int i=top*W+left;
    int changed=change[i+dx+dy*W]-change[i+dx]-change[i+dy*W]+change[i];
    if(changed<dx*dy*(near?.35:.51)*evidence)continue;
    int l=0,r=0,t=0,b=0;
    for(int off=-pad;off<=pad;off++){
     int c=i+off,j=i+off*W;
     l=Math.Max(l,vertical[c+dy*W]-vertical[c]);
     r=Math.Max(r,vertical[c+dx+dy*W]-vertical[c+dx]);
     t=Math.Max(t,horizontal[j+dx]-horizontal[j]);
     b=Math.Max(b,horizontal[j+dy*W+dx]-horizontal[j+dy*W]);
    }
    double sides=orientation==0?Math.Min(l,r)/(double)dy:Math.Min(t,b)/(double)dx;
    double end=orientation==0?Math.Max(t,b)/(double)dx:Math.Max(l,r)/(double)dy;
    double other=orientation==0?Math.Min(t,b)/(double)dx:Math.Min(l,r)/(double)dy;
    if(other<.35*evidence)continue;
    if(sides<(near?.40:.56)*evidence||end<(near?.45:.57)*evidence)continue;
    var box=new Rectangle(left*4,top*4,dx*4,dy*4);
    if(!near&&OverlapsFace(box,face))continue;
    double rank=(l+r)/(double)dy+(t+b)/(double)dx+.35*changed/(dx*dy)+.002*length+(prior.IntersectsWith(box)?.28:0);
    if(rank>high){high=rank;best=box;}
   }
  }
  return best;
 }
 bool CheckPhone(byte[] a,byte[] bg,int w,int h,bool hint){
  if(CardActive&&!phone)return false;
  var box=PhoneBox(a,bg,w,h,FaceVisible?front.box:rememberFace,phonePrior,Raised,Math.Max(1,Evidence));
  var now=DateTime.UtcNow;
  if(!Held(box))box=Rectangle.Empty;
  if(box.IsEmpty){
   if((now-phoneSeen).TotalMilliseconds>350)phoneHits=0;
   if(phone&&(now-phoneSeen).TotalMilliseconds>650){LeaveObject();return true;}
   return phone;
  }
  bool same=Continuous(phonePrior,box)&&Math.Abs(box.Width-phonePrior.Width)<box.Width*.34&&Math.Abs(box.Height-phonePrior.Height)<box.Height*.34;
  if(phone&&!same){if((now-phoneSeen).TotalMilliseconds>650)LeaveObject();return true;}
  phoneHits=same&&(now-phoneSeen).TotalMilliseconds<500?Math.Min(9,phoneHits+1):1;
  phonePrior=box;phoneSeen=proofTime=now;
  if(phone||phoneHits>=Math.Max(3,SmallFrames)){
   phone=true;ResetSmall();EnterObject(box);
  }
  return true;
 }
 static void PhoneTests(){
  int w=640,h=360;
  var bg=new byte[w*h*4];
  var strip=new byte[bg.Length];
  for(int y=208;y<296;y++)for(int x=280;x<320;x++)strip[(y*w+x)*4+1]=145;
  if(!PhoneBox(strip,bg,w,h,Rectangle.Empty,Rectangle.Empty,true,1).IsEmpty)throw new Exception("narrow false phone");
  foreach(var rect in new[]{new Rectangle(80,52,108,220),new Rectangle(270,150,220,108)}){
   var a=new byte[bg.Length];
   for(int y=rect.Top;y<rect.Bottom;y++)for(int x=rect.Left;x<rect.Right;x++)a[(y*w+x)*4+1]=138;
   if(!PhoneBox(a,bg,w,h,Rectangle.Empty,Rectangle.Empty,false,1.075).IntersectsWith(rect)||
      !PhoneBox(a,a,w,h,Rectangle.Empty,Rectangle.Empty,true,1).IsEmpty||
      !PhoneBox(bg,a,w,h,Rectangle.Empty,Rectangle.Empty,true,1).IsEmpty)throw new Exception("phone handoff");
  }
 }
}
