using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class DiskRecycle {
 const FileAttributes Blocked=FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Encrypted|FileAttributes.ReadOnly;
 static readonly string[] names={"Windows","Program Files","Program Files (x86)","ProgramData","WindowsApps","WpSystem","System Volume Information","$RECYCLE.BIN","Recovery","Boot","EFI","Config.Msi","AppData","SystemApps","SteamLibrary","steamapps"};
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Inside(string p,string a){return !String.IsNullOrEmpty(a)&&p.StartsWith(a.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
 public static bool Allowed(string p,string root,bool temporary=false){
  if(temporary){
   try{var t=new FileInfo(p);if(!String.Equals(t.DirectoryName,CleanScan.TempPath,StringComparison.OrdinalIgnoreCase)||!CleanScan.Eligible(t,DateTime.UtcNow)||!Inside(p,root))return false;
    for(string a=p;!Eq(a,root);a=Path.GetDirectoryName(a)){if(String.IsNullOrEmpty(a)||(File.GetAttributes(a)&(Eq(a,p)?Blocked:Blocked&~FileAttributes.ReadOnly))!=0)return false;}return true;
   }catch{return false;}
  }
  try{
   if(!SpaceTree.IsLocalPath(p)||!Eq(Path.GetFullPath(p),p)||p.IndexOf(':',2)>=0||!Inside(p,root)||Eq(p.TrimEnd('\\'),root.TrimEnd('\\')))return false;
   string rel=p.Substring(root.TrimEnd('\\').Length+1);string[] bits=rel.Split('\\');
   if(bits.Any(t=>t.Length==0||t[0]=='.'||names.Any(n=>Eq(t,n))))return false;
   if(bits.Length<=2&&Eq(bits[0],"Users"))return false;
   var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
   if(Eq(p,home)||Inside(home,p))return false;
   for(string a=p;!Eq(a,root);a=Path.GetDirectoryName(a)){
    if(String.IsNullOrEmpty(a)||(File.GetAttributes(a)&(Eq(a,p)?Blocked:Blocked&~FileAttributes.ReadOnly))!=0)return false;
   }
   return true;
  }catch{return false;}
 }
 // A selected folder is eligible only if its entire tree can be verified, without crossing linked directories.
 public static bool Verify(SpaceItem x,string root,CancellationToken token){
  if(x==null||!Allowed(x.Path,root,x.Temp))return false;
  try{
   if(x.Folder!=Directory.Exists(x.Path))return false;
   if(!x.Folder){var f=new FileInfo(x.Path);return f.Exists&&f.Length==x.Bytes&&f.LastWriteTimeUtc.Ticks==x.Stamp;}
   var d=new DirectoryInfo(x.Path);
   if(d.LastWriteTimeUtc.Ticks!=x.Stamp)return false;
   long bytes=0,files=0; int visits=0;
   var stack=new Stack<DirectoryInfo>();stack.Push(d);
   while(stack.Count>0){
    token.ThrowIfCancellationRequested();
    foreach(var e in stack.Pop().EnumerateFileSystemInfos()){
     token.ThrowIfCancellationRequested();
     if(++visits>100000||e.Name.StartsWith(".")||names.Any(n=>Eq(n,e.Name))||(e.Attributes&Blocked)!=0)return false;
     var child=e as DirectoryInfo;
     if(child!=null)stack.Push(child);else{var f=e as FileInfo;if(f==null)return false;bytes+=f.Length;files++;}
    }
   }
   return bytes==x.Bytes&&files==x.Files;
  }catch(OperationCanceledException){throw;}catch{return false;}
 }
 [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFileOperation {
  void Advise(IntPtr s,out uint cookie);void Unadvise(uint cookie);void SetOperationFlags(uint flags);
  void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)]string message);void SetProgressDialog(IntPtr p);void SetProperties(IntPtr p);void SetOwnerWindow(IntPtr h);
  void ApplyPropertiesToItem(IntPtr a);void ApplyPropertiesToItems(IntPtr a);void RenameItem(IntPtr a,IntPtr b,IntPtr c);void RenameItems(IntPtr a,IntPtr b);
  void MoveItem(IntPtr a,IntPtr b,IntPtr c,IntPtr d);void MoveItems(IntPtr a,IntPtr b);void CopyItem(IntPtr a,IntPtr b,IntPtr c,IntPtr d);void CopyItems(IntPtr a,IntPtr b);
  void DeleteItem([MarshalAs(UnmanagedType.Interface)]object item,IntPtr sink);void DeleteItems(IntPtr a);void NewItem(IntPtr a,uint b,IntPtr c,IntPtr d,IntPtr s);
  void PerformOperations();void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr binding,ref Guid riid,[MarshalAs(UnmanagedType.Interface)]out object item);
 [StructLayout(LayoutKind.Sequential)]struct BinInfo{public int Size;public long Bytes,Count;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHQueryRecycleBin(string path,ref BinInfo info);
 public static bool CanRecycle(string root,string volume) {
  try{var d=new DriveInfo(root);var b=new BinInfo{Size=Marshal.SizeOf(typeof(BinInfo))};return d.IsReady&&d.DriveType==DriveType.Fixed&& !String.IsNullOrEmpty(volume)&&Eq(Native.Volume(root),volume)&&SHQueryRecycleBin(root,ref b)>=0;}
  catch{return false;}
 }
 public static int RecycleMany(SpaceItem[] choices,string root,string volume,IntPtr h){
  if(!CanRecycle(root,volume))return 0;
  var received=new List<object>();var paths=new List<string>();object raw=null;
  try{
   raw=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
   var op=(IFileOperation)raw;
   op.SetOwnerWindow(h);
   // User initiated, recycle only. Keep the Shell warning if permanent removal is required; never call a permanent-delete API.
   op.SetOperationFlags(0x20000000u|0x00080000u|0x4000u|0x0400u);
   foreach(var x in choices){
    if(!Allowed(x.Path,root,x.Temp))continue;
    try{
     if(x.Folder){if(Directory.GetLastWriteTimeUtc(x.Path).Ticks!=x.Stamp)continue;}
     else{var f=new FileInfo(x.Path);if(!f.Exists||f.Length!=x.Bytes||f.LastWriteTimeUtc.Ticks!=x.Stamp)continue;}
     var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");object item;
     SHCreateItemFromParsingName(x.Path,IntPtr.Zero,ref iid,out item);received.Add(item);
     op.DeleteItem(item,IntPtr.Zero);paths.Add(x.Path);
    }catch{}
   }
   if(paths.Count>0)op.PerformOperations();
  }catch{}finally{foreach(var item in received)if(item!=null)Marshal.FinalReleaseComObject(item);if(raw!=null)Marshal.FinalReleaseComObject(raw);}
  return paths.Count(p=>!File.Exists(p)&&!Directory.Exists(p));
 }
}
sealed class DriveCleaner:UserControl {
 string root,volume;
 public string Drive{get{return root;}}
 string folder;
 readonly Label path,status,total;
 readonly Label filterLabel;
 readonly Button parent,open,recycle,refresh,quick,uninstall;
 readonly DataGridView grid,overview;
 readonly Panel body;
 readonly Button overviewButton;
 SpaceCategory category;
 bool summaryView=true,probing,hostFeed;
 string returnTitle,actionNote;
 internal void SetFixtureProbe(){probing=true;}
 internal string[] VisibleDrives{get{return chips.Controls.Cast<Button>().Select(b=>(string)b.Tag).ToArray();}}
 internal void ClickDrive(string id){chips.Controls.Cast<Button>().Single(b=>String.Equals((string)b.Tag,id,StringComparison.OrdinalIgnoreCase)).PerformClick();}
 readonly Label title;
 readonly FlowLayoutPanel chips;
 readonly Button back;
 readonly Dictionary<string,SpaceSnapshot> cacheByDrive=new Dictionary<string,SpaceSnapshot>(StringComparer.OrdinalIgnoreCase);
 TableLayoutPanel lay;
 Panel confirmPane;
 TaskCompletionSource<bool> decision;
 public event Action ReturnRequested,CacheRequested;
 public bool PreventHide{get{return applying||decision!=null;}}
 public SpaceSnapshot Snapshot{get{return map;}}
 public bool AtDriveRoot{get{return String.Equals(folder,root,StringComparison.OrdinalIgnoreCase);}}
 public void BackStep(){
  if(decision!=null){ResolveReview(false);return;}
  if(applying)return;
  if(!summaryView){summaryView=true;category=null;
   if(!AtDriveRoot){SpaceSnapshot s;cacheByDrive.TryGetValue(root,out s);Navigate(root,s);}
   else FillRows(null);
   return;
  }
  if(ReturnRequested!=null)ReturnRequested();
 }

 readonly ComboBox scope;
 readonly TextBox search;
 SpaceSnapshot map;
 CancellationTokenSource job;
 bool closePending,busy,applying,changing,previewDelivered;
 int generation;
 static readonly Color Bg=Color.FromArgb(23,25,29), Well=Color.FromArgb(32,35,41), Ink=Color.FromArgb(236,240,246), Muted=Color.FromArgb(171,181,195), Cue=Color.FromArgb(175,219,239);
 public bool Changed{get;private set;}
 static Button Btn(string text){var b=new Button{Text=text,AutoSize=true,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Well,ForeColor=Ink,Margin=new Padding(0,0,8,0),Padding=new Padding(7,0,7,0)};b.FlatAppearance.BorderColor=Color.FromArgb(60,66,75);return b;}
 static Label LabelOf(string t,Color color,float size){return new Label{Text=t,ForeColor=color,Font=new Font("Microsoft YaHei UI",size),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};}
 public DriveCleaner(string drive,string start,SpaceSnapshot known,SpaceItem target,string[] roots,string returnLabel="占用图") {
  root=drive;volume=Native.Volume(root);folder=start;
  Size=new Size(890,640);BackColor=Bg;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",9);AutoScaleMode=AutoScaleMode.None;
  lay=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22,16,22,15),ColumnCount=1,RowCount=7};
  foreach(int h in new[]{43,42,25,43,0,30,43})lay.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
  Controls.Add(lay);
  var heading=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
  heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  returnTitle=returnLabel;back=Btn("‹  "+returnLabel);back.AccessibleName="返回上一级";back.Click+=(s,e)=>BackStep();heading.Controls.Add(back,0,0);
  title=LabelOf("清理  "+root.TrimEnd('\\'),Ink,17);title.Font=new Font(title.Font,FontStyle.Bold);heading.Controls.Add(title,1,0);lay.Controls.Add(heading,0,0);
  chips=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Padding=new Padding(0,3,0,1),Margin=new Padding(0)};
  foreach(var d in roots.Concat(new[]{root}).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n)){
   var chip=Btn(d.TrimEnd('\\'));chip.Tag=d;chip.AccessibleName=d+" 磁盘";chip.Click+=(s,e)=>SelectDrive((string)((Button)s).Tag);chips.Controls.Add(chip);}
  lay.Controls.Add(chips,0,1);StyleChips();
  path=LabelOf(folder,Muted,9);lay.Controls.Add(path,0,2);
  var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,4,0,0),WrapContents=false};
  parent=Btn("上一级");refresh=Btn("重新扫描");overviewButton=Btn("概览");
  scope=new ComboBox{Width=124,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Well,ForeColor=Ink,Margin=new Padding(0,6,8,0),AccessibleName="查看范围"};scope.Items.AddRange(new object[]{"最大文件","当前目录"});
  search=new TextBox{Width=145,BackColor=Well,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,7,0,0),AccessibleName="筛选文件名"};filterLabel=new Label{Text="筛选",AutoSize=true,Margin=new Padding(7,10,6,0),ForeColor=Muted};
  tools.Controls.AddRange(new Control[]{overviewButton,parent,scope,refresh,filterLabel,search});lay.Controls.Add(tools,0,3);
  grid=new DataGridView{Dock=DockStyle.Fill,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Well,BorderStyle=BorderStyle.None,GridColor=Bg,EnableHeadersVisualStyles=false,ColumnHeadersHeight=34,RowTemplate={Height=34}};
  grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Well,ForeColor=Muted,SelectionBackColor=Well,SelectionForeColor=Muted,Padding=new Padding(5,0,4,0)};
  grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Ink,SelectionBackColor=Color.FromArgb(49,62,73),SelectionForeColor=Ink,Padding=new Padding(5,0,4,0)};
  grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(28,30,35);
  grid.Columns.Add(new DataGridViewCheckBoxColumn{Width=41,HeaderText="",SortMode=DataGridViewColumnSortMode.NotSortable});
  grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="名称",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,FillWeight=61,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable});
  grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="大小",Width=126,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable,DefaultCellStyle=new DataGridViewCellStyle{Alignment=DataGridViewContentAlignment.MiddleRight,Padding=new Padding(0,0,12,0),ForeColor=Cue}});
  grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="位置",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,FillWeight=39,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable});
  overview=new DataGridView{Dock=DockStyle.Fill,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,ReadOnly=true,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Bg,BorderStyle=BorderStyle.None,GridColor=Bg,EnableHeadersVisualStyles=false,ColumnHeadersHeight=36,RowTemplate={Height=40},Cursor=Cursors.Hand};
  grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;overview.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
  grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;overview.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
  overview.ColumnHeadersDefaultCellStyle=grid.ColumnHeadersDefaultCellStyle;overview.DefaultCellStyle=grid.DefaultCellStyle;overview.AlternatingRowsDefaultCellStyle=grid.AlternatingRowsDefaultCellStyle;
  overview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="占用类别",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,FillWeight=64,SortMode=DataGridViewColumnSortMode.NotSortable});
  overview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="占用",Width=133,SortMode=DataGridViewColumnSortMode.NotSortable,DefaultCellStyle=new DataGridViewCellStyle{Alignment=DataGridViewContentAlignment.MiddleRight,Padding=new Padding(0,0,14,0),ForeColor=Cue}});
  overview.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="怎么处理",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,FillWeight=36,SortMode=DataGridViewColumnSortMode.NotSortable});
  overview.CellPainting+=(s,e)=>{
   if(e.RowIndex<0||e.ColumnIndex!=1||map==null||map.Bytes==0)return;
   var c=overview.Rows[e.RowIndex].Tag as SpaceCategory;if(c==null)return;
   e.Paint(e.ClipBounds,e.PaintParts);
   var scale=e.Graphics.DpiX/96f;int pad=(int)(10*scale);int range=Math.Max(2,e.CellBounds.Width-2*pad);
   var b=new Rectangle(e.CellBounds.Left+pad,e.CellBounds.Bottom-(int)(5*scale),range,Math.Max(1,(int)(2*scale)));
   using(var track=new SolidBrush(Color.FromArgb(54,63,73)))e.Graphics.FillRectangle(track,b);
   b.Width=Math.Max(1,(int)(range*(double)c.Bytes/map.Bytes));
   using(var ink=new SolidBrush(c.Safe?Color.FromArgb(136,194,155):Color.FromArgb(99,158,185)))e.Graphics.FillRectangle(ink,b);
   e.Handled=true;
  };
  overview.Paint+=(s,e)=>{
   if(overview.Rows.Count!=0)return;
   var message=busy?"正在读取所选磁盘…":map!=null&&map.Skipped>0?"没有能读到的占用分类":"这块盘暂无可列出的项目";
   TextRenderer.DrawText(e.Graphics,message,Font,new Rectangle(0,52,overview.Width,55),Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
  };
  overview.CellClick+=(s,e)=>{if(e.RowIndex>=0)ShowCategory(overview.Rows[e.RowIndex].Tag as SpaceCategory);};
  overview.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&overview.CurrentRow!=null){ShowCategory(overview.CurrentRow.Tag as SpaceCategory);e.Handled=true;e.SuppressKeyPress=true;}};
  body=new Panel{Dock=DockStyle.Fill};body.Controls.Add(grid);body.Controls.Add(overview);lay.Controls.Add(body,0,4);

  status=LabelOf("",Muted,9);lay.Controls.Add(status,0,5);
  var foot=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
  foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));foot.ColumnCount=5;foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  total=LabelOf("未选中",Ink,10);foot.Controls.Add(total,0,0);
  var cache=Btn("缓存与系统清理");cache.Click+=(s,e)=>{if(Changed){try{Process.Start("explorer.exe","shell:RecycleBinFolder");}catch{}return;}if(CacheRequested!=null)CacheRequested();};cache.Name="CleanupCacheButton";foot.Controls.Add(cache,1,0);
  open=Btn("定位");recycle=Btn("移到回收站");recycle.ForeColor=Cue;foot.Controls.Add(open,2,0);foot.Controls.Add(recycle,3,0);
  quick=Btn("清理旧临时文件"); quick.ForeColor=Cue; quick.Click+=async(s,e)=>await Apply(true);
  uninstall=Btn("打开系统卸载");uninstall.Click+=(s,e)=>{try{Process.Start("ms-settings:appsfeatures");}catch{}};
  var actions=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};actions.Controls.Add(quick);actions.Controls.Add(uninstall);foot.Controls.Add(actions,4,0);lay.Controls.Add(foot,0,6);
  overviewButton.Click+=(s,e)=>{summaryView=true;category=null;if(!String.Equals(folder,root,StringComparison.OrdinalIgnoreCase))Navigate(root,null);else FillRows(null);};
  parent.Click+=(s,e)=>{var p=Directory.GetParent(folder);if(p!=null)Navigate(p.FullName,null);};
  refresh.Click+=(s,e)=>{if(!busy&&!hostFeed){actionNote=null;Navigate(folder,null);}};
  scope.SelectedIndexChanged+=(s,e)=>{if(!changing)FillRows(null);};
  search.TextChanged+=(s,e)=>{if(!changing)FillRows(null);};
  grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  grid.CellValueChanged+=(s,e)=>{if(!changing)UpdateSelection();};
  grid.SelectionChanged+=(s,e)=>{if(!changing)UpdateSelection();};
  grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex==0)return;var n=(SpaceItem)grid.Rows[e.RowIndex].Tag;if(n.Folder){category=null;Navigate(n.Path,null);}else Reveal(n);};
  open.Click+=(s,e)=>Reveal(Current());
  recycle.Click+=async(s,e)=>await Apply(false);
 }
 internal void BeginHosted(SpaceSnapshot known,SpaceItem target,bool waitForMap){
  if(probing){map=known;busy=false;FillRows(target);return;}
  summaryView=target==null&&AtDriveRoot;changing=true;scope.SelectedIndex=target!=null?1:0;changing=false;
  if(waitForMap){hostFeed=true;map=known;busy=true;FillRows(target);status.Text="正在扫描这块盘";return;}
  Navigate(folder,known,target);
 }
 internal void SupplyHost(SpaceSnapshot data){
  if(!hostFeed||data==null||!String.Equals(data.Path,folder,StringComparison.OrdinalIgnoreCase))return;
  if(!data.Complete&&map!=null)return;
  if(data.Complete){hostFeed=false;busy=false;if(data.Categories!=null)cacheByDrive[root]=data;}
  map=data;FillRows(null);
  status.Text=data.Complete?(data.Skipped>0?"有未读到的项目 · 未计入分类":"大小按文件估算，回收后可到回收站恢复"):"正在扫描 · 已显示部分结果";
 }
 void StyleChips(){
  foreach(Button chip in chips.Controls){bool here=String.Equals(chip.Tag as string,root,StringComparison.OrdinalIgnoreCase);
   chip.BackColor=here?Color.FromArgb(48,70,84):Well;chip.ForeColor=here?Cue:Muted;chip.FlatAppearance.BorderColor=here?Color.FromArgb(85,132,155):Color.FromArgb(53,58,65);}
 }
 internal void SelectDrive(string next){
  if(PreventHide||String.Equals(next,root,StringComparison.OrdinalIgnoreCase))return;
  if(!Directory.Exists(next)){status.Text="这块盘暂不可用，仍保留当前盘";return;}
  root=next;volume=Native.Volume(root);summaryView=true;category=null;actionNote=null;title.Text="清理  "+root.TrimEnd('\\');StyleChips();
  changing=true;search.Clear();changing=false;
  SpaceSnapshot s;cacheByDrive.TryGetValue(root,out s);
  if(probing){folder=next;map=s;FillRows(null);return;}
  Navigate(root,s);
 }
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Escape){BackStep();return true;}
  return base.ProcessCmdKey(ref m,k);
 }
 protected override void Dispose(bool disposing){if(disposing){closePending=true;ResolveReview(false);CancelScan();}base.Dispose(disposing);}

 internal void ProbeCleanup(string outDir,SpaceSnapshot sample) {
  probing=true;CreateControl();PerformLayout();map=sample;busy=false;changing=true;scope.SelectedIndex=0;changing=false;summaryView=true;
  FillRows(null);PerformLayout();
  if(overview.Rows.Count<3||grid.Visible||overview.Columns.Count!=3)throw new InvalidOperationException("Overview must be category-first");
  if(overview.Rows.Cast<DataGridViewRow>().Any(n=>n.Cells.Cast<DataGridViewCell>().Any(c=>(c.Value as string??"").Contains("\\"))))throw new InvalidOperationException("Overview leaked paths");
  RenderProbe(outDir,"cleanup-overview");
  var video=sample.Categories.First(q=>q.Key=="video");ShowCategory(video);PerformLayout();
  if(grid.Rows.Count!=video.Top.Length||category.Key!="video"||Picked().Count!=0)throw new InvalidOperationException("Detail must only show selected group, no bulk selection");
  grid.Rows[0].Cells[0].Value=true;UpdateSelection();
  if(Picked().Count!=1||!recycle.Enabled)throw new InvalidOperationException("Explicit selection must enable review");
  RenderProbe(outDir,"cleanup-detail");
  var pending=Review("将 1 个选中的文件移到回收站？\n\nTravel.mov  ·  56.64 KB\n\n可以到回收站恢复。清空回收站后才会释放磁盘空间。");
  if(!PreventHide||pending.IsCompleted||FindForm()==null)throw new InvalidOperationException("Review must be an inline pending confirmation");
  RenderProbe(outDir,"cleanup-review");
  BackStep();if(!pending.IsCompleted||pending.Result||PreventHide||Picked().Count!=1)throw new InvalidOperationException("Cancel must retain the detail selection and not execute");
  BackStep();if(!summaryView)throw new InvalidOperationException("Back from detail must return to the same disk overview");
 }
 void RenderProbe(string dir,string name){
  Application.DoEvents();
  using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save(Path.Combine(dir,name+".png"));}

 }
 void CancelScan(){if(job!=null){job.Cancel();job=null;}}
 void Navigate(string dest,SpaceSnapshot known,SpaceItem focus=null){
  if(!Directory.Exists(dest)||!String.Equals(Path.GetPathRoot(dest),root,StringComparison.OrdinalIgnoreCase))return;
  CancelScan();hostFeed=false;previewDelivered=false;folder=dest;int gen=++generation;var c=new CancellationTokenSource();job=c;busy=true;map=known;path.Text=folder;parent.Enabled=!String.Equals(root,folder,StringComparison.OrdinalIgnoreCase);
  FillRows(focus);if(known!=null&&known.Complete&&known.Categories!=null){if(AtDriveRoot)cacheByDrive[root]=known;busy=false;status.Text="沿用已完成扫描 · 需要时可重新扫描";UpdateSelection();return;}status.Text="正在扫描 · 不读取文件内容";
  int firstPreview=0;
  Task.Run(()=>{try{
    var data=SpaceTree.Scan(dest,c.Token,s=>{
     if(s.Largest==null||s.Largest.Length==0||Interlocked.CompareExchange(ref firstPreview,1,0)!=0)return;
     if(!c.IsCancellationRequested&&IsHandleCreated)BeginInvoke((Action)(()=>{
      if(closePending||!busy||gen!=generation||previewDelivered)return;
      previewDelivered=true;map=s;FillRows(focus);
      status.Text="正在扫描 · 已先显示部分文件";
     }));
    },true);
    if(!c.IsCancellationRequested&&IsHandleCreated)BeginInvoke((Action)(()=>{
      if(closePending||gen!=generation)return;map=data;busy=false;if(AtDriveRoot)cacheByDrive[root]=data;var selected=Picked().Select(n=>n.Path).ToArray();
      FillRows(null,selected);status.Text=actionNote!=null?actionNote+(data.Skipped>0?" 有未计入项。":" 已刷新占用。"):data.Skipped>0?"已跳过无法访问或链接项 · 大小为文件标注容量":"大小为文件标注容量 · 放入回收站不会立即腾出空间";}));
   }catch(OperationCanceledException){}catch{
    try{if(!c.IsCancellationRequested&&IsHandleCreated)BeginInvoke((Action)(()=>{if(gen==generation){busy=false;status.Text="未能完成扫描，可重试";UpdateSelection();}}));}catch(InvalidOperationException){}
   }finally{/* token source is owned by UI while it can still receive cancellation */}});
 }
 static string SizeLabel(long n){double a=n;string[] u={"B","KB","MB","GB","TB"};int i=0;while(a>=1024&&i<u.Length-1){a/=1024;i++;}return a.ToString(i==0?"0":"0.##")+" "+u[i];}
 List<SpaceItem> Picked(){return grid.Rows.Cast<DataGridViewRow>().Where(r=>r.Tag is SpaceItem&&Object.Equals(r.Cells[0].Value,true)).Select(r=>(SpaceItem)r.Tag).ToList();}
 SpaceItem Current(){return grid.CurrentRow==null?null:grid.CurrentRow.Tag as SpaceItem;}
 void FillRows(SpaceItem focus,string[] prior=null){
  if(applying)return;
  overview.Visible=summaryView;grid.Visible=!summaryView;
  if(summaryView)overview.BringToFront();else grid.BringToFront();
  parent.Visible=!summaryView&&category==null&&!AtDriveRoot;scope.Visible=search.Visible=filterLabel.Visible=!summaryView;overviewButton.Visible=false;back.Text=summaryView?"‹  "+returnTitle:"‹  分类";
  if(summaryView){
   overview.Rows.Clear();
   if(map!=null&&map.Categories!=null){
    foreach(var q in map.Categories){var r=overview.Rows[overview.Rows.Add(q.Name,SizeLabel(q.Bytes),q.Advice+"   ›")];r.Tag=q;r.Cells[2].Style.ForeColor=q.Safe?Color.FromArgb(174,225,187):q.Key=="system"||q.Key=="apps"?Muted:Cue;}
   }
   overview.ClearSelection();path.Text="点开类别再看文件位置";
   UpdateSelection();return;
  }
  path.Text=category==null?folder:category.Name+"  ·  "+SizeLabel(category.Bytes);
  if(category!=null&&map!=null&&map.Categories!=null){var latest=map.Categories.FirstOrDefault(x=>x.Key==category.Key);if(latest!=null)category=latest;}
  var rows=category!=null?category.Top:map==null?new SpaceItem[0]:(scope.SelectedIndex==0?map.Largest:(map.All??map.Items));
  if(rows==null)rows=new SpaceItem[0];
  var keep=new HashSet<string>(prior??Picked().Select(n=>n.Path).ToArray(),StringComparer.OrdinalIgnoreCase);
  changing=true;
  try{
   grid.Rows.Clear();
   foreach(var n in rows.Where(n=>n.Path!=null&&(String.IsNullOrWhiteSpace(search.Text)||n.Name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)).Take(600)){
    bool allow=(!n.Folder||map.Complete)&&n.Stamp>0&&DiskRecycle.Allowed(n.Path,root,n.Temp);
    string loc=Path.GetDirectoryName(n.Path)??root;
    if(loc.StartsWith(root,StringComparison.OrdinalIgnoreCase))loc=loc.Substring(root.Length);
    var row=grid.Rows[grid.Rows.Add(allow&&keep.Contains(n.Path),n.Name+(n.Folder?"  /":""),SizeLabel(n.Bytes),String.IsNullOrEmpty(loc)?"盘根目录":loc)];
    row.Tag=n;row.Cells[0].ReadOnly=!allow;row.Cells[1].ToolTipText=n.Path;row.Cells[3].ToolTipText=allow?n.Path:"受保护或不可访问，不能在这里回收";
    if(!allow)row.DefaultCellStyle.ForeColor=Muted;
    if(focus!=null&&String.Equals(n.Path,focus.Path,StringComparison.OrdinalIgnoreCase)){grid.CurrentCell=row.Cells[1];if(allow)row.Cells[0].Value=true;}
   }
  }finally{changing=false;}
  UpdateSelection();
 }
 void ShowCategory(SpaceCategory q){
  if(q==null)return;
  summaryView=false;category=q;changing=true;search.Clear();changing=false;FillRows(null);
 }
 void UpdateSelection(){
  quick.Visible=summaryView&&map!=null&&map.Complete&&map.Categories!=null&&map.Categories.Any(q=>q.Safe&&q.Top.Length>0);
  quick.Enabled=!applying;uninstall.Visible=!summaryView&&category!=null&&category.Key=="apps";
  if(summaryView){refresh.Enabled=!applying&&!busy&&!hostFeed;total.Text=map==null?"正在读取磁盘":SizeLabel(map.Bytes)+(map.Complete?" 已识别":" 已扫描");recycle.Visible=open.Visible=false;return;}
  recycle.Visible=open.Visible=true;scope.Visible=category==null;
  refresh.Enabled=!applying&&!busy&&!hostFeed;
  var a=Picked();total.Text=a.Count==0?(busy?"正在扫描":"未选中"):"已选 "+a.Count+" 项  ·  "+SizeLabel(a.Sum(n=>n.Bytes));
  recycle.Enabled=!applying&&a.Count>0;open.Enabled=!applying&&Current()!=null;
 }
 void Reveal(SpaceItem x){
  if(x==null)return;
  try{if(x.Folder)Process.Start("explorer.exe","\""+x.Path+"\"");else Process.Start("explorer.exe","/select,\""+x.Path+"\"");}catch{}
 }
 Task<bool> Review(string text){
  if(decision!=null)return Task.FromResult(false);
  decision=new TaskCompletionSource<bool>();var result=decision.Task;
  confirmPane=new Panel{Dock=DockStyle.Fill,BackColor=Bg};
  var card=new Panel{BackColor=Well,Padding=new Padding(25,23,25,19)};
  confirmPane.Controls.Add(card);
  Action place=()=>{
   double d=1;using(var g=confirmPane.CreateGraphics()){d=g.DpiX/96;}
   int width=Math.Max(250,Math.Min(confirmPane.ClientSize.Width-32,(int)(575*d)));
   int height=Math.Max(205,Math.Min(confirmPane.ClientSize.Height-32,(int)(306*d)));
   card.Bounds=new Rectangle((confirmPane.ClientSize.Width-width)/2,(confirmPane.ClientSize.Height-height)/2,width,height);
  };
  confirmPane.SizeChanged+=(s,e)=>place();
  var l=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};
  l.RowStyles.Add(new RowStyle(SizeType.Absolute,50));l.RowStyles.Add(new RowStyle(SizeType.Percent,100));l.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
  l.Controls.Add(LabelOf("确认移到回收站",Ink,16),0,0);
  var note=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Well,ForeColor=Ink,Text=text.Replace("\n","\r\n")};l.Controls.Add(note,0,1);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
  var yes=Btn("移到回收站");yes.ForeColor=Cue;yes.Click+=(s,e)=>ResolveReview(true);var no=Btn("取消");no.Click+=(s,e)=>ResolveReview(false);
  bar.Controls.Add(yes);bar.Controls.Add(no);l.Controls.Add(bar,0,2);card.Controls.Add(l);Controls.Add(confirmPane);place();
  lay.Visible=false;confirmPane.BringToFront();no.Focus();return result;
 }
 void ResolveReview(bool accept){
  var pending=decision;if(pending==null)return;decision=null;
  Controls.Remove(confirmPane);confirmPane.Dispose();confirmPane=null;lay.Visible=true;
  pending.TrySetResult(accept);
 }
 async Task Apply(bool batchTemp){
  if(applying)return;
  var all=batchTemp?(map==null||map.Categories==null?new List<SpaceItem>():map.Categories.Where(c=>c.Safe).SelectMany(c=>c.Top).ToList()):Picked();
  var selected=all.Where(x=>!all.Any(y=>y.Folder&&!ReferenceEquals(x,y)&&x.Path.StartsWith(y.Path.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))).ToArray();
  if(selected.Length==0)return;if(!batchTemp&&selected.Length>8){status.Text="为方便逐项核对，每次最多回收 8 项。";return;}
  if(!DiskRecycle.CanRecycle(root,volume)){status.Text="这块盘的 Windows 回收站不可用，未改动文件。";return;}
  var lines=selected.Select(n=>n.Path+"   ·   "+SizeLabel(n.Bytes)).ToArray();
  string summary=String.Join("\n",lines);
  string question=batchTemp?"把 "+selected.Length+" 个超过 48 小时的临时文件（"+SizeLabel(selected.Sum(x=>x.Bytes))+"）移到回收站？\n只处理当前 Windows 用户临时目录顶层的 .tmp、.log、.etl。":"把以下 "+selected.Length+" 项移到 Windows 回收站？\n\n"+summary;
  if(!await Review(question+"\n\n可以到回收站恢复。只有清空回收站才会释放磁盘空间。若系统提示只能永久删除，请取消。"))return;
  CancelScan();hostFeed=false;cacheByDrive.Remove(root);generation++;applying=true;refresh.Enabled=parent.Enabled=grid.Enabled=scope.Enabled=search.Enabled=chips.Enabled=false;status.Text="正在核对所选文件，跳过已变化或受保护的项目";UpdateSelection();
  try{
   var safe=await Task.Run(()=>selected.Where(x=>DiskRecycle.Verify(x,root,CancellationToken.None)).ToArray());
   int moved=DiskRecycle.RecycleMany(safe,root,volume,Handle);
   Changed|=moved>0;if(Changed){var action=Controls.Find("CleanupCacheButton",true).FirstOrDefault();if(action!=null)action.Text="查看回收站";}
   var names=selected.Select(x=>x.Path).ToArray();changing=true;
   foreach(DataGridViewRow r in grid.Rows)if(r.Tag is SpaceItem&&names.Contains(((SpaceItem)r.Tag).Path))r.Cells[0].Value=false;
   changing=false;
   actionNote="已移入回收站 "+moved+" 项；未处理 "+(selected.Length-moved)+" 项。";status.Text=actionNote;
  }finally{
   applying=false;busy=false;refresh.Enabled=grid.Enabled=scope.Enabled=search.Enabled=chips.Enabled=true;parent.Enabled=!AtDriveRoot;UpdateSelection();
   if(Changed&&!closePending)Navigate(folder,null);
  }
 }
}
