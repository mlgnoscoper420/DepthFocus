using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Security.Cryptography;
using System.Windows.Forms;

partial class Meter {
 public bool mjpeg;
 public string format;
 public static bool Compressed(string s){
  return string.Equals(s,"MJPG",StringComparison.OrdinalIgnoreCase)||string.Equals(s,"MJPEG",StringComparison.OrdinalIgnoreCase);
 }
 // Shared browser streams can supply compressed buffers without a VideoMediaFrame.
 // Decode only sampled frames. Never request a different format from the camera.
 void DecodeJpeg(byte[] data){
  using(var input=new MemoryStream(data,false))
  using(var jpeg=new Bitmap(input)){
   int w=Math.Max(1,Math.Min(3,jpeg.Width/640))*640;
   int h=(int)Math.Round(320.0*jpeg.Height/jpeg.Width)*2*(w/640);
   if(h<32||h>w*2)throw new InvalidDataException();
   using(var scaled=(w==jpeg.Width&&h==jpeg.Height)?null:new Bitmap(jpeg,w,h)){
    var bitmap=scaled??jpeg;
    if(pixels==null||pixels.Length!=w*h*4)pixels=new byte[w*h*4];
    var bits=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
    try{
     if(bits.Stride==w*4)Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
     else for(int i=0;i<h;i++)Marshal.Copy(IntPtr.Add(bits.Scan0,i*bits.Stride),pixels,i*w*4,w*4);
    }finally{bitmap.UnlockBits(bits);}
    sourceWidth=w;sourceHeight=h;
   }
  }
 }
 public static void JpegTest(){
  using(var m=new Meter())
  using(var test=new Bitmap(1280,720))
  using(var stream=new MemoryStream()){
   using(var g=Graphics.FromImage(test)){g.Clear(Color.Red);g.FillRectangle(Brushes.Blue,640,0,640,720);}
   test.Save(stream,ImageFormat.Jpeg);
   m.DecodeJpeg(stream.ToArray());
   if(m.sourceWidth!=1280||m.sourceHeight!=720||m.pixels[2]<200||m.pixels[4000]<200||!Compressed("mjpg")||Compressed("NV12"))throw new Exception("MJPEG color");
  }
 }
}

partial class BackgroundFocus {
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
 readonly Icon[] indicators=new Icon[4];
 int lastIndicator=-1;
 void Indicator(int code){
  if(code==lastIndicator)return;
  if(indicators[code]==null){
   using(var image=new Bitmap(32,32))
   using(var g=Graphics.FromImage(image)){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    var color=new[]{Color.SlateGray,Color.DodgerBlue,Color.SeaGreen,Color.DarkOrange}[code];
    using(var brush=new SolidBrush(color))g.FillEllipse(brush,1,1,30,30);
    using(var pen=new Pen(Color.White,3)){
     g.DrawEllipse(pen,2,2,28,28);
     if(code==0)g.DrawLine(pen,9,16,23,16);
     if(code==1)g.DrawEllipse(pen,10,10,12,12);
     if(code==2)g.DrawLines(pen,new[]{new Point(8,16),new Point(14,22),new Point(24,10)});
     if(code==3){g.DrawLine(pen,16,8,16,18);g.FillEllipse(Brushes.White,14,21,4,4);}
    }
    var handle=image.GetHicon();
    try{using(var ico=Icon.FromHandle(handle))indicators[code]=(Icon)ico.Clone();}finally{DestroyIcon(handle);}
   }
  }
  tray.Icon=indicators[code];lastIndicator=code;
 }
}
partial class Studio{
 bool lensError;
 bool LiveVideo {get{return feed!=null&&rendered>0&&(DateTime.UtcNow-lastImage).TotalMilliseconds<850;}}
 bool NeedsVideo {get{return Head&&active&&!LiveVideo&&!KinectDriving;}}
 bool ConfirmedLock {get{
  if(PendingLight||!active||!ready||automatic||lensError||!LiveVideo||scanList!=null||!Head)return false;
  if(CardActive)return Stable&&valid&&ObjectReady&&cardDone&&scanBest>=2&&(DateTime.UtcNow-lastCard).TotalMilliseconds<900;
  if(!FaceVisible)return false;

  return !learning&&valid&&Stable&&closeLockMm>0&&current==closeLens;
 }}
 public int Light {get{
  if(!ready||lensError)return 3;
  if(!active)return 0;
  if(automatic||NeedsVideo)return 3;
  return ConfirmedLock?2:1;
 }}
 public string TitleState{get{
  if(!ready)return "Camera unavailable";
  if(lensError)return "Check lens control";
  if(!active)return "Tracking stopped";
  if(automatic)return "Check manual focus";
  if(Head&&FaceVisible&&valid&&Stable&&Calibrated&&!learning&&!CardActive&&!personReady&&!PendingLight&&LiveVideo&&!ConfirmedLock)return "Active  |  Focusing on person";
  if(KinectDriving)return "Active  |  Kinect focus";
  if(NeedsVideo)return "Waiting for camera video";
  if(PendingLight)return "Active  |  Adjusting exposure";
  if(Head&&(!valid||!Stable))return "Waiting for Kinect depth";
  if(learning&&Head&&!CardActive&&FaceVisible&&valid&&Stable&&scanList==null)return "Active  |  Calibrating  "+curve.Count+" / "+Needed;
  if(ConfirmedLock)return CardActive?"Locked  |  Object":"Locked  |  Face";
  if(scanList!=null)return CardActive?"Active  |  Focusing on object":"Active  |  Checking sharpness";
  if(CardActive)return "Active  |  Tracking object";
  if(Head&&!FaceVisible)return valid?"Kinect  |  Calibration needed":"Active  |  Looking for face";

  if(learning)return "Active  |  Calibrating  "+curve.Count+" / "+Needed;
  return valid&&Stable?"Active  |  Depth tracking":"Active  |  Holding focus";
 }}
 public string StatusLine{get{
  if(!ready)return info.Text;
  if(!active||lensError)return status.Text;
  if(NeedsVideo)return feed==null?feedMessage:"No recent webcam frames. Waiting for video.";
  var video=LiveVideo?feed.format:"No video";
  string depth=valid&&Stable?"Kinect "+(z/1000.0).ToString("0.00")+" m":valid?"Kinect starting":"No depth";
  var hint=learning&&Head&&FaceVisible&&scanList==null&&!CardActive&&curve.Count>0&&Stable&&valid?"Move at least 6 cm closer or farther, then hold still.":status.Text;
  return video+"   |   "+depth+"   |   Lens "+current+(quiet?"   |   Power saving":"")+"\n"+hint;
 }}
}
