using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Independently implemented: preview -> choose -> confirm, inspired by BleachBit.
// Kept native and dependency-free. No external recipes or arbitrary cleaner commands.
sealed class CleanLeaf {
 public string Path,Base;
 public long Bytes,Ticks;
 public int AgeHours;
}
sealed class CleanGroup {
 public readonly string Key,Name,Hint;
 public bool Available,Partial;
 public readonly List<CleanLeaf> Files=new List<CleanLeaf>();
 public long Bytes{get{return Files.Sum(x=>x.Bytes);}}
 public CleanGroup(string key,string name,string hint){Key=key;Name=name;Hint=hint;}
}
sealed class CleanOutcome {public int Removed,Skipped;public long LogicalBytes;public bool VolumeChanged;}
sealed class CleanScan {
 public bool BinKnown;
 public long BinBytes,BinCount;
 public string Root,Volume;
 public DateTime At;
 public readonly List<CleanGroup> Groups=new List<CleanGroup>();
 public bool TempKnown{get{return Groups.Any(g=>g.Key=="temp"&&g.Available&&!g.Partial);}}
 public static string TempPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp");}}
 static readonly FileAttributes Protected=FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Encrypted|FileAttributes.ReadOnly;
 const long MinBytes=1024L*1024;
 [StructLayout(LayoutKind.Sequential)] struct RecycleBinInfo { public int Size; public long Bytes,Count; }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHQueryRecycleBin(string root,ref RecycleBinInfo info);
 internal static bool Eligible(FileInfo f,DateTime now){
  string ext=f.Extension.ToLowerInvariant();
  return (ext==".tmp"||ext==".log"||ext==".etl")&&f.LastWriteTimeUtc<=now.AddHours(-48)&&(f.Attributes&Protected)==0;
 }
 static bool IsRoot(string p){return p!=null&&p.Length==3&&Char.IsLetter(p[0])&&p[1]==':'&&p[2]=='\\';}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool OnDisk(string p,string disk){return Same(Path.GetPathRoot(p),disk);}
 static bool SafeDir(string p){
  try{for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)if(!d.Exists||(d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;return true;}catch{return false;}
 }
 static bool DirectSafe(string p,string root){
  try{return Same(Path.GetFullPath(p),p)&&p.IndexOf(':',2)<0&&p.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)&&SafeDir(Path.GetDirectoryName(p));}catch{return false;}
 }
 static void Collect(CleanGroup g,string root,bool temp,DateTime now,CancellationToken ct,Stopwatch total=null,int ageHours=48,string onlyExtension=null,bool topOnly=false){
  if(!Directory.Exists(root))return;
  if(total!=null&&total.ElapsedMilliseconds>3500){g.Partial=true;return;}
  if(!SafeDir(root)){g.Partial=true;return;}
  g.Available=true;var clock=Stopwatch.StartNew();int visited=0;
  var todo=new Stack<Tuple<DirectoryInfo,int>>();todo.Push(Tuple.Create(new DirectoryInfo(root),0));
  while(todo.Count>0){
   ct.ThrowIfCancellationRequested();
   var dir=todo.Pop();
   try{
    if(!SafeDir(dir.Item1.FullName)){g.Partial=true;continue;}
    foreach(var entry in dir.Item1.EnumerateFileSystemInfos()){
     ct.ThrowIfCancellationRequested();
     if(++visited>4500||g.Files.Count>=2500||clock.ElapsedMilliseconds>900||(total!=null&&total.ElapsedMilliseconds>3500)){g.Partial=true;return;}
     try{
      var info=entry as FileInfo;
      if(info!=null){
       if((info.Attributes&Protected)!=0)continue;
       if(info.LastWriteTimeUtc>now.AddHours(-ageHours)||temp&&!Eligible(info,now)||onlyExtension!=null&&!Same(info.Extension,onlyExtension))continue;
       if(info.Length<=0)continue;
       g.Files.Add(new CleanLeaf{Path=info.FullName,Base=root,Bytes=info.Length,Ticks=info.LastWriteTimeUtc.ToFileTimeUtc(),AgeHours=ageHours});
      }else if(!temp&&!topOnly&&entry is DirectoryInfo&&(entry.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0){
       if(dir.Item2<5)todo.Push(Tuple.Create((DirectoryInfo)entry,dir.Item2+1));else g.Partial=true;
      }
     }catch(IOException){g.Partial=true;}catch(UnauthorizedAccessException){g.Partial=true;}
    }
   }catch(IOException){g.Partial=true;}catch(UnauthorizedAccessException){g.Partial=true;}
  }
 }
 static bool BrowserProfile(string name){
  if(name=="Default")return true;
  int k;return name.StartsWith("Profile ",StringComparison.Ordinal)&&Int32.TryParse(name.Substring(8),out k)&&k>=0&&name=="Profile "+k;
 }
 public static CleanScan Read(string root,CancellationToken ct=default(CancellationToken)) {
  var o=new CleanScan{Root=root,At=DateTime.UtcNow};
  if(!IsRoot(root))return o;
  try{var drv=new DriveInfo(root);if(!drv.IsReady||drv.DriveType!=DriveType.Fixed)return o;o.Volume=Native.Volume(root);}catch{return o;}
  try{var i=new RecycleBinInfo{Size=Marshal.SizeOf(typeof(RecycleBinInfo))};if(SHQueryRecycleBin(root,ref i)>=0){o.BinKnown=true;o.BinBytes=i.Bytes;o.BinCount=i.Count;}}catch{}
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(String.IsNullOrEmpty(local)||!OnDisk(local,root))return o;
  o.ReadRules(local,ct);
  return o;
 }
 void ReadRules(string local,CancellationToken ct){
  var temp=new CleanGroup("temp","旧临时文件","仅 48 小时前的临时文件和日志");
  var gpu=new CleanGroup("gpu","图形缓存","DirectX / NVIDIA · 可重新生成");
  var browser=new CleanGroup("web","网页缓存","Chrome / Edge / Brave / Firefox · 保留登录和历史");
  var dumps=new CleanGroup("dumps","旧崩溃转储","Windows 本地诊断文件 · 仅 30 天以前");
  Groups.AddRange(new[]{temp,gpu,browser,dumps});var budget=Stopwatch.StartNew();
  Collect(temp,Path.Combine(local,"Temp"),true,At,ct,budget);
  Collect(dumps,Path.Combine(local,"CrashDumps"),false,At,ct,budget,720,".dmp",true);
  foreach(var p in new[]{@"D3DSCache",@"NVIDIA\DXCache"})Collect(gpu,Path.Combine(local,p),false,At,ct,budget);
  string[] names={@"Google\Chrome\User Data",@"Microsoft\Edge\User Data",@"BraveSoftware\Brave-Browser\User Data",@"Mozilla\Firefox\Profiles"};
  for(int idx=0;idx<names.Length;idx++){
   var source=new CleanGroup("provider","","");bool firefox=idx==3;
   var profileRoot=Path.Combine(local,names[idx]);if(!Directory.Exists(profileRoot))continue;
   if(!SafeDir(profileRoot)){browser.Partial=true;continue;}
   try{
    if(budget.ElapsedMilliseconds>3500){browser.Partial=true;break;}
    var profiles=new DirectoryInfo(profileRoot).EnumerateDirectories().Take(65).ToList();
    if(profiles.Count>64)source.Partial=true;
    var matching=profiles.Take(64).Where(d=>firefox||BrowserProfile(d.Name)).ToList();
    if(matching.Count>8)source.Partial=true;
    foreach(var profile in matching.Take(8)){
     ct.ThrowIfCancellationRequested();
     foreach(var folder in firefox?new[]{@"cache2\entries"}:new[]{"Cache","Code Cache","GPUCache"}){
      if(source.Files.Count>=2500){source.Partial=true;break;}
      Collect(source,Path.Combine(profile.FullName,folder),false,At,ct,budget);
     }
    }
   }catch(UnauthorizedAccessException){source.Partial=true;}catch(IOException){source.Partial=true;}
   browser.Available|=source.Available;browser.Partial|=source.Partial;browser.Files.AddRange(source.Files);
  }
 }
 internal static CleanScan RuleFixture(string dir,DateTime now){
  var o=new CleanScan{Root=Path.GetPathRoot(dir),Volume=Native.Volume(dir),At=now};
  o.ReadRules(dir,CancellationToken.None);return o;
 }
 public static CleanScan Fixture(string dir,DateTime now){
  var o=new CleanScan{Root=Path.GetPathRoot(dir),Volume=Native.Volume(dir),At=now};var g=new CleanGroup("temp","旧临时文件","测试目录");Collect(g,dir,true,now,CancellationToken.None);o.Groups.Add(g);return o;
 }
 public static bool Selectable(CleanGroup g){return g.Files.Count>0&&g.Bytes>=MinBytes;}
 public List<CleanLeaf> Selected(IEnumerable<string> keys){
  var pick=new HashSet<string>(keys,StringComparer.Ordinal);
  return Groups.Where(g=>pick.Contains(g.Key)&&Selectable(g)).SelectMany(g=>g.Files).GroupBy(f=>f.Path,StringComparer.OrdinalIgnoreCase).Select(f=>f.First()).ToList();
 }
 // Windows handles pin the identity being deleted: no folders, hardlinks, online-only
 // objects or changed files. Recheck the path resolved by the kernel under the open handle.
 [StructLayout(LayoutKind.Sequential)] struct FileStamp {
  public uint Attributes,CreatedLo,CreatedHi,ReadLo,ReadHi,WriteLo,WriteHi,Volume,SizeHi,SizeLo,Links,IndexHi,IndexLo;
 }
 [StructLayout(LayoutKind.Sequential)] struct Disposition { public byte DeleteFile; }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle f,out FileStamp info);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandle(SafeFileHandle f,StringBuilder path,uint cap,uint flags);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetFileInformationByHandle(SafeFileHandle f,int cls,ref Disposition info,uint n);
 static bool RemoveIdentical(CleanLeaf leaf,string volume){
  if(!DirectSafe(leaf.Path,leaf.Base))return false;
  using(var handle=CreateFile(@"\\?\"+leaf.Path,0x10080,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
   if(handle.IsInvalid)return false;
   FileStamp i;if(!GetFileInformationByHandle(handle,out i))return false;
   if((i.Attributes&(uint)(Protected|FileAttributes.Directory))!=0||i.Links!=1)return false;
   long length=(long)(((ulong)i.SizeHi<<32)|i.SizeLo), stamp=(long)(((ulong)i.WriteHi<<32)|i.WriteLo);
   if(length!=leaf.Bytes||stamp!=leaf.Ticks||stamp>DateTime.UtcNow.AddHours(-leaf.AgeHours).ToFileTimeUtc())return false;
   var path=new StringBuilder(4096);uint n=GetFinalPathNameByHandle(handle,path,(uint)path.Capacity,1);
   if(n==0||n>=path.Capacity||!Same(path.ToString(),volume.TrimEnd('\\')+"\\"+leaf.Path.Substring(3)))return false;
   var d=new Disposition{DeleteFile=1};return SetFileInformationByHandle(handle,4,ref d,1);
  }
 }
 public CleanOutcome Apply(List<CleanLeaf> selected){
  var o=new CleanOutcome();
  if(!IsRoot(Root)||String.IsNullOrEmpty(Volume)||!Same(Native.Volume(Root),Volume)){o.VolumeChanged=true;o.Skipped=selected.Count;return o;}
  var allowed=new HashSet<CleanLeaf>(Groups.Where(Selectable).SelectMany(g=>g.Files));
  foreach(var file in selected){
   try{
    if(!allowed.Remove(file)||!OnDisk(file.Path,Root)||!RemoveIdentical(file,Volume)){o.Skipped++;continue;}
    o.Removed++;o.LogicalBytes+=file.Bytes;
   }catch{o.Skipped++;}
  }
  return o;
 }
 public static void OpenWindowsCleanup(string root){
  if(!IsRoot(root))return;
  var app=Path.Combine(Environment.SystemDirectory,"cleanmgr.exe");
  if(File.Exists(app))Process.Start(new ProcessStartInfo(app,"/d "+root[0]){UseShellExecute=true});
  else Process.Start(new ProcessStartInfo("ms-settings:storagerecommendations"){UseShellExecute=true});
 }
}
