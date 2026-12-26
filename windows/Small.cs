using System;
using System.Drawing;
partial class Studio{
 bool smallTarget;
 Rectangle smallPrior;
 int smallHits,smallMiss;
 DateTime smallSeen;
 void ResetSmall(){smallTarget=false;smallPrior=Rectangle.Empty;smallHits=smallMiss=0;}
 // Changes in any colour channel count, including red paint with little green contrast.
 static int Delta(byte[] a,int i,byte[] b,int j){
  return Math.Max(Math.Abs(a[i]-b[j]),Math.Max(Math.Abs(a[i+1]-b[j+1]),Math.Abs(a[i+2]-b[j+2])));
 }
 static Rectangle SmallObject(byte[] a,byte[] bg,int w,int h,Rectangle face,Rectangle last,bool near,Rectangle zone,double evidence=1){
  if(bg==null||bg.Length!=a.Length||w<200||h<130)return Rectangle.Empty;
  Rectangle best=Rectangle.Empty;double high=0;
  int[] span=new int[15];
  // Sample both sides of a narrow shaft. Reject single edges and unchanged stripes.
  for(int angle=0;angle<24;angle++){
   double c=Math.Cos(angle*Math.PI/24),s=Math.Sin(angle*Math.PI/24);
   for(int j=-7;j<=7;j++)span[j+7]=4*((int)Math.Round(j*4*c)+w*(int)Math.Round(j*4*s));
   for(int radius=5;radius<=11;radius+=6){
    int normal=4*((int)Math.Round(-radius*s)+w*(int)Math.Round(radius*c));
    for(int y=Math.Max(42,zone.Top);y<Math.Min(h-42,zone.Bottom);y+=3)for(int x=Math.Max(42,zone.Left);x<Math.Min(w-42,zone.Right);x+=3){
     if(x<42||x>=w-42||face.Contains(x,y))continue;
     int k=4*(y*w+x);
     if(Delta(a,k,bg,k)<29*evidence||Delta(a,k,a,k-normal)<26||Delta(a,k,a,k+normal)<26)continue;
     int good=0,clean=0,fresh=0,uniform=0,both=0,old=0;
     for(int t=0;t<15;t++){
      int i=k+span[t];
      if(Delta(a,i,bg,i)>=24*evidence&&Delta(a,i,a,i-normal)>=24&&Delta(a,i,a,i+normal)>=24){
       good++;if(Delta(bg,i,bg,i-normal)>16&&Delta(bg,i,bg,i+normal)>16)old++;if(Delta(a,i,a,k)<32)uniform++;if(Delta(a,i-normal,bg,i-normal)<32&&Delta(a,i+normal,bg,i+normal)<32)both++;if(Delta(a,i,bg,i+normal)>18&&Delta(a,i,bg,i-normal)>18)fresh++;if(Delta(a,i-normal,bg,i-normal)<28||Delta(a,i+normal,bg,i+normal)<28)clean++;
      }
      if(t-good>2)break;
     }
     if(good<12||old>6||uniform<9||fresh<8||both<(near?2:6)||clean<7)continue;
     double rank=good*4+clean+(last.Contains(x,y)?13:0);
     if(rank>high){high=rank;best=new Rectangle(x-18,y-18,36,36);}
    }
   }
  }
  if(!best.IsEmpty)return best;
  // Short, wide objects with new top and bottom contours and internal edges.
  for(int r=8;r<=24;r+=8){
   for(int y=Math.Max(40,zone.Top);y<Math.Min(h-40,zone.Bottom);y+=5)for(int x=Math.Max(48,zone.Left);x<Math.Min(w-48,zone.Right);x+=5){
    int k=4*(y*w+x);
    if(face.Contains(x,y)||Delta(a,k,bg,k)<27)continue;
    int top=0,bottom=0,detail=0,novel=0,changed=0;
    for(int q=-6;q<=6;q++){
     int i=k+4*q*(r/4+1),offset=4*w*(r+4);
     if(Delta(a,i,bg,i)>26){
      changed++;
      if(Delta(a,i,a,i-offset)>30&&Delta(a,i-offset,bg,i-offset)<35)top++;
      if(Delta(a,i,a,i+offset)>30)bottom++;
     }
     for(int j=-r;j<=r;j+=4){
      int p=i+j*w*4;
      int contrast=Math.Max(Delta(a,p,a,p+12),Delta(a,p,a,p+12*w));
      if(contrast>35){detail++;if(contrast>Math.Max(Delta(bg,p,bg,p+12),Delta(bg,p,bg,p+12*w))+20)novel++;}
     }
    }
    if(changed<9||top<(near?4:7)||bottom<6||detail<14*evidence||novel<11*evidence)continue;
    double rank=top+bottom+Math.Min(novel,28)*.6+(last.Contains(x,y)?12:0);
    if(rank>high){high=rank;best=new Rectangle(x-22,y-18,44,36);}
   }
  }
  return best;
 }
 // Short flat items can have very little internal texture. Check for a pair
 // of newly visible sides plus an exposed end, in the vicinity of a hand.
 static Rectangle ShortItem(byte[] a,byte[] bg,int w,int h,Rectangle zone,Rectangle face,Rectangle last){
  zone.Intersect(new Rectangle(36,36,w-72,h-72));
  double high=0;Rectangle best=Rectangle.Empty;
  for(int angle=0;angle<12;angle++){
   double c=Math.Cos(angle*Math.PI/12),s=Math.Sin(angle*Math.PI/12);
   int step=4*((int)Math.Round(c*4)+w*(int)Math.Round(s*4));
   foreach(int radius in new[]{6,10,15}){
    int across=4*((int)Math.Round(-radius*s)+w*(int)Math.Round(radius*c));
    for(int y=zone.Top;y<zone.Bottom;y+=3)for(int x=zone.Left;x<zone.Right;x+=3){
     if(face.Contains(x,y))continue;
     int k=4*(y*w+x);
     if(Delta(a,k,bg,k)<24||Delta(a,k,a,k+across)<23||Delta(a,k,a,k-across)<23)continue;
     int sides=0,clean=0;
     for(int i=-3;i<=3;i++){
      int p=k+i*step;
      if(Delta(a,p,bg,p)<19||Delta(a,p,a,p+across)<22||Delta(a,p,a,p-across)<22)continue;
      if(Delta(bg,p,bg,p-across)>20&&Delta(bg,p,bg,p+across)>20)continue;
      sides++;
      if(Delta(a,p+across,bg,p+across)<28||Delta(a,p-across,bg,p-across)<28)clean++;
     }
     if(sides<6||clean<4)continue;
     bool end=false;
     for(int i=4;i<=7&&!end;i++)foreach(int sign in new[]{-1,1}){
      int p=k+sign*i*step;
      if(Delta(a,p,bg,p)<22&&Delta(a,p,a,k)>28){end=true;break;}
     }
     if(!end)continue;
     double rank=sides+clean+(last.Contains(x,y)?5:0);
     if(rank>high){best=new Rectangle(x-16,y-16,32,32);high=rank;}
    }
   }
  }
  return best;
 }
  // When Kinect confirms a raised object, tolerate partial and blurred outlines.
 static Rectangle NewDetail(byte[] a,byte[] bg,int w,int h,Rectangle face,Rectangle zone,double evidence=1){
  if(bg==null||bg.Length!=a.Length)return Rectangle.Empty;
  zone.Intersect(new Rectangle(20,20,w-40,h-40));
  Rectangle best=Rectangle.Empty;double high=0;
  for(int y=zone.Top;y<zone.Bottom;y+=10)for(int x=zone.Left;x<zone.Right;x+=10){
   if(face.Contains(x,y))continue;
   int changed=0,detail=0,horizontal=0,vertical=0;
   for(int j=y-18;j<y+18;j+=2)for(int i=x-18;i<x+18;i+=2){
    int k=(j*w+i)*4;
    if(Delta(a,k,bg,k)<22)continue;
    changed++;
    int edge=Math.Max(Delta(a,k,a,k+12),Delta(a,k,a,k+12*w));
    if(edge>20&&edge>Math.Max(Delta(bg,k,bg,k+12),Delta(bg,k,bg,k+12*w))+10){detail++;if(Delta(a,k,a,k+12)>20)horizontal++;if(Delta(a,k,a,k+12*w)>20)vertical++;}
   }
   if(changed<24*evidence||detail<10*evidence||horizontal<6||vertical<6)continue;
   double rank=detail+.08*changed;
   if(rank>high){high=rank;best=new Rectangle(x-18,y-18,36,36);}
  }
  return best;
 }
 void CheckSmall(byte[] a,int w,int h,Rectangle face,bool hint,byte[] reference,Rectangle detail=default(Rectangle),bool depthCue=true,Rectangle compact=default(Rectangle)){
  if(!hint){
   if(smallTarget&&!pinned){
    var nearby=card;nearby.Inflate(14,14);var held=NewDetail(a,reference,w,h,face,nearby,Evidence);
    if(!held.IsEmpty&&(DateTime.UtcNow-nearUntil).TotalSeconds<4.5){EnterObject(held);return;}
    LeaveObject();
   }
   ResetSmall();return;
  }
  if(CardActive&&!smallTarget&&card.Size!=new Size(80,96))return;
  var z=HandZone(palm.Area);
  if(z.IsEmpty){
   if(!demo&&!Raised&&!smallTarget)return;
   z=new Rectangle(0,0,w,h);
  }
  if(smallTarget){var local=card;local.Inflate(9,9);z.Intersect(local);if(z.Width<=0||z.Height<=0)return;}
  var b=!compact.IsEmpty?compact:SmallObject(a,reference,w,h,face,smallPrior,depthCue,z,Evidence);
  if(b.IsEmpty&&depthCue&&!palm.Area.IsEmpty&&(smallTarget||!Raised))b=ShortItem(a,reference,w,h,z,face,smallPrior);
  if(b.IsEmpty&&depthCue&&hint&&(demo||smallTarget)){if(!smallPrior.IsEmpty){var local=smallPrior;local.Inflate(24,24);b=NewDetail(a,reference,w,h,face,local,Evidence);}if(b.IsEmpty)b=NewDetail(a,reference,w,h,face,z,Evidence);}
  if(b.IsEmpty&&smallTarget&&!palm.Area.IsEmpty&&z.IntersectsWith(detail)&&depthCue&&proof>=2&&!detail.IsEmpty&&!OverlapsFace(detail,face))b=NewDetail(a,reference,w,h,face,detail,Evidence);
  if(b.IsEmpty||!demo&&!Held(b)||!z.Contains(b.X+b.Width/2,b.Y+b.Height/2)||smallTarget&&!Continuous(card,b)){if(++smallMiss>=3){smallHits=0;smallPrior=Rectangle.Empty;}return;}
  if(!Continuous(smallPrior,b)||(DateTime.UtcNow-smallSeen).TotalSeconds>.8)smallHits=0;
  smallMiss=0;smallSeen=proofTime=DateTime.UtcNow;smallPrior=b;
  if(++smallHits>=SmallFrames+(depthCue?0:2)||smallTarget&&smallHits>=2){
   if(CardActive&&!smallTarget)LeaveObject();smallTarget=true;EnterObject(b);
  }
 }
 static void SmallTests(){
  int w=640,h=360;var bg=new byte[w*h*4];var none=Rectangle.Empty;var zone=new Rectangle(265,125,110,110);
  for(int angle=0;angle<180;angle+=5){
   var a=new byte[bg.Length];double c=Math.Cos(angle*Math.PI/180),s=Math.Sin(angle*Math.PI/180);
   for(int y=-60;y<=60;y++)for(int x=-60;x<=60;x++)
    if(Math.Abs(x*c+y*s)<52&&Math.Abs(x*s-y*c)<3)a[4*((180+y)*w+320+x)+2]=166;
   if(SmallObject(a,IgnoreUprights(a,bg,w,h),w,h,none,none,false,zone).IsEmpty)throw new Exception("pencil "+angle);
  }
  var full=new Rectangle(0,0,w,h);
  foreach(int x in new[]{60,320,575})foreach(int y in new[]{70,180,290}){
   var pencil=new byte[bg.Length];
   for(int j=y-50;j<y+50;j++)for(int i=x-3;i<x+3;i++)pencil[4*(j*w+i)+1]=175;
   var found=SmallObject(pencil,IgnoreUprights(pencil,bg,w,h),w,h,none,none,true,full);
   if(found.IsEmpty||Math.Abs(found.Left+18-x)>5)throw new Exception("full frame pencil "+x+" "+y);
  }
  var usb=new byte[bg.Length];
  for(int y=173;y<187;y++)for(int x=300;x<340;x++)usb[(y*w+x)*4+1]=98;
  if(!ShortItem(usb,bg,w,h,zone,none,none).Contains(320,180)||!ShortItem(usb,usb,w,h,zone,none,none).IsEmpty||
     !PhoneBox(usb,bg,w,h,none,none,true,1).IsEmpty)throw new Exception("USB stick versus phone");
  var car=new byte[bg.Length];
  for(int y=165;y<195;y++)for(int x=278;x<362;x++){
   if(y<175&&(x<297||x>340))continue;
   int d=(x-297)*(x-297),e=(x-344)*(x-344);
   car[4*(y*w+x)+2]=(byte)(y<175?70:Math.Min(d,e)+(y-191)*(y-191)<56?20:210);
  }
  if(NewDetail(car,bg,w,h,none,zone).IsEmpty||!NewDetail(car,car,w,h,none,zone).IsEmpty)throw new Exception("foreground");if(!SmallObject(car,bg,w,h,none,none,true,new Rectangle(95,120,110,110)).IsEmpty)throw new Exception("outside zone");if(SmallObject(car,bg,w,h,none,none,false,zone).IsEmpty||!SmallObject(car,car,w,h,none,none,true,zone).IsEmpty)throw new Exception("miniature");
  foreach(int offset in new[]{-230,230}){
   var shifted=new byte[car.Length];Buffer.BlockCopy(car,Math.Max(0,-offset*4),shifted,Math.Max(0,offset*4),car.Length-Math.Abs(offset*4));
   if(SmallObject(shifted,bg,w,h,none,none,true,full).IsEmpty)throw new Exception("toy near edge");
  }
  for(int y=0;y<h;y++)for(int x=170;x<360;x++)car[4*(y*w+x)+2]=200;
  if(!NewDetail(car,bg,w,h,none,zone).IsEmpty||!SmallObject(car,bg,w,h,none,none,true,zone).IsEmpty)throw new Exception("door edge");
 }
}
