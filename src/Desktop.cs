using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

sealed class EdgeGate {
 double entered=-1,lastY; bool visible; double outside=-1;
 public bool Step(double ms,bool atEdge,bool inside,bool pressed,int y,double quietRadius,bool keep){
  if(pressed){entered=-1;outside=-1;return visible=keep;}
  if(atEdge){if(entered<0||Math.Abs(y-lastY)>quietRadius){entered=ms;lastY=y;}if(ms-entered>=145)visible=true;}
  else entered=-1;
  if(inside||atEdge||keep){outside=-1;if(keep)visible=true;}
  else if(visible){if(outside<0)outside=ms;if(ms-outside>=265){outside=-1;visible=false;}}
  return visible;
 }
 public void Reset(){entered=-1;outside=-1;visible=false;}
}
sealed class EasePanel {
 public double X=0;
 public double Step(bool show,double dt,bool reduced){
  if(reduced)return X=show?1:0;
  var goal=show?1.0:0.0;var tau=show?48.0:36.0;
  X=goal+(X-goal)*Math.Exp(-Math.Max(0,Math.Min(60,dt))/tau);
  if(Math.Abs(goal-X)<0.011)X=goal;return X;
 }
}
static class WinDesk {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint p,out int v,uint flags);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 public static void DpiOn(){try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch{}Native.SetProcessDPIAware();}
 public static double ScaleFor(Rectangle r){try{uint x,y;var m=MonitorFromPoint(new Point(r.Left+r.Width/2,r.Top+r.Height/2),2);if(GetDpiForMonitor(m,0,out x,out y)==0&&x>=72&&x<=384)return x/96d;}catch{}return 1d;}
 public static bool Reduce(){try{int v;return SystemParametersInfo(0x1042,0,out v,0)&&v==0;}catch{return false;}}
}
sealed class Desk:ApplicationContext {
 public readonly Inbox I; public readonly Canvas Pane; public readonly DropTarget Target; public bool DragOut,MenuUp;
 public bool ReceptionActive{get{return Target.Visible;}}
 public readonly Dictionary<string,DiskRead> DriveReads=new Dictionary<string,DiskRead>(StringComparer.OrdinalIgnoreCase);
 public readonly Dictionary<string,List<DiskPoint>> DiskHistory=new Dictionary<string,List<DiskPoint>>(StringComparer.OrdinalIgnoreCase); string[] diskRoots;
 readonly NotifyIcon tray;readonly System.Windows.Forms.Timer clock;readonly ContextMenuStrip menu;readonly PinHotkey hot;
 readonly EdgeGate gate=new EdgeGate();readonly EasePanel motion=new EasePanel();readonly Stopwatch watch=Stopwatch.StartNew();
 bool previousPressed,enabled,scanBusy,sampleBusy,reduced;Point press;
 internal const int DefaultWidth=596,DefaultHeight=688,MinWidth=420,MinHeight=392,MaxWidth=1024,MaxHeight=1040;
 int panelWidth=DefaultWidth,panelHeight=DefaultHeight; public int CardWidth{get;private set;} const int DefaultCardWidth=260; string CardSizeFile{get{return Path.Combine(Path.GetDirectoryName(sizeFile),"gallery-width.txt");}}
 readonly string sizeFile;
 Point sizePointer; Size sizeStart; int? resizeAnchor;
 public int SizeMode{get;private set;} public Size PreferredSize{get{return new Size(panelWidth,panelHeight);}}
 double pinUntil,dropAt,feedbackUntil,lastTick,lastGeometry,lastSample,lastScan,suppressEdgeUntil;
 Rectangle stage,screenBounds,work;double scale=1;
 List<string> previous=new List<string>();
 public Desk(Inbox inbox,bool normal) {
  I=inbox;sizeFile=Path.Combine(Path.GetDirectoryName(inbox.Db),"panel-size.txt");CardWidth=DefaultCardWidth;ReadPanelSize();Pane=new Canvas(this);Target=new DropTarget(this);UpdatePanelLayout();
  if(!normal)return;
  enabled=true; reduced=WinDesk.Reduce();
  menu=new ContextMenuStrip();
  menu.Items.Add("展开落点",null,(s,e)=>Pin(true));menu.Items.Add("重置面板大小",null,(s,e)=>{panelWidth=DefaultWidth;panelHeight=DefaultHeight;resizeAnchor=null;WritePanelSize();UpdatePanelLayout();});menu.Items.Add("切换按时间／类型展示",null,(s,e)=>{Pin(true);Pane.ToggleGrouping();});
  menu.Items.Add("撤销上次收纳",null,(s,e)=>Undo());menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("选择接收目录…",null,(s,e)=>Choose(true));menu.Items.Add("添加最近文件目录…",null,(s,e)=>Choose(false));menu.Items.Add("恢复默认监看目录",null,(s,e)=>ResetWatch());menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出落点",null,(s,e)=>ExitThread());
  tray=new NotifyIcon{Icon=LandingIcon(),Text="落点 · 右边缘唤出",Visible=true,ContextMenuStrip=menu};
  tray.DoubleClick+=(s,e)=>Pin(true);menu.Opening+=(s,e)=>MenuUp=true;menu.Closed+=(s,e)=>MenuUp=false;
  hot=new PinHotkey(()=>Pin(true));
  clock=new System.Windows.Forms.Timer{Interval=16};clock.Tick+=(s,e)=>Tick();clock.Start();
  PrepareHandle();Pane.PrimeRecent();StartScan();StartSample();
 }
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
 static Icon LandingIcon(){using(var b=new Bitmap(32,32))using(var g=Graphics.FromImage(b))using(var pen=new Pen(Color.WhiteSmoke,2f)){
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.HighQuality;using(var fill=new SolidBrush(Color.FromArgb(48,48,51)))g.FillEllipse(fill,1,1,30,30);
  g.DrawLine(pen,16,7,16,21);g.DrawLines(pen,new[]{new Point(11,16),new Point(16,21),new Point(21,16)});g.DrawArc(pen,8,16,16,10,0,180);
  var h=b.GetHicon();try{using(var borrowed=Icon.FromHandle(h))return (Icon)borrowed.Clone();}finally{DestroyIcon(h);}
 }}
 void ReadPanelSize(){try{var f=File.ReadAllText(sizeFile).Split('x');int w,h,cols;if(f.Length>=2&&int.TryParse(f[0],out w)&&int.TryParse(f[1],out h)){panelWidth=Math.Max(MinWidth,Math.Min(MaxWidth,w));panelHeight=Math.Max(MinHeight,Math.Min(MaxHeight,h));if(f.Length>=3&&int.TryParse(f[2],out cols)){cols=Math.Max(1,Math.Min(4,cols));SetCardWidth((panelWidth-48-(cols-1)*12)/cols,false);}}}catch{} try{int v;if(int.TryParse(File.ReadAllText(CardSizeFile),out v))SetCardWidth(v,false);}catch{}}
 void WritePanelSize(){try{Directory.CreateDirectory(Path.GetDirectoryName(sizeFile));var t=sizeFile+".tmp";File.WriteAllText(t,panelWidth+"x"+panelHeight);if(File.Exists(sizeFile))File.Replace(t,sizeFile,null);else File.Move(t,sizeFile);}catch{}}
 public void SetCardWidth(int n,bool save){CardWidth=Math.Max(Canvas.MinCardWidth,Math.Min(Canvas.MaxCardWidth,n));if(save)try{var p=CardSizeFile;Directory.CreateDirectory(Path.GetDirectoryName(p));var t=p+".tmp";File.WriteAllText(t,CardWidth.ToString());if(File.Exists(p))File.Replace(t,p,null);else File.Move(t,p);}catch{}}
 internal static Size DragSize(Size original, Point delta,double dpi,int mode,Size max){
  int x=(mode&1)!=0?original.Width-(int)Math.Round(delta.X/dpi):original.Width;
  int y=(mode&2)!=0?original.Height+(int)Math.Round(delta.Y/dpi):original.Height;
  return new Size(Math.Max(Math.Min(MinWidth,max.Width),Math.Min(Math.Min(MaxWidth,max.Width),x)),Math.Max(Math.Min(MinHeight,max.Height),Math.Min(Math.Min(MaxHeight,max.Height),y)));
 }
 public void BeginResize(int mode,Point p){
  if(mode==0)return;SizeMode=mode;sizePointer=p;resizeAnchor=Pane.Top;
  sizeStart=new Size((int)Math.Round(Pane.Width/scale),Pane.disk?panelHeight:(int)Math.Round(Pane.Height/scale));
 }
 public void TrackResize(Point p){
  if(SizeMode==0)return;var delta=new Point(p.X-sizePointer.X,p.Y-sizePointer.Y);
  var bounds=new Size(Math.Max(160,(int)(work.Width/scale)-32),Math.Max(160,(int)((work.Bottom-resizeAnchor.Value)/scale)));
  var size=DragSize(sizeStart,delta,scale,SizeMode,bounds);
  if((SizeMode&1)!=0)panelWidth=size.Width;if((SizeMode&2)!=0)panelHeight=size.Height;
  stage=Stage(work,scale,Pane.disk,panelWidth,panelHeight,resizeAnchor,Pane.SpaceOpen||Pane.CleanerOpen);visualHeight=stage.Height;visualWidth=stage.Width;Place(motion.X);
 }
 public void EndResize(){if(SizeMode==0)return;SizeMode=0;WritePanelSize();}
 double visualHeight,visualWidth;
 public static Rectangle Stage(Rectangle w,double dpi,bool disk,int panelWidth=DefaultWidth,int panelHeight=DefaultHeight,int? anchorTop=null,bool tree=false){
  int inset=(int)Math.Round(16*dpi), aw=Math.Max(160,w.Width-2*inset), ah=Math.Max(160,w.Height-2*inset);
  int width=Math.Min((int)Math.Round((tree?Math.Max(1080,panelWidth):panelWidth)*dpi),aw);
  int mainHeight=Math.Min((int)Math.Round((tree?Math.Max(758,panelHeight):panelHeight)*dpi),ah),height=disk&&!tree?Math.Min((int)Math.Round(429*dpi),ah):mainHeight;
  int y=anchorTop.HasValue?Math.Max(w.Top,Math.Min(w.Bottom-mainHeight,anchorTop.Value)):w.Top+(w.Height-mainHeight)/2;
  return new Rectangle(w.Right-inset-width,y,width,height);
 }
 public void UpdatePanelLayout(){var s=Screen.AllScreens.OrderByDescending(x=>x.Bounds.Right).ThenBy(x=>x.Bounds.Top).First();screenBounds=s.Bounds;work=s.WorkingArea;scale=WinDesk.ScaleFor(s.Bounds);Pane.ScaleUI=scale;Target.ScaleUI=scale;stage=Stage(work,scale,Pane.disk,panelWidth,panelHeight,resizeAnchor,Pane.SpaceOpen||Pane.CleanerOpen);if(Pane.Visible)Place(motion.X);}
 int D(double n){return (int)Math.Round(n*scale);}
 void Place(double amount){int renderWidth=Math.Max(1,(int)Math.Round(visualWidth>0?visualWidth:stage.Width));var x=stage.Right-renderWidth+(int)Math.Round((1-amount)*D(26));if(Math.Abs(Pane.Opacity-amount)>.002)Pane.Opacity=Math.Min(1,Math.Max(0,amount));Native.SetWindowPos(Pane.Handle,new IntPtr(-1),x,stage.Top,renderWidth,Math.Max(1,(int)Math.Round(visualHeight>0?visualHeight:stage.Height)),0x0010u|0x0200u);}
 void ShowPane(){
  if(Pane.Visible)return;
  resizeAnchor=null;if(!Pane.CleanerOpen){Pane.disk=false;Pane.scroll=0;Pane.ResetInteraction();}UpdatePanelLayout();visualHeight=stage.Height;visualWidth=stage.Width;Pane.Bounds=new Rectangle(stage.Left+D(26),stage.Top,stage.Width,stage.Height);
  Pane.Opacity=reduced?1:0;Pane.Show();var b=Pane.Bounds;Native.SetWindowPos(Pane.Handle,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0050u|0x0200u);
 }
 void Pin(bool explicitIntent){pinUntil=watch.Elapsed.TotalMilliseconds+6500;ShowPane();if(explicitIntent){WinDesk.SetForegroundWindow(Pane.Handle);Pane.Focus();}}
 public void Recede(){pinUntil=0;suppressEdgeUntil=watch.Elapsed.TotalMilliseconds+650;gate.Reset();}
 public IEnumerable<string> Monitored(){return diskRoots??LocalVolumes(I.State.Target);}
 public static string[] LocalVolumes(string target){
  var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable){if(d.IsReady)roots.Add(d.Name);}}catch{}
  var system=Path.GetPathRoot(Environment.SystemDirectory);
  if(!String.IsNullOrEmpty(system))roots.Add(system);
  try{if(!String.IsNullOrWhiteSpace(target)){string t=Path.GetPathRoot(target);if(!String.IsNullOrEmpty(t)&&!t.StartsWith(@"\\")&&t.Length==3)roots.Add(t);}}catch{}
  return roots.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 static DiskRead ReadDrive(string root){
  try{var d=new DriveInfo(root);if(!d.IsReady)return new DiskRead();return new DiskRead{Ready=true,Total=d.TotalSize,Free=d.TotalFreeSpace,Used=d.TotalSize-d.TotalFreeSpace,Key=Native.Volume(root)};}catch{return new DiskRead();}
 }
 public void FillDiskPreview(){diskRoots=LocalVolumes(I.State.Target);foreach(var r in Monitored())DriveReads[r]=ReadDrive(r);}
 void StartSample(){
  lastSample=watch.Elapsed.TotalMilliseconds;if(sampleBusy)return;sampleBusy=true;string target=I.State.Target;
  Task.Run(()=>{Dictionary<string,DiskRead> data=null;try{data=LocalVolumes(target).ToDictionary(r=>r,ReadDrive,StringComparer.OrdinalIgnoreCase);}catch{}
   Post(()=>{sampleBusy=false;if(data==null)return;diskRoots=data.Keys.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    var now=DateTime.UtcNow;var day=DateTime.Today.ToString("yyyy-MM-dd");bool changed=false;
    foreach(var p in data){
     var item=p.Value;
     if(item.Ready&&!string.IsNullOrWhiteSpace(item.Key)){
      Disk baseline;if(!I.State.Disks.TryGetValue(item.Key,out baseline)||baseline.Day!=day){baseline=new Disk{Day=day,Base=item.Used};I.State.Disks[item.Key]=baseline;changed=true;}item.Delta=item.Used-baseline.Base;
      List<DiskPoint> series;if(!DiskHistory.TryGetValue(item.Key,out series))DiskHistory[item.Key]=series=new List<DiskPoint>();
      series.RemoveAll(x=>(now-x.At).TotalHours>1);series.Add(new DiskPoint{At=now,Used=item.Used});
     }
     DriveReads[p.Key]=item;
    }
    if(changed)try{I.Save();}catch{}if(Pane.Visible&&Pane.disk)Pane.Invalidate();
   });
  });
 }
 void Post(Action work){if(!enabled||Pane.IsDisposed)return;try{Pane.BeginInvoke(work);}catch{}}
 void StartScan(){
  lastScan=watch.Elapsed.TotalMilliseconds;if(scanBusy)return;scanBusy=true;
  var folders=I.CaptureFolders();var prev=I.CaptureLast();var ignore=I.Ignored();Task.Run(()=>{Inbox.WatchScan r;try{r=Inbox.Probe(folders,prev,ignore);}catch{r=null;}
   Post(()=>{scanBusy=false;if(r==null||!folders.SequenceEqual(I.CaptureFolders(),StringComparer.OrdinalIgnoreCase))return;try{if(I.ApplyScan(r)){Pane.PrimeRecent();if(Pane.Visible&&!Pane.disk)Pane.Invalidate();}}catch{}});});
 }
 void Choose(bool target){using(var f=new FolderBrowserDialog()){f.Description=target?"选择落点接收目录（不要选择系统盘）":"添加一个最近文件目录（只看目录顶层）";f.ShowNewFolderButton=target;if(f.ShowDialog()!=DialogResult.OK)return;string dir=f.SelectedPath;var root=Path.GetPathRoot(dir);if(root==null||root.StartsWith(@"\\")||!Directory.Exists(dir))return;
  if(target){if(string.Equals(root,Environment.GetEnvironmentVariable("SystemDrive")+@"\",StringComparison.OrdinalIgnoreCase)||dir==root||String.IsNullOrEmpty(Native.Volume(dir))){MessageBox.Show("请选择非系统盘上的文件夹。","落点");return;}var old=I.State.Target;var vol=I.State.Volume;I.State.Target=dir;I.State.Volume=Native.Volume(dir);if(!I.TargetOk()){I.State.Target=old;I.State.Volume=vol;MessageBox.Show("不能把接收目录设到重定向的文件夹。","落点");return;}StartSample();}
  else if(I.State.Watch.Count<10&&!I.State.Watch.Contains(dir,StringComparer.OrdinalIgnoreCase))I.State.Watch.Add(dir);
  I.Save();}}
 void ResetWatch(){I.State.Watch=new Inbox(Path.Combine(Path.GetDirectoryName(I.Db),"unused-defaults"),true).State.Watch;I.Save();}
 void Undo(){if(previous.Count==0)return;var at=previous.ToArray();previous.Clear();I.State.Items.RemoveAll(x=>at.Contains(x.Path,StringComparer.OrdinalIgnoreCase));I.State.Ignored.AddRange(at.Where(x=>Path.IsPathRooted(x)&&!I.State.Ignored.Contains(x,StringComparer.OrdinalIgnoreCase)));I.State.Ignored=I.State.Ignored.Skip(Math.Max(0,I.State.Ignored.Count-300)).ToList();I.Save();Pane.Invalidate();
  tray.ShowBalloonTip(1250,"落点","已移出最近收纳；实体文件未删除。",ToolTipIcon.None);}
 public void Drop(IDataObject data){
  try{List<string> added;Target.Feedback=I.Import(data,out added);if(added.Count>0)previous=added;}
  catch{Target.Feedback="收纳失败，原文件未动";}
  feedbackUntil=watch.Elapsed.TotalMilliseconds+1100;dropAt=watch.Elapsed.TotalMilliseconds;Target.Invalidate();Pane.Invalidate();
 }
 void Tick(){
  var stamp=watch.Elapsed.TotalMilliseconds;double dt=stamp-lastTick;lastTick=stamp;
  var point=Cursor.Position;
  if(stamp-lastGeometry>1600){UpdatePanelLayout();reduced=WinDesk.Reduce();lastGeometry=stamp;}
  bool pressed=(Native.GetAsyncKeyState(1)&0x8000)!=0;
  if(pressed&&!previousPressed)press=point;
  bool dragging=pressed&&(Math.Abs(press.X-point.X)+Math.Abs(press.Y-point.Y)>D(10));
  previousPressed=pressed;
  bool edge=stamp>=suppressEdgeUntil&&point.X>=screenBounds.Right-D(10)&&point.X<screenBounds.Right&&point.Y>=work.Top+D(12)&&point.Y<work.Bottom-D(12);
  if(dragging&&edge&&!DragOut&&SizeMode==0&&stamp>=feedbackUntil&&!Pane.CleanApplying){
   if(!Target.Visible){
    int y=Math.Max(work.Top+D(8),Math.Min(work.Bottom-D(83),point.Y-D(34)));
    Target.Feedback="";Target.Over=false;Target.Bounds=new Rectangle(screenBounds.Right-D(108),y,D(108),D(72));Target.Show();
    var b=Target.Bounds;Native.SetWindowPos(Target.Handle,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0050u|0x0200u);
   }
   dropAt=stamp;pinUntil=0;gate.Reset();motion.X=0;if(Pane.Visible)Pane.Hide();
  }
  if(Target.Visible&&stamp>=feedbackUntil){
   if((pressed&&(Target.Over||Target.Bounds.Contains(point)))&&!DragOut)dropAt=stamp;
   if(stamp-dropAt>210){Target.Hide();Target.Over=false;Target.Feedback="";suppressEdgeUntil=stamp+220;}
  }
  var bridge=new Rectangle(stage.Left-D(8),stage.Top-D(10),screenBounds.Right-stage.Left+D(8),stage.Height+D(20));
  bool inside=Pane.Visible&&(Pane.Bounds.Contains(point)||bridge.Contains(point));
  bool lane=edge&&!Target.Visible&&point.Y>=stage.Top-D(62)&&point.Y<=stage.Bottom+D(62);
  bool want=!Target.Visible&&gate.Step(stamp,lane,inside,dragging&&!DragOut&&SizeMode==0,point.Y,D(15),stamp<pinUntil||MenuUp||DragOut||SizeMode!=0||Pane.CleanApplying);
  double prevMotion=motion.X;double nowMotion=motion.Step(want,dt,reduced);
  if(want&&!Pane.Visible)ShowPane();
  var lastHeight=visualHeight;var lastWidth=visualWidth;if(Pane.Visible){double gap=stage.Height-visualHeight, gapW=stage.Width-visualWidth;var blend=1-Math.Exp(-Math.Min(dt,64)/52);visualHeight=reduced||Math.Abs(gap)<1?stage.Height:visualHeight+gap*blend;visualWidth=reduced||Math.Abs(gapW)<1?stage.Width:visualWidth+gapW*blend;if(prevMotion!=nowMotion||Pane.Opacity<.99||Math.Round(lastHeight)!=Math.Round(visualHeight)||Math.Round(lastWidth)!=Math.Round(visualWidth))Place(nowMotion);}
  if(!want&&nowMotion==0&&Pane.Visible){if(!Pane.CleanerOpen)Pane.ResetInteraction();Pane.Hide();}
  if(Pane.Visible&&!pressed&&nowMotion>.85)Pane.PollHover(DateTime.UtcNow);
  if(stamp-lastScan>=4000)StartScan();
  if(stamp-lastSample>=20000)StartSample();
 }
 public void PrepareHandle(){var h=Pane.Handle;}
 protected override void ExitThreadCore(){enabled=false;if(clock!=null)clock.Stop();if(hot!=null)hot.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();}Pane.Dispose();Target.Dispose();base.ExitThreadCore();}
 sealed class PinHotkey:NativeWindow,IDisposable {readonly Action action; public PinHotkey(Action a){action=a;CreateHandle(new CreateParams());Native.RegisterHotKey(Handle,17,0x4003u,0x4A);}protected override void WndProc(ref Message m){if(m.Msg==0x0312&&m.WParam.ToInt32()==17)action();base.WndProc(ref m);}public void Dispose(){Native.UnregisterHotKey(Handle,17);DestroyHandle();}}
}
static class MainApp {
 [STAThread] static int Main(string[] args){
  WinDesk.DpiOn();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==2&&args[0]=="--cleanup-test"){try{CleanupTest(args[1]);return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"drive-clean-test-failure.txt"),ex.ToString());return 1;}}
  if(args.Length==2&&args[0]=="--selftest"){try{SelfTest(args[1]);return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"selftest-failure.txt"),ex.ToString());return 1;}}
  bool first;using(var m=new Mutex(true,@"Local\FileLanding-v01",out first)){if(!first)return 0;var db=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FileLanding","index.json");var desk=new Desk(new Inbox(db,true),true);desk.PrepareHandle();Application.Run(desk);return 0;}
 }
 static void CleanupTest(string qa){
  if(!Directory.Exists(qa)||Directory.EnumerateFileSystemEntries(qa).Any())throw new InvalidOperationException("QA requires a new empty folder");
  var volume=Path.GetPathRoot(qa);var sample=Path.Combine(qa,"fixture");Directory.CreateDirectory(sample);
  var videos=Directory.CreateDirectory(Path.Combine(sample,"Clips"));
  var nested=Directory.CreateDirectory(Path.Combine(videos.FullName,"Selects"));
  var protectedDir=Directory.CreateDirectory(Path.Combine(sample,"AppData"));
  var photo=Path.Combine(sample,"Reference.png"); var media=Path.Combine(nested.FullName,"Travel.mov");
  File.WriteAllBytes(photo,new byte[17000]);File.WriteAllBytes(media,new byte[58000]);File.WriteAllBytes(Path.Combine(sample,"Collection.zip"),new byte[24000]);File.WriteAllBytes(Path.Combine(protectedDir.FullName,"profile.db"),new byte[48000]);
  var snap=SpaceTree.Scan(sample,CancellationToken.None,s=>{},true);
  Check(snap.Complete&&snap.Categories.Sum(x=>x.Bytes)==147000&&snap.Categories.Sum(x=>x.Count)==4,"whole scanned category totals");
  Check(snap.Categories.First(x=>x.Key=="video").Bytes==58000&&snap.Largest[0].Path==media,"find nested large video");
  Check(snap.Categories.First(x=>x.Key=="system").Bytes==48000,"system grouping");
  var one=snap.Largest[0];Check(DiskRecycle.Verify(one,volume,CancellationToken.None),"exact file passes");
  var folder=snap.All.First(x=>x.Folder&&x.Name=="Clips");Check(DiskRecycle.Verify(folder,volume,CancellationToken.None),"exact folder allowed when scanned tree still matches");
  Check(!DiskRecycle.Allowed(volume,volume)&&!DiskRecycle.Allowed(Path.Combine(protectedDir.FullName,"profile.db"),volume),"never recycle root or protected state");
  File.AppendAllText(media,"changed");Check(!DiskRecycle.Verify(one,volume,CancellationToken.None)&&!DiskRecycle.Verify(folder,volume,CancellationToken.None),"skip files and folders changed after scan");
  using(var desk=new Desk(new Inbox(Path.Combine(qa,"qa-inbox.json"),false),false)){
   desk.FillDiskPreview();
   var found=Desk.LocalVolumes(null).Where(x=>Directory.Exists(x)).OrderBy(x=>x).ToArray();
   desk.Pane.ScaleUI=1.5;desk.Pane.Size=new Size(1160,780);desk.Pane.StartPosition=FormStartPosition.Manual;desk.Pane.Location=new Point(-15000,-15000);desk.Pane.ShowInTaskbar=false;desk.Pane.Opacity=.01;desk.Pane.Show();Application.DoEvents();desk.Pane.ProbeIntegratedCleaner(found,qa,snap);desk.Pane.Hide();
   File.WriteAllText(Path.Combine(qa,"integrated-volumes.txt"),String.Join(", ",found));
  }
  Check(File.Exists(photo)&&File.Exists(media),"UI QA does not move files");
  File.WriteAllText(Path.Combine(qa,"drive-clean-test-ok.txt"),"PASS whole recursive categories, nested largest file, protected paths, changed file and folder rejection, overview then category, explicit checkbox, no real removal.");
 }
 static void Check(bool v,string msg){if(!v)throw new InvalidOperationException(msg);}
 static void Render(Desk d,string root,string key,double dpi,Size size,bool group,bool disk){
  d.Pane.ScaleUI=dpi;d.Pane.Size=size;d.Pane.grouped=group;d.Pane.disk=disk;d.Pane.scroll=0;d.Pane.ReviewPointer=new Point(-100,-100);d.Pane.WarmPreviewThumbnails();
  using(var render=new Bitmap(size.Width,size.Height)){d.Pane.DrawToBitmap(render,new Rectangle(Point.Empty,size));render.Save(Path.Combine(root,key+".png"));}
 }

 static void RunScanMotionProof(string root,Desk d,double scale,Size size){
  const long gb=1024L*1024*1024;
  Func<string,long,SpaceItem> tile=(n,amount)=>new SpaceItem{Path=Path.Combine(root,n),Name=n,Bytes=amount*gb,Folder=true};
  var a=tile("Assets",24);var b=tile("Library",13);var c=tile("System",16);var x=tile("Cache",6);
  Func<SpaceItem[],bool,SpaceSnapshot> make=(items,done)=>new SpaceSnapshot {Path=root,Items=items,Bytes=items.Sum(n=>n.Bytes),At=DateTime.Now,Complete=done};
  var reserve=new SpaceItem{Name="尚未扫描",Bytes=63*gb};
  var bench=new SpaceMotion();var grid=new Size(1200,800);
  bench.Apply(make(new[]{a,b,reserve},false),0,false);
  Func<string,RectangleF> rect=key=>bench.Layout(grid).Single(t=>t.Item.Name==key).Bounds;
  var a0=rect("Assets");var b0=rect("Library");var reserve0=rect("尚未扫描");
  bench.Apply(make(new[]{a,b,c,new SpaceItem{Name="尚未扫描",Bytes=47*gb}},false),20,false);
  Check(a0==rect("Assets")&&b0==rect("Library")&&reserve0==rect("尚未扫描")&&bench.Layout(grid).All(v=>v.Item.Name!="System"),"packet insertion holds pre-arrival geometry");
  bench.Advance(95,false);var early=rect("System");var shrunk=rect("尚未扫描");
  Check(early.Width*early.Height>0&&shrunk.Width<reserve0.Width,"new block grows from zero as pending reserve recedes");
  var retarget=rect("Assets");bench.Apply(make(new[]{tile("Assets",34),b,c,x,new SpaceItem{Name="尚未扫描",Bytes=31*gb}},false),95,false);
  Check(retarget==rect("Assets"),"second packet begins at prior in-flight frame");
  for(int step=0;step<30;step++){
   bench.Advance(95+step*16,false);var boxes=bench.Layout(grid);
   for(int i=0;i<boxes.Count;i++)for(int j=i+1;j<boxes.Count;j++){
    var overlap=RectangleF.Intersect(boxes[i].Bounds,boxes[j].Bounds);
    Check(overlap.Width*overlap.Height<1e-6,"shared boundaries do not overlap");
   }
  }
  bench.Apply(make(new[]{a,b,c,x},true),600,false);
  var tail=rect("尚未扫描");Check(tail.Width>0,"final batch does not jump the remaining reserve away");
  bench.Advance(1900,false);var final=bench.Layout(grid);
  Check(!bench.Active&&final.Count==4&&final.All(t=>Math.Abs(t.Bounds.Width*t.Bounds.Height-t.Item.Bytes/(double)(59*gb))<1e-5),"final area settles to actual bytes, no stale blocks");
  bench.Apply(make(new[]{a,b,c},true),1910,true);
  Check(!bench.Active&&bench.Layout(grid).Count==3,"reduced motion commits final topology immediately");
  // Exercise the actual paint path for a sustained scan stream at irregular timestamps.
  d.Pane.ProbeMapClock(3000,true);d.Pane.ProbeSpace(make(new[]{a,b},false),null);
  d.Pane.ProbeMapScan(make(new[]{a,b},false),100*gb,true);
  Render(d,root,"scan-stream-start",scale,size,false,true);
  var stats=new List<double>();var dense=Enumerable.Range(1,62).Select(i=>tile("Folder "+i,i%4+1)).ToArray();
  using(var img=new Bitmap(size.Width,size.Height)){
   for(int frame=0;frame<76;frame++){
    if(frame==0)d.Pane.ProbeMapScan(make(dense.Take(49).ToArray(),false),200*gb,true);
    if(frame==17)d.Pane.ProbeMapScan(make(dense.Take(57).ToArray(),false),200*gb,true);
    if(frame==33)d.Pane.ProbeMapScan(make(dense.ToArray(),false),200*gb,true);
    if(frame==53)d.Pane.ProbeMapScan(make(dense,true),200*gb,false);
    d.Pane.ProbeMapClock(3016+frame*16,true);
    var watch=Stopwatch.StartNew();d.Pane.DrawToBitmap(img,new Rectangle(Point.Empty,size));
    if(frame>=3)stats.Add(watch.Elapsed.TotalMilliseconds);
    if(frame==3||frame==18||frame==38||frame==58)img.Save(Path.Combine(root,"scan-stream-"+frame+".png"));
   }
  }
  stats.Sort();
  File.WriteAllText(Path.Combine(root,"scan-stream-receipt.txt"),String.Format("PASS: irregular packet insertion; in-flight retarget; no overlapping blocks; stable final area; immediate Windows reduced motion. Dense running scan paint median {0:F2} ms; P95 {1:F2} ms.",stats[stats.Count/2],stats[(int)Math.Floor((stats.Count-1)*.95)]));
 }
 static void SelfTest(string root){
  Directory.CreateDirectory(root);var src=Path.Combine(root,"sample");Directory.CreateDirectory(src);var dest=Path.Combine(root,"owned");Directory.CreateDirectory(dest);var db=Path.Combine(root,"index.json");var i=new Inbox(db,false);i.State.Watch.Add(src);
  var treeDir=Path.Combine(root,"treemap-fixture");Directory.CreateDirectory(Path.Combine(treeDir,"项目资料"));Directory.CreateDirectory(Path.Combine(treeDir,"课程与录屏"));Directory.CreateDirectory(Path.Combine(treeDir,"缓存"));
  foreach(var entry in new[]{Tuple.Create(@"项目资料\第一辑.mp4",35000),Tuple.Create(@"项目资料\第二辑.mp4",15000),Tuple.Create(@"项目资料\预览.mp4",10000),Tuple.Create(@"课程与录屏\课程.mp4",26000),Tuple.Create(@"缓存\临时文件.tmp",8000),Tuple.Create("目录说明.txt",6000)})File.WriteAllBytes(Path.Combine(treeDir,entry.Item1),new byte[entry.Item2]);
  var outer=SpaceTree.Scan(treeDir,System.Threading.CancellationToken.None,x=>{});
  var inner=SpaceTree.Scan(Path.Combine(treeDir,"项目资料"),System.Threading.CancellationToken.None,x=>{});
  Check(outer.Complete&&outer.Bytes==100000&&outer.Items[0].Bytes==60000&&inner.Bytes==60000,"treemap scan totals and folder children");
  var board=new RectangleF(0,0,800,500);var beforeMap=SpaceTree.Layout(outer,board);var chosen=beforeMap.First();var rest=beforeMap.Skip(1).Select(x=>x.Bounds).ToArray();var insideMap=SpaceTree.Layout(inner,chosen.Bounds);
  Check(Math.Abs(chosen.Bounds.Width*chosen.Bounds.Height/(board.Width*board.Height)-.6)<.002,"treemap area follows real bytes");
  Check(insideMap.All(x=>x.Bounds.Left>=chosen.Bounds.Left-.01&&x.Bounds.Right<=chosen.Bounds.Right+.01&&x.Bounds.Top>=chosen.Bounds.Top-.01&&x.Bounds.Bottom<=chosen.Bounds.Bottom+.01)&&rest.SequenceEqual(SpaceTree.Layout(outer,board).Skip(1).Select(x=>x.Bounds)),"nested blocks stay inside the original box; sibling geometry fixed");
  var file=Path.Combine(src,"家庭宽带服务及安装信息.pdf");File.WriteAllBytes(file,new byte[]{1,2,3});File.SetLastWriteTime(file,DateTime.Now.AddYears(-2));File.WriteAllText(Path.Combine(src,"半成品.crdownload"),"unfinished");
  Check(!i.WatchTick(),"first observation must wait"); Check(i.WatchTick(),"second stable scan");
  Check(i.State.Items.Count==1&&new DateTime(i.State.Items[0].At,DateTimeKind.Utc)>DateTime.UtcNow.AddDays(-1),"unfinished excluded; arrival not modification time");
  var oldtemp=Path.Combine(src,"verify.tmp");File.WriteAllBytes(oldtemp,new byte[]{1});File.SetLastWriteTimeUtc(oldtemp,DateTime.UtcNow.AddDays(-3));
  Check(CleanScan.Eligible(new FileInfo(oldtemp),DateTime.UtcNow)&&!CleanScan.Eligible(new FileInfo(file),DateTime.UtcNow),"cleanup only old whitelisted temp files");File.Delete(oldtemp);
  var data=new DataObject();data.SetText("https://example.org/网页里的视频");List<string> added;Check(i.Import(data,out added)=="已收链接"&&i.State.Items.Count==2,"browser URL as link");
  data=new DataObject();data.SetData(DataFormats.FileDrop,new[]{file});Check(i.Import(data,out added)=="已收文件"&&File.Exists(file),"file copy out model preserves original");
  data=new DataObject();using(var img=new Bitmap(160,96)){using(var g=Graphics.FromImage(img)){g.Clear(Color.FromArgb(38,57,90));g.FillEllipse(Brushes.OldLace,98,10,22,22);g.FillPolygon(Brushes.DarkTurquoise,new[]{new Point(0,92),new Point(64,28),new Point(122,96)});g.FillPolygon(Brushes.CadetBlue,new[]{new Point(55,96),new Point(125,47),new Point(159,96)});}data.SetData(DataFormats.Bitmap,img);i.State.Target=dest;i.State.Volume="bad-volume";Check(i.Import(data,out added)=="接收盘未就绪，未保存"&&Directory.GetFiles(dest).Length==0,"wrong volume must not write");
  i.State.Volume=Native.Volume(dest);Check(i.TargetOk(),"test volume identity");Check(i.Import(data,out added)=="已收图片"&&File.Exists(added[0]),"bitmap content saved");}
  var hold=new Inbox(db,false);Check(hold.State.Items.Count==3&&hold.State.Items[0]!=null,"persistent entries");
  var gate=new EdgeGate();Check(!gate.Step(0,true,false,false,500,15,false),"no instant activation");Check(!gate.Step(80,true,false,false,530,15,false),"vertical pass resets");Check(!gate.Step(100,false,false,false,550,15,false),"no fleeting activation");Check(!gate.Step(150,true,false,false,500,15,false),"dwell begins");Check(gate.Step(300,true,false,false,504,15,false),"dwell opens");Check(gate.Step(340,false,false,false,504,15,false),"leave hysteresis");Check(gate.Step(550,false,true,false,504,15,false),"re-entry preserves open");Check(!gate.Step(555,false,false,true,504,15,false),"external drag suppresses navigation");
  var ease=new EasePanel();double a=ease.Step(true,16,false),b=ease.Step(false,16,false),c=ease.Step(true,16,false);Check(a>0&&a<1&&b>0&&b<a&&c>b&&c<1,"continuous reversal");for(int k=0;k<13;k++)ease.Step(true,16,false);Check(ease.X>=.98,"open settles");for(int k=0;k<11;k++)ease.Step(false,16,false);Check(ease.X==0,"close settles");Check(ease.Step(true,0,true)==1,"reduced motion snaps");
  var actual=Screen.AllScreens.OrderByDescending(x=>x.Bounds.Right).First();var bounds=actual.WorkingArea;double dp=WinDesk.ScaleFor(actual.Bounds);var native=Desk.Stage(bounds,dp,false);Check(native.Right<=bounds.Right&&native.Top>=bounds.Top&&native.Bottom<=bounds.Bottom,"live work area fit");
  var grown=Desk.DragSize(new Size(596,688),new Point(-150,75),1.5,3,new Size(900,900));Check(grown.Width==696&&grown.Height==738,"corner resize at 150%");
  var onlyWidth=Desk.DragSize(new Size(596,688),new Point(999,100),1.5,1,new Size(750,800));Check(onlyWidth.Width==420&&onlyWidth.Height==688,"width minimum and independent height");
  var placed=Desk.Stage(new Rectangle(0,0,1200,900),1.5,false,696,520,30);Check(placed.Right==1176&&placed.Top==30&&placed.Height==780,"resize keeps right/top anchors");
  var narrow=Desk.Stage(new Rectangle(0,0,850,570),1.5,false);Check(narrow.Right<=850&&narrow.Bottom<=570&&narrow.Width>480,"short 150% display still readable");
  var imageFile=Path.Combine(src,"紫色晨光 · 超宽图像.png");using(var img=new Bitmap(2600,1430)){using(var g=Graphics.FromImage(img)){
   using(var colorGradient=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,2600,1430),Color.FromArgb(45,40,108),Color.FromArgb(144,65,103),40f))g.FillRectangle(colorGradient,0,0,2600,1430);
   g.FillEllipse(Brushes.Bisque,1750,160,320,320);g.FillPolygon(Brushes.DarkSlateBlue,new[]{new Point(0,1240),new Point(580,355),new Point(1370,1200),new Point(1955,720),new Point(2600,1280),new Point(2600,1430),new Point(0,1430)});
   }img.Save(imageFile);}
  using(var bitmap=MediaPreview.Decode(imageFile,false,900)){Check(bitmap!=null&&bitmap.Width==900&&bitmap.Height>400,"large PNG decoded at preview size");}
  var synthetic=Path.Combine(root,"synthetic-video.mp4");
  if(File.Exists(synthetic)){
   using(var bitmap=MediaPreview.Decode(synthetic,true,900)){Check(bitmap!=null&&bitmap.Width>=320&&bitmap.GetPixel(bitmap.Width/2,bitmap.Height/2).A==255,"video decoded into real poster");}
   hold.Put(synthetic,"测试片 · 视频画面.mp4",false,true,DateTime.UtcNow.AddSeconds(-15).Ticks);
  }
  hold.Put(imageFile,"紫色晨光 · 超宽图像.png",false,true,DateTime.UtcNow.AddSeconds(-20).Ticks);
  var dragFile=hold.State.Items.Single(x=>x.Path==imageFile);var dragData=Canvas.BuildDrag(dragFile);var transferable=(string[])dragData.GetData(DataFormats.FileDrop);Check(transferable.Length==1&&transferable[0]==imageFile,"OLE transfers the original path");
  var dragLink=Canvas.BuildDrag(hold.State.Items.First(x=>x.Link));Check(dragLink.GetDataPresent("UniformResourceLocatorW")&&dragLink.GetDataPresent(DataFormats.UnicodeText),"browser links retain URI and text drag payload");
  Check(Canvas.GripAt(new Point(3,898),600,900,10,false)==3&&Canvas.GripAt(new Point(3,300),600,900,10,false)==1&&Canvas.GripAt(new Point(599,400),600,900,10,false)==0,"panel resize hit zones");
  Check(Canvas.IsMove(new Point(9,9),new Point(15,9),6)&&!Canvas.IsMove(new Point(9,9),new Point(14,9),6),"small deliberate drag threshold");
  var items=hold.State.Items.ToList();
  using(var d=new Desk(hold,false)){
   Render(d,root,"real-profile-few",dp,native.Size,false,false);
   d.Pane.ShowDetail(dragFile);d.Pane.ProbeZoom(2);Check(Math.Abs(d.Pane.PreviewScale-1.5)<.01,"image independent zoom");
   Render(d,root,"image-zoomed",dp,native.Size,false,false);d.Pane.ResetInteraction();
   d.BeginResize(3,new Point(native.Left,native.Bottom));d.TrackResize(new Point(native.Left-90,native.Bottom+30));d.EndResize();
   using(var again=new Desk(hold,false)){Check(again.PreferredSize.Width>Desk.DefaultWidth&&again.PreferredSize.Height>Desk.DefaultHeight,"size restores from disk");}
   var testVideo=hold.State.Items.FirstOrDefault(x=>x.Path==synthetic);
   if(testVideo!=null){
    d.Pane.ShowDetail(testVideo);Render(d,root,"video-detail",dp,native.Size,false,false);
    d.Pane.Opacity=0;d.Pane.Show();var playback=d.Pane.PlaybackProbe(testVideo);d.Pane.Hide();Check(playback!="not decoded"&&playback!="invalid controls","inline media: "+playback);File.WriteAllText(Path.Combine(root,"player-ok.txt"),"Muted H.264 decoded and advanced "+playback+" ms; pause, seek and independent video zoom tested.");
   }
   var folders=new[]{"街区照片", "会议记录", "手册", "归档", "蓝牙设备"};
   for(int k=0;k<18;k++){if(k%4==0)hold.Put("https://example.org/"+k,folders[k%5]+" · 第 "+k+" 项",true,true,DateTime.UtcNow.AddMinutes(-9-k*13).Ticks);else hold.Put(Path.Combine(src,"sample-"+k+(k%2==0?".zip":".pdf")),folders[k%5]+" · "+k.ToString("00")+" 资料及非常长的名称用于验证截断不会遮住接收时间",false,true,DateTime.UtcNow.AddMinutes(-9-k*13).Ticks);}
   Render(d,root,"real-profile-many",dp,native.Size,false,false);
   Render(d,root,"forced-150-grouped",1.5,new Size(894,1032),true,false);
   Render(d,root,"short-150-many",1.5,narrow.Size,false,false);
   hold.State.Items.Clear();Render(d,root,"real-profile-empty",dp,native.Size,false,false);
   hold.State.Items=items;hold.State.Target=Path.Combine(root,"FileLanding-selftest-render");d.FillDiskPreview();
   Render(d,root,"real-profile-disks",dp,Desk.Stage(bounds,dp,true).Size,false,true);
   Render(d,root,"forced-150-disks",1.5,new Size(894,644),false,true);
   Render(d,root,"disk-cards-150",1.5,new Size(630,644),false,true);
   var cards=d.Pane.ProbeDiskTargets();
   Check(cards.Length>0&&cards.Length==d.Monitored().Count(p=>d.DriveReads.ContainsKey(p)&&d.DriveReads[p].Ready&&d.DriveReads[p].Total>0),"each ready local disk gets one whole visible card");
   foreach(var hit in cards){var boundsCard=hit.Item1;
    Check(d.Pane.ProbeDiskTargetAt(new Point(boundsCard.Left+6,boundsCard.Top+6))==hit.Item2&&d.Pane.ProbeDiskTargetAt(new Point(boundsCard.Right-7,boundsCard.Bottom-5))==hit.Item2,"both corners of card open matching disk");
    Check(d.Pane.ProbeDiskTargetAt(new Point(boundsCard.Left-1,boundsCard.Top+boundsCard.Height/2))==null,"outside card isn't clickable");
   }
   Check(d.Pane.ProbeDiskTargetAt(new Point(380,48))==null,"quick clean header stays separate");
   d.Pane.ReviewPointer=new Point(cards[0].Item1.Left+24,cards[0].Item1.Top+24);
   using(var hover=new Bitmap(d.Pane.Width,d.Pane.Height)){d.Pane.DrawToBitmap(hover,new Rectangle(Point.Empty,d.Pane.Size));hover.Save(Path.Combine(root,"disk-card-hover-150.png"));}
   d.Pane.ProbeDiskActivation(treeDir,cards[0].Item1);
   File.WriteAllText(Path.Combine(root,"disk-card-receipt.txt"),"PASS: whole ready disk cards hit on both ends, outside/header non-hit, right click no-op, left click opens matching native space map.");
   var ready=d.DriveReads.Where(x=>x.Value.Ready).Select(x=>x.Key).OrderBy(x=>x).ToArray();
   File.WriteAllText(Path.Combine(root,"live-volumes.txt"),String.Join(", ",ready));
   Check(d.Monitored().SequenceEqual(Desk.LocalVolumes(hold.State.Target)), "all current local volumes and configured target");

   var cleanTest=Path.Combine(root,"cleanup-fixture");Directory.CreateDirectory(cleanTest);
   var good=Path.Combine(cleanTest,"old.tmp");var recent=Path.Combine(cleanTest,"new.tmp");var protectedMedia=Path.Combine(cleanTest,"project.mov");
   var changed=Path.Combine(cleanTest,"changed.log");var busy=Path.Combine(cleanTest,"locked.etl");
   foreach(var item in new[]{good,recent,protectedMedia,changed,busy})File.WriteAllBytes(item,new byte[1200000]);
   foreach(var item in new[]{good,protectedMedia,changed,busy})File.SetLastWriteTimeUtc(item,DateTime.UtcNow.AddDays(-4));
   var trial=CleanScan.Fixture(cleanTest,DateTime.UtcNow);
   var selected=trial.Selected(new[]{"temp"});Check(selected.Count==3&&File.Exists(good)&&File.Exists(changed),"preview is read-only, recent files and media excluded");
   d.Pane.ProbeCleanFixture(trial);
   Render(d,root,"clean-unchecked",1.5,new Size(630,644),false,true);
   Check(d.Pane.ProbeCleanSelected==0,"no default selected cleanup");
   d.Pane.ProbeCleanToggle("temp");Render(d,root,"clean-selected",1.5,new Size(630,644),false,true);
   d.Pane.ProbeCleanReview();Render(d,root,"clean-confirm",1.5,new Size(630,644),false,true);
   Check(d.Pane.ProbeCleanReviewCount==3&&File.Exists(good),"review never deletes");
   d.Pane.ProbeCleanCancel();
   Check(File.Exists(good)&&d.Pane.ProbeCleanReviewCount==0,"cancel keeps all files");
   File.AppendAllText(changed,"changed after preview");
   using(var lockFile=new FileStream(busy,FileMode.Open,FileAccess.Read,FileShare.None)){
    var receipt=trial.Apply(selected);
    Check(receipt.Removed==1&&receipt.Skipped==2&&!File.Exists(good)&&File.Exists(recent)&&File.Exists(protectedMedia)&&File.Exists(changed)&&File.Exists(busy),"native cleanup removes only unchanged eligible file; changed and locked remain");
   }
   File.WriteAllText(Path.Combine(root,"cleanup-fixture-ok.txt"),"PASS: read-only preview; selection off by default; consent review and cancel; native exact fixture cleanup; old verified file removed; recent, media, changed and locked files retained.");
   var rules=Path.Combine(root,"cleanup-catalog-fixture");
   Action<string,int> make=(relative,days)=>{
    var item=Path.Combine(rules,relative);Directory.CreateDirectory(Path.GetDirectoryName(item));
    File.WriteAllBytes(item,new byte[1200000]);File.SetLastWriteTimeUtc(item,DateTime.UtcNow.AddDays(-days));
   };
   var br=@"BraveSoftware\Brave-Browser\User Data\Default\";
   var ff=@"Mozilla\Firefox\Profiles\abcd.default-release\";
   string[] allowed={br+@"Cache\entry",br+@"Code Cache\code",br+@"GPUCache\gpu",ff+@"cache2\entries\entry",@"CrashDumps\old-app.1.dmp"};
   string[] keep={br+@"Service Worker\CacheStorage\offline",br+@"Network\Cookies",br+"History",br+@"Cache\recent",ff+@"cache2\index",ff+"places.sqlite",@"CrashDumps\new-app.2.dmp",@"CrashDumps\unrelated.txt",@"CrashDumps\subfolder\not-top-level.dmp"};
   foreach(var item in allowed)make(item,40);
   foreach(var item in keep)make(item,item.Contains("recent")?1:item.Contains("new-app")?9:40);
   var catalog=CleanScan.RuleFixture(rules,DateTime.UtcNow);
   var web=catalog.Selected(new[]{"web"});var dumps=catalog.Selected(new[]{"dumps"});
   Check(web.Count==4&&dumps.Count==1&&allowed.Concat(keep).All(p=>File.Exists(Path.Combine(rules,p))),"catalog preview is read-only and uses exact paths");
   d.Pane.ProbeCleanFixture(catalog);
   Render(d,root,"clean-catalog-150",1.5,new Size(630,644),false,true);
   Check(d.Pane.ProbeCleanSelected==0,"new catalog still defaults to unchecked");
   var cleaned=catalog.Apply(web.Concat(dumps).ToList());
   Check(cleaned.Removed==5&&cleaned.Skipped==0&&allowed.All(p=>!File.Exists(Path.Combine(rules,p)))&&keep.All(p=>File.Exists(Path.Combine(rules,p))),"catalog keeps CSS session state, cookies, site data, recent diagnostics and unrelated files");
   File.WriteAllText(Path.Combine(root,"cleanup-catalog-ok.txt"),"PASS 4 cached files and 1 old local dump; 9 protected or recent files untouched; preview unchecked at 150%.");
   d.Pane.ResetInteraction();
   var systemDrive=Path.GetPathRoot(Environment.SystemDirectory);
   Check(d.Pane.ProbeClean(systemDrive),"read-only cleanup preview provider");
   Render(d,root,"clean-review",1.5,new Size(630,644),false,true);d.Pane.ResetInteraction();
   var treeSize=Desk.Stage(bounds,dp,true,596,688,null,true).Size;
   Check(treeSize.Width>native.Width&&treeSize.Height>=native.Height,"secondary map grows without changing normal panel settings");
   d.Pane.ProbeSpace(outer,null);Render(d,root,"space-overview",dp,treeSize,false,true);
   d.Pane.ProbeSpace(outer,inner);Render(d,root,"space-expanded",dp,treeSize,false,true);

   d.Pane.ProbeMapClock(1000,true);d.Pane.ProbeSpace(outer,null);
   var sampleAssets=outer.Items.Select(z=>new SpaceItem{Path=z.Path,Name=z.Name,Folder=z.Folder,Bytes=z.Bytes*720000}).ToArray();
   var partial=new SpaceSnapshot{Path=outer.Path,Items=sampleAssets,Bytes=sampleAssets.Sum(z=>z.Bytes),Complete=false,At=outer.At};
   d.Pane.ProbeMapScan(partial,191000000000,true);
   Render(d,root,"space-scanning",dp,treeSize,false,true);
   d.Pane.ProbeSpace(outer,null);
   Render(d,root,"space-motion-before",dp,treeSize,false,true);
   var childBox=d.Pane.ProbeMapHit(inner.Path,0);var sibling=outer.Items.First(x=>x.Path!=inner.Path).Path;
   var siblingBox=d.Pane.ProbeMapHit(sibling,0);
   d.Pane.ProbeMapOpen(inner);d.Pane.ProbeMapClock(1056,true);
   Render(d,root,"space-motion-enter",dp,treeSize,false,true);
   var nestedBox=d.Pane.ProbeMapHit(inner.Items[0].Path,1);
   Check(!nestedBox.IsEmpty&&childBox.Contains(nestedBox)&&d.Pane.ProbeMapHit(sibling,0)==siblingBox,"opening keeps siblings still and children inside parent");
   d.Pane.ProbeMapClock(1240,true);Render(d,root,"space-motion-settled",dp,treeSize,false,true);
   d.Pane.ProbeMapBack();d.Pane.ProbeMapClock(1280,true);Render(d,root,"space-motion-exit",dp,treeSize,false,true);
   Check(d.Pane.ProbeMapHit(inner.Items[0].Path,1).IsEmpty&&d.Pane.ProbeMapHit(sibling,0)==siblingBox,"closing disables outgoing hits without moving siblings");
   var newItems=outer.Items.Select(z=>new SpaceItem{Path=z.Path,Name=z.Name,Folder=z.Folder,Bytes=z.Path==inner.Path?z.Bytes/3:z.Bytes*2}).ToArray();
   var reroute=new SpaceSnapshot{Path=outer.Path,Items=newItems,Bytes=newItems.Sum(z=>z.Bytes),Complete=true,At=outer.At};
   d.Pane.ProbeMapClock(1500,true);d.Pane.ProbeMapScan(reroute,reroute.Bytes,false);
   Render(d,root,"space-retarget-start",dp,treeSize,false,true);
   Check(d.Pane.ProbeMapHit(inner.Path,0)==childBox,"retarget starts from displayed geometry");
   d.Pane.ProbeMapClock(1570,true);Render(d,root,"space-retarget-middle",dp,treeSize,false,true);
   var mid=d.Pane.ProbeMapHit(inner.Path,0);
   d.Pane.ProbeMapClock(1740,true);Render(d,root,"space-retarget-end",dp,treeSize,false,true);
   var done=d.Pane.ProbeMapHit(inner.Path,0);
   Check(mid!=childBox&&mid!=done&&done!=childBox,"real intermediate frame and settled block geometry");
   d.Pane.ProbeMapClock(1760,false);d.Pane.ProbeMapScan(outer,outer.Bytes,false);
   Render(d,root,"space-reduce-150",1.5,new Size(1340,880),false,true);
   Check(d.Pane.ProbeMapHit(inner.Path,0)!=Rectangle.Empty,"reduced motion commits immediately at 150%");
   d.Pane.ProbeMapClock(2000,true);d.Pane.ProbeSpace(outer,null);
   d.Pane.ScaleUI=dp;d.Pane.Size=treeSize;
   using(var img=new Bitmap(treeSize.Width,treeSize.Height)){
    var denseAssets=Enumerable.Range(1,65).Select(n=>new SpaceItem{Path=Path.Combine(treeDir,"item"+n),Name="Asset "+n,Bytes=(66-n)*(long)(66-n)*6800000}).ToArray();
    var dense=new SpaceSnapshot{Path=outer.Path,Items=denseAssets,Bytes=denseAssets.Sum(z=>z.Bytes),Complete=true,At=DateTime.Now};
    var times=new List<double>();d.Pane.ProbeMapScan(dense,dense.Bytes,false);
    for(int iFrame=0;iFrame<26;iFrame++){d.Pane.ProbeMapClock(2000+iFrame*16,true);var frameTime=Stopwatch.StartNew();d.Pane.DrawToBitmap(img,new Rectangle(Point.Empty,treeSize));if(iFrame>1)times.Add(frameTime.Elapsed.TotalMilliseconds);}
    times.Sort();File.WriteAllText(Path.Combine(root,"space-motion-receipt.txt"),String.Format("PASS original bounds, nested exit hit testing, scan interpolation, 150% reduced motion; dense 65-block paint median {0:F2} ms, p95 {1:F2} ms.",times[times.Count/2],times[(int)Math.Floor((times.Count-1)*.95)]));
   }

   RunScanMotionProof(root,d,dp,treeSize);

   d.Pane.ProbeMapClock(5500,true);d.Pane.ProbeSpace(outer,null);
   Render(d,root,"branch-closed",dp,treeSize,false,true);
   var aPath=Path.Combine(treeDir,"项目资料");var bPath=Path.Combine(treeDir,"课程与录屏");
   var aFile=Path.Combine(aPath,"第一辑.mp4");var bFile=Path.Combine(bPath,"课程.mp4");var outside=Path.Combine(treeDir,"目录说明.txt");
   d.Pane.ProbeMapClick(aPath,0);
   Check(d.Pane.ProbeMapExpanded(aPath),"first folder opens through tile hit");
   d.Pane.ProbeMapClock(5750,true);Render(d,root,"branch-first",dp,treeSize,false,true);
   d.Pane.ProbeMapClick(outside,0);
   Check(d.Pane.ProbeMapExpanded(aPath)&&d.Pane.ProbeMapSelected(outside),"clicking a neighboring file does not close expanded folder");
   d.Pane.ProbeMapClick(bPath,0);d.Pane.ProbeMapWait();
   d.Pane.ProbeMapClock(6000,true);Render(d,root,"branch-scans-settling",dp,treeSize,false,true); d.Pane.ProbeMapClock(6500,true);Render(d,root,"branch-parallel",dp,treeSize,false,true);
   Check(d.Pane.ProbeMapExpanded(aPath)&&d.Pane.ProbeMapExpanded(bPath),"siblings stay expanded concurrently");
   Check(!d.Pane.ProbeMapHit(aFile,1).IsEmpty&&!d.Pane.ProbeMapHit(bFile,1).IsEmpty,"both real scans deliver file tiles");
   d.Pane.ProbeMapClick(bFile,1);
   Check(d.Pane.ProbeMapExpanded(aPath)&&d.Pane.ProbeMapExpanded(bPath)&&d.Pane.ProbeMapSelected(bFile),"selecting a file in second branch leaves first branch untouched");
   var bbox=d.Pane.ProbeMapHit(bFile,1);
   d.Pane.ProbeMapClick(aPath,0);
   d.Pane.ProbeMapClock(6590,true);Render(d,root,"branch-close-one",dp,treeSize,false,true);
   Check(!d.Pane.ProbeMapExpanded(aPath)&&d.Pane.ProbeMapExpanded(bPath)&&d.Pane.ProbeMapHit(aFile,1).IsEmpty&&d.Pane.ProbeMapHit(bFile,1)==bbox,"only explicit parent header collapses; sibling geometry and hit remain");
   d.Pane.ProbeMapClick(aPath,0);d.Pane.ProbeMapWait();
   d.Pane.ProbeMapClock(7060,true);Render(d,root,"branch-reopen",dp,treeSize,false,true);
   Check(d.Pane.ProbeMapExpanded(aPath)&&d.Pane.ProbeMapExpanded(bPath),"reopen mid-collapse does not disturb sibling");
   d.Pane.ProbeMapClock(7460,false);d.Pane.ProbeMapClick(bPath,0);
   Render(d,root,"branch-reduced",1.5,new Size(1340,880),false,true);
   Check(d.Pane.ProbeMapExpanded(aPath)&&!d.Pane.ProbeMapExpanded(bPath)&&d.Pane.ProbeMapHit(bFile,1).IsEmpty,"reduced motion collapses only targeted sibling");
   File.WriteAllText(Path.Combine(root,"branch-hit-receipt.txt"),"PASS native tile selection, concurrent sibling scans, explicit parent collapse, sibling hit bounds, rapid reopening, and reduced motion.");
   d.Pane.ProbeMapClock(null,null);
   Check(d.Pane.ProbeScannerDelivery(treeDir,outer.Bytes)==100000,"real filesystem scan posts final bytes through the native timer mailbox");
   var started=d.Pane.ProbeStartedScans;
   d.Pane.ProbeStorageRoot(treeDir);
   d.Pane.ProbeMapWait();
   Check(d.Pane.ProbeStartedScans==started+1&&d.Pane.ProbeVisibleScanBytes==100000,"a new disk map starts one real scan");
   var held=d.Pane.ProbeStartedScans;
   Render(d,root,"scan-once",dp,treeSize,false,true);
   // A real file change and a simulated long-open view must not schedule a full walk.
   File.WriteAllBytes(Path.Combine(treeDir,"new-file.bin"),new byte[1234]);
   d.Pane.ProbeMapClock(210000,true);
   for(int iTick=0;iTick<12;iTick++){Application.DoEvents();Thread.Sleep(12);}
   Check(d.Pane.ProbeStartedScans==held&&d.Pane.ProbeVisibleScanBytes==100000,"idle view and unrelated traffic keep verified snapshot");
   d.Pane.ProbeCloseStorage();
   d.Pane.ProbeStorageRoot(treeDir);
   Check(d.Pane.ProbeStartedScans==held&&d.Pane.ProbeVisibleScanBytes==100000,"reopening within session cache does not scan again");
   Render(d,root,"scan-cached",dp,treeSize,false,true);
   d.Pane.ProbeRefreshMap();d.Pane.ProbeRefreshMap();d.Pane.ProbeRefreshMap();
   Check(d.Pane.ProbeStartedScans==held+1&&d.Pane.ProbeVisibleScanBytes==100000,"repeat refresh clicks do not restart scan and old snapshot is retained");
   d.Pane.ProbeMapWait();
   Check(d.Pane.ProbeVisibleScanBytes==101234&&d.Pane.ProbeStartedScans==held+1,"explicit refresh gets latest real file bytes exactly once");
   d.Pane.ProbeMapClock(null,null);
   File.WriteAllText(Path.Combine(root,"scan-dedup-receipt.txt"),"PASS: actual folder scanned once; filesystem write and idle time did not enqueue walk; cached reopen reused; three refresh clicks yielded one scan; final bytes 100000 -> 101234.");

   d.Pane.ResetInteraction();
   Check(Canvas.EffectiveCardWidth(420,167)==167&&Canvas.EffectiveCardWidth(420,168)==168&&Canvas.GridColumns(420,167)==2&&Canvas.GridColumns(420,193)==1&&Canvas.GridColumns(1024,112)>4,"continuous sizing and wrap");
   d.SetCardWidth(175,true);Render(d,root,"gallery-175",1.5,new Size(630,1032),false,false);
   d.SetCardWidth(192,true);Render(d,root,"gallery-192",1.5,new Size(630,1032),false,false);
   using(var again=new Desk(hold,false)){Check(again.CardWidth==192,"exact width persists");}
   d.Target.ScaleUI=dp;d.Target.Size=new Size((int)(108*dp),(int)(72*dp));d.Target.Over=true;
   using(var render=new Bitmap(d.Target.Width,d.Target.Height)){d.Target.DrawToBitmap(render,new Rectangle(Point.Empty,d.Target.Size));render.Save(Path.Combine(root,"drag-receiver.png"));}
  }
  File.WriteAllText(Path.Combine(root,"selftest-ok.txt"),"PASS ingress/storage, gate dwell/reentry, continuous open/close reversal, reduced motion, live sizing and short 150%, seven visual states. Native profile: "+bounds.Width+"x"+bounds.Height+" DPI scale "+dp+" panel "+native.Width+"x"+native.Height);
 }
}
