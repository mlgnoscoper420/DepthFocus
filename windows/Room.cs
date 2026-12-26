using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
partial class Studio{
 int roomLevel=0;
 double roomScore,roomWeight;
 bool roomScan;
 double[] roomSample=new double[3],roomRanks=new double[5],faceRanks=new double[5];
 public void SetRoom(int value){
  roomLevel=value;
  if(active&&Head&&!closeView&&!CardActive&&!learning){
   CancelScan();ClearPortrait();anchor=null;
  }
 }
 static double RoomWeight(double distance,int level){
  return Math.Max(0,Math.Min(1,(distance-1200)/650.0))*level/100.0;
 }
 static double RoomDetail(byte[] a,int w,int h,Rectangle face){
  double sum=0;int count=0;
  face.Inflate(12,12);
  for(int y=0;y<3;y++)for(int x=0;x<5;x++){
   var tile=new Rectangle(w*x/5,h*y/3,w/5,h/3);
   if(tile.IntersectsWith(face))continue;
   sum+=Math.Log(1+Sharpness(a,w,h,tile));count++;
  }
  return count>0?sum/count:0;
 }
 static int SelectRoom(double[] f,double[] b,int count,double weight){
  double bestFace=0;int choice=0;
  for(int i=0;i<count;i++)if(f[i]>bestFace){bestFace=f[i];choice=i;}
  if(bestFace<1)return 0;
  double high=double.MinValue;
  for(int j=0;j<count;j++){
   double sharp=f[j]/bestFace;
   if(sharp<1-.12*weight)continue;
   double merit=sharp+weight*b[j];
   if(merit>high+.015){high=merit;choice=j;}
  }
  return choice;
 }
 static void RoomTests(){
  if(!SeatSensor.Moved(780,1050)||SeatSensor.Moved(800,830))throw new Exception("pose reset");var bed=new ushort[1];if(SeatSensor.NewSurface(bed,0,710,1100)||SeatSensor.NewSurface(bed,0,710,1100)||!SeatSensor.NewSurface(bed,0,590,1100)||SeatSensor.NewSurface(bed,0,710,1100))throw new Exception("stationary foreground");
  double[] f={100,97,70},b={2,2.6,5};
  if(SelectRoom(f,b,3,RoomWeight(700,100))!=0||SelectRoom(f,b,3,RoomWeight(1800,50))!=1||SelectRoom(f,b,3,1)!=1||RoomWeight(1800,0)!=0)throw new Exception("room tradeoff");
 }
}
partial class BackgroundFocus{
 TrackBar room;
 string roomPath=Path.Combine(Path.GetDirectoryName(Sensitivity.SettingsFile),"room.txt");
 void AddRoom(){
  var group=new GroupBox{Left=18,Top=311,Width=451,Height=122,Text="Room focus (Kinect mode only)"};
  room=new TrackBar{Left=7,Top=24,Width=350,Height=40,Minimum=0,Maximum=100,LargeChange=10,TickFrequency=10,AccessibleName="Room focus",Value=Sensitivity.Load(roomPath,0)};
  var info=new Label{Left=13,Top=88,Width=430,Height=28};
  var reset=new Button{Text="Reset",Left=360,Top=26,Width=78,Height=30};
  group.Controls.AddRange(new Control[]{room,info,reset,new Label{Left=13,Top=64,Width=120,Height=23,Text="Face only"},new Label{Left=156,Top=64,Width=191,Height=23,TextAlign=ContentAlignment.TopRight,Text="More room detail"}});
  Controls.Add(group);
  Action update=delegate{info.Text=room.Value+" / 100    "+(room.Value==0?"Room balancing off":"Close up, face detail takes priority automatically.");};
  room.ValueChanged+=delegate{update();if(session!=null)session.SetRoom(room.Value);if(!Sensitivity.Save(roomPath,room.Value))info.Text="Applied for this session only.";};
  reset.Click+=delegate{room.Value=0;};update();
 }
}




