using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Web.Script.Serialization;

static class Native {
 [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int h2,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool GetVolumeNameForVolumeMountPoint(string p,StringBuilder b,int n);
 public static string Volume(string p) { try {var b=new StringBuilder(1024); return GetVolumeNameForVolumeMountPoint(Path.GetPathRoot(p),b,b.Capacity)?b.ToString():"";}catch{return "";} }
}
public class Entry {public string Path{get;set;} public string Title{get;set;} public long At{get;set;} public bool Link{get;set;} public bool Manual{get;set;} }
public class Disk {public string Day{get;set;} public long Base{get;set;} }
public class Saved { public string Target{get;set;} public string Volume{get;set;} public List<string> Watch{get;set;} public List<Entry> Items{get;set;} public List<string> Ignored{get;set;} public Dictionary<string,Disk> Disks{get;set;} }
sealed class Inbox {
 public Saved State; public readonly string Db; public readonly JavaScriptSerializer Json=new JavaScriptSerializer();
 readonly Dictionary<string,string> last=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public Inbox(string db,bool real) {
  Db=db; try{State=Json.Deserialize<Saved>(File.ReadAllText(db));}catch{}
  if(State==null)State=new Saved();
  if(State.Items==null)State.Items=new List<Entry>();
  if(State.Ignored==null)State.Ignored=new List<string>();
  if(State.Disks==null)State.Disks=new Dictionary<string,Disk>();
  if(State.Watch==null) {
   State.Watch=new List<string>();if(real) {
    object key=null;try{key=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null);}catch{}
    string downloads=key!=null?Environment.ExpandEnvironmentVariables(key.ToString()):System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    State.Watch.Add(downloads);
    string shotId="{B7BEDE81-DF94-4682-A7D8-57A52620B86F}";
    object shot=null;try{shot=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",shotId,null);}catch{}
    State.Watch.Add(shot!=null?Environment.ExpandEnvironmentVariables(shot.ToString()):System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots"));
    try {
     string d=System.IO.Path.GetPathRoot(downloads), win=System.IO.Path.GetPathRoot(Environment.SystemDirectory);
     if(SpaceTree.IsLocalPath(downloads)&&!String.Equals(d,win,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(downloads)){
      var parent=Directory.GetParent(downloads);var volume=Native.Volume(downloads);
      if(parent!=null&&!String.IsNullOrEmpty(volume)){State.Target=System.IO.Path.Combine(parent.FullName,"落点");State.Volume=volume;}
     }
    }catch{}
   }
  }
 }
 public void Save() {var folder=Path.GetDirectoryName(Db);Directory.CreateDirectory(folder);var t=Db+".tmp";File.WriteAllText(t,Json.Serialize(State),new UTF8Encoding(false));if(File.Exists(Db)){File.Replace(t,Db,null);}else File.Move(t,Db);}
 public static bool IsTemp(string p){var e=Path.GetExtension(p).ToLowerInvariant();return new[]{".crdownload",".part",".partial",".tmp",".download",".opdownload",".lnk",".url"}.Contains(e)||Path.GetFileName(p).StartsWith("~");}
 public void Put(string p,string title,bool link,bool manual,long time=0) {
  var old=State.Items.FirstOrDefault(x=>string.Equals(x.Path,p,link?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase));if(old!=null){if(!manual)return;State.Items.Remove(old);}
  State.Items.Add(new Entry{Path=p,Title=title,Link=link,Manual=manual,At=time==0?DateTime.UtcNow.Ticks:time});
  State.Items=State.Items.OrderByDescending(x=>x.At).Take(600).ToList();
 }
 public static bool Web(string s,out Uri u){return Uri.TryCreate(s,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https")&&string.IsNullOrEmpty(u.UserInfo)&&!string.IsNullOrEmpty(u.Host);}
 public static string Kind(Entry i) {
  if(i.Link)return "链接";
  var e=Path.GetExtension(i.Path).ToLowerInvariant();
  if(new[]{".jpg",".jpeg",".png",".gif",".webp",".bmp",".avif",".svg",".heic",".tif",".ico"}.Contains(e))return "图片";
  if(new[]{".mp4",".mkv",".mov",".avi",".webm",".mpg",".m4v"}.Contains(e))return "视频";
  if(new[]{".pdf",".doc",".docx",".xls",".xlsx",".ppt",".pptx",".txt",".md",".csv",".rtf"}.Contains(e))return "文档";
  if(new[]{".zip",".7z",".rar",".tar",".gz"}.Contains(e))return "压缩包";
  if(new[]{".mp3",".wav",".m4a",".flac",".aac",".ogg"}.Contains(e))return "音频";
  return "其他";
 }
 public sealed class WatchScan {
  public readonly Dictionary<string,string> Seen=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public readonly List<Entry> Arrivals=new List<Entry>();
  public readonly HashSet<string> CompleteFolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 }
 readonly HashSet<string> scannedOnce=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public string[] CaptureFolders(){return State.Watch.Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToArray();}
 public Dictionary<string,string> CaptureLast(){return new Dictionary<string,string>(last,StringComparer.OrdinalIgnoreCase);}
 public string[] Ignored(){return State.Ignored.ToArray();}
 public static WatchScan Probe(string[] folders,Dictionary<string,string> prior,string[] ignored){
  var result=new WatchScan();var exclude=new HashSet<string>(ignored,StringComparer.OrdinalIgnoreCase);long min=DateTime.Today.AddDays(-1).ToUniversalTime().Ticks;
  foreach(var folder in folders){try{
   if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)continue;
   int n=0; bool clipped=false;
   foreach(var p in Directory.EnumerateFiles(folder)){
    if(++n>4000){clipped=true;break;}if(IsTemp(p)||exclude.Contains(p))continue;
    try{var f=new FileInfo(p);if((f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0||f.Length==0)continue;
     var sig=f.Length+":"+f.LastWriteTimeUtc.Ticks; result.Seen[p]=sig; string old;
     if(!prior.TryGetValue(p,out old)||old!=sig||f.CreationTimeUtc.Ticks<min)continue;
     try{using(var read=File.Open(p,FileMode.Open,FileAccess.Read,FileShare.None)){} }catch{continue;}
     result.Arrivals.Add(new Entry{Path=p,Title=f.Name,At=Math.Min(DateTime.UtcNow.Ticks,f.CreationTimeUtc.Ticks)});
    }catch{}
   }
   if(!clipped)result.CompleteFolders.Add(folder);
  }catch{}}
  return result;
 }
 public bool ApplyScan(WatchScan r){
  last.Clear();foreach(var kv in r.Seen)last[kv.Key]=kv.Value;
  foreach(var f in r.CompleteFolders)scannedOnce.Add(f);
  var existing=new HashSet<string>(State.Items.Where(x=>!x.Link).Select(x=>x.Path),StringComparer.OrdinalIgnoreCase);
  var suppressed=new HashSet<string>(State.Ignored,StringComparer.OrdinalIgnoreCase);
  bool changed=false;
  foreach(var a in r.Arrivals.OrderByDescending(x=>x.At).Take(160))if(!existing.Contains(a.Path)&&!suppressed.Contains(a.Path)){Put(a.Path,a.Title,false,false,a.At);changed=true;}
  int removed=State.Items.RemoveAll(i=>!i.Link&&!i.Manual&&r.CompleteFolders.Contains(Path.GetDirectoryName(i.Path))&&!r.Seen.ContainsKey(i.Path));
  if(changed||removed!=0)Save();return changed||removed!=0;
 }
 public bool WatchTick(){return ApplyScan(Probe(CaptureFolders(),CaptureLast(),Ignored()));}

 public bool TargetOk(){try{
  if(String.IsNullOrEmpty(State.Target)||String.IsNullOrEmpty(State.Volume)||!String.Equals(Native.Volume(State.Target),State.Volume,StringComparison.OrdinalIgnoreCase))return false;
  var at=new DirectoryInfo(State.Target); for(;at!=null;at=at.Parent)if(at.Exists&&(at.Attributes&FileAttributes.ReparsePoint)!=0)return false;
  return true;
 }catch{return false;}}
 public string SaveBitmap(Image img){if(!TargetOk())return null;if((long)img.Width*img.Height>40000000L)return null;
  Directory.CreateDirectory(State.Target); if(!TargetOk())return null;
  string p=Path.Combine(State.Target,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png");
  var temp=p+".tmp";try{using(var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))img.Save(f,System.Drawing.Imaging.ImageFormat.Png);if(!TargetOk())throw new IOException("Target volume changed");File.Move(temp,p);return p;}finally{if(TargetOk()&&File.Exists(temp))File.Delete(temp);}
 }
 public static Uri PickUrl(IDataObject d){
  foreach(string field in new[]{"UniformResourceLocatorW","UniformResourceLocator","text/x-moz-url",DataFormats.UnicodeText,DataFormats.Text}){
   try { object v=d.GetData(field,false);string s=v as string;var m=v as MemoryStream;if(s==null&&m!=null&&m.Length<200000)s=(field.EndsWith("W")||field=="text/x-moz-url"?Encoding.Unicode:Encoding.UTF8).GetString(m.ToArray());if(s==null)continue;
    var line=s.Trim('\uFEFF','\0',' ','\r','\n').Split('\r','\n','\0')[0].Trim();Uri u;if(Web(line,out u))return u;
   }catch{}
  }
  var html=Html(d); if(html!=null){foreach(string k in new[]{"img","video","a"}){var attr=k=="a"?"href":"src";var m=Regex.Match(html,"<"+k+"\\b[^>]*?\\b"+attr+"\\s*=\\s*['\"]([^'\"]+)['\"]",RegexOptions.IgnoreCase);Uri u;if(m.Success&&Web(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value),out u))return u;}}
  return null;
 }
 public static string Html(IDataObject d){try{return d.GetData(DataFormats.Html,false) as string;}catch{return null;}}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
 [DllImport("ole32.dll")] static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM medium);
 [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
 [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
 internal static MemoryStream GetVirtualImage(IDataObject data) {
  var native=data as System.Runtime.InteropServices.ComTypes.IDataObject; if(native==null)return null;
  var fmt=new System.Runtime.InteropServices.ComTypes.FORMATETC{ cfFormat=unchecked((short)RegisterClipboardFormat("FileContents")), dwAspect=System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,lindex=0,tymed=System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM|System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL };
  System.Runtime.InteropServices.ComTypes.STGMEDIUM med=default(System.Runtime.InteropServices.ComTypes.STGMEDIUM);bool got=false;
  const int Max=24*1024*1024;
  try{
   native.GetData(ref fmt,out med);got=true;
   if(med.tymed==System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM){
    var st=(System.Runtime.InteropServices.ComTypes.IStream)Marshal.GetObjectForIUnknown(med.unionmember);
    IntPtr n=Marshal.AllocCoTaskMem(4);try{
     var result=new MemoryStream();var buf=new byte[16384];try{
      while(true){Marshal.WriteInt32(n,0);st.Read(buf,buf.Length,n);int used=Marshal.ReadInt32(n);if(used<0||used>buf.Length||result.Length+used>Max){result.Dispose();return null;}if(used==0)break;result.Write(buf,0,used);}
      result.Position=0;return result;
     }catch{result.Dispose();throw;}
    }finally{Marshal.FreeCoTaskMem(n); if(Marshal.IsComObject(st))Marshal.ReleaseComObject(st);}
   }
   if(med.tymed==System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL){ulong len=GlobalSize(med.unionmember).ToUInt64();if(len==0||len>Max)return null;IntPtr b=GlobalLock(med.unionmember); if(b==IntPtr.Zero)return null;try{var bytes=new byte[(int)len];Marshal.Copy(b,bytes,0,bytes.Length);return new MemoryStream(bytes);}finally{GlobalUnlock(med.unionmember);}}
  }catch{}finally{if(got)ReleaseStgMedium(ref med);}return null;
 }
 public static Bitmap BitmapFrom(IDataObject d){
  try{var img=d.GetData(DataFormats.Bitmap,true) as Image;if(img!=null && (long)img.Width*img.Height<=40000000L)return new Bitmap(img);}catch{}
  try{var h=Html(d);if(h!=null&&h.Length<12000000){var m=Regex.Match(h,"src\\s*=\\s*['\"]data:image/(?:png|jpeg|gif|bmp|webp);base64,([A-Za-z0-9+/=]+)['\"]",RegexOptions.IgnoreCase);if(m.Success){using(var b=new MemoryStream(Convert.FromBase64String(m.Groups[1].Value)))using(var img=Image.FromStream(b,true,true))if((long)img.Width*img.Height<=40000000L)return new Bitmap(img);}}}catch{}
  try{var m=d.GetData("FileContents",false) as MemoryStream;if(m!=null&&m.Length>0&&m.Length<24*1024*1024){m.Position=0;using(var img=Image.FromStream(m,true,true))if((long)img.Width*img.Height<=40000000L)return new Bitmap(img);}}catch{}
  try{using(var m=GetVirtualImage(d))if(m!=null)using(var img=Image.FromStream(m,true,true))if((long)img.Width*img.Height<=40000000L)return new Bitmap(img);}catch{}
  return null;
 }
 public string Import(IDataObject data,out List<string> added){
  added=new List<string>();var paths=data.GetData(DataFormats.FileDrop,false) as string[];
  if(paths!=null){foreach(var p in paths.Take(48)){try{if(Path.IsPathRooted(p)&&!p.StartsWith(@"\\")&&!IsTemp(p)&&File.Exists(p)&&(File.GetAttributes(p)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0){Put(p,Path.GetFileName(p),false,true);added.Add(p);}}catch{}}}
  if(added.Count>0){var included=added.ToArray();State.Ignored.RemoveAll(x=>included.Contains(x,StringComparer.OrdinalIgnoreCase));Save();return added.Count==1?"已收文件":"已收 "+added.Count+" 项";}
  var u=PickUrl(data);
  using(var img=BitmapFrom(data)){
   if(img!=null){var p=SaveBitmap(img); if(p!=null){Put(p,"网页图片 · "+DateTime.Now.ToString("HH:mm:ss"),false,true);added.Add(p);Save();return "已收图片";} if(u==null)return "接收盘未就绪，未保存";}
  }
  if(u!=null){string name=Path.GetFileName(u.AbsolutePath);try{name=Uri.UnescapeDataString(name);}catch{}if(String.IsNullOrWhiteSpace(name))name=u.Host;name=new string(name.Where(c=>!Char.IsControl(c)).Take(120).ToArray());Put(u.AbsoluteUri,name,true,true);added.Add(u.AbsoluteUri);Save();return "已收链接";}
  return "没有可收的文件或链接";
 }
}
