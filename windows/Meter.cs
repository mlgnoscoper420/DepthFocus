using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
partial class Meter:IDisposable{
 MediaCapture mc;MediaFrameReader reader;
 public async Task Open(Camera cam,bool allowNative=true){
 mc=new MediaCapture();
 var op=mc.InitializeAsync(new MediaCaptureInitializationSettings{VideoDeviceId=cam.VideoId,StreamingCaptureMode=StreamingCaptureMode.Video,MemoryPreference=allowNative?MediaCaptureMemoryPreference.Auto:MediaCaptureMemoryPreference.Cpu,SharingMode=MediaCaptureSharingMode.SharedReadOnly});
 while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(40);op.GetResults();
 var source=mc.FrameSources.Values.First(s=>s.Info.SourceKind==MediaFrameSourceKind.Color);
 var fmt=source.CurrentFormat.VideoFormat;
 format=source.CurrentFormat.Subtype+" "+fmt.Width+"x"+fmt.Height;
 bool encoded=Compressed(source.CurrentFormat.Subtype);
 if(encoded||(allowNative&&Supported(fmt.Width,fmt.Height)&&String.Equals(source.CurrentFormat.Subtype,"NV12",StringComparison.OrdinalIgnoreCase))){
  try{
   var raw=mc.CreateFrameReaderAsync(source);
   while(raw.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(25);
   reader=raw.GetResults();var begin=reader.StartAsync();
   while(begin.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(25);
   if(begin.GetResults()==MediaFrameReaderStartStatus.Success){native=!encoded;mjpeg=encoded;return;}
  }catch{}
  if(reader!=null){reader.Dispose();reader=null;}
 }
 for(uint scale=Math.Min(3u,Math.Max(1u,fmt.Width/640));scale>=1;scale--){
 try{
 var size=new BitmapSize{Width=640*scale,Height=(uint)(Math.Round(320.0*fmt.Height/fmt.Width)*2)*scale};
 var create=mc.CreateFrameReaderAsync(source,MediaEncodingSubtypes.Bgra8,size);
 while(create.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(40);
 reader=create.GetResults();var start=reader.StartAsync();
 while(start.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(40);
 var result=start.GetResults();if(result!=MediaFrameReaderStartStatus.Success)throw new Exception(result.ToString());
 return;
 }catch{if(reader!=null)reader.Dispose();reader=null;if(scale==1)throw;}
 }
 }
 public void Dispose(){try{if(reader!=null)reader.Dispose();}finally{if(mc!=null)mc.Dispose();}reader=null;mc=null;}
}





