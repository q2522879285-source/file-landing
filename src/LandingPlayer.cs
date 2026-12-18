using System;
using System.IO;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Media;

sealed class LandingPlayer : IDisposable {
 public readonly ElementHost Host;
 readonly MediaElement element;
 public bool Ready, Playing, Failed;
 public Action Changed;
 public bool Muted {get{return element.IsMuted;}}
 public TimeSpan Position {get{return Ready?element.Position:TimeSpan.Zero;}}
 public TimeSpan Duration {get{return Ready&&element.NaturalDuration.HasTimeSpan?element.NaturalDuration.TimeSpan:TimeSpan.Zero;}}
 public LandingPlayer(){
  element=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Stretch=Stretch.Uniform,IsMuted=true,IsHitTestVisible=false,Focusable=false,ScrubbingEnabled=true};
  var stage=new Grid{Background=new SolidColorBrush(System.Windows.Media.Color.FromRgb(18,18,20)),IsHitTestVisible=false,Focusable=false,ClipToBounds=true};
  stage.Children.Add(element);
  Host=new ElementHost{Child=stage,Visible=false,TabStop=false,Enabled=false};
  element.MediaOpened+=(s,e)=>{Ready=true;Failed=false;if(!Playing)element.Pause();ChangedNow();};
  element.MediaEnded+=(s,e)=>{Playing=false;element.Pause();ChangedNow();};
  element.MediaFailed+=(s,e)=>{Ready=false;Playing=false;Failed=true;Host.Hide();ChangedNow();};
 }
 void ChangedNow(){if(Changed!=null)Changed();}
 public bool Open(string path){
  Stop();try{
   if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||!File.Exists(path))return false;
   element.Source=new Uri(path,UriKind.Absolute);Playing=true;element.Play();return true;
  }catch{Failed=true;return false;}
 }
 public void Toggle(){if(!Ready)return;if(Playing){element.Pause();Playing=false;}else{if(Duration>TimeSpan.Zero&&Duration-Position<TimeSpan.FromMilliseconds(150))element.Position=TimeSpan.Zero;element.Play();Playing=true;}ChangedNow();}
 public double CurrentZoom{get{var s=element.RenderTransform as ScaleTransform;return s==null?1:s.ScaleX;}}
 public void SetZoom(double amount){element.RenderTransformOrigin=new System.Windows.Point(.5,.5);element.RenderTransform=new ScaleTransform(amount,amount);}
 public void ToggleAudio(){element.IsMuted=!element.IsMuted;ChangedNow();}
 public void Seek(double fraction){if(!Ready||Duration.Ticks==0)return;element.Position=TimeSpan.FromTicks((long)(Duration.Ticks*Math.Min(.999,Math.Max(0,fraction))));ChangedNow();}
 public void Stop(){try{element.Close();element.Source=null;}catch{}Ready=false;Failed=false;Playing=false;element.IsMuted=true;Host.Hide();}
 public void Dispose(){Stop();Host.Dispose();}
}