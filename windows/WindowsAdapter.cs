using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public static class WindowsAdapter {
 public static int Run(string ignored){
  string[] args=Environment.GetCommandLineArgs();
  try{
   if(Native.df_version()!=9)throw new InvalidOperationException("Wrong DepthFocus engine version.");
   Studio.RunSession(args);
   return Environment.ExitCode;
  }catch(Exception ex){
   if(Array.IndexOf(args,"--test")>=0)File.WriteAllText("failed.txt",ex.ToString());
   else MessageBox.Show(ex.Message,"DepthFocus Rust");
   return 1;
  }
 }
}
internal static class Native {
 const string Host="DepthFocus.exe";
 [DllImport(Host)]internal static extern void df_preview([In]byte[] src,[Out]byte[] dst,int len,int lift);
 [DllImport(Host)]internal static extern int df_object([In]byte[] a,[In]byte[] bg,int len,int h,[In]int[] settings,[Out]int[] result);
 [DllImport(Host)]internal static extern int df_version();
 [DllImport(Host)]internal static extern double df_detail([In]byte[] data,int len,int width,int height,int x,int y,int w,int h,int gray);
 [DllImport(Host)]internal static extern int df_depth([In]ushort[] pixels,int length,int x,int y);
 [DllImport(Host)]internal static extern int df_axis(int x,int y,int z,[In]int[] placement);
 [DllImport(Host)]internal static extern int df_reach(double mm,int min,int max,int step,[In]int[] pairs,int length);
 [DllImport(Host)]internal static extern int df_lens(double mm,int min,int max,int step,[In]int[] pairs,int length);
 [DllImport(Host)]internal static extern int df_trusted([In]int[] bins,double mm,int origin,int steps);
 [DllImport(Host)]internal static extern int df_peak([In,Out]int[] bins,double mm,int index);
 [DllImport(Host)]internal static extern int df_confirmed(double baseline,double candidate);
}
