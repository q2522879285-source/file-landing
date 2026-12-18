using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

// Input updates target bytes, never positions. A stable binary subdivision is evaluated
// from continuously moving weights; new leaves begin at zero, without shifting old boxes.
sealed class SpaceMotion {
 sealed class Node {
  public Node Left,Right;
  public SpaceItem Item;
  public readonly SpaceBox Box=new SpaceBox();
  public string Key;
  public uint Hash;
  public double Value,V,Target,Sum;
  public int Axis;
  public Node(Node a,Node b,int axis){Left=a;Right=b;Axis=axis;}
  public Node(string key,uint hash,SpaceItem item){Key=key;Hash=hash;Item=item;}
  public double Weigh(){Sum=Item!=null?Value:Left.Weigh()+Right.Weigh();return Sum;}
  public void Layout(RectangleF area,bool firstX,List<SpaceBox> output){
   if(Sum<=0)return;
   if(Item!=null){Box.Item=Item;Box.Bounds=area;Box.VisualBytes=Value;Box.TargetBytes=Target;output.Add(Box);return;}
   var a=Left.Sum;var b=Right.Sum;
   if(a<=0){Right.Layout(area,firstX,output);return;}
   if(b<=0){Left.Layout(area,firstX,output);return;}
   float f=(float)(a/Sum);
   if(firstX!=(Axis%2!=0)){
    float w=area.Width*f;
    Left.Layout(new RectangleF(area.X,area.Y,w,area.Height),firstX,output);
    Right.Layout(new RectangleF(area.X+w,area.Y,area.Width-w,area.Height),firstX,output);
   }else{
    float h=area.Height*f;
    Left.Layout(new RectangleF(area.X,area.Y,area.Width,h),firstX,output);
    Right.Layout(new RectangleF(area.X,area.Y+h,area.Width,area.Height-h),firstX,output);
   }
  }
 }
 readonly Dictionary<string,Node> leaves=new Dictionary<string,Node>(StringComparer.OrdinalIgnoreCase);
 readonly List<SpaceBox> boxes=new List<SpaceBox>(72);
 Node root;double last,unit;bool seeded,dirty;
 public bool Active{get;private set;}
 public double shownKnown;
 public double shownTotal;
 static string Key(SpaceItem item){return item.Path??(item.Name.StartsWith("其他",StringComparison.Ordinal)?"#other":"#pending");}
 static uint Hash(string key){unchecked{uint h=2166136261;foreach(char c in key){h^=Char.ToUpperInvariant(c);h*=16777619;}h^=h>>16;h*=0x85ebca6b;h^=h>>13;h*=0xc2b2ae35;return h^(h>>16);}}
 static Node Make(Node[] a,int lo,int hi,int bit){
  if(lo==hi)return null;if(hi-lo==1)return a[lo];
  if(bit<0){int pivot=lo+(hi-lo)/2;return new Node(Make(a,lo,pivot,bit),Make(a,pivot,hi,bit),33);}
  uint mask=1u<<bit;int mid=lo;while(mid<hi&&(a[mid].Hash&mask)==0)mid++;
  if(mid==lo||mid==hi)return Make(a,lo,hi,bit-1);
  return new Node(Make(a,lo,mid,bit-1),Make(a,mid,hi,bit-1),32-bit);
 }
 void Rebuild(){
  var a=leaves.Values.Where(x=>x.Key!="#pending").OrderBy(x=>x.Hash).ThenBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToArray();
  var known=Make(a,0,a.Length,31);
  Node pending;leaves.TryGetValue("#pending",out pending);
  root=pending==null?known:known==null?pending:new Node(pending,known,0);
  dirty=false;
 }
 public void Advance(double now,bool snap){
  if(!seeded)return;
  double dt=Math.Max(0,now-last);last=now;
  double omega=.011;double e=Math.Exp(-omega*dt),eps=Math.Max(1e-8,unit*.000009);
  Active=false;shownKnown=0;shownTotal=0;
  foreach(var n in leaves.Values){
   if(snap){n.Value=n.Target;n.V=0;}
   else if(dt>0){
    // Analytic critical damping preserves speed even if another packet arrives mid-flight.
    double x=n.Value-n.Target,t=n.V+omega*x;
    n.Value=n.Target+(x+t*dt)*e;n.V=(n.V-omega*t*dt)*e;
    if(n.Value<0){n.Value=0;n.V=0;}
   }
   if(Math.Abs(n.Target-n.Value)<=eps&&Math.Abs(n.V)<=eps*omega){n.Value=n.Target;n.V=0;}
   else Active=true;
   shownTotal+=n.Value;if(n.Key!="#pending")shownKnown+=n.Value;
  }
 }
 public void Apply(SpaceSnapshot snapshot,double now,bool snap){
  Advance(now,snap);
  foreach(var n in leaves.Values)n.Target=0;
  var data=snapshot==null?new SpaceItem[0]:snapshot.Items;
  unit=Math.Max(1,data.Sum(z=>(double)z.Bytes));
  foreach(var item in data){
   var key=Key(item);Node n;
   if(!leaves.TryGetValue(key,out n)){n=new Node(key,Hash(key),item);leaves.Add(key,n);dirty=true;}
   n.Item=item;n.Target=item.Bytes;
  }
  if(!seeded){last=now;seeded=true;snap=true;}
  Advance(now,snap);
 }
 public List<SpaceBox> Layout(Size size){
  if(!Active){
   var dead=leaves.Values.Where(n=>n.Target<=0&&n.Value<=0).Select(n=>n.Key).ToArray();
   foreach(var key in dead){leaves.Remove(key);dirty=true;}
  }
  if(dirty)Rebuild();
  boxes.Clear();if(root!=null){root.Weigh();root.Layout(new RectangleF(0,0,1,1),size.Width>=size.Height,boxes);}
  return boxes;
 }
}
