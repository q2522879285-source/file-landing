using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

class Surface:Form {
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x00000080;return p;}}
 public Surface(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;BackColor=Color.FromArgb(23,23,25);SetStyle(ControlStyles.ResizeRedraw,true);}
 protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
}
static class PanelArt {
 public static readonly Color Bg=C(23,23,25), Text=C(246,245,244), Muted=C(184,183,183), Sub=C(151,149,151), Hair=C(59,57,60), Hover=C(37,37,40), Filled=C(43,43,46), Well=C(33,33,36);
 public static Color C(int r,int g,int b){return Color.FromArgb(r,g,b);}
 public static GraphicsPath Round(Rectangle r,int rr){var p=new GraphicsPath();int d=Math.Max(2,Math.Min(2*rr,Math.Min(r.Width,r.Height)));if(r.Width<2||r.Height<2){p.AddRectangle(r);return p;}p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 public static void Soft(Graphics g,Rectangle r,int radius,Color c){if(r.Width<1||r.Height<1)return;using(var p=Round(r,radius))using(var b=new SolidBrush(c))g.FillPath(b,p);}
 public static void Outline(Graphics g,Rectangle r,int radius,Color c){if(r.Width<1||r.Height<1)return;using(var p=Round(r,radius))using(var b=new Pen(c,1f))g.DrawPath(b,p);}
 public static void T(Graphics g,string text,int sz,FontStyle style,Color c,Rectangle r,TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter){if(r.Width<1||r.Height<1)return;using(var f=new Font("Microsoft YaHei UI",sz,style,GraphicsUnit.Pixel))TextRenderer.DrawText(g,text??"",f,r,c,flags|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.PreserveGraphicsClipping);}
 public static void Glyph(Graphics g,string type,Rectangle box,Color c,float stroke=1.55f){
  var s=g.Save();g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/20f,box.Height/20f);using(var pen=new Pen(c,stroke){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
   switch(type){
    case "play": using(var b=new SolidBrush(c))g.FillPolygon(b,new[]{new PointF(6,3),new PointF(16,10),new PointF(6,17)});break; case "pause":g.DrawLine(pen,7,4,7,16);g.DrawLine(pen,13,4,13,16);break; case "mute": case "sound":g.DrawPolygon(pen,new[]{new PointF(3,8),new PointF(6,8),new PointF(10,4),new PointF(10,16),new PointF(6,12),new PointF(3,12)});if(type=="sound")g.DrawArc(pen,9,5,8,10,-58,116);else{g.DrawLine(pen,13,8,17,12);g.DrawLine(pen,13,12,17,8);}break; case "folder":using(var p=Round(new Rectangle(2,6,16,11),2))g.DrawPath(pen,p);g.DrawLines(pen,new[]{new PointF(2,7),new PointF(2,4),new PointF(8,4),new PointF(10,6)});break; case "minus": g.DrawLine(pen,5,10,15,10);break; case "plus": g.DrawLine(pen,5,10,15,10);g.DrawLine(pen,10,5,10,15);break; case "grip": for(int j=5;j<=15;j+=5){g.DrawEllipse(pen,7,j,1,1);g.DrawEllipse(pen,12,j,1,1);}break; case "expand": g.DrawLines(pen,new[]{new PointF(4,8),new PointF(4,4),new PointF(8,4)});g.DrawLines(pen,new[]{new PointF(12,4),new PointF(16,4),new PointF(16,8)});g.DrawLines(pen,new[]{new PointF(16,12),new PointF(16,16),new PointF(12,16)});g.DrawLines(pen,new[]{new PointF(8,16),new PointF(4,16),new PointF(4,12)});break; case "back": g.DrawLines(pen,new[]{new PointF(12,4),new PointF(6,10),new PointF(12,16)});break; case "recent": g.DrawEllipse(pen,2.6f,2.6f,14.8f,14.8f);g.DrawLines(pen,new[]{new PointF(10,5.8f),new PointF(10,10),new PointF(13.3f,11.9f)});break;
    case "disk": using(var p=Round(new Rectangle(2,6,16,10),3))g.DrawPath(pen,p);g.DrawLine(pen,5,10,15,10);g.DrawLine(pen,12.5f,13,14.5f,13);break;
    case "group": for(int y=3;y<=12;y+=8)for(int x=3;x<=12;x+=8)g.DrawRectangle(pen,x,y,5,5);break;
    case "图片": using(var p=Round(new Rectangle(2,3,16,14),3))g.DrawPath(pen,p);g.DrawEllipse(pen,5,6,2.3f,2.3f);g.DrawLines(pen,new[]{new PointF(3.2f,14),new PointF(8,10.8f),new PointF(10.2f,13),new PointF(13.2f,9.3f),new PointF(17,13)});break;
    case "视频": using(var p=Round(new Rectangle(2,4,16,12),3))g.DrawPath(pen,p);g.DrawPolygon(pen,new[]{new PointF(8,7),new PointF(12.8f,10),new PointF(8,13)});break;
    case "链接":g.DrawArc(pen,2,8,10,8,44,257);g.DrawArc(pen,7,4,10,8,224,257);g.DrawLine(pen,7,12.5f,12.5f,7);break;
    case "压缩包":using(var p=Round(new Rectangle(4,2,12,16),2))g.DrawPath(pen,p);g.DrawLine(pen,10,3,10,10);g.DrawRectangle(pen,8.6f,10.5f,2.8f,4);break;
    case "音频":g.DrawLines(pen,new[]{new PointF(7,14),new PointF(7,5),new PointF(15,3),new PointF(15,11)});g.DrawEllipse(pen,3,13,4,3);g.DrawEllipse(pen,11,10,4,3);break;
    case "inbox":g.DrawLines(pen,new[]{new PointF(2,11),new PointF(4,5),new PointF(16,5),new PointF(18,11),new PointF(18,16.5f),new PointF(2,16.5f),new PointF(2,11),new PointF(7,11),new PointF(8.5f,13.4f),new PointF(11.5f,13.4f),new PointF(13,11),new PointF(18,11)});break;
    default:g.DrawPolygon(pen,new[]{new PointF(5,2),new PointF(12,2),new PointF(16,6),new PointF(16,18),new PointF(5,18)});g.DrawLines(pen,new[]{new PointF(12,2),new PointF(12,6),new PointF(16,6)});g.DrawLine(pen,8,10,13,10);g.DrawLine(pen,8,13,13,13);break;
   }
  }g.Restore(s);
 }
}
partial class Canvas:Surface {
 static readonly TextFormatFlags Center=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter;
 static readonly TextFormatFlags RightAligned=TextFormatFlags.Right|TextFormatFlags.VerticalCenter;
 public Desk OwnerDesk; public bool disk,grouped; readonly List<Tuple<Rectangle,string>> cleanupVolumes=new List<Tuple<Rectangle,string>>();public int scroll;public double ScaleUI=1;
 public Point? ReviewPointer;
 readonly List<Tuple<Rectangle,Entry>> rows=new List<Tuple<Rectangle,Entry>>();
 readonly List<Tuple<Rectangle,Entry>> previewButtons=new List<Tuple<Rectangle,Entry>>();
 readonly Dictionary<string,Image> thumbs=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly ToolTip hoverTip=new ToolTip{InitialDelay=420,ReshowDelay=240,AutoPopDelay=3000,ShowAlways=false};
 string hoverDisk;
 Point down; Entry picked,detail; Rectangle backButton,detailOpen,playButton,muteButton,seekBar,playerBox; readonly List<Tuple<Rectangle,Entry>> filmButtons=new List<Tuple<Rectangle,Entry>>(); LandingPlayer player; System.Windows.Forms.Timer mediaClock; bool loadingMedia; DateTime mediaStart; int maxScroll, navHover=-1,lastTip=-1,keyRow=-1;
 DateTime navAt; bool focusRows; Entry lastPointerItem;
 Rectangle navRecent,navDisk,groupButton,itemsBox,cardSlider,cardRail,quickClean,cleanBack,cleanLaunch,cleanRenew,zoomLess,zoomMore,zoomReset,detailGrip; double zoom=1; bool sizingCards; int gripMode; public double PreviewScale {get{return zoom;}}
 public Canvas(Desk d){OwnerDesk=d;VisibleChanged+=(s,e)=>{if(!Visible&&!CleanerOpen){StopSpace(false);ExitClean();CloseDetail();}};KeyPreview=true;AccessibleName="落点";MouseWheel+=(s,e)=>{if(detail!=null){if(e.Delta!=0)BumpZoom(Math.Sign(e.Delta));}else if(disk&&cleanRoot!=null){if(cleanPending==null){cleanScroll=Math.Max(0,Math.Min(cleanMaxScroll,cleanScroll-e.Delta/120*42));Invalidate();}return;}else if(!disk&&(ModifierKeys&Keys.Control)!=0){if(e.Delta!=0)ChangeCardSize(e.Delta/120.0);}else ScrollBy(-e.Delta/120*D(130));};}
 int D(double n){return Math.Max(n>0?1:0,(int)Math.Round(n*ScaleUI));}
 Rectangle R(int x,int y,int w,int h){return new Rectangle(D(x),D(y),D(w),D(h));}
 int W{get{return (int)Math.Round(Width/ScaleUI);}} int H{get{return (int)Math.Round(Height/ScaleUI);}}
 void TextAt(Graphics g,string s,int size,FontStyle style,Color c,Rectangle rect,TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter){PanelArt.T(g,s,D(size),style,c,rect,flags);}
 void Fill(Graphics g,Rectangle r,int rr,Color c){PanelArt.Soft(g,r,D(rr),c);}
 public void ResetInteraction(){DiscardCleaner();pickCleanupDrive=false;hoverDisk=null;navHover=-1;lastTip=-1;hoverTip.Hide(this);keyRow=-1;focusRows=false;StopSpace(false);ExitClean();CloseDetail();}
 public void ApplyCorners(){if(Width<2||Height<2)return;using(var p=PanelArt.Round(new Rectangle(0,0,Width,Height),D(23))){var old=Region;Region=new Region(p);if(old!=null)old.Dispose();}}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);ApplyCorners();LayoutCleaner();}
 void ScrollBy(int amount){int n=Math.Max(0,Math.Min(maxScroll,scroll+amount));if(n!=scroll){scroll=n;Invalidate();}}
 public WindowViews Model(){return new WindowViews(OwnerDesk.I.State);}
 public static int HeightDip(int rows,bool disk){return disk?429:688;}
 void Switch(bool showDisk){if(disk==showDisk||CleanerBusy)return;DiscardCleaner();pickCleanupDrive=false;disk=showDisk;scroll=0;keyRow=-1;StopSpace(false);ExitClean();CloseDetail();OwnerDesk.UpdatePanelLayout();Invalidate();}
 Tuple<Rectangle,string> HitDiskCard(Point p){return disk&&cleanRoot==null&&!SpaceOpen?diskCards.FirstOrDefault(x=>x.Item1.Contains(p)):null;}
 int HitNav(Point p){return navRecent.Contains(p)?0:navDisk.Contains(p)?1:groupButton.Contains(p)&&!disk?2:-1;}
 public void PollHover(DateTime now){
  if(CleanerOpen||SpaceOpen||!Visible||OwnerDesk.DragOut||OwnerDesk.MenuUp||OwnerDesk.ReceptionActive){navHover=-1;return;}
  var p=PointToClient(Cursor.Position);int at=HitNav(p);
  if(at!=navHover){navHover=at;navAt=now;Invalidate();}
  if(at!=lastTip){lastTip=at;hoverTip.SetToolTip(this,at==0?"最近收纳":at==1?"磁盘监控":at==2?(grouped?"按时间展示（G）":"按类型分组（G）"):null);}
  if((at==0||at==1)&&(now-navAt).TotalMilliseconds>=85)Switch(at==1);
 }
 public static int GripAt(Point p,int width,int height,int edge,bool disk){
  if(p.X<0||p.Y<0||p.X>=width||p.Y>=height)return 0;
  if(!disk&&p.X<=edge*3&&p.Y>=height-edge*3)return 3;
  return (p.X<=edge?1:0)|(!disk&&p.Y>=height-edge?2:0);
 }
 internal static bool IsMove(Point a,Point b,int dead){return Math.Abs(a.X-b.X)>=dead||Math.Abs(a.Y-b.Y)>=dead;}
 public static DataObject BuildDrag(Entry entry){
  if(entry==null)return null;
  var ob=new DataObject();
  if(entry.Link){Uri u;if(!Inbox.Web(entry.Path,out u))return null;ob.SetText(entry.Path);ob.SetData("UniformResourceLocatorW",new MemoryStream(System.Text.Encoding.Unicode.GetBytes(entry.Path+"\0")));}
  else{if(!File.Exists(entry.Path))return null;ob.SetData(DataFormats.FileDrop,new[]{entry.Path});}return ob;
 }
 void StartDrag(Entry item){
  picked=null;OwnerDesk.DragOut=true;Capture=false;
  try{var ob=BuildDrag(item);if(ob!=null)DoDragDrop(ob,DragDropEffects.Copy|DragDropEffects.Link);}catch{}finally{OwnerDesk.DragOut=false;}
 }
 static readonly double[] ZoomStops={.50,.67,.85,1,1.25,1.5,2,2.5};
 void SetZoom(double value){zoom=value;if(player!=null)player.SetZoom(value);Invalidate();}
 void BumpZoom(int delta){int i=Array.IndexOf(ZoomStops,zoom);SetZoom(ZoomStops[Math.Max(0,Math.Min(ZoomStops.Length-1,i+delta))]);}
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);if(CleanerFront)return;if(SpaceOpen&&!inCache){TrackSpacePointer(e.Location);return;}if(sizingCards){TrackCardSlider(e.X);return;}bool hadKey=focusRows;focusRows=false;
  if(OwnerDesk.SizeMode!=0){OwnerDesk.TrackResize(PointToScreen(e.Location));return;}
  int grip=GripAt(e.Location,Width,Height,D(7),disk);
  var diskCard=grip==0?HitDiskCard(e.Location):null;var nextDisk=diskCard==null?null:diskCard.Item2;
  if(gripMode!=grip||hoverDisk!=nextDisk){gripMode=grip;hoverDisk=nextDisk;Invalidate();}
  Cursor=grip==3?Cursors.SizeNESW:grip==2?Cursors.SizeNS:grip==1?Cursors.SizeWE:diskCard!=null?Cursors.Hand:Cursors.Default;
  if(picked!=null&&e.Button==MouseButtons.Left&&IsMove(e.Location,down,D(4))){StartDrag(picked);return;}
  var hover=rows.Where(x=>x.Item1.Contains(e.Location)).Select(x=>x.Item2).FirstOrDefault();
  if(hadKey||detail!=null||hover!=lastPointerItem){lastPointerItem=hover;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(OwnerDesk.SizeMode==0){gripMode=0;Cursor=Cursors.Default;}lastPointerItem=null;hoverDisk=null;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){OwnerDesk.EndResize();FinishCardSlider();}}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);picked=null;down=e.Location;if(CleanerFront)return;if(!inCache&&MouseSpace(e.Location,e.Button))return;
  if(e.Button==MouseButtons.Left){
   int grip=GripAt(e.Location,Width,Height,D(7),disk);if(grip!=0){OwnerDesk.BeginResize(grip,PointToScreen(e.Location));Capture=true;return;}
   if(disk){
    if(cleanRoot!=null){HandleClean(e.Location);return;
    }else{
     if(quickClean.Contains(e.Location)){pickCleanupDrive=!pickCleanupDrive;Invalidate();return;}
     var card=HitDiskCard(e.Location);if(card!=null){hoverDisk=null;Cursor=Cursors.Default;if(pickCleanupDrive)WholeDriveCleaner(card.Item2,card.Item2,null,null);else OpenSpace(card.Item2);return;}
    }
   }
   if(!disk&&detail!=null){
    if(backButton.Contains(e.Location)){CloseDetail();Invalidate();return;}
    if(detailOpen.Contains(e.Location)){Open(detail);return;}
    if(zoomLess.Contains(e.Location)){BumpZoom(-1);return;}if(zoomMore.Contains(e.Location)){BumpZoom(1);return;}if(zoomReset.Contains(e.Location)){SetZoom(1);return;}
    if(detailGrip.Contains(e.Location)||playerBox.Contains(e.Location)){picked=detail;Capture=true;return;}
    var film=filmButtons.FirstOrDefault(x=>x.Item1.Contains(e.Location));if(film!=null){picked=film.Item2;Capture=true;return;}
    if(Inbox.Kind(detail)=="视频"){if(playButton.Contains(e.Location)){ToggleMedia();return;}if(player!=null&&player.Ready&&muteButton.Contains(e.Location)){player.ToggleAudio();return;}if(player!=null&&player.Ready&&seekBar.Contains(e.Location)){player.Seek((double)(e.X-seekBar.Left)/seekBar.Width);return;}}
    return;
   }
   int at=HitNav(e.Location);if(at==0||at==1){Switch(at==1);return;}if(at==2){ToggleGrouping();return;}if(!disk&&cardSlider.Contains(e.Location)){if(e.X<cardRail.Left-D(5)){ChangeCardSize(-1);return;}if(e.X>cardRail.Right+D(5)){ChangeCardSize(1);return;}sizingCards=true;OwnerDesk.MenuUp=true;Capture=true;TrackCardSlider(e.X);return;}
  }
  picked=rows.Where(x=>x.Item1.Contains(e.Location)).Select(x=>x.Item2).FirstOrDefault();
  if(e.Button==MouseButtons.Left&&picked!=null)Capture=true;
  if(e.Button==MouseButtons.Right&&picked==null&&detail!=null&&playerBox.Contains(e.Location))picked=detail;
  if(e.Button==MouseButtons.Right&&picked!=null){var item=picked;var m=new ContextMenuStrip();if(IsMedia(item)&&detail==null)m.Items.Add("放大预览",null,(s,a)=>ShowDetail(item));m.Items.Add("打开",null,(s,a)=>Open(item));
   if(!item.Link)m.Items.Add("在文件夹中显示",null,(s,a)=>{if(File.Exists(item.Path))Process.Start("explorer.exe","/select,\""+item.Path+"\"");});
   m.Items.Add(item.Link?"复制链接":"复制文件路径",null,(s,a)=>{try{Clipboard.SetText(item.Path);}catch{}});m.Closed+=(s,a)=>{OwnerDesk.MenuUp=false;m.Dispose();};OwnerDesk.MenuUp=true;m.Show(this,e.Location);picked=null;}
 }
 public void ToggleGrouping(){if(disk)Switch(false);grouped=!grouped;scroll=0;CloseDetail();keyRow=-1;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);if(e.Button!=MouseButtons.Left)return;
  if(sizingCards){TrackCardSlider(e.X);FinishCardSlider();Capture=false;return;}if(OwnerDesk.SizeMode!=0){OwnerDesk.EndResize();Capture=false;return;}
  var item=picked;picked=null;Capture=false;if(item==null||IsMove(e.Location,down,D(4)))return;
  if(detail!=null){if(playerBox.Contains(down)&&playerBox.Contains(e.Location)&&Inbox.Kind(detail)=="视频"){ToggleMedia();return;}if(filmButtons.Any(x=>x.Item2==item&&x.Item1.Contains(down)&&x.Item1.Contains(e.Location))&&item!=detail)ShowDetail(item);return;}
  if(IsMedia(item)&&rows.Any(x=>x.Item2==item&&x.Item1.Contains(e.Location)))ShowDetail(item);
 }
 protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);var item=rows.Where(x=>x.Item1.Contains(e.Location)).Select(x=>x.Item2).FirstOrDefault();if(item!=null)Open(item);}
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(CleanerFront){if(e.KeyCode==Keys.Escape)driveCleaner.BackStep();e.Handled=true;return;}if(e.KeyCode==Keys.Escape){if(inCache&&cleanRoot!=null&&cleanPending==null){ReturnFromCache();}else if(pickCleanupDrive){pickCleanupDrive=false;Invalidate();}else if(SpaceOpen&&!inCache){BackSpace();}else if(cleanRoot!=null){if(cleanPending!=null){cleanPending=null;Invalidate();}else ExitClean();}else if(detail!=null){CloseDetail();Invalidate();}else OwnerDesk.Recede();e.Handled=true;return;}if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){if(detail!=null){var media=MediaOrder();int i=media.FindIndex(x=>x.Path==detail.Path)+(e.KeyCode==Keys.Right?1:-1);if(i>=0&&i<media.Count)ShowDetail(media[i]);}else Switch(e.KeyCode==Keys.Right);e.Handled=true;return;}
  if(disk)return;if(detail!=null&&(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus||e.KeyCode==Keys.Subtract||e.KeyCode==Keys.OemMinus||e.KeyCode==Keys.D0)){if(e.KeyCode==Keys.D0)SetZoom(1);else BumpZoom(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus?1:-1);e.Handled=true;return;}if(detail!=null&&e.KeyCode==Keys.Space){if(Inbox.Kind(detail)=="视频")ToggleMedia();else {CloseDetail();Invalidate();}e.Handled=true;return;}if(e.KeyCode==Keys.Space&&keyRow>=0&&keyRow<rows.Count&&IsMedia(rows[keyRow].Item2)){ShowDetail(rows[keyRow].Item2);e.Handled=true;return;}if(e.KeyCode==Keys.G){ToggleGrouping();return;} if(detail==null&&(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus||e.KeyCode==Keys.Subtract||e.KeyCode==Keys.OemMinus)){ChangeCardSize(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus?1:-1);e.Handled=true;return;}
  if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){focusRows=true;int n=keyRow+(e.KeyCode==Keys.Down?1:-1);if(n>=rows.Count){ScrollBy(D(61));n=Math.Max(0,rows.Count-1);}else if(n<0){ScrollBy(-D(61));n=0;}keyRow=n;Invalidate();}
  if(e.KeyCode==Keys.Enter&&keyRow>=0&&keyRow<rows.Count)Open(rows[keyRow].Item2);
 }
 void Open(Entry x){try{Uri u;if(x.Link&&!Inbox.Web(x.Path,out u))return;if(!x.Link&&!File.Exists(x.Path))return;var ext=Path.GetExtension(x.Path).ToLowerInvariant();if(!x.Link&&new[]{".exe",".msi",".cmd",".bat",".ps1",".com",".scr",".vbs",".js",".lnk"}.Contains(ext)){MessageBox.Show("此类型不在落点直接运行。可在文件夹中查看。","落点");return;}Process.Start(new ProcessStartInfo(x.Path){UseShellExecute=true});}catch{}}
 static bool IsMedia(Entry e){string kind=Inbox.Kind(e);return kind=="图片"||kind=="视频";}
 public void ShowDetail(Entry e){CloseDetail();detail=e;SetZoom(1);}
 void CloseDetail(){loadingMedia=false;if(mediaClock!=null)mediaClock.Stop();if(player!=null)player.Stop();detail=null;}
 void ToggleMedia(){
  if(detail==null||loadingMedia)return;
  if(player!=null&&player.Ready){player.Toggle();return;}
  if(player==null){
   player=new LandingPlayer();Controls.Add(player.Host);
   player.Changed=()=>{loadingMedia=false;if(player.Ready){player.Host.Bounds=playerBox;player.Host.Show();player.Host.BringToFront();}Invalidate();};
   mediaClock=new System.Windows.Forms.Timer{Interval=120};
   mediaClock.Tick+=(s,e)=>{
    if(loadingMedia&&(DateTime.UtcNow-mediaStart).TotalSeconds>5){player.Stop();player.Failed=true;loadingMedia=false;Invalidate();}
    else if(player.Ready||loadingMedia)Invalidate(new Rectangle(D(24),playButton.Top,Math.Max(0,Width-D(48)),D(38)));
   };
  }
  mediaStart=DateTime.UtcNow;loadingMedia=player.Open(detail.Path);player.SetZoom(zoom);mediaClock.Start();Invalidate();
 }
 static string ClockText(TimeSpan t){return t.TotalHours>=1?t.ToString(@"h\:mm\:ss"):t.ToString(@"m\:ss");}
 Image Thumb(Entry e){
  Image img;if(thumbs.TryGetValue(e.Path,out img))return img;
  if(!IsMedia(e)||pending.Count>=4||pending.Contains(e.Path)||!IsHandleCreated)return null;
  var p=e.Path;bool video=Inbox.Kind(e)=="视频";pending.Add(p);
  Task.Run(()=>{var done=MediaPreview.Decode(p,video,900);
   try { BeginInvoke(new Action(()=>{pending.Remove(p);if(IsDisposed){if(done!=null)done.Dispose();return;}if(thumbs.Count>=45){var k=thumbs.Keys.First();if(thumbs[k]!=null)thumbs[k].Dispose();thumbs.Remove(k);}thumbs[p]=done;Invalidate();})); }catch{if(done!=null)done.Dispose();}
  });return null;
 }
 public void PrimeRecent(){if(IsDisposed||!IsHandleCreated)return;foreach(var m in Model().Items.Where(IsMedia).Take(4))Thumb(m);}
 string When(Entry e){return new DateTime(e.At,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");}
 void DrawMedia(Graphics g,Rectangle art,Entry row,bool fit,bool hot=false){
  var picture=Thumb(row);
  Fill(g,art,11,PanelArt.Well);
  if(picture==null){
   var edge=D(23);PanelArt.Glyph(g,Inbox.Kind(row),new Rectangle(art.X+(art.Width-edge)/2,art.Y+(art.Height-edge)/2,edge,edge),PanelArt.Sub);
  }else{
   var restore=g.Save();using(var shape=PanelArt.Round(art,D(11)))g.SetClip(shape,CombineMode.Intersect);
   var a=(fit?Math.Min((double)art.Width/picture.Width,(double)art.Height/picture.Height):Math.Max((double)art.Width/picture.Width,(double)art.Height/picture.Height))*(fit?zoom:1);
   int w=Math.Max(1,(int)Math.Round(picture.Width*a)),h=Math.Max(1,(int)Math.Round(picture.Height*a));
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(picture,new Rectangle(art.X+(art.Width-w)/2,art.Y+(art.Height-h)/2,w,h));g.Restore(restore);
   PanelArt.Outline(g,new Rectangle(art.X,art.Y,art.Width-1,art.Height-1),D(11),Color.FromArgb(27,255,255,255));
  }
  if(!fit&&(hot||Inbox.Kind(row)=="视频")){
   var b=new Rectangle(art.Right-D(30),art.Bottom-D(29),D(22),D(21));Fill(g,b,6,Color.FromArgb(202,17,17,19));
   if(hot){PanelArt.Glyph(g,"expand",new Rectangle(b.X+D(4),b.Y+D(3),D(14),D(14)),Color.WhiteSmoke);previewButtons.Add(Tuple.Create(Rectangle.Intersect(b,itemsBox),row));}else using(var brush=new SolidBrush(Color.WhiteSmoke))g.FillPolygon(brush,new[]{new Point(b.X+D(9),b.Y+D(6)),new Point(b.X+D(9),b.Y+D(15)),new Point(b.X+D(15),b.Y+D(10))});
  }
 }
 List<Entry> MediaOrder(){var i=Model().Items;if(grouped)return i.GroupBy(x=>Inbox.Kind(x)).SelectMany(x=>x).Where(IsMedia).ToList();return i.Where(IsMedia).ToList();}
 void PaintFilm(Graphics g,Point pt,int y){
  var media=MediaOrder();int at=media.FindIndex(x=>String.Equals(x.Path,detail.Path,StringComparison.OrdinalIgnoreCase));
  if(at<0||media.Count<2)return;int cap=Math.Min(7,Math.Max(2,(W-48)/65));int start=Math.Max(0,Math.Min(at-cap/2,media.Count-cap));
  for(int i=start;i<Math.Min(media.Count,start+cap);i++){
   var item=media[i];var cell=R(24+(i-start)*63,y,56,37);var thumb=Thumb(item);
   var frame=Rectangle.Inflate(cell,D(2),D(2));if(i==at||cell.Contains(pt))PanelArt.Outline(g,frame,D(8),i==at?PanelArt.Text:PanelArt.Sub);
   Fill(g,cell,6,PanelArt.Well);
   if(thumb!=null){var save=g.Save();using(var p=PanelArt.Round(cell,D(6)))g.SetClip(p,CombineMode.Intersect);
    double s=Math.Max((double)cell.Width/thumb.Width,(double)cell.Height/thumb.Height);int w=(int)(s*thumb.Width),h=(int)(s*thumb.Height);g.DrawImage(thumb,cell.X+(cell.Width-w)/2,cell.Y+(cell.Height-h)/2,w,h);g.Restore(save);
   }else PanelArt.Glyph(g,Inbox.Kind(item),new Rectangle(cell.X+D(20),cell.Y+D(10),D(16),D(16)),PanelArt.Sub);
   filmButtons.Add(Tuple.Create(frame,item));
  }
  TextAt(g,(at+1).ToString("00")+" / "+media.Count.ToString("00"),11,FontStyle.Regular,PanelArt.Sub,R(W-88,y,64,37),RightAligned);
 }
 void PaintDetail(Graphics g,Point pt){
  int w=W,h=H;bool video=Inbox.Kind(detail)=="视频";bool film=h>=395&&MediaOrder().Count>1;int footer=film?70:14;backButton=R(20,16,34,34);detailOpen=R(w-104,16,80,34);
  if(backButton.Contains(pt))Fill(g,backButton,8,PanelArt.Hover);PanelArt.Glyph(g,"back",R(28,24,18,18),PanelArt.Text);
  if(detailOpen.Contains(pt))Fill(g,detailOpen,8,PanelArt.Hover);
  TextAt(g,"打开原件",12,FontStyle.Regular,PanelArt.Muted,detailOpen,Center);
    zoomLess=R(w-250,18,25,30);zoomReset=R(w-225,18,45,30);zoomMore=R(w-180,18,25,30);detailGrip=R(w-147,18,33,30);
  foreach(var b in new[]{zoomLess,zoomReset,zoomMore,detailGrip})if(b.Contains(pt))Fill(g,b,7,PanelArt.Hover);
  PanelArt.Glyph(g,"minus",R(w-245,25,15,15),zoom<=.50?PanelArt.Hair:PanelArt.Muted);
  TextAt(g,((int)Math.Round(zoom*100))+"%",11,FontStyle.Regular,PanelArt.Muted,zoomReset,Center);
  PanelArt.Glyph(g,"plus",R(w-175,25,15,15),zoom>=2.5?PanelArt.Hair:PanelArt.Muted);
  PanelArt.Glyph(g,"grip",R(w-139,24,17,17),PanelArt.Muted);
  TextAt(g,detail.Title,14,FontStyle.Regular,PanelArt.Text,R(61,16,Math.Max(35,w-320),34));
  var art=R(24,67,w-48,Math.Max(54,h-67-footer-(video?40:9)));playerBox=Rectangle.Inflate(art,-D(1),-D(1));DrawMedia(g,art,detail,true);
  if(video){
   int y=h-footer-35;playButton=R(25,y,32,32);muteButton=R(w-58,y,33,32);seekBar=R(63,y,w-187,32);
   bool ready=player!=null&&player.Ready;bool error=player!=null&&player.Failed;
   if(ready&&player.Host.Bounds!=playerBox)player.Host.Bounds=playerBox;
   if(!ready&&!loadingMedia&&!error){var overlay=new Rectangle(art.X+(art.Width-D(55))/2,art.Y+(art.Height-D(55))/2,D(55),D(55));Fill(g,overlay,28,Color.FromArgb(205,18,18,22));PanelArt.Glyph(g,"play",new Rectangle(overlay.X+D(17),overlay.Y+D(16),D(24),D(24)),PanelArt.Text);}
   if(playButton.Contains(pt))Fill(g,playButton,8,PanelArt.Hover);
   PanelArt.Glyph(g,ready&&player.Playing?"pause":"play",R(33,y+8,16,16),PanelArt.Text);
   if(ready){
    var rail=R(66,y+15,w-193,3);Fill(g,rail,2,PanelArt.Filled);
    if(player.Duration>TimeSpan.Zero){var ratio=Math.Min(1,Math.Max(0,player.Position.TotalSeconds/player.Duration.TotalSeconds));var used=new Rectangle(rail.X,rail.Y,Math.Max(1,(int)(rail.Width*ratio)),rail.Height);Fill(g,used,2,PanelArt.Text);}
    TextAt(g,ClockText(player.Position)+" / "+ClockText(player.Duration),11,FontStyle.Regular,PanelArt.Muted,R(w-116,y+1,57,30),Center);
    if(muteButton.Contains(pt))Fill(g,muteButton,8,PanelArt.Hover);
    PanelArt.Glyph(g,player.Muted?"mute":"sound",R(w-50,y+8,17,17),PanelArt.Text);
   }else if(error||loadingMedia)TextAt(g,error?"此格式无法在面板播放，可打开原件":"正在载入",12,FontStyle.Regular,PanelArt.Sub,R(65,y,w-98,32));

  } if(film)PaintFilm(g,pt,h-52);
 }
 public const int MinCardWidth=112,MaxCardWidth=500;
 public static int EffectiveCardWidth(int width,int wanted){return Math.Max(1,Math.Min(Math.Max(MinCardWidth,Math.Min(MaxCardWidth,wanted)),width-48));}
 public static int GridColumns(int width,int wanted){return Math.Max(1,(width-48+12)/(EffectiveCardWidth(width,wanted)+12));}
 int CardSliderMaximum{get{return Math.Max(MinCardWidth,Math.Min(MaxCardWidth,W-48));}}
 void ChangeCardSize(double delta){int width=EffectiveCardWidth(W,OwnerDesk.CardWidth);OwnerDesk.SetCardWidth(Math.Min(CardSliderMaximum,width+(int)Math.Round(delta*14)),true);Invalidate();}
 void TrackCardSlider(int x){if(cardRail.Width<1)return;double f=Math.Max(0,Math.Min(1,(double)(x-cardRail.Left)/cardRail.Width));int n=MinCardWidth+(int)Math.Round((CardSliderMaximum-MinCardWidth)*f);if(n!=OwnerDesk.CardWidth){OwnerDesk.SetCardWidth(n,false);Invalidate();}}
 void FinishCardSlider(){if(!sizingCards)return;sizingCards=false;OwnerDesk.MenuUp=false;OwnerDesk.SetCardWidth(OwnerDesk.CardWidth,true);Invalidate();}
 void PaintNav(Graphics g,int w,Point pt){
  navRecent=R(w-107,16,38,34);navDisk=R(w-61,16,38,34);groupButton=R(w-160,16,38,34);
  cardSlider=cardRail=Rectangle.Empty;if(!disk){
   cardSlider=R(w-286,16,107,34);cardRail=R(w-264,31,62,3);
   if(sizingCards||cardSlider.Contains(pt))Fill(g,cardSlider,9,PanelArt.Well);
   Fill(g,cardRail,2,PanelArt.Hair);
   double f=(double)(EffectiveCardWidth(w,OwnerDesk.CardWidth)-MinCardWidth)/Math.Max(1,CardSliderMaximum-MinCardWidth);
   int x=cardRail.Left+(int)Math.Round(cardRail.Width*Math.Max(0,Math.Min(1,f)));
   if(x>cardRail.Left)Fill(g,new Rectangle(cardRail.Left,cardRail.Top,x-cardRail.Left,cardRail.Height),2,PanelArt.Muted);
   Fill(g,new Rectangle(x-D(4),cardRail.Top-D(3),D(9),D(9)),5,PanelArt.Text);
   PanelArt.Glyph(g,"minus",R(w-280,25,12,14),PanelArt.Sub);
   PanelArt.Glyph(g,"plus",R(w-197,25,12,14),PanelArt.Sub);
   if(grouped||groupButton.Contains(pt))Fill(g,groupButton,10,grouped?PanelArt.Filled:PanelArt.Hover);
   PanelArt.Glyph(g,"group",R(w-150,24,18,18),grouped?PanelArt.Text:PanelArt.Sub);
  }
  foreach(var at in new[]{0,1}){bool active=disk==(at==1);var box=at==0?navRecent:navDisk;
   if(active||box.Contains(pt))Fill(g,box,10,active?PanelArt.Filled:PanelArt.Hover);
   PanelArt.Glyph(g,at==0?"recent":"disk",new Rectangle(box.X+D(9),box.Y+D(7),D(20),D(20)),active?PanelArt.Text:PanelArt.Muted);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(PanelArt.Bg);
  if(Width>1&&Height>1){
   int ambientHeight=SpaceOpen?Math.Min(Height,D(126)):Height;
   using(var ambient=new LinearGradientBrush(new Rectangle(0,0,Width,ambientHeight),PanelArt.C(28,28,32),PanelArt.Bg,LinearGradientMode.Vertical))g.FillRectangle(ambient,0,0,Width,ambientHeight);
  }
  PanelArt.Outline(g,new Rectangle(0,0,Width-1,Height-1),D(23),PanelArt.Hair);
  int w=W,h=H;var pt=ReviewPointer??PointToClient(Cursor.Position);
  if(!disk){using(var pen=new Pen(gripMode!=0?PanelArt.Muted:PanelArt.Hair,D(1))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,D(10),Height-D(16),D(21),Height-D(5));g.DrawLine(pen,D(12),Height-D(10),D(17),Height-D(5));}}
  rows.Clear();previewButtons.Clear();filmButtons.Clear();cleanupVolumes.Clear();diskCards.Clear();quickClean=Rectangle.Empty;
  if(CleanerFront){navRecent=navDisk=groupButton=Rectangle.Empty;return;}
  if(SpaceOpen&&!inCache){navRecent=navDisk=groupButton=Rectangle.Empty;PaintSpace(g,pt);return;}
  if(detail!=null&&!disk){navRecent=navDisk=groupButton=Rectangle.Empty;PaintDetail(g,pt);return;}
  TextAt(g,disk?(cleanRoot!=null?"清理预览":pickCleanupDrive?"选择要清理的磁盘":"磁盘监控"):"最近收纳",21,FontStyle.Bold,PanelArt.Text,R(24,16,Math.Max(36,w-(disk?188:298)),34));PaintNav(g,w,pt);if(disk){if(cleanRoot!=null)PaintClean(g,pt);else{quickClean=R(w-199,18,82,30);CleanAction(g,quickClean,pickCleanupDrive?"取消":"清理磁盘",pt,true);PaintDisk(g);}return;}
  var model=Model();
  if(model.Items.Count==0){maxScroll=0;scroll=0;int cy=Math.Max(79,Math.Min(h-133,h/2-44));var rect=R(w/2-27,cy,54,54);
   Fill(g,rect,14,PanelArt.Well);PanelArt.Glyph(g,"inbox",R(w/2-12,cy+15,24,24),PanelArt.Muted);TextAt(g,"还没有文件",15,FontStyle.Regular,PanelArt.Text,R(20,cy+69,w-40,26),Center);TextAt(g,"把文件拖到右边缘",13,FontStyle.Regular,PanelArt.Sub,R(20,cy+98,w-40,23),Center);return;}
  itemsBox=R(10,60,w-20,h-74);
  var clip=g.Save();g.SetClip(itemsBox);
  int y=D(61)-scroll;
  var sets=model.Items.GroupBy(i=>grouped?Inbox.Kind(i):new DateTime(i.At,DateTimeKind.Utc).ToLocalTime().Date==DateTime.Today?"今天":"昨天");
  foreach(var set in sets){
   if(y+D(25)>itemsBox.Top&&y<itemsBox.Bottom)TextAt(g,set.Key,12,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(24),y,D(w-48),D(23)));
   y+=D(28);var batch=set.ToList();int tileW=EffectiveCardWidth(w,OwnerDesk.CardWidth);int cols=GridColumns(w,tileW);int artH=Math.Max(65,(int)Math.Round(tileW*0.58));
   for(int i=0;i<batch.Count;){
    var row=batch[i++];
    if(IsMedia(row)){
     var mediaRow=new List<Entry>{row};while(mediaRow.Count<cols&&i<batch.Count&&IsMedia(batch[i]))mediaRow.Add(batch[i++]);
     int x=24;
     foreach(var item in mediaRow){
      if(item==null)break;
      var rect=new Rectangle(D(x),y,D(tileW),D(artH+44));
      if(rect.Bottom>itemsBox.Top&&rect.Top<itemsBox.Bottom){
       var painted=Rectangle.Intersect(rect,itemsBox);rows.Add(Tuple.Create(painted,item));
       bool over=painted.Contains(pt)||(focusRows&&keyRow==rows.Count-1);
       if(over)Fill(g,new Rectangle(rect.X-D(4),rect.Y-D(4),rect.Width+D(8),rect.Height+D(8)),13,PanelArt.Hover);
       DrawMedia(g,new Rectangle(rect.X,rect.Y,D(tileW),D(artH)),item,false,over);
       TextAt(g,item.Title,13,FontStyle.Regular,PanelArt.Text,new Rectangle(rect.X+D(1),y+D(artH+6),rect.Width-D(2),D(19)));
       TextAt(g,When(item),11,FontStyle.Regular,PanelArt.Sub,new Rectangle(rect.X+D(1),y+D(artH+25),rect.Width-D(2),D(16)));
      }
      x+=tileW+12;
     }
     y+=D(artH+52);
    }else{
     var rect=new Rectangle(D(20),y,D(w-40),D(43));
     if(rect.Bottom>itemsBox.Top&&rect.Top<itemsBox.Bottom){
      var painted=Rectangle.Intersect(rect,itemsBox);rows.Add(Tuple.Create(painted,row));
      if(painted.Contains(pt)||(focusRows&&keyRow==rows.Count-1))Fill(g,rect,9,PanelArt.Hover);
      PanelArt.Glyph(g,Inbox.Kind(row),new Rectangle(D(25),y+D(12),D(18),D(18)),PanelArt.Muted);
      TextAt(g,row.Title,13,FontStyle.Regular,PanelArt.Text,new Rectangle(D(53),y,D(w-131),D(43)));
      TextAt(g,When(row),11,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(w-71),y,D(46),D(43)),RightAligned);
     }
     y+=D(44);
    }
   }y+=D(13);
  }
  g.Restore(clip);maxScroll=Math.Max(0,y+scroll-itemsBox.Bottom);if(scroll>maxScroll){scroll=maxScroll;BeginInvoke(new Action(Invalidate));}
  if(scroll>0) FadeBoundary(g,new Rectangle(itemsBox.X,itemsBox.Y,itemsBox.Width,D(12)),true);
  if(scroll<maxScroll) FadeBoundary(g,new Rectangle(itemsBox.X,itemsBox.Bottom-D(18),itemsBox.Width,D(18)),false);
  if(maxScroll>0){int view=itemsBox.Height;int len=Math.Max(D(20),view*view/(view+maxScroll));Fill(g,new Rectangle(Width-D(9),itemsBox.Y+(view-len)*scroll/maxScroll,D(3),len),2,PanelArt.Hair);}
 }
 void FadeBoundary(Graphics g,Rectangle rect,bool top){if(rect.Height<1||rect.Width<1)return; var clr=PanelArt.Bg;var clear=Color.FromArgb(0,clr);using(var brush=new LinearGradientBrush(rect,top?clr:clear,top?clear:clr,LinearGradientMode.Vertical))g.FillRectangle(brush,rect); }

 string cleanRoot;CleanScan cleanResult;bool cleanBusy,cleanApplying;
 int cleanEpoch;System.Threading.CancellationTokenSource cleanStop;
 readonly HashSet<string> cleanPicked=new HashSet<string>(StringComparer.Ordinal);
 readonly List<Tuple<Rectangle,CleanGroup>> cleanTiles=new List<Tuple<Rectangle,CleanGroup>>();
 List<CleanLeaf> cleanPending;
 double cleanConfirmedAfter;
 Rectangle cleanAccept,cleanCancel,cleanConfirm;
 string cleanStatus;
 int cleanScroll,cleanMaxScroll;
 void ExitClean(){
  if(cleanRoot==null||cleanApplying)return;
  if(cleanStop!=null){try{cleanStop.Cancel();}catch(ObjectDisposedException){}cleanStop=null;}
  cleanEpoch++;cleanRoot=null;cleanResult=null;cleanPending=null;cleanBusy=false;cleanStatus=null;cleanPicked.Clear();cleanScroll=0;Invalidate();
 }
 public bool ProbeClean(string root){cleanRoot=root;cleanResult=CleanScan.Read(root);cleanBusy=false;return cleanResult.BinKnown||cleanResult.TempKnown;}
 public void ProbeCleanFixture(CleanScan plan){cleanRoot=plan.Root;cleanResult=plan;cleanPicked.Clear();cleanBusy=false;cleanPending=null;cleanStatus=null;}
 public bool CleanApplying{get{return cleanApplying||CleanerBusy;}}
 public int ProbeCleanSelected{get{return cleanPicked.Count;}}
 public void ProbeCleanToggle(string id){
  var t=cleanTiles.First(z=>z.Item2.Key==id);HandleClean(PointInside(t.Item1));
 }
 public void ProbeCleanReview(){HandleClean(PointInside(cleanConfirm));}
 public void ProbeCleanCancel(){HandleClean(PointInside(cleanCancel));}
 public int ProbeCleanReviewCount{get{return cleanPending==null?0:cleanPending.Count;}}
 static Point PointInside(Rectangle r){return new Point(r.Left+r.Width/2,r.Top+r.Height/2);}
 void ReadClean(string root,bool preserveStatus=false){
  if(cleanApplying||cleanBusy&&String.Equals(root,cleanRoot,StringComparison.OrdinalIgnoreCase))return;
  if(cleanStop!=null)try{cleanStop.Cancel();}catch(ObjectDisposedException){}
  var job=new System.Threading.CancellationTokenSource();cleanStop=job;cleanRoot=root;cleanResult=null;cleanBusy=true;cleanPending=null;cleanPicked.Clear();cleanScroll=0;
  if(!preserveStatus)cleanStatus=null;int epoch=++cleanEpoch;Invalidate();
  Task.Run(()=>{try{
   var current=CleanScan.Read(root,job.Token);
   if(job.IsCancellationRequested)return;
   try{BeginInvoke(new Action(()=>{if(IsDisposed||epoch!=cleanEpoch)return;cleanResult=current;cleanBusy=false;cleanStop=null;Invalidate();}));}catch{}
  }catch(OperationCanceledException){}
   catch{try{BeginInvoke(new Action(()=>{if(IsDisposed||epoch!=cleanEpoch)return;cleanBusy=false;cleanStop=null;cleanStatus="读取未完成，可以重试";Invalidate();}));}catch{}}
   finally{job.Dispose();}
  });
 }
 void HandleClean(Point pt){
  if(cleanApplying)return;
  if(cleanPending!=null){
   if(cleanCancel.Contains(pt)||cleanBack.Contains(pt)){cleanPending=null;Invalidate();return;}
   if(cleanAccept.Contains(pt)&&MapNow>=cleanConfirmedAfter)ApplyClean();
   return;
  }
  if(cleanBack.Contains(pt)){if(inCache)ReturnFromCache();else ExitClean();return;}
  var change=cleanupVolumes.FirstOrDefault(z=>z.Item1.Contains(pt));
  if(change!=null){if(change.Item2!=cleanRoot)ReadClean(change.Item2);return;}
  if(cleanLaunch.Contains(pt)){try{CleanScan.OpenWindowsCleanup(cleanRoot);}catch{cleanStatus="未能打开 Windows 清理";Invalidate();}return;}
  if(cleanBusy)return;
  if(cleanRenew.Contains(pt)){ReadClean(cleanRoot);return;}
  var tile=cleanTiles.FirstOrDefault(z=>z.Item1.Contains(pt));
  if(tile!=null){
   if(cleanResult!=null&&!String.IsNullOrEmpty(cleanResult.Volume)&&CleanScan.Selectable(tile.Item2)){
    if(!cleanPicked.Add(tile.Item2.Key))cleanPicked.Remove(tile.Item2.Key);Invalidate();
   }return;
  }
  if(cleanConfirm.Contains(pt)&&cleanResult!=null){
   var selection=cleanResult.Selected(cleanPicked);
   if(selection.Count>0){cleanPending=selection;cleanConfirmedAfter=MapNow+350;Invalidate();}
  }
 }
 void ApplyClean(){
  if(cleanPending==null||cleanResult==null||cleanApplying)return;
  var data=cleanResult;var files=cleanPending;var root=cleanRoot;
  if(DateTime.UtcNow-data.At>TimeSpan.FromMinutes(5)){cleanPending=null;cleanStatus="预览已过期，重新核对后再选";ReadClean(root,true);return;}
  cleanPending=null;cleanApplying=true;Invalidate();
  Task.Run(()=>{
   CleanOutcome result=null;try{result=data.Apply(files);}catch{}
   try{BeginInvoke(new Action(()=>{
    if(IsDisposed)return;
    cleanApplying=false;
    if(result==null)cleanStatus="清理未完成，重新核对后再试";
    else if(result.VolumeChanged)cleanStatus="磁盘已更换，未清理";
    else cleanStatus="已清理 "+result.Removed+" 项 · "+SizeText(result.LogicalBytes)+(result.Skipped>0?" · 跳过 "+result.Skipped+" 项":"");
    ReadClean(root,true);
   }));}catch{}
  });
 }
 void CleanAction(Graphics g,Rectangle b,string label,Point pt,bool primary=false){
  if(primary||b.Contains(pt))Fill(g,b,8,b.Contains(pt)?PanelArt.Filled:PanelArt.Well);
  TextAt(g,label,12,FontStyle.Regular,primary?PanelArt.Text:PanelArt.Muted,b,Center);
 }
 string CleanSize(long bytes){return bytes==0?"0 B":SizeText(bytes);}
 void PaintClean(Graphics g,Point pt){
  var w=W;var h=H;int foot=Math.Max(143,h-56);
  cleanBack=R(24,61,32,32);cleanRenew=R(w-82,61,58,32);cleanLaunch=Rectangle.Empty;cleanConfirm=Rectangle.Empty;cleanAccept=cleanCancel=Rectangle.Empty;cleanTiles.Clear();
  if(cleanBack.Contains(pt))Fill(g,cleanBack,8,PanelArt.Hover);PanelArt.Glyph(g,"back",R(31,68,18,18),PanelArt.Text);
  TextAt(g,cleanRoot.TrimEnd('\\'),16,FontStyle.Bold,PanelArt.Text,R(65,61,44,32));
  if(cleanPending!=null){
   TextAt(g,"确认清理",15,FontStyle.Bold,PanelArt.Text,R(118,61,w-160,32));
   var reviewed=cleanPending;long bytes=reviewed.Sum(z=>z.Bytes);
   int inside=Math.Max(56,Math.Min(101,foot-107));
   Fill(g,R(24,101,w-48,inside),11,PanelArt.Well);
   TextAt(g,reviewed.Count+" 项  ·  "+CleanSize(bytes),18,FontStyle.Bold,PanelArt.Text,R(38,109,w-76,31));
   var names=String.Join("、",cleanResult.Groups.Where(z=>cleanPicked.Contains(z.Key)).Select(z=>z.Name));
   TextAt(g,"永久删除 · "+names,12,FontStyle.Regular,PanelArt.C(231,196,175),R(38,142,w-76,25));
   if(inside>=87)TextAt(g,"正在使用或扫描后变动的文件会跳过。",11,FontStyle.Regular,PanelArt.Muted,R(38,171,w-76,24));
   cleanCancel=R(24,foot,88,32); cleanAccept=R(w-145,foot,121,32);
   CleanAction(g,cleanCancel,"返回",pt);
   Fill(g,cleanAccept,8,cleanAccept.Contains(pt)?PanelArt.C(113,69,57):PanelArt.C(89,55,47));
   TextAt(g,"确认永久清理",12,FontStyle.Bold,PanelArt.Text,cleanAccept,Center);
   return;
  }
  if(!cleanApplying)CleanAction(g,cleanRenew,cleanBusy?"读取中":"刷新",pt);
  int dx=113;foreach(var root in OwnerDesk.Monitored().Take(Math.Max(1,(w-206)/37))){
   var chip=R(dx,64,32,26);bool on=String.Equals(root,cleanRoot,StringComparison.OrdinalIgnoreCase);
   if(on||chip.Contains(pt))Fill(g,chip,7,PanelArt.Filled);
   TextAt(g,root.TrimEnd('\\'),11,FontStyle.Regular,on?PanelArt.Text:PanelArt.Muted,chip,Center);cleanupVolumes.Add(Tuple.Create(chip,root));dx+=37;
  }
  var chosen=cleanResult==null?new List<CleanLeaf>():cleanResult.Selected(cleanPicked);
  var groups=cleanResult==null?new List<CleanGroup>():cleanResult.Groups.Where(z=>z.Available||z.Partial).ToList();
  int row=46,contentTop=105,viewport=Math.Max(32,foot-contentTop-28),contents=groups.Count*row+44;
  cleanMaxScroll=Math.Max(0,contents-viewport);cleanScroll=Math.Max(0,Math.Min(cleanScroll,cleanMaxScroll));
  if(cleanBusy||cleanApplying)TextAt(g,cleanApplying?"正在清理已选项目…":"正在核对可清理范围…",13,FontStyle.Regular,PanelArt.Muted,R(24,118,w-48,40));
  else{
   var clip=R(24,contentTop,w-48,viewport);var cg=g.Save();g.SetClip(clip);
   int y=contentTop-cleanScroll;
   foreach(var group in groups){
    var tile=R(24,y,w-48,42);bool on=cleanPicked.Contains(group.Key),enabled=CleanScan.Selectable(group)&&!String.IsNullOrEmpty(cleanResult.Volume);
    Fill(g,tile,8,on?PanelArt.C(42,54,62):tile.Contains(pt)&&enabled?PanelArt.Hover:PanelArt.Well);
    var tick=R(36,y+12,15,15);
    PanelArt.Outline(g,tick,D(4),on?PanelArt.C(167,209,225):PanelArt.Hair);
    if(on){using(var pen=new Pen(PanelArt.C(186,220,232),D(1.4))){g.DrawLines(pen,new[]{new Point(tick.Left+D(3),tick.Top+D(8)),new Point(tick.Left+D(6),tick.Top+D(11)),new Point(tick.Left+D(12),tick.Top+D(4))});}}
    TextAt(g,group.Name,13,FontStyle.Bold,enabled?PanelArt.Text:PanelArt.Muted,R(60,y+3,w-189,21));
    TextAt(g,group.Hint,10,FontStyle.Regular,PanelArt.Sub,R(60,y+21,w-145,17));
    var label=group.Bytes>0?(group.Partial?"≥ ":"")+CleanSize(group.Bytes):group.Partial?"未完整读取":"无可清理项";
    TextAt(g,label,12,FontStyle.Regular,enabled?PanelArt.Text:PanelArt.Muted,R(w-126,y+4,89,23),RightAligned);
    var hit=Rectangle.Intersect(clip,tile);if(!hit.IsEmpty)cleanTiles.Add(Tuple.Create(hit,group));y+=row;
   }
   var b=R(24,y,w-48,41);Fill(g,b,8,PanelArt.Well);
   TextAt(g,"回收站",13,FontStyle.Bold,PanelArt.Muted,R(37,y+4,115,21));
   TextAt(g,"由 Windows 单独处理，不计入已选",10,FontStyle.Regular,PanelArt.Sub,R(37,y+21,w-112,17));
   var bs=cleanResult==null?"未读取":cleanResult.BinKnown?CleanSize(cleanResult.BinBytes):"未能读取";
   TextAt(g,bs,12,FontStyle.Regular,PanelArt.Muted,R(w-126,y+4,89,23),RightAligned);
   g.Restore(cg);
  }
  var msg=cleanStatus??(chosen.Count>0?"已选 "+chosen.Count+" 项 · "+CleanSize(chosen.Sum(z=>z.Bytes)):"默认不选 · 不碰下载、项目和浏览器登录信息");
  TextAt(g,msg,11,FontStyle.Regular,PanelArt.Muted,R(24,foot-23,w-48,20));
  if(!cleanApplying){
   cleanLaunch=R(24,foot,117,32);CleanAction(g,cleanLaunch,"Windows 清理",pt);
   if(chosen.Count>0&&!cleanBusy){cleanConfirm=R(w-139,foot,115,32);CleanAction(g,cleanConfirm,"检查并清理",pt,true);}
  }
 }
 void PaintTrend(Graphics g,Rectangle r,DiskRead diskInfo){
  List<DiskPoint> sample;if(!OwnerDesk.DiskHistory.TryGetValue(diskInfo.Key??"",out sample)||sample.Count<2)return;
  var lo=sample.Min(q=>q.Used);var hi=sample.Max(q=>q.Used);double spread=Math.Max(128*1024*1024,hi-lo);
  var start=sample[0].At;var seconds=Math.Max(1,(sample[sample.Count-1].At-start).TotalSeconds);
  var points=sample.Select(q=>new PointF(r.Left+(float)((q.At-start).TotalSeconds/seconds*r.Width),r.Bottom-D(2)-(float)((q.Used-lo)/spread*(r.Height-D(4))))).ToArray();
  var s=g.Save();g.SetClip(r,CombineMode.Intersect);
  using(var p=new Pen(PanelArt.C(137,162,189),D(1.25)))g.DrawLines(p,points);
  g.Restore(s);
 }
 void PaintDisk(Graphics g){
  int w=W,h=H;int y=D(64)-scroll;var window=R(12,64,w-24,h-76);
  var save=g.Save();g.SetClip(window,CombineMode.Intersect);
  var drives=OwnerDesk.Monitored().ToList();foreach(var root in drives){
   DiskRead info;bool ok=OwnerDesk.DriveReads.TryGetValue(root,out info)&&info.Ready;
   var card=new Rectangle(D(24),y,D(w-48),D(82));var visible=Rectangle.Intersect(card,window);
   bool target=ok&&info.Total>0&&visible.Width>0&&visible.Height>0;
   if(target)diskCards.Add(Tuple.Create(visible,root));
   var pointer=ReviewPointer??PointToClient(Cursor.Position);
   Fill(g,card,13,target&&visible.Contains(pointer)?PanelArt.Hover:PanelArt.Well);
   if(visible.Width>0&&visible.Height>0){
    var mark=new Rectangle(D(35),y+D(11),D(29),D(28));Fill(g,mark,7,PanelArt.Filled);
    PanelArt.Glyph(g,"disk",new Rectangle(D(41),y+D(17),D(17),D(17)),PanelArt.Muted);
    TextAt(g,root.TrimEnd('\\'),16,FontStyle.Bold,PanelArt.Text,new Rectangle(D(73),y+D(10),D(52),D(30)));
    if(ok){
     var warning=info.Free<Math.Max(1L,Math.Min(info.Total/12,15L*1024*1024*1024));
     var status=warning?PanelArt.C(234,181,127):PanelArt.Text;
     TextAt(g,SizeText(info.Free)+" 可用",15,FontStyle.Regular,status,new Rectangle(D(116),y+D(10),D(w-275),D(29)));
     string incr=(info.Delta>0?"+":info.Delta<0?"−":"")+SizeText(info.Delta);
     TextAt(g,incr,14,FontStyle.Regular,PanelArt.Text,new Rectangle(D(w-146),y+D(10),D(111),D(28)),RightAligned);
     TextAt(g,"总 "+SizeText(info.Total),11,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(35),y+D(42),D(87),D(17)));
     if(w>=443)PaintTrend(g,new Rectangle(D(w-222),y+D(43),D(66),D(15)),info);
     TextAt(g,"今日净变化",10,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(w-143),y+D(42),D(108),D(17)),RightAligned);
     var rail=new Rectangle(D(35),y+D(66),D(w-70),D(3));Fill(g,rail,2,PanelArt.Filled);int bar=(int)Math.Round(rail.Width*Math.Max(0,Math.Min(1,info.Total>0?(double)info.Used/info.Total:0)));if(bar>0)Fill(g,new Rectangle(rail.X,rail.Y,bar,rail.Height),2,warning?PanelArt.C(216,158,105):PanelArt.C(121,144,168));
    }else TextAt(g,info==null?"正在读取":"未连接",13,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(116),y+D(10),D(w-155),D(29)));
   }
   y+=D(90);
  }
  TextAt(g,"最多保留近 1 小时曲线 · 今日变化以首次采样为准",10,FontStyle.Regular,PanelArt.Sub,new Rectangle(D(25),y+D(5),D(w-50),D(23)));
  g.Restore(save);maxScroll=Math.Max(0,y+D(33)+scroll-window.Bottom);if(scroll>maxScroll){scroll=maxScroll;BeginInvoke(new Action(Invalidate));}
  if(scroll<maxScroll){FadeBoundary(g,new Rectangle(window.X,window.Bottom-D(16),window.Width,D(16)),false);int len=Math.Max(D(15),window.Height*window.Height/(window.Height+maxScroll));Fill(g,new Rectangle(Width-D(9),window.Y+(window.Height-len)*scroll/maxScroll,D(3),len),2,PanelArt.Hair);}
 }
 public static string SizeText(long n){double value=Math.Abs((double)n);string[] units={"B","KB","MB","GB","TB"};int i=0;while(value>=1024&&i<4){value/=1024;i++;}return value.ToString(value>=10||i<2?"0":"0.0",CultureInfo.InvariantCulture)+" "+units[i];}
 internal Tuple<Rectangle,string>[] ProbeDiskTargets(){return diskCards.ToArray();}
 internal string ProbeDiskTargetAt(Point pt){var t=HitDiskCard(pt);return t==null?null:t.Item2;}
 internal void ProbeDiskActivation(string fixture,Rectangle area){
  diskCards.Clear();diskCards.Add(Tuple.Create(area,fixture));
  var pt=new Point(area.Right-2,area.Bottom-2);
  OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,pt.X,pt.Y,0));
  if(SpaceOpen)throw new InvalidOperationException("right click must not open disk details");
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0));
  if(!SpaceOpen||spaceFocus.Path!=fixture)throw new InvalidOperationException("disk card click did not open the corresponding map");
  StopSpace(false);diskCards.Clear();
 }
 public void ProbeZoom(int n){BumpZoom(n);}
 public string PlaybackProbe(Entry sample){ShowDetail(sample);ToggleMedia();var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<6000){Application.DoEvents();if(player!=null&&player.Ready&&player.Position.TotalMilliseconds>350){var before=player.Position;SetZoom(1.5);if(Math.Abs(player.CurrentZoom-1.5)>.01)return "invalid controls";player.Toggle();player.Seek(.66);if(player.Playing||!player.Muted||player.Duration.TotalSeconds<2||player.Position.TotalSeconds<1.7)return "invalid controls";player.ToggleAudio();if(player.Muted)return "invalid controls";player.ToggleAudio();CloseDetail();return before.TotalMilliseconds.ToString("0");}if(player!=null&&player.Failed)break;System.Threading.Thread.Sleep(15);}CloseDetail();return "not decoded";}
 public void WarmPreviewThumbnails(){foreach(var e in Model().Items.Where(IsMedia).Take(8))if(!thumbs.ContainsKey(e.Path))thumbs[e.Path]=MediaPreview.Decode(e.Path,Inbox.Kind(e)=="视频",900);}
 protected override void Dispose(bool a){if(a){StopSpace(false);if(spacePaintTimer!=null)spacePaintTimer.Dispose();foreach(var font in plotFonts.Values)font.Dispose();plotFonts.Clear();if(mediaClock!=null)mediaClock.Dispose();if(player!=null)player.Dispose();hoverTip.Dispose();foreach(var i in thumbs.Values)if(i!=null)i.Dispose();}base.Dispose(a);}
}
class WindowViews {
 public readonly List<Entry> Items;
 public WindowViews(Saved state){long lo=DateTime.Today.AddDays(-1).ToUniversalTime().Ticks;Items=state.Items.Where(x=>x.At>=lo&&x.At<=DateTime.MaxValue.Ticks).OrderByDescending(x=>x.At).Take(160).ToList();}
}
sealed class DiskPoint {public DateTime At; public long Used;}
sealed class DiskRead { public bool Ready; public long Total,Free,Used,Delta;public string Key; }
class DropTarget:Surface {
 public readonly Desk Desk;public bool Over; public string Feedback=""; public double ScaleUI=1;
 public DropTarget(Desk d){Desk=d;AllowDrop=true;AccessibleName="落点接收口";}
 int D(int n){return (int)Math.Round(n*ScaleUI);}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(Width>4&&Height>4)using(var p=PanelArt.Round(new Rectangle(0,0,Width,Height),D(18))){var old=Region;Region=new Region(p);if(old!=null)old.Dispose();}}
 protected override void OnDragEnter(DragEventArgs e){Over=true;e.Effect=(e.AllowedEffect&DragDropEffects.Copy)!=0?DragDropEffects.Copy:((e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:DragDropEffects.None);Invalidate();}
 protected override void OnDragOver(DragEventArgs e){OnDragEnter(e);}
 protected override void OnDragLeave(EventArgs e){Over=false;Invalidate();}
 protected override void OnDragDrop(DragEventArgs e){Over=false;Desk.Drop(e.Data);}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Over?PanelArt.Filled:PanelArt.Bg);PanelArt.Outline(g,new Rectangle(0,0,Width-1,Height-1),D(17),Over?PanelArt.Sub:PanelArt.Hair);
  PanelArt.Glyph(g,"inbox",new Rectangle(Width/2-D(11),D(12),D(22),D(22)),PanelArt.Text);
  PanelArt.T(g,string.IsNullOrEmpty(Feedback)?"松手收下":Feedback,D(13),FontStyle.Regular,PanelArt.Muted,new Rectangle(D(4),D(40),Width-D(8),D(20)),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
 }
}
