using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;

static class MediaPreview {
 static readonly Lazy<string> Ffmpeg=new Lazy<string>(FindFfmpeg);
 static readonly SemaphoreSlim Slots=new SemaphoreSlim(2,2);
 static string FindFfmpeg(){
  var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Packages");
  try {
   foreach(var pkg in Directory.GetDirectories(root,"Gyan.FFmpeg_Microsoft.Winget.Source_*"))
    foreach(var leaf in Directory.GetDirectories(pkg,"ffmpeg-*").OrderByDescending(x=>x)){
     var p=Path.Combine(leaf,"bin","ffmpeg.exe");if(File.Exists(p))return p;
    }
  }catch{}
  var app=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bin","ffmpeg.exe");return File.Exists(app)?app:null;
 }
 public static string Tool {get{return Ffmpeg.Value;}}
 static string Q(string s){return "\""+s+"\"";}
 public static Bitmap Decode(string p,bool video,int limit){
  Slots.Wait();try{
   if(!Path.IsPathRooted(p)||p.StartsWith(@"\\")||p.Contains("\"")||!File.Exists(p))return null;
   if(!video){
    try{using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var i=Image.FromStream(f,false,false)) {
       if((long)i.Width*i.Height>100000000L)return null;
       try{if(i.PropertyIdList.Contains(0x112)){int o=i.GetPropertyItem(0x112).Value[0];if(o==6)i.RotateFlip(RotateFlipType.Rotate90FlipNone);if(o==3)i.RotateFlip(RotateFlipType.Rotate180FlipNone);if(o==8)i.RotateFlip(RotateFlipType.Rotate270FlipNone);}}catch{}
       return Resize(i,limit);
      }
    }catch{}
   }
   if(Tool==null)return null;
   if(video){var f=Run(p,limit,"-ss 2 ");if(f!=null)return f;}
   return Run(p,limit,"");
  }catch{return null;}finally{Slots.Release();}
 }
 static Bitmap Resize(Image i,int limit){
  double a=Math.Min(1,Math.Min((double)limit/i.Width,(double)limit/i.Height));
  var b=new Bitmap(Math.Max(1,(int)(i.Width*a)),Math.Max(1,(int)(i.Height*a)),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(i,0,0,b.Width,b.Height);}return b;
 }
 static Bitmap Run(string p,int size,string seek){
  using(var job=new Process()){
   job.StartInfo=new ProcessStartInfo(Tool,"-hide_banner -loglevel error -nostdin -protocol_whitelist file,pipe -threads 1 "+seek+"-i "+Q(p)+" -map 0:v:0 -an -sn -dn -frames:v 1 -filter_threads 1 -vf \"scale="+size+":"+size+":force_original_aspect_ratio=decrease\" -threads 1 -c:v png -f image2pipe pipe:1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   job.Start();job.ErrorDataReceived+=(s,e)=>{};job.BeginErrorReadLine();
   try{
    using(var ms=new MemoryStream()){
     var io=job.StandardOutput.BaseStream.CopyToAsync(ms);
     if(!job.WaitForExit(2200)){job.Kill();job.WaitForExit(300);return null;}
     if(!io.Wait(400)||job.ExitCode!=0||ms.Length==0||ms.Length>4000000)return null;ms.Position=0;
     using(var i=Image.FromStream(ms))return new Bitmap(i);
    }
   }finally{try{if(!job.HasExited)job.Kill();}catch{}}
  }
 }
}