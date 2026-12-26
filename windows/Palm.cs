using System;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

sealed class Palm {
 LearningModelSession session;
 string input;
 DateTime requested,found;
 bool busy,disabled;
 float[] data;
 public void Stop(){
  disabled=true;
  if(!busy&&session!=null){session.Dispose();session=null;data=null;}
 }
 Rectangle region;
 int samples;
 public DateTime LastSeen {get{return found;}}
 public bool Confirmed {get{return samples>=2&&!Area.IsEmpty;}}
 public void Observe(Rectangle box,DateTime at){
  var vicinity=region;vicinity.Inflate(region.Width/2,region.Height/2);
  samples=(at-found).TotalMilliseconds<940&&vicinity.IntersectsWith(box)?Math.Min(samples+1,5):1;
  region=box;found=at;
 }
 public Rectangle Area {get{return (DateTime.UtcNow-found).TotalMilliseconds<850?region:Rectangle.Empty;}}
 public async void Update(byte[] pixels,int w,int h,bool fast){
  if(disabled||busy||(DateTime.UtcNow-requested).TotalMilliseconds<(fast?175:410))return;
  requested=DateTime.UtcNow;busy=true;
  try{
   var box=await Task.Run(()=>Detect(pixels,w,h));
   if(!box.IsEmpty){
    // Avoid hopping to the smaller resting hand during a brief occlusion.
    if((requested-found).TotalMilliseconds<520&&box.Width<region.Width*.73&&!box.IntersectsWith(region))return;
    Observe(box,requested);
   }
  }catch(Exception){disabled=true;}
  finally{busy=false;if(disabled)Stop();}
 }
 public Rectangle Detect(byte[] a,int w,int h){
  if(session==null){
   using(var file=typeof(Palm).Assembly.GetManifestResourceStream("palm.onnx"))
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
  int rows=h*192/w,pad=(192-rows)/2;
  if(data==null)data=new float[192*192*3];else Array.Clear(data,0,data.Length);
  for(int y=0;y<rows;y++)for(int x=0;x<192;x++){
   int j=3*((y+pad)*192+x),i=4*(((2*y+1)*h/(2*rows))*w+(2*x+1)*w/384);
   for(int c=0;c<3;c++){
    int k=i+2-c;
    float v=(a[k]+a[k-4]+a[k+4]+a[k-4*w]+a[k+4*w])/1275f;
    data[j+c]=(float)(.75*Math.Sqrt(v)+.25*v);
   }
  }
  var binding=new LearningModelBinding(session);
  using(var tensor=TensorFloat.CreateFromArray(new long[]{1,192,192,3},data)){
   binding.Bind(input,tensor);
   var result=session.Evaluate(binding,"palm").Outputs;
   try{
    var output=result.Values.Cast<TensorFloat>().OrderBy(t=>t.Shape.Last()).ToArray();
    var scores=output[0].GetAsVectorView().ToArray();
    if(scores.Length!=2016||output[1].Shape.Last()!=18)throw new Exception("Palm layout");
    int best=0;for(int i=1;i<scores.Length;i++)if(scores[i]>scores[best])best=i;
    if(scores[best]<-.32)return Rectangle.Empty;
    var d=output[1].GetAsVectorView();
    int u=best<1152?best/2:(best-1152)/6,stride=best<1152?8:16,n=192/stride;
    double scale=w/192.0;
    int cx=(int)(((u%n+.5)*stride+d[18*best])*scale);
    int cy=(int)(((u/n+.5)*stride+d[18*best+1]-pad)*scale);
    int side=(int)(d[18*best+2]*scale);
    if(side<19||side>w/2||cx<0||cy<0||cx>=w||cy>=h)return Rectangle.Empty;
    return new Rectangle(cx-side/2,cy-side/2,side,side);
   }finally{foreach(var value in result.Values)((TensorFloat)value).Dispose();}
  }
 }
}
partial class Studio {
 Palm palm=new Palm();
 static bool Continuous(Rectangle a,Rectangle b){
  if(a.IsEmpty||b.IsEmpty)return false;
  return Math.Abs(a.Left+a.Right-b.Left-b.Right)<=Math.Max(48,a.Width)&&
   Math.Abs(a.Top+a.Bottom-b.Top-b.Bottom)<=Math.Max(48,a.Height);
 }
 static Rectangle HandZone(Rectangle hand){
  if(hand.IsEmpty)return hand;
  int reach=Math.Max(42,hand.Width);
  return Rectangle.FromLTRB(hand.Left-reach,hand.Top-reach*2,hand.Right+reach,hand.Bottom+reach/2);
 }
}
