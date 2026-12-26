using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Collections.Generic;
[ComImport,Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface DevEnum { [PreserveSig]int CreateClassEnumerator(ref Guid id,out IEnumMoniker e,int flags); }
[ComImport,Guid("55272A00-42CB-11CE-8135-00AA004BB851"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Bag {void Read([MarshalAs(UnmanagedType.LPWStr)]string key,[MarshalAs(UnmanagedType.Struct)]out object val,IntPtr log);}
[ComImport,Guid("C6E13370-30AC-11D0-A18C-00A0C9118956"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Lens {
 [PreserveSig]int GetRange(int id,out int min,out int max,out int step,out int def,out int caps);
 [PreserveSig]int Set(int id,int value,int mode);
 [PreserveSig]int Get(int id,out int value,out int mode);
}
partial class Camera {
 public string name,path; public IMoniker mon;
 public override string ToString(){return display??name;}
 public static List<Camera> List(){
 var result=new List<Camera>();
 var d=(DevEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86")));
 Guid cat=new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86"); IEnumMoniker e;
 if(d.CreateClassEnumerator(ref cat,out e,0)!=0)return result;
 var a=new IMoniker[1];
 while(e.Next(1,a,IntPtr.Zero)==0){
 object o=null,n; Guid b=typeof(Bag).GUID; string p;
 try{a[0].BindToStorage(null,null,ref b,out o); ((Bag)o).Read("FriendlyName",out n,IntPtr.Zero);
 a[0].GetDisplayName(null,null,out p);
 object id=null;try{((Bag)o).Read("DevicePath",out id,IntPtr.Zero);}catch{}
 result.Add(new Camera{name=n.ToString(),mon=a[0],path=p,device=id as string});}catch{}finally{if(o!=null)Marshal.ReleaseComObject(o);}
 }return result;}
 public object Open(){object o;Guid g=new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770");mon.BindToObject(null,null,ref g,out o);return o;}
}


