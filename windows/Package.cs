using System;
using System.IO;
using System.Runtime.InteropServices;
class Package {
 static dynamic db,wi;
 static void Sql(string sql){
 try {dynamic v=db.OpenView(sql);v.Execute();v.Close();}
 catch{Console.WriteLine(sql);throw;}
 }
 static void Table(string name,string fields,string key){
 Sql("CREATE TABLE `"+name+"` ("+fields+" PRIMARY KEY `"+key+"`)");
 }
 static void Row(string name,params object[] vals){
 dynamic v=db.OpenView("SELECT * FROM `"+name+"`");v.Execute();
 dynamic r=wi.CreateRecord(vals.Length);
 for(int j=0;j<vals.Length;j++){
 if(vals[j] is int) r.IntegerData[j+1]=(int)vals[j];
 else if(vals[j]!=null)r.StringData[j+1]=(string)vals[j];
 }
 try{v.Modify(1,r);}catch{Console.WriteLine(name+" "+vals[0]);throw;}v.Close();
 }
 static string Id(){return Guid.NewGuid().ToString("B").ToUpperInvariant();}
 static void Main(){
 try{Build();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 }
 static void Build(){
 wi=Activator.CreateInstance(Type.GetTypeFromProgID("WindowsInstaller.Installer"));
 string file=Path.GetFullPath("DepthFocus.msi");
 if(File.Exists(file))File.Delete(file);
 db=wi.OpenDatabase(file,3);
 dynamic si=db.SummaryInformation[20];
 si.Property[2]="Installation Database";si.Property[3]="Depth Focus";si.Property[4]="Depth Focus";
 si.Property[7]="x64;1033";si.Property[9]=Id();si.Property[14]=500;si.Property[15]=10;si.Property[18]="Depth Focus";si.Persist();
 Table("Property","`Property` CHAR(72) NOT NULL, `Value` CHAR(0) NOT NULL","Property");
 string[] props={"ProductName","Depth Focus Rust","ProductVersion","1.7.33","ProductCode","{639E3FBF-F1C2-47DB-A8AA-E46B52390B8D}","UpgradeCode","{43608143-854D-4603-AC8B-263DC88AC1E6}","Manufacturer","Depth Focus","ProductLanguage","1033","INSTALLLEVEL","1","ARPNOMODIFY","1"};
 for(int j=0;j<props.Length;j+=2)Row("Property",props[j],props[j+1]);
 Row("Property","SecureCustomProperties","PREVIOUSFOCUS");
 Sql("CREATE TABLE `Upgrade` (`UpgradeCode` CHAR(38) NOT NULL, `VersionMin` CHAR(20), `VersionMax` CHAR(20), `Language` CHAR(255), `Attributes` LONG NOT NULL, `Remove` CHAR(255), `ActionProperty` CHAR(72) NOT NULL PRIMARY KEY `UpgradeCode`, `VersionMin`, `VersionMax`, `Language`, `Attributes`)");
 Row("Upgrade","{43608143-854D-4603-AC8B-263DC88AC1E6}","1.0.0","1.7.33",null,256,null,"PREVIOUSFOCUS");
 Table("Directory","`Directory` CHAR(72) NOT NULL, `Directory_Parent` CHAR(72), `DefaultDir` CHAR(255) NOT NULL LOCALIZABLE","Directory");
 Row("Directory","TARGETDIR",null,"SourceDir");Row("Directory","LocalAppDataFolder","TARGETDIR",".");Row("Directory","Apps","LocalAppDataFolder","Programs");Row("Directory","INSTALLDIR","Apps","DFRUST~1|Depth Focus Rust");Row("Directory","ProgramMenuFolder","TARGETDIR",".");
 Table("Component","`Component` CHAR(72) NOT NULL, `ComponentId` CHAR(38), `Directory_` CHAR(72) NOT NULL, `Attributes` SHORT NOT NULL, `Condition` CHAR(255), `KeyPath` CHAR(72)","Component");
 Row("Component","Main", "{E34F009D-1FB4-4FDC-95B5-816D458E1698}","INSTALLDIR",260,null,"Installed");
 Table("Feature","`Feature` CHAR(38) NOT NULL, `Feature_Parent` CHAR(38), `Title` CHAR(64) LOCALIZABLE, `Description` CHAR(255) LOCALIZABLE, `Display` SHORT, `Level` SHORT NOT NULL, `Directory_` CHAR(72), `Attributes` SHORT NOT NULL","Feature");
 Row("Feature","Focus",null,"Depth Focus",null,1,1,"INSTALLDIR",0);
 Sql("CREATE TABLE `FeatureComponents` (`Feature_` CHAR(38) NOT NULL, `Component_` CHAR(72) NOT NULL PRIMARY KEY `Feature_`, `Component_`)");
 Row("FeatureComponents","Focus","Main");
 Table("Registry","`Registry` CHAR(72) NOT NULL, `Root` SHORT NOT NULL, `Key` CHAR(255) NOT NULL LOCALIZABLE, `Name` CHAR(255) LOCALIZABLE, `Value` CHAR(0) LOCALIZABLE, `Component_` CHAR(72) NOT NULL","Registry");
 Row("Registry","Installed",1,@"Software\DepthFocus-Rust","InstallLocation","[INSTALLDIR]","Main");
 // Leave sign-in startup opt-in for test builds.
 Table("File","`File` CHAR(72) NOT NULL, `Component_` CHAR(72) NOT NULL, `FileName` CHAR(255) NOT NULL LOCALIZABLE, `FileSize` LONG NOT NULL, `Version` CHAR(72), `Language` CHAR(20), `Attributes` SHORT, `Sequence` SHORT NOT NULL","File");
 Row("File","App","Main","DEPTHF~1.EXE|DepthFocus.exe",(int)new FileInfo("App").Length,null,null,512,1);
 Row("File","Guide","Main","Guide.txt",(int)new FileInfo("Guide").Length,null,null,512,2);
 Row("File","Adapter","Main","DFWIN~1.DLL|DepthFocus.Windows.dll",(int)new FileInfo("Adapter").Length,System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.GetFullPath("Adapter")).FileVersion,null,512,3);
 Table("Shortcut","`Shortcut` CHAR(72) NOT NULL, `Directory_` CHAR(72) NOT NULL, `Name` CHAR(128) NOT NULL LOCALIZABLE, `Component_` CHAR(72) NOT NULL, `Target` CHAR(72) NOT NULL, `Arguments` CHAR(255), `Description` CHAR(255) LOCALIZABLE, `Hotkey` SHORT, `Icon_` CHAR(72), `IconIndex` SHORT, `ShowCmd` SHORT, `WkDir` CHAR(72), `DisplayResourceDLL` CHAR(255), `DisplayResourceId` SHORT, `DescriptionResourceDLL` CHAR(255), `DescriptionResourceId` SHORT","Shortcut");
 Row("Shortcut","Start","ProgramMenuFolder","DFRUST~1|Depth Focus Rust","Main","[#App]",null,"Kinect-guided custom autofocus",null,null,null,1,"INSTALLDIR");
 Table("Media","`DiskId` SHORT NOT NULL, `LastSequence` SHORT NOT NULL, `DiskPrompt` CHAR(64) LOCALIZABLE, `Cabinet` CHAR(255), `VolumeLabel` CHAR(32), `Source` CHAR(72)","DiskId");
 Row("Media",1,3,null,"#Focus.cab",null,null);
 dynamic v=db.OpenView("SELECT * FROM `_Streams`");v.Execute();dynamic rec=wi.CreateRecord(2);rec.StringData[1]="Focus.cab";rec.SetStream(2,Path.GetFullPath("Focus.cab"));v.Modify(1,rec);v.Close();
 Table("InstallExecuteSequence","`Action` CHAR(72) NOT NULL, `Condition` CHAR(255), `Sequence` SHORT","Action");
 int n=100;foreach(string act in "FindRelatedProducts CostInitialize FileCost CostFinalize InstallValidate InstallInitialize RemoveExistingProducts ProcessComponents UnpublishFeatures RemoveRegistryValues RemoveShortcuts RemoveFiles InstallFiles CreateShortcuts WriteRegistryValues RegisterUser RegisterProduct PublishFeatures PublishProduct InstallFinalize".Split(' '))Row("InstallExecuteSequence",act,null,n+=100);
 Table("AdminExecuteSequence","`Action` CHAR(72) NOT NULL, `Condition` CHAR(255), `Sequence` SHORT","Action");
 n=0;foreach(string act in "CostInitialize FileCost CostFinalize InstallValidate InstallInitialize InstallAdminPackage InstallFiles InstallFinalize".Split(' '))Row("AdminExecuteSequence",act,null,n+=100);
 db.Commit();
 }
}
