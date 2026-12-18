using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Canvas {
 sealed class SpaceLevel {
  public string Path,Name;public long Expected;public SpaceSnapshot Map;
  public double ShownBytes;
  public readonly SpaceMotion Motion=new SpaceMotion();
  public bool Busy,Failed;public SpaceSnapshot Measuring;public Color Accent;public string VolumeKey;
  public SpaceSnapshot LayoutSource,PlotModel;
  public bool LayoutBusy;
  public List<SpaceBox> Boxes;
  public Size PlotSize;
  public double OpenedAt;
  public bool Enter,Closing;
  public double ClosedAt,ClosedOpacity;
  public SpaceLevel Parent;
  public readonly List<SpaceLevel> Children=new List<SpaceLevel>();
  public int Depth{get{return Parent==null?0:Parent.Depth+1;}}
 }
 readonly List<SpaceLevel> spaceLevels=new List<SpaceLevel>();
 readonly List<Tuple<Rectangle,SpaceItem,Color,SpaceLevel>> tileHits=new List<Tuple<Rectangle,SpaceItem,Color,SpaceLevel>>();
 readonly List<Tuple<Rectangle,SpaceLevel>> folderHeaders=new List<Tuple<Rectangle,SpaceLevel>>();
 SpaceLevel spaceFocus;
 readonly List<Tuple<Rectangle,string>> diskCards=new List<Tuple<Rectangle,string>>();
 readonly List<Tuple<Rectangle,SpaceLevel>> spaceCrumbs=new List<Tuple<Rectangle,SpaceLevel>>();
 System.Windows.Forms.Timer spacePaintTimer;
 readonly Stopwatch mapClock=Stopwatch.StartNew();
 bool? forceMapMotion; double? forceMapTime;
 readonly Dictionary<int,Font> plotFonts=new Dictionary<int,Font>();
 void PlotText(Graphics g,string text,int size,FontStyle style,Color color,Rectangle rect,TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter){
  if(rect.Width<1||rect.Height<1)return;
  int pixels=D(size),key=pixels*8+(int)style;Font f;
  if(!plotFonts.TryGetValue(key,out f)){
   if(plotFonts.Count>=32){foreach(var old in plotFonts.Values)old.Dispose();plotFonts.Clear();}
   f=new Font("Microsoft YaHei UI",pixels,style,GraphicsUnit.Pixel);plotFonts[key]=f;
  }
  TextRenderer.DrawText(g,text??"",f,rect,color,flags|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.PreserveGraphicsClipping);
 }
 static readonly Color PlotWell=PanelArt.C(23,26,31), PlotPending=PanelArt.C(30,34,41);
 double MapNow{get{return forceMapTime??mapClock.Elapsed.TotalMilliseconds;}}
 bool MapReduced{get{return forceMapMotion.HasValue?!forceMapMotion.Value:WinDesk.Reduce();}}
 static double MapFade(double elapsed,double duration){double x=Math.Max(0,Math.Min(1,elapsed/duration));return 1-Math.Pow(1-x,3);}

 static RectangleF MapRect(RectangleF r,Rectangle a){return new RectangleF(a.X+r.X*a.Width,a.Y+r.Y*a.Height,r.Width*a.Width,r.Height*a.Height);}
 void ReflowSpace(SpaceLevel f,Rectangle area,double now,bool reduce){
  bool changed=!ReferenceEquals(f.LayoutSource,f.Map)||(f.Map==null&&f.LayoutBusy!=f.Busy);
  if(!changed&&f.Boxes!=null&&!f.Motion.Active&&f.PlotSize==area.Size)return;
  if(changed||f.Boxes==null){
   f.LayoutSource=f.Map;f.LayoutBusy=f.Busy;f.PlotModel=WithUnresolved(f);
   f.Motion.Apply(f.PlotModel,now,reduce);
  }else f.Motion.Advance(now,reduce);
  f.PlotSize=area.Size;f.Boxes=f.Motion.Layout(area.Size);
  f.ShownBytes=f.Motion.shownKnown;
 }
 void DrainScan(){
  bool updated=false;
  foreach(var job in scanJobs.Values.ToArray()){
   var sample=Interlocked.Exchange(ref job.Latest,null);
   if(sample==null)continue;
   var level=job.Level;level.Measuring=sample;updated=true;if(CleanerFront&&level.Parent==null)driveCleaner.SupplyHost(sample);
   if(sample.Complete){
    bool unreadable=sample.Skipped>0&&sample.Items.Length==0;
    level.Failed=unreadable;level.Busy=false;scanJobs.Remove(level);
    if(!unreadable||!job.KeepPrevious)level.Map=sample;
    if(!unreadable)StoreSpace(level,sample);
   }else if(!job.KeepPrevious)level.Map=sample;
  }
  if(updated)Invalidate();
 }
 void SetMapReveal(SpaceLevel f){f.Enter=!MapReduced;f.OpenedAt=MapNow;RequestSpaceFrames();}
 void RequestSpaceFrames(){
  if(MapReduced){Invalidate();return;}
  EnsureSpaceFrameTimer();spacePaintTimer.Start();Invalidate();
 }
 void EnsureSpaceFrameTimer(){
  if(spacePaintTimer==null){
   spacePaintTimer=new System.Windows.Forms.Timer{Interval=16};spacePaintTimer.Tick+=(s,e)=>{
    double now=MapNow;
    DrainScan();
    var expired=spaceLevels.Where(f=>f.Closing&&now-f.ClosedAt>=155).ToArray();
    foreach(var f in expired)DetachSpace(f);
    bool moving=SpaceOpen&&Visible&&(expired.Length>0||spaceLevels.Any(f=>f.Closing||(f.Enter&&now-f.OpenedAt<225)||f.Motion.Active));
    if(!moving&&scanJobs.Count==0)spacePaintTimer.Stop();
    if(moving)Invalidate();
   };
  }
 }
 sealed class ScanJob{
  public readonly SpaceLevel Level;
  public readonly CancellationTokenSource Stop=new CancellationTokenSource();
  public SpaceSnapshot Latest;
  public readonly bool KeepPrevious;
  public ScanJob(SpaceLevel level){Level=level;KeepPrevious=level.Map!=null&&level.Map.Complete;}
 }
 readonly Dictionary<SpaceLevel,ScanJob> scanJobs=new Dictionary<SpaceLevel,ScanJob>();
 readonly SemaphoreSlim scanSlots=new SemaphoreSlim(2,2);
 sealed class CachedSpace{public SpaceSnapshot Map;public DateTime KeptUtc;}
 readonly Dictionary<string,CachedSpace> spaceCache=new Dictionary<string,CachedSpace>(StringComparer.OrdinalIgnoreCase);
 const int SpaceCacheMinutes=5,SpaceCacheLimit=96;
 int startedScans;
 string CacheKey(SpaceLevel f){return String.IsNullOrEmpty(f.VolumeKey)?null:f.VolumeKey+"|"+f.Path;}
 void LoadSpace(SpaceLevel f){
  var key=CacheKey(f);CachedSpace v;
  if(key!=null&&spaceCache.TryGetValue(key,out v)){
   if(DateTime.UtcNow-v.KeptUtc<=TimeSpan.FromMinutes(SpaceCacheMinutes)){f.Map=v.Map;f.Measuring=null;f.Failed=false;}
   else spaceCache.Remove(key);
  }
 }
 void StoreSpace(SpaceLevel f,SpaceSnapshot map){
  var key=CacheKey(f);if(key==null||!map.Complete)return;
  if(spaceCache.Count>=SpaceCacheLimit&&!spaceCache.ContainsKey(key))spaceCache.Remove(spaceCache.OrderBy(t=>t.Value.KeptUtc).First().Key);
  spaceCache[key]=new CachedSpace{Map=map,KeptUtc=DateTime.UtcNow};
 }
 Rectangle spaceBack,spaceRefresh,spaceSurface,spaceReveal;
 SpaceItem spacePicked; string spaceHover;
 void TrackSpacePointer(Point p){
  var head=folderHeaders.LastOrDefault(x=>x.Item1.Contains(p));
  var hit=tileHits.LastOrDefault(x=>x.Item1.Contains(p));
  string key=head!=null?head.Item2.Path:hit!=null?(hit.Item2.Path??hit.Item2.Name):spaceBack.Contains(p)?"#back":spaceRefresh.Contains(p)?"#refresh":null;
  Cursor=key!=null?Cursors.Hand:Cursors.Default;
  if(spaceHover!=key){spaceHover=key;Invalidate();}
 }
 public bool SpaceOpen {get{return spaceLevels.Count>0;}}
 static readonly Color[] Plot={PanelArt.C(64,103,124),PanelArt.C(92,82,129),PanelArt.C(63,113,105),PanelArt.C(113,77,104),PanelArt.C(78,99,137),PanelArt.C(117,99,72),PanelArt.C(100,83,115),PanelArt.C(84,111,124),PanelArt.C(94,111,86),PanelArt.C(122,88,86),PanelArt.C(80,91,126)};
 static Color Mix(Color a,Color b,double m){return Color.FromArgb((int)(a.R+(b.R-a.R)*m),(int)(a.G+(b.G-a.G)*m),(int)(a.B+(b.B-a.B)*m));}
 static int HashColor(string n){unchecked{int v=17;foreach(char c in n??"")v=v*31+c;return (v&0x7fffffff)%Plot.Length;}}
 string SpaceVolume(string p){try{return Native.Volume(Path.GetPathRoot(p));}catch{return null;}}
 void CancelSpace(SpaceLevel level){
  ScanJob job;if(!scanJobs.TryGetValue(level,out job))return;
  scanJobs.Remove(level);level.Busy=false;
  try{job.Stop.Cancel();}catch(ObjectDisposedException){}
 }
 void CancelSubtree(SpaceLevel f){CancelSpace(f);foreach(var child in f.Children)CancelSubtree(child);}
 void DetachSpace(SpaceLevel f){
  foreach(var child in f.Children.ToArray())DetachSpace(child);
  CancelSpace(f);if(f.Parent!=null)f.Parent.Children.Remove(f);spaceLevels.Remove(f);
 }
 void StopSpace(bool layout){
  if(!SpaceOpen)return;foreach(var f in spaceLevels.ToArray())CancelSpace(f);spaceLevels.Clear();spaceFocus=null;
  if(spacePaintTimer!=null)spacePaintTimer.Stop();spacePicked=null;tileHits.Clear();folderHeaders.Clear();spaceCrumbs.Clear();
  if(layout){OwnerDesk.UpdatePanelLayout();Invalidate();}
 }
 void OpenSpace(string root){
  if(!SpaceTree.IsLocalPath(root)||!Directory.Exists(root))return;
  ExitClean();StopSpace(false);spacePicked=null;
  DiskRead info;OwnerDesk.DriveReads.TryGetValue(root,out info);
  spaceLevels.Add(new SpaceLevel{Path=root,Name=root.TrimEnd('\\'),Expected=info==null?0:info.Used,VolumeKey=SpaceVolume(root),Accent=Plot[0]});
  spaceFocus=spaceLevels[0];scroll=0;OwnerDesk.UpdatePanelLayout();
  LoadSpace(spaceFocus);EnsureSpaceScan(spaceFocus,false);Invalidate();
 }
 // No watcher or periodic full-tree scan. Dashboard volume totals update separately.
 void EnsureSpaceScan(SpaceLevel frame,bool refresh){
  if(frame.Busy||frame.Closing)return;
  if(!refresh&&frame.Map!=null&&frame.Map.Complete&&!frame.Failed)return;
  if(!String.IsNullOrEmpty(frame.VolumeKey)&&SpaceVolume(frame.Path)!=frame.VolumeKey){frame.Failed=true;Invalidate();return;}
  frame.Busy=true;frame.Failed=false;frame.Measuring=null;startedScans++;
  var job=new ScanJob(frame);scanJobs.Add(frame,job);
  EnsureSpaceFrameTimer();spacePaintTimer.Start();Invalidate();
  Action<SpaceSnapshot> receive=sample=>{if(!job.Stop.IsCancellationRequested)Interlocked.Exchange(ref job.Latest,sample);};
  Task.Run(()=>{
   bool slot=false;
   try{scanSlots.Wait(job.Stop.Token);slot=true;receive(SpaceTree.Scan(frame.Path,job.Stop.Token,receive,frame.Parent==null));}
   catch(OperationCanceledException){}
   catch{receive(new SpaceSnapshot{Path=frame.Path,Items=new SpaceItem[0],Skipped=1,Complete=true,At=DateTime.Now});}
   finally{if(slot)scanSlots.Release();job.Stop.Dispose();}
  });
 }
 SpaceLevel AddChild(SpaceLevel parent,string path,string name,long bytes,Color color,SpaceSnapshot map){
  var child=new SpaceLevel{Parent=parent,Path=path,Name=name,Expected=bytes,VolumeKey=parent.VolumeKey,Accent=color,Map=map};
  parent.Children.Add(child);spaceLevels.Add(child);spaceFocus=child;return child;
 }
 void FocusSpace(SpaceLevel f){
  if(f==null||f.Closing)return;spaceFocus=f;spacePicked=null;Invalidate();
 }
 void CloseChild(SpaceLevel child){
  if(child==null||child.Parent==null||child.Closing)return;
  for(var leaf=spaceFocus;leaf!=null;leaf=leaf.Parent)if(leaf==child){spaceFocus=child.Parent;break;}
  spacePicked=null;
  CancelSubtree(child);
  if(MapReduced)DetachSpace(child);
  else{
   child.ClosedOpacity=child.Enter?MapFade(MapNow-child.OpenedAt,215):1;
   child.Closing=true;child.ClosedAt=MapNow;RequestSpaceFrames();
  }
  Invalidate();
 }
 void OpenChild(SpaceLevel parent,SpaceItem item,Color color){
  if(item==null||parent.Closing)return;
  if(!item.Folder||!SpaceTree.IsLocalPath(item.Path)||!Directory.Exists(item.Path)){spaceFocus=parent;spacePicked=item;Invalidate();return;}
  var prev=parent.Children.FirstOrDefault(x=>String.Equals(x.Path,item.Path,StringComparison.OrdinalIgnoreCase));
  if(prev!=null){
   if(prev.Closing){
    var v=prev.ClosedOpacity*(1-MapFade(MapNow-prev.ClosedAt,155));
    prev.OpenedAt=MapNow-215*(1-Math.Pow(1-Math.Max(0,Math.Min(1,v)),1.0/3));
    prev.Closing=false;prev.Enter=!MapReduced;FocusSpace(prev);RequestSpaceFrames();
    EnsureSpaceScan(prev,false);
   }else CloseChild(prev);
   return;
  }
  var child=AddChild(parent,item.Path,item.Name,item.Bytes,color,null);
  SetMapReveal(child);spacePicked=null;LoadSpace(child);EnsureSpaceScan(child,false);Invalidate();
 }
 void BackSpace(){if(spaceFocus==null||spaceFocus.Parent==null)StopSpace(true);else CloseChild(spaceFocus);}
 Rectangle spaceClean;
 DriveCleaner driveCleaner;
 bool inCache,enteredFromMap,pickCleanupDrive,probeCleanupLink;
 public bool CleanerOpen{get{return driveCleaner!=null;}}
 bool CleanerFront{get{return driveCleaner!=null&&!inCache;}}
 bool CleanerBusy{get{return driveCleaner!=null&&driveCleaner.PreventHide;}}
 internal string[] CleaningRoots(string chosen){
  var roots=OwnerDesk.Monitored().Concat(Desk.LocalVolumes(OwnerDesk.I.State.Target)).Concat(new[]{chosen});
  return roots.Where(r=>SpaceTree.IsLocalPath(r)&&r==Path.GetPathRoot(r)&&Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r=>r).ToArray();
 }
 void LayoutCleaner(){if(driveCleaner!=null)driveCleaner.Bounds=Rectangle.Inflate(ClientRectangle,-D(8),-D(8));}
 void WholeDriveCleaner(string root,string folder,SpaceSnapshot known,SpaceItem selected){
  if(!SpaceTree.IsLocalPath(root)||!Directory.Exists(root))return;
  ExitClean();DiscardCleaner();enteredFromMap=SpaceOpen;pickCleanupDrive=false;
  var page=new DriveCleaner(root,folder,known,selected,CleaningRoots(root),enteredFromMap?"占用图":"磁盘");
  driveCleaner=page;inCache=false;disk=true;if(probeCleanupLink)page.SetFixtureProbe();
  page.ReturnRequested+=()=>LeaveCleaner();
  page.CacheRequested+=()=>{
   if(!CleanerFront)return;
   inCache=true;page.Hide();ReadClean(page.Drive);OwnerDesk.UpdatePanelLayout();Invalidate();
  };
  Controls.Add(page);LayoutCleaner();page.BringToFront();page.Focus();
  OwnerDesk.UpdatePanelLayout();Invalidate();
  var shared=SpaceOpen&&spaceLevels[0].Busy&&String.Equals(folder,spaceLevels[0].Path,StringComparison.OrdinalIgnoreCase)&&selected==null;
  page.BeginHosted(known,selected,shared);
 }
 void LeaveCleaner(){
  if(!CleanerOpen||CleanerBusy)return;
  var page=driveCleaner;string target=page.Drive;var snap=page.Snapshot;bool mutated=page.Changed;
  bool fromMap=enteredFromMap;
  if(mutated)spaceCache.Clear();
  DiscardCleaner();
  if(fromMap&&SpaceOpen){
   var root=spaceLevels[0];
   if(!String.Equals(target,root.Path,StringComparison.OrdinalIgnoreCase)){
    if(!mutated&&snap!=null&&snap.Complete&&String.Equals(snap.Path,target,StringComparison.OrdinalIgnoreCase)){
     StopSpace(false);DiskRead info;OwnerDesk.DriveReads.TryGetValue(target,out info);
     root=new SpaceLevel{Path=target,Name=target.TrimEnd('\\'),Expected=info==null?0:info.Used,VolumeKey=SpaceVolume(target),Accent=Plot[0],Map=snap};
     spaceFocus=root;spaceLevels.Add(root);StoreSpace(root,snap);
    }else if(probeCleanupLink){ProbeStoragePlaceholder(target);}
    else OpenSpace(target);
   }else if(mutated){
    foreach(var v in spaceLevels.Where(x=>!x.Closing).ToArray())EnsureSpaceScan(v,true);
   }
  }
  OwnerDesk.UpdatePanelLayout();Invalidate();
 }
 void ProbeStoragePlaceholder(string root){
  StopSpace(false);var data=new SpaceLevel{Path=root,Name=root.TrimEnd('\\'),VolumeKey=SpaceVolume(root),Accent=Plot[0]};
  spaceLevels.Add(data);spaceFocus=data;
 }
 internal void ProbeIntegratedCleaner(string[] drives,string qa,SpaceSnapshot sample){
  if(drives.Length<1)throw new InvalidOperationException("No usable local drive for integrated QA");
  probeCleanupLink=true;disk=true;
  var initialHandle=Handle;
  var start=drives[drives.Length-1];var second=drives[Math.Max(0,drives.Length-2)];
  ProbeStoragePlaceholder(start);
  WholeDriveCleaner(start,start,null,null);
  if(!ReferenceEquals(driveCleaner.FindForm(),this)||driveCleaner.Drive!=start||Handle!=initialHandle)throw new InvalidOperationException("D/E from map must open in the exact same HWND");
  if(!driveCleaner.VisibleDrives.SequenceEqual(drives,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Ready drives missing from embedded selector");
  driveCleaner.ClickDrive(second);
  if(driveCleaner.Drive!=second)throw new InvalidOperationException("Switch via native drive chip did not retain selected volume");
  driveCleaner.BackStep();
  if(CleanerOpen||!SpaceOpen||spaceFocus.Path!=second||Handle!=initialHandle)throw new InvalidOperationException("Back must show the last chosen disk map in the same surface");
  StopSpace(false);pickCleanupDrive=true;
  var rect=new Rectangle(25,100,220,75);
  diskCards.Clear();diskCards.Add(Tuple.Create(rect,start));
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,rect.X+12,rect.Y+9,0));
  if(!CleanerOpen||driveCleaner.Drive!=start||SpaceOpen)throw new InvalidOperationException("Chooser must use clicked disk, not C");
  driveCleaner.BackStep();
  if(CleanerOpen||SpaceOpen||!disk)throw new InvalidOperationException("Back from direct cleanup must reach dashboard");
  WholeDriveCleaner(Path.GetPathRoot(sample.Path),sample.Path,sample,null);
  if(driveCleaner.Width<=1)throw new InvalidOperationException("Embedded surface has no usable area");
  driveCleaner.ProbeCleanup(qa,sample);
  DiscardCleaner();probeCleanupLink=false;
 }
 void ReturnFromCache(){var current=cleanRoot;ExitClean();inCache=false;if(driveCleaner!=null){if(current!=null)driveCleaner.SelectDrive(current);driveCleaner.Show();driveCleaner.BringToFront();driveCleaner.Focus();}Invalidate();}
 void DiscardCleaner(){
  if(driveCleaner==null)return;
  var old=driveCleaner;driveCleaner=null;inCache=false;Controls.Remove(old);old.Dispose();
 }
 bool MouseSpace(Point p,MouseButtons button){
  if(!SpaceOpen)return false;
  if(button==MouseButtons.Right){
   var hit=tileHits.LastOrDefault(x=>x.Item1.Contains(p));
   var hd=folderHeaders.LastOrDefault(x=>x.Item1.Contains(p));
   var here=spaceFocus??spaceLevels[0];SpaceItem item=null;SpaceLevel parent=null;
   if(hd!=null){parent=hd.Item2.Parent;item=parent==null||parent.Map==null?null:parent.Map.Items.FirstOrDefault(n=>String.Equals(n.Path,hd.Item2.Path,StringComparison.OrdinalIgnoreCase));}
   else if(hit!=null){item=hit.Item2;parent=hit.Item4;}
   if(item!=null&&item.Path!=null&&parent!=null){
    var target=item;var from=parent;var root=spaceLevels[0].Path;var menu=new ContextMenuStrip();
    menu.Items.Add("在清理列表中查看",null,(s,e)=>BeginInvoke((Action)(()=>WholeDriveCleaner(root,from.Path,from.Map,target))));
    menu.Closed+=(s,e)=>{OwnerDesk.MenuUp=false;menu.Dispose();};OwnerDesk.MenuUp=true;menu.Show(this,p);
   }
   return true;
  }
  if(button!=MouseButtons.Left)return true;
  if(spaceClean.Contains(p)){var f=spaceLevels[0];WholeDriveCleaner(f.Path,f.Path,f.Map,null);return true;}
  if(spaceBack.Contains(p)){BackSpace();return true;}
  if(spaceRefresh.Contains(p)){EnsureSpaceScan(spaceFocus??spaceLevels[0],true);return true;}
  if(spaceReveal.Contains(p)&&spacePicked!=null&&SpaceTree.IsLocalPath(spacePicked.Path)){
   try{if(spacePicked.Folder&&Directory.Exists(spacePicked.Path))Process.Start("explorer.exe","\""+spacePicked.Path+"\"");else if(File.Exists(spacePicked.Path))Process.Start("explorer.exe","/select,\""+spacePicked.Path+"\"");}catch{}return true;
  }
  foreach(var cr in spaceCrumbs)if(cr.Item1.Contains(p)){FocusSpace(cr.Item2);return true;}
  var header=folderHeaders.LastOrDefault(x=>x.Item1.Contains(p));if(header!=null){CloseChild(header.Item2);return true;}
  var t=tileHits.LastOrDefault(x=>x.Item1.Contains(p));if(t!=null){OpenChild(t.Item4,t.Item2,t.Item3);return true;}
  spacePicked=null;Invalidate();return true;
 }
 static Rectangle IntBox(RectangleF r){return Rectangle.FromLTRB((int)Math.Round(r.Left),(int)Math.Round(r.Top),(int)Math.Round(r.Right),(int)Math.Round(r.Bottom));}
 static SpaceSnapshot WithUnresolved(SpaceLevel frame){
  var model=frame.Map;
  if(model==null){
   if(!frame.Busy||frame.Expected<=0)return null;
   model=new SpaceSnapshot{Path=frame.Path,Items=new SpaceItem[0],Complete=false,At=DateTime.Now};
  }
  long unknown=Math.Max(0,frame.Expected-model.Bytes);
  if(unknown==0||(model.Complete&&unknown<Math.Max(1024L*1024,frame.Expected/1000)))return model;
  var list=model.Items.ToList();list.Add(new SpaceItem{Name=model.Complete?"未归因空间":"尚未扫描",Bytes=unknown});
  return new SpaceSnapshot{Path=model.Path,Items=list.ToArray(),Bytes=model.Bytes,Files=model.Files,Skipped=model.Skipped,Complete=model.Complete,At=model.At};
 }
 void PaintSpaceFrame(Graphics g,Point pt,Rectangle area,SpaceLevel frame,double now,bool reduce,double opacity,bool interactive){
  if(area.Width<4||area.Height<4||opacity<.012)return;
  int depth=frame.Depth;
  ReflowSpace(frame,area,now,reduce);
  var model=frame.PlotModel;bool has=frame.Boxes.Count>0;
  if(!reduce&&frame.Motion.Active){EnsureSpaceFrameTimer();if(!spacePaintTimer.Enabled)spacePaintTimer.Start();}
  if(!has){
   if(depth>0)Fill(g,area,5,Mix(PlotWell,frame.Accent,.12*opacity));
   var m=model==null?"正在读取":model.Skipped>0?"未能读取内容":"这个文件夹没有可计入的文件";
   PlotText(g,m,12,FontStyle.Regular,Mix(PlotWell,PanelArt.Muted,opacity),Rectangle.Inflate(area,-D(8),0),Center);return;
  }
  var branches=frame.Boxes;
  double modelBytes=frame.Motion.shownTotal;
  foreach(var b in branches){
   var raw=IntBox(MapRect(b.Bounds,area));if(raw.Width<2||raw.Height<2)continue;
   var rect=Rectangle.Inflate(raw,-Math.Min(D(1),raw.Width/5),-Math.Min(D(1),raw.Height/5));if(rect.Width<2||rect.Height<2)continue;
   var item=b.Item;var displayBytes=(long)Math.Round(b.VisualBytes);bool unknown=String.IsNullOrEmpty(item.Path)&&item.Name.IndexOf("其他",StringComparison.Ordinal)!=0;
   Color tone=depth==0?Plot[HashColor(item.Name)]:Mix(frame.Accent,Plot[HashColor(item.Name)],.13+.055*(HashColor(item.Name)%4));
   tone=unknown?PlotPending:Mix(tone,PlotWell,depth==0?.32:.19);tone=Mix(PlotWell,tone,opacity);
   var next=item.Folder&&item.Path!=null?frame.Children.FirstOrDefault(z=>String.Equals(z.Path,item.Path,StringComparison.OrdinalIgnoreCase)):null;
   bool isOpen=next!=null&&!next.Closing;
   bool hot=interactive&&!isOpen&&rect.Contains(pt)&&!unknown,selected=interactive&&spacePicked!=null&&spacePicked.Path==item.Path&&!unknown;
   var start=Mix(tone,Color.White,(hot?.105:.043)*opacity);var end=Mix(tone,PlotWell,.23*opacity);
   if(unknown||(rect.Width>=D(175)&&rect.Height>=D(110)&&((long)rect.Width*rect.Height)>(long)area.Width*area.Height/8)){
    using(var shape=PanelArt.Round(rect,D(6)))using(var brush=new LinearGradientBrush(rect,start,end,LinearGradientMode.ForwardDiagonal))g.FillPath(brush,shape);
   }else if(rect.Width<D(38)||rect.Height<D(22)){using(var bsh=new SolidBrush(start))g.FillRectangle(bsh,rect);}
   else Fill(g,rect,5,start);
   if(unknown&&rect.Width>=D(12)&&rect.Height>=D(12)){
    var clip=g.Save();using(var path=PanelArt.Round(rect,D(6)))g.SetClip(path,CombineMode.Intersect);
    using(var p=new Pen(Color.FromArgb((int)(12*opacity),171,195,219),Math.Max(1,D(1))))for(int i=-rect.Height;i<rect.Width;i+=D(15))g.DrawLine(p,rect.X+i,rect.Bottom,rect.X+i+rect.Height,rect.Top);g.Restore(clip);
   }
   if(selected||hot)PanelArt.Outline(g,new Rectangle(rect.X,rect.Y,rect.Width-1,rect.Height-1),D(6),Color.FromArgb(selected?187:125,234,239,248));
   if(!isOpen&&rect.Width>=D(62)&&rect.Height>=D(27)){
    int pad=D(10);int titleWidth=rect.Width-2*pad-(item.Folder&&rect.Width>=D(112)?D(20):0);
    var body=new Rectangle(rect.X+pad,rect.Y+D(5),Math.Max(1,titleWidth),D(21));
    PlotText(g,item.Name,rect.Width>=D(170)&&rect.Height>=D(62)?14:11,unknown?FontStyle.Regular:FontStyle.Bold,Mix(PlotWell,unknown?PanelArt.Muted:PanelArt.Text,opacity),body);
    if(rect.Height>=D(49))PlotText(g,SizeText(displayBytes),11,FontStyle.Regular,Mix(PlotWell,unknown?PanelArt.Sub:PanelArt.C(206,216,224),opacity),new Rectangle(body.X,body.Bottom,body.Width,D(17)));
    if(rect.Width>=D(210)&&rect.Height>=D(155)&&!unknown&&modelBytes>0){var share=(displayBytes/modelBytes*100).ToString("0") +"%";PlotText(g,share,19,FontStyle.Regular,Mix(tone,PanelArt.C(220,229,246),.46*opacity),new Rectangle(rect.Right-D(83),rect.Bottom-D(35),D(70),D(25)),RightAligned);}
    if(rect.Width>=D(112)&&item.Folder)PanelArt.Glyph(g,"folder",new Rectangle(rect.Right-D(23),rect.Top+D(7),D(14),D(14)),Mix(PlotWell,PanelArt.C(189,206,223),opacity));
   }
   if(!unknown&&interactive&&!isOpen&&b.TargetBytes>0)tileHits.Add(Tuple.Create(rect,item,tone,frame));
   if(next!=null){
    double a=next.Closing?(reduce?0:next.ClosedOpacity*(1-MapFade(now-next.ClosedAt,155))):(reduce||!next.Enter?1:MapFade(now-next.OpenedAt,215));
    double alpha=opacity*a;
    bool canUse=interactive&&!next.Closing&&b.TargetBytes>0;
    PaintSpaceBranch(g,pt,rect,next,now,reduce,alpha,canUse);
   }
  }
 }

 void PaintSpaceBranch(Graphics g,Point pt,Rectangle rect,SpaceLevel child,double now,bool reduce,double alpha,bool interactive){
  var rim=new Rectangle(rect.X,rect.Y,rect.Width-1,rect.Height-1);
  var title=new Rectangle(rect.X+D(5),rect.Y+D(5),Math.Max(1,rect.Width-D(10)),D(19));
  bool hasTitle=rect.Width>=D(59)&&rect.Height>=D(40);
  if(interactive)folderHeaders.Add(Tuple.Create(hasTitle?new Rectangle(rect.Left,rect.Top,rect.Width,title.Bottom-rect.Top+D(2)):rect,child));
  if(alpha<.012)return;
  bool hot=interactive&&(hasTitle?title:rect).Contains(pt);
  bool current=ReferenceEquals(child,spaceFocus);
  PanelArt.Outline(g,rim,D(6),Color.FromArgb((int)((current||hot?200:124)*alpha),172,209,224));
  Rectangle area;
  if(hasTitle){
   Fill(g,title,3,Color.FromArgb((int)(242*alpha),hot?47:29,hot?57:35,hot?67:43));
   PlotText(g,child.Name,10,FontStyle.Regular,Mix(PlotWell,PanelArt.Text,alpha),new Rectangle(title.X+D(6),title.Y,Math.Max(1,title.Width-D(32)),title.Height));
   var cue=Mix(PlotWell,PanelArt.C(184,207,224),alpha);
   PanelArt.Glyph(g,"minus",new Rectangle(title.Right-D(20),title.Y+D(2),D(15),D(15)),cue);
   area=Rectangle.FromLTRB(rect.Left+D(3),title.Bottom+D(2),rect.Right-D(3),rect.Bottom-D(3));
  }else area=Rectangle.Empty;
  if(area.Width<4||area.Height<4)return;
  Fill(g,area,4,Color.FromArgb((int)(248*alpha),23,26,31));
  PaintSpaceFrame(g,pt,area,child,now,reduce,alpha,interactive);
 }
 void PaintSpace(Graphics g,Point pt){
  int w=W,h=H;double now=MapNow;bool reduce=MapReduced;
  tileHits.Clear();folderHeaders.Clear();spaceCrumbs.Clear();spaceBack=R(21,17,35,34);spaceRefresh=R(w-187,18,72,32);spaceClean=R(w-103,18,78,32);spaceReveal=Rectangle.Empty;
  var first=spaceLevels[0];var frame=spaceFocus??first;
  var chain=new List<SpaceLevel>();for(var part=frame;part!=null;part=part.Parent)chain.Insert(0,part);
  int depth=chain.Count-1;
  if(spaceBack.Contains(pt))Fill(g,spaceBack,8,PanelArt.Hover);PanelArt.Glyph(g,"back",R(29,25,18,18),PanelArt.Text);
  PlotText(g,first.Name+"  空间占用",21,FontStyle.Bold,PanelArt.Text,R(66,16,w-334,36));
  if(!frame.Busy&&spaceRefresh.Contains(pt))Fill(g,spaceRefresh,8,PanelArt.Hover);
  PlotText(g,"重新扫描",12,FontStyle.Regular,frame.Busy?PanelArt.Sub:PanelArt.Muted,spaceRefresh,Center);
  Fill(g,spaceClean,8,spaceClean.Contains(pt)?PanelArt.Hover:PanelArt.Well);
  PlotText(g,"清理磁盘",12,FontStyle.Regular,PanelArt.Text,spaceClean,Center);
  if(frame.Busy){
   Fill(g,R(w-253,27,6,6),3,PanelArt.C(130,181,201));
   PlotText(g,"扫描中",11,FontStyle.Regular,PanelArt.C(167,190,217),R(w-241,15,53,31));
  }
  string details=frame.Map==null?"正在读取文件大小":SizeText(frame.Map.Bytes)+" 已识别";
  if(frame.Map!=null&&frame.Map.Skipped>0)details+="  ·  有未计入项";
  if(frame.Failed)details=frame.Map==null?"未能读取目录":"刷新未完成  ·  保留上次结果";
  else if(!frame.Busy&&frame.Map!=null)details+="  ·  扫描于 "+frame.Map.At.ToString("HH:mm:ss");
  PlotText(g,details,11,FontStyle.Regular,PanelArt.Muted,R(w-315,56,290,22),RightAligned);
  if(frame.Busy&&frame.Expected>0&&(frame.Measuring!=null||frame.Map!=null)){
   var rail=R(w-158,81,133,2);Fill(g,rail,1,PanelArt.Well);
   double scanned=frame.Measuring!=null?frame.Measuring.Bytes:frame.ShownBytes;
   float f=(float)Math.Min(1,scanned/frame.Expected);
   if(f>0)Fill(g,new Rectangle(rail.X,rail.Y,Math.Max(1,(int)(rail.Width*f)),rail.Height),1,PanelArt.C(126,175,194));
  }
  int lead=24;int cap=Math.Max(1,(w-330)/120);
  var display=new List<int>();if(depth+1>cap){display.Add(0);for(int i=Math.Max(1,depth-cap+2);i<=depth;i++)display.Add(i);}else for(int i=0;i<=depth;i++)display.Add(i);
  foreach(int i in display.Distinct()){
   var name=chain[i].Name;
   int span=i==0?40:Math.Min(116,Math.Max(55,18+name.Length*7));var crumb=R(lead,57,span,27);
   if(i==depth||crumb.Contains(pt))Fill(g,crumb,6,PanelArt.Well);
   PlotText(g,name,11,FontStyle.Regular,i==depth?PanelArt.Text:PanelArt.Muted,crumb,Center);
   spaceCrumbs.Add(Tuple.Create(crumb,chain[i]));lead+=span+7;
  }
  spaceSurface=R(24,96,w-48,Math.Max(64,h-151));Fill(g,spaceSurface,12,PlotWell);
  var area=Rectangle.Inflate(spaceSurface,-D(4),-D(4));
  PaintSpaceFrame(g,pt,area,first,now,reduce,1,true);
  if(spacePicked!=null){
   PlotText(g,spacePicked.Name+"  ·  "+SizeText(spacePicked.Bytes),12,FontStyle.Regular,PanelArt.Text,R(25,h-47,w-175,30));
   if(!String.IsNullOrEmpty(spacePicked.Path)){spaceReveal=R(w-135,h-47,110,30);if(spaceReveal.Contains(pt))Fill(g,spaceReveal,8,PanelArt.Well);PlotText(g,"在文件夹中定位",11,FontStyle.Regular,PanelArt.Muted,spaceReveal,Center);}
  }else PlotText(g,"点击展开文件夹  ·  右键在清理列表中定位",11,FontStyle.Regular,PanelArt.Sub,R(25,h-47,w-50,30));
 }
 public void ProbeSpace(SpaceSnapshot outer,SpaceSnapshot inner){
  StopSpace(false);var first=new SpaceLevel{Path=outer.Path,Name="D:",Expected=outer.Bytes,Map=outer,Accent=Plot[0]};spaceLevels.Add(first);spaceFocus=first;
  if(inner!=null)AddChild(first,inner.Path,Path.GetFileName(inner.Path),inner.Bytes,Plot[1],inner);
 }
 public void ProbeMapClock(double? time,bool? animate){forceMapTime=time;forceMapMotion=animate;}
 public void ProbeMapScan(SpaceSnapshot map,long expected,bool busy){
  var f=spaceLevels[0];f.Expected=expected;f.Map=map;f.Busy=busy;
 }
 public void ProbeMapOpen(SpaceSnapshot child){
  var parent=spaceLevels[0];
  var f=AddChild(parent,child.Path,Path.GetFileName(child.Path),child.Bytes,Plot[1],child);
  SetMapReveal(f);
 }
 public void ProbeMapBack(){if(spaceFocus!=null&&spaceFocus.Parent!=null)CloseChild(spaceFocus);}
 public long ProbeScannerDelivery(string path,long expected){
  StopSpace(false);
  var level=new SpaceLevel{Path=path,Name=Path.GetFileName(path),Expected=expected,Accent=Plot[0]};
  spaceLevels.Add(level);spaceFocus=level;EnsureSpaceScan(level,false);
  var timeout=Stopwatch.StartNew();
  while(level.Busy&&timeout.ElapsedMilliseconds<4500){Application.DoEvents();Thread.Sleep(5);}
  if(level.Busy||level.Map==null||!level.Map.Complete)throw new InvalidOperationException("Native scanner to timer mailbox failed");
  return level.Map.Bytes;
 }
 public Rectangle ProbeMapHit(string p,int d){var t=tileHits.FirstOrDefault(x=>x.Item4.Depth==d&&x.Item2.Path==p);if(t!=null)return t.Item1;var h=folderHeaders.FirstOrDefault(x=>x.Item2.Depth==d+1&&x.Item2.Path==p);return h==null?Rectangle.Empty:h.Item1;}
 public void ProbeMapClick(string p,int d){var r=ProbeMapHit(p,d);if(r.IsEmpty)throw new InvalidOperationException("No live hit for "+p);MouseSpace(new Point(r.X+r.Width/2,r.Y+r.Height/2),MouseButtons.Left);}
 public bool ProbeMapExpanded(string p){return spaceLevels.Any(x=>x.Parent!=null&&!x.Closing&&x.Path==p);}
 public bool ProbeMapSelected(string p){return spacePicked!=null&&spacePicked.Path==p;}
 public int ProbeStartedScans{get{return startedScans;}}
 public void ProbeCloseStorage(){StopSpace(false);}
 public long ProbeVisibleScanBytes{get{return spaceFocus!=null&&spaceFocus.Map!=null?spaceFocus.Map.Bytes:-1;}}
 public void ProbeRefreshMap(){var r=spaceRefresh;MouseSpace(new Point(r.Left+2,r.Top+2),MouseButtons.Left);}
 public void ProbeStorageRoot(string p){OpenSpace(p);}
 public void ProbeMapWait(){
  var elapsed=Stopwatch.StartNew();
  while(scanJobs.Count>0&&elapsed.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(5);}
  if(scanJobs.Count>0)throw new InvalidOperationException("Sibling scans failed to complete");
 }

}