using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;

sealed class SpaceItem {
 public string Path,Name;public bool Folder,Temp; public long Bytes,Files,Stamp;
}
sealed class SpaceCategory {
 public string Key,Name,Advice;
 public long Bytes,Count;
 public SpaceItem[] Top;
 public bool Safe;
}
sealed class SpaceSnapshot {
 public string Path; public SpaceItem[] Items,Largest,All;public SpaceCategory[] Categories; public long Bytes,Files;public int Skipped;public bool Complete;public DateTime At;
}
sealed class SpaceBox {public SpaceItem Item;public RectangleF Bounds;public double VisualBytes,TargetBytes;}
static class SpaceTree {
 public static readonly string[] CategoryKeys={"temp","video","images","archives","downloads","apps","system","other"};
 public static readonly string[] CategoryNames={"旧临时文件","视频和音频","图片和设计","压缩包和安装包","其他下载","应用和游戏","系统及应用数据","其他个人文件"};
 public static readonly string[] CategoryAdvice={"可清 · 仅旧临时文件","选后可回收","选后可回收","选后可回收","选后可回收","用系统卸载","受保护 · 不直接清","选后可回收"};
 static readonly HashSet<string> Media=new HashSet<string>(".mp4 .mov .mkv .webm .avi .mxf .mpg .wmv .wav .mp3 .flac .aac .m4v .m4a .aiff .opus".Split(' '),StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> Images=new HashSet<string>(".png .jpg .jpeg .heic .avif .raw .dng .tiff .gif .bmp .webp .psd .exr .ai .blend .svg .tif".Split(' '),StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> Packages=new HashSet<string>(".zip .rar .7z .tar .gz .iso .msi .msix .dmg .apk .cab .bz2 .xz .wim".Split(' '),StringComparer.OrdinalIgnoreCase);
 static readonly string userTemp=CleanScan.TempPath.TrimEnd('\\')+"\\";
 public static string Bucket(FileInfo f,DateTime asOf){
  var p=f.FullName;var rel=p.Substring(Math.Min(3,p.Length));var top=rel.Split('\\');
  if(p.StartsWith(userTemp,StringComparison.OrdinalIgnoreCase)&&String.Equals(f.DirectoryName,CleanScan.TempPath,StringComparison.OrdinalIgnoreCase)&&CleanScan.Eligible(f,asOf))return "temp";
  if(top.Any(t=>String.Equals(t,"steamapps",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"SteamLibrary",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"Program Files",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"Program Files (x86)",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"WindowsApps",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"WpSystem",StringComparison.OrdinalIgnoreCase)))return "apps";
  if(top.Any(t=>String.Equals(t,"Windows",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"AppData",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"ProgramData",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"$RECYCLE.BIN",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"Recovery",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"System Volume Information",StringComparison.OrdinalIgnoreCase))||(f.Attributes&(FileAttributes.System|FileAttributes.Offline|FileAttributes.Encrypted|FileAttributes.ReadOnly))!=0)return "system";
  var ext=f.Extension;
  if(Media.Contains(ext))return "video";
  if(Images.Contains(ext))return "images";
  if(Packages.Contains(ext)||top.Any(t=>String.Equals(t,"Downloads",StringComparison.OrdinalIgnoreCase))&&(ext==".exe"||ext==".msu"))return "archives";
  if(top.Any(t=>String.Equals(t,"Downloads",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"下载",StringComparison.OrdinalIgnoreCase)))return "downloads";
  return "other";
 }

 public static bool IsLocalPath(string p){
  try{var root=Path.GetPathRoot(p);return p!=null&&root!=null&&root.Length==3&&root[1]==':'&&root[2]=='\\'&&!p.StartsWith(@"\\")&&Path.IsPathRooted(p);}catch{return false;}
 }
 public static SpaceSnapshot Scan(string root,CancellationToken token,Action<SpaceSnapshot> publish,bool clean=false){
  var totals=new List<SpaceItem>();
  var largest=new SortedSet<SpaceItem>(Comparer<SpaceItem>.Create((a,b)=>{int n=b.Bytes.CompareTo(a.Bytes);return n!=0?n:StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path);}));
  Func<SpaceItem,SpaceItem> clone=t=>new SpaceItem{Path=t.Path,Name=t.Name,Folder=t.Folder,Bytes=t.Bytes,Files=t.Files,Stamp=t.Stamp};int skips=0;long files=0,bytes=0,step=0;
  var clock=Stopwatch.StartNew();long next=140;var started=DateTime.UtcNow;
  var sums=new long[CategoryKeys.Length];var counts=new long[CategoryKeys.Length];
  var tops=CategoryKeys.Select(k=>new SortedSet<SpaceItem>(largest.Comparer)).ToArray();

  Func<bool,SpaceSnapshot> copy=end=>{
   var sorted=totals.Where(t=>t.Bytes>0).OrderByDescending(t=>t.Bytes).ThenBy(t=>t.Name,StringComparer.OrdinalIgnoreCase).ToList();
   var items=sorted.Take(65).Select(clone).ToList();
   if(sorted.Count>65){var other=sorted.Skip(65).ToList();items.Add(new SpaceItem{Name="其他 "+other.Count+" 项",Bytes=other.Sum(t=>t.Bytes),Files=other.Sum(t=>t.Files)});}
   return new SpaceSnapshot{Path=root,Items=items.ToArray(),All=clean?totals.OrderByDescending(t=>t.Bytes).ThenBy(t=>t.Name,StringComparer.OrdinalIgnoreCase).Take(600).Select(clone).ToArray():null,Largest=clean?largest.ToArray():null,Categories=clean?CategoryKeys.Select((k,i)=>new SpaceCategory{Key=k,Name=CategoryNames[i],Advice=CategoryAdvice[i],Safe=i==0,Bytes=sums[i],Count=counts[i],Top=tops[i].ToArray()}).Where(z=>z.Count>0).OrderByDescending(z=>z.Safe).ThenByDescending(z=>z.Bytes).ToArray():null,Bytes=bytes,Files=files,Skipped=skips,Complete=end,At=DateTime.Now};
  };
  if(!IsLocalPath(root))return new SpaceSnapshot{Path=root,Items=new SpaceItem[0],Skipped=1,Complete=true,At=DateTime.Now};
  Action<SpaceItem,FileInfo> count=(item,f)=>{
   try{
    if((f.Attributes&FileAttributes.ReparsePoint)!=0){skips++;return;}
    long n=f.Length;item.Bytes+=n;item.Files++;files++;bytes+=n;
    if(clean&&n>0){
     var i=Array.IndexOf(CategoryKeys,Bucket(f,started));sums[i]+=n;counts[i]++;
     var t=tops[i];bool overall=largest.Count<200||n>=largest.Max.Bytes;
     if(overall||t.Count<160||n>=t.Max.Bytes){
      var leaf=new SpaceItem{Path=f.FullName,Name=f.Name,Folder=false,Bytes=n,Files=1,Temp=i==0,Stamp=f.LastWriteTimeUtc.Ticks};
      if(overall){largest.Add(leaf);if(largest.Count>200)largest.Remove(largest.Max);}
      t.Add(leaf);if(t.Count>160)t.Remove(t.Max);
     }
    }
    if(clean&&!item.Folder)item.Stamp=f.LastWriteTimeUtc.Ticks;
   }catch(IOException){skips++;}catch(UnauthorizedAccessException){skips++;}
   if((++step&127)==0){token.ThrowIfCancellationRequested();if(clock.ElapsedMilliseconds>=next){publish(copy(false));next=clock.ElapsedMilliseconds+265;}if((step&4095)==0)Thread.Sleep(10);}
  };
  Action<SpaceItem,DirectoryInfo,int> visit=null;
  visit=(bucket,dir,depth)=>{
   token.ThrowIfCancellationRequested();
   if(depth>120){skips++;return;}
   try{
    if((dir.Attributes&FileAttributes.ReparsePoint)!=0){skips++;return;}
    foreach(var fs in dir.EnumerateFileSystemInfos()){
     token.ThrowIfCancellationRequested();
     var child=fs as DirectoryInfo;
     if(child!=null)visit(bucket,child,depth+1);else if(fs is FileInfo)count(bucket,(FileInfo)fs);
    }
   }catch(IOException){skips++;}catch(UnauthorizedAccessException){skips++;}catch(System.Security.SecurityException){skips++;}
  };
  try{
   var d=new DirectoryInfo(root);
   for(var check=d;check!=null;check=check.Parent)if((check.Attributes&FileAttributes.ReparsePoint)!=0)return new SpaceSnapshot{Path=root,Items=new SpaceItem[0],Skipped=1,Complete=true,At=DateTime.Now};
   var list=d.EnumerateFileSystemInfos().ToList();
   foreach(var fs in list){
    token.ThrowIfCancellationRequested();
    var item=new SpaceItem{Path=fs.FullName,Name=fs.Name,Folder=fs is DirectoryInfo};totals.Add(item);
    if(item.Folder){visit(item,(DirectoryInfo)fs,0);try{item.Stamp=Directory.GetLastWriteTimeUtc(item.Path).Ticks;}catch{}}else if(fs is FileInfo)count(item,(FileInfo)fs);
    if(clock.ElapsedMilliseconds>=next){publish(copy(false));next=clock.ElapsedMilliseconds+265;}
   }
  }catch(IOException){skips++;}catch(UnauthorizedAccessException){skips++;}catch(System.Security.SecurityException){skips++;}
  return copy(true);
 }
 static double Score(List<Tuple<SpaceItem,double>> row,double side){
  if(row.Count==0||side<=0)return double.PositiveInfinity;
  double sum=row.Sum(n=>n.Item2),min=row.Min(n=>n.Item2),max=row.Max(n=>n.Item2);
  return Math.Max(side*side*max/(sum*sum),sum*sum/(side*side*min));
 }
 public static List<SpaceBox> Layout(SpaceSnapshot model,RectangleF scene){
  var result=new List<SpaceBox>();if(model==null||scene.Width<1||scene.Height<1)return result;
  var items=model.Items.Where(x=>x.Bytes>0).OrderByDescending(x=>x.Bytes).ToList();double sum=items.Sum(x=>(double)x.Bytes);if(sum<=0)return result;
  double area=(double)scene.Width*scene.Height;
  var ws=items.Select(x=>Tuple.Create(x,x.Bytes/sum*area)).ToList();
  var remaining=scene;var row=new List<Tuple<SpaceItem,double>>();
  Action flush=()=>{
   if(row.Count==0)return;
   var s=row.Sum(n=>n.Item2);
   bool portrait=remaining.Width>=remaining.Height;
   float width=portrait?(float)Math.Min(remaining.Width,s/remaining.Height):remaining.Width;
   float height=portrait?remaining.Height:(float)Math.Min(remaining.Height,s/remaining.Width);
   float off=0;
   foreach(var n in row){
    float a=portrait?(float)(height*n.Item2/s):(float)(width*n.Item2/s);
    result.Add(new SpaceBox{Item=n.Item1,Bounds=portrait?new RectangleF(remaining.X,remaining.Y+off,width,a):new RectangleF(remaining.X+off,remaining.Y,a,height)});off+=a;
   }
   remaining=portrait?new RectangleF(remaining.X+width,remaining.Y,Math.Max(.0001f,remaining.Width-width),remaining.Height):new RectangleF(remaining.X,remaining.Y+height,remaining.Width,Math.Max(.0001f,remaining.Height-height));row.Clear();
  };
  int i=0;
  while(i<ws.Count){
   double side=Math.Min(remaining.Height,remaining.Width);
   var candidate=ws[i];
   double before=Score(row,side);row.Add(candidate);
   if(row.Count==1||Score(row,side)<=before){i++;continue;}
   row.RemoveAt(row.Count-1);flush();
  }
  flush();return result;
 }
}