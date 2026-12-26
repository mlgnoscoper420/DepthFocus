using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
partial class Meter {
 public bool native;
 public int smallHeight;
 byte[] pixels;
 int sourceWidth,sourceHeight;
 public static bool Supported(uint w,uint h){
  return (w==640||w==1280||w==1920||w==3840)&&h>=w/4&&h<=w&&h%(2*(w/640))==0;
 }
 static byte Clip(int x){return x<0?(byte)0:x>255?(byte)255:(byte)x;}
 // Only the small tracking image needs RGB. Keep luma at capture resolution
 // until we know which part of the image is needed for lens evaluation.
 internal static void ConvertSmall(byte[] src,byte[] dst,int w,int h){
  int step=w/640,uv=w*h,j=0;
  for(int y=step/2;y<h;y+=step){
   int line=w*y,chroma=uv+w*(y/2);
   for(int x=step/2;x<w;x+=step){
    int i=chroma+(x&~1),u=src[i]-128,v=src[i+1]-128,l=298*(src[line+x]-16)+128;
    dst[j++]=Clip((l+541*u)>>8);
    dst[j++]=Clip((l-55*u-136*v)>>8);
    dst[j++]=Clip((l+459*v)>>8);
    dst[j++]=255;
   }
  }
 }
 public byte[] ReadPixels(){
  if(reader==null)return null;
  using(var frame=reader.TryAcquireLatestFrame()){
   if(frame==null)return null;
   if(mjpeg){
    var buffer=frame.BufferMediaFrame;
    if(buffer==null)return null;
    byte[] compressed;
    Windows.Security.Cryptography.CryptographicBuffer.CopyToByteArray(buffer.Buffer,out compressed);
    try{DecodeJpeg(compressed);}catch(ArgumentException){return null;}
   }else{
   if(frame.VideoMediaFrame==null)return null;
   var bitmap=frame.VideoMediaFrame.SoftwareBitmap;
   if(bitmap==null){
    using(var surface=frame.VideoMediaFrame.Direct3DSurface){
     if(surface==null)return null;
     var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(surface);
     var timeout=System.Diagnostics.Stopwatch.StartNew();
     while(op.Status==Windows.Foundation.AsyncStatus.Started){
      if(timeout.ElapsedMilliseconds>180){op.Cancel();throw new TimeoutException();}
      System.Threading.Thread.Sleep(1);
     }
     bitmap=op.GetResults();
    }
   }
   using(var bmp=bitmap){
    if(bmp==null)return null;
    int w=bmp.PixelWidth,h=bmp.PixelHeight;
    if(native&&(bmp.BitmapPixelFormat!=BitmapPixelFormat.Nv12||!Supported((uint)w,(uint)h)))throw new InvalidOperationException();
    if(!native&&(bmp.BitmapPixelFormat!=BitmapPixelFormat.Bgra8||w%640!=0||w<640))throw new InvalidOperationException();
    int length=checked(native?w*h*3/2:w*h*4);
    if(pixels==null||pixels.Length!=length){
     pixels=new byte[length];
     pixelBuffer=(Windows.Storage.Streams.IBuffer)typeof(WindowsRuntimeBufferExtensions).GetMethod("AsBuffer",new[]{typeof(byte[])}).Invoke(null,new object[]{pixels});
    }
    bmp.CopyToBuffer(pixelBuffer);
    sourceWidth=w;sourceHeight=h;
   }
   }
  }
  int scale=sourceWidth/640;
  smallHeight=sourceHeight/scale;
  detailW=Math.Min(1920,sourceWidth);detailH=smallHeight*(detailW/640);
  var bytes=new byte[640*smallHeight*4];
  if(native)ConvertSmall(pixels,bytes,sourceWidth,sourceHeight);
  else for(int y=0;y<smallHeight;y++)for(int x=0;x<640;x++){
   int k=4*((y*scale+scale/2)*sourceWidth+x*scale+scale/2);
   int j=4*(y*640+x);
   bytes[j]=pixels[k];bytes[j+1]=pixels[k+1];bytes[j+2]=pixels[k+2];bytes[j+3]=255;
  }
  return bytes;
 }
 public byte[] DetailRegion(Rectangle r){
  if(!native)return pixels;
  if(sourceWidth==detailW)return pixels;
  if(detail==null||detail.Length!=detailW*detailH)detail=new byte[detailW*detailH];
  r.Inflate(2,2);r.Intersect(new Rectangle(0,0,detailW,detailH));
  for(int y=r.Top;y<r.Bottom;y++){
   int from=y*2*sourceWidth,to=y*detailW;
   for(int x=r.Left;x<r.Right;x++){
    int p=from+2*x;
    detail[to+x]=(byte)((pixels[p]+pixels[p+1]+pixels[p+sourceWidth]+pixels[p+sourceWidth+1]+2)>>2);
   }
  }
  return detail;
 }
 public static void TestNative(){
  if(!Supported(3840,2160)||!Supported(1280,720)||Supported(1366,768)||Supported(1920,1081)||Supported(0,0))throw new Exception("video sizes");
  var raw=new byte[640*360*3/2];
  for(int i=640*360;i<raw.Length;i++)raw[i]=128;
  raw[0]=16;raw[1]=235;
  var rgb=new byte[640*360*4];ConvertSmall(raw,rgb,640,360);
  if(rgb[0]!=0||rgb[4]!=255||rgb[5]!=255||rgb[6]!=255||rgb[7]!=255)throw new Exception("NV12 levels");
  using(var m=new Meter{sourceWidth=16,sourceHeight=16,detailW=8,detailH=8,native=true,pixels=new byte[256]}){
   m.pixels[254]=64;m.pixels[255]=128;
   var area=m.DetailRegion(new Rectangle(6,6,1,1));
   if(area[63]!=48||area[0]!=0)throw new Exception("luma averaging and bounds");
  }
 }
 public static Bitmap Display(byte[] bytes,int h){
  var image=new Bitmap(640,h,PixelFormat.Format32bppRgb);
  var bits=image.LockBits(new Rectangle(0,0,640,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
  try{Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);}finally{image.UnlockBits(bits);}
  return image;
 }
}




