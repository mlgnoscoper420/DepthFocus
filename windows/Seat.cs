using System;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using Windows.Media.FaceAnalysis;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
using Microsoft.Kinect;

class Finder{
 FaceDetector detector;
 public bool busy;
 public int scans,count; public string error="";
 public Rectangle box;
 public DateTime seen;
 public bool Live{get{return !box.IsEmpty&&(DateTime.UtcNow-seen).TotalMilliseconds<830;}}
 public async void Read(byte[] gray,int w,int h){
  if(busy)return;
  busy=true;
  try{
   if(detector==null){
    var op=FaceDetector.CreateAsync();while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(20);detector=op.GetResults();
   }
   using(var b=SoftwareBitmap.CreateCopyFromBuffer(CryptographicBuffer.CreateFromByteArray(gray),BitmapPixelFormat.Gray8,w,h)){
    var op=detector.DetectFacesAsync(b);while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(15);
    var results=op.GetResults();scans++;count=results.Count;
    if(count==1){var r=results[0].FaceBox;box=new Rectangle((int)r.X,(int)r.Y,(int)r.Width,(int)r.Height);seen=DateTime.UtcNow;}
    if(count>1)box=Rectangle.Empty;error="";
   }
  }catch(Exception ex){error=ex.HResult.ToString("X");}finally{busy=false;}
 }
}
class SeatSensor:IDisposable{
 public Finder face=new Finder();
 ColorFrameReader reader;
 KinectSensor k;
 byte[] raw=new byte[1920*1080*2],gray=new byte[640*360];
 ColorSpacePoint[] projection=new ColorSpacePoint[512*424];
 DateTime next;
 public int frames;
 public string error="";
 public int x,y,z;
 public DateTime measured;
 public bool Fresh{get{return face.Live&&z>0&&(DateTime.UtcNow-measured).TotalMilliseconds<490;}}
 public bool nearer;
 public int foregroundIndex=-1;
 readonly int[] counts=new int[152],indices=new int[152];
 public int baselineDistance,poseChanges;
 public static bool Moved(int from,int to){return Math.Abs(from-to)>Math.Max(145,from/7);}
 readonly ushort[] restingDepth=new ushort[512*424];
 public static bool NewSurface(ushort[] baseline,int i,int mm,int faceDepth){
  int prior=baseline[i];
  bool closer=mm<faceDepth-95;
  if(prior==0||!closer||mm>=prior)baseline[i]=(ushort)mm;
  else if(prior-mm<60)baseline[i]=(ushort)((prior*3+mm)/4);
  return closer&&prior>0&&prior-mm>=65;
 }
 public SeatSensor(KinectSensor sensor){k=sensor;reader=k.ColorFrameSource.OpenReader();}
 public void Dispose(){reader.Dispose();}
 public void Read(ushort[] depth){
  if(DateTime.UtcNow<next||face.busy)return;
  next=DateTime.UtcNow.AddMilliseconds(145);
  try{
   using(var f=reader.AcquireLatestFrame()){
    if(f==null)return;
    if(f.RawColorImageFormat==ColorImageFormat.Yuy2)f.CopyRawFrameDataToArray(raw);
    else f.CopyConvertedFrameDataToArray(raw,ColorImageFormat.Yuy2);
    for(int j=0;j<360;j++)for(int i=0;i<640;i++)gray[j*640+i]=raw[((3*j+1)*1920+3*i+1)*2];
    frames++;
   }
   face.Read(gray,640,360);z=0;
   if(!face.Live)return;
   var box=face.box;
   k.CoordinateMapper.MapDepthFrameToColorSpace(depth,projection);
   int cx=3*box.X+box.Width*3/2,cy=3*box.Y+box.Height*3/2;
   int[] bins=new int[207];int n=0;long sx=0,sy=0;
   for(int j=0;j<projection.Length;j+=2){
    if(depth[j]<500||depth[j]>3000)continue;
    var p=projection[j];if(!(Math.Abs(p.X-cx)<box.Width*.65&&Math.Abs(p.Y-cy)<box.Height*.66))continue;
    bins[depth[j]/15]++;n++;sx+=j%512;sy+=j/512;
   }
   if(n<18)return;int s=0;
   for(int i=0;i<bins.Length;i++){s+=bins[i];if(s*2>=n){z=i*15+7;break;}}
   int mid=z/15,total=0;for(int i=mid-5;i<=mid+5;i++)total+=bins[i];
   if(total<n*.65){z=0;return;}
   if(baselineDistance==0||Moved(baselineDistance,z)){
    Array.Clear(restingDepth,0,restingDepth.Length);baselineDistance=z;poseChanges++;
   }
   Array.Clear(counts,0,counts.Length);foregroundIndex=-1;
   int foreground=0,accepted=0;long sum=0;sx=0;sy=0;
   for(int i=0;i<projection.Length;i+=2){
    int mm=depth[i];if(mm<500||mm>3000)continue;
    var p=projection[i];
    if(!(Math.Abs(p.X-cx)<box.Width*4&&p.Y>cy-box.Height*1.8&&p.Y<cy+box.Height*4.8))continue;
    if(NewSurface(restingDepth,i,mm,z)&&p.Y<cy+box.Height*3.2){foreground++;counts[mm/20]++;indices[mm/20]=i;}
    if(Math.Abs(mm-z)>70||Math.Abs(p.X-cx)>box.Width*.62||Math.Abs(p.Y-cy)>box.Height*.65)continue;
    sx+=i%512;sy+=i/512;sum+=mm;accepted++;
   }
   if(accepted<15){z=0;return;}
   nearer=false;
   if(foreground>=40){for(int j=25;j<150;j++)if(counts[j]>=9&&counts[j-1]+counts[j]+counts[j+1]>=36){foregroundIndex=indices[j];nearer=true;break;}}
   x=(int)(sx/accepted);y=(int)(sy/accepted);z=(int)(sum/accepted);measured=DateTime.UtcNow;
  }catch(Exception ex){error=ex.HResult.ToString("X");z=0;}
 }
}
