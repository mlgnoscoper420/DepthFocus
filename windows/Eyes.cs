using System;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

sealed class Eyes {
 LearningModelSession session;
 string input;
 DateTime requested,found;
 bool busy,disabled;
 float[] data;
 public void Stop(){
  disabled=true;
  if(!busy&&session!=null){session.Dispose();session=null;data=null;}
 }
 int lastHeight;
 public string error;
 public PointF[] pair;
 Rectangle source;
 public PointF[] At(Rectangle face){
  if(pair==null||(DateTime.UtcNow-found).TotalMilliseconds>950||
    Rectangle.Intersect(source,face).Width<Math.Max(source.Width,face.Width)*.75||
    Rectangle.Intersect(source,face).Height<Math.Max(source.Height,face.Height)*.75)return null;
  return pair;
 }
 public async void Update(byte[] a,int w,int h,Rectangle face,bool quiet){
  if(disabled||busy||face.Width<24||w!=640||h>640||(DateTime.UtcNow-requested).TotalMilliseconds<(quiet&&At(face)!=null?460:225))return;
  busy=true;requested=DateTime.UtcNow;
  try{
   var result=await Task.Run(()=>Detect(a,w,h,face));
   if(result!=null){pair=result;source=face;found=requested;}
  }catch(Exception e){disabled=true;error=e.ToString();}
  finally{busy=false;if(disabled)Stop();}
 }
 public PointF[] Detect(byte[] a,int w,int h,Rectangle face){
  if(session==null){
   using(var file=typeof(Eyes).Assembly.GetManifestResourceStream("yunet.onnx"))
   using(var stream=new InMemoryRandomAccessStream())
   using(var writer=new DataWriter(stream)){
    var bytes=new System.IO.BinaryReader(file).ReadBytes((int)file.Length);
    writer.WriteBytes(bytes);var op=writer.StoreAsync();
    while(op.Status==Windows.Foundation.AsyncStatus.Started)System.Threading.Thread.Sleep(2);
    op.GetResults();stream.Seek(0);
    var model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(stream));
    input=model.InputFeatures[0].Name;
    session=new LearningModelSession(model,new LearningModelDevice(LearningModelDeviceKind.Cpu));
   }
  }
  const int plane=640*640;
  if(data==null)data=new float[plane*3];
  if(lastHeight>h)Array.Clear(data,0,data.Length);
  lastHeight=h;
  for(int i=0;i<w*h;i++){data[i]=a[4*i];data[i+plane]=a[4*i+1];data[i+plane*2]=a[4*i+2];}
  var binding=new LearningModelBinding(session);
  using(var tensor=TensorFloat.CreateFromArray(new long[]{1,3,640,640},data)){
   binding.Bind(input,tensor);
   var result=session.Evaluate(binding,"eyes").Outputs;
   try{
    double best=.65*.65;PointF[] answer=null;
    foreach(int s in new[]{8,16,32}){
     var cls=((TensorFloat)result["cls_"+s]).GetAsVectorView().ToArray();
     var obj=((TensorFloat)result["obj_"+s]).GetAsVectorView().ToArray();
     var k=((TensorFloat)result["kps_"+s]).GetAsVectorView();
     for(int i=0;i<cls.Length;i++){
      double score=cls[i]*obj[i];if(score<=best)continue;
      int col=i%(640/s),row=i/(640/s);
      var pts=new PointF[2];
      for(int j=0;j<2;j++)pts[j]=new PointF(((col+k[i*10+j*2])*s-face.X)/face.Width,((row+k[i*10+j*2+1])*s-face.Y)/face.Height);
      float span=pts[1].X-pts[0].X;
      if(span<.17||span>.81||Math.Abs(pts[1].Y-pts[0].Y)>.24||pts.Any(p=>p.X<.03||p.X>.97||p.Y<.08||p.Y>.66))continue;
      answer=pts;best=score;
     }
    }
    return answer;
   }finally{foreach(var value in result.Values) ((TensorFloat)value).Dispose();}
  }
 }
}



