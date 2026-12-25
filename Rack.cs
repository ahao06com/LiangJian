using System;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Threading;
using Path=System.IO.Path;
public class Paper { public string Body=""; public int Color; public bool Done; }
public class Shelf {
 public List<Paper> Notes=new List<Paper>();
 public double Position=.5;
 public double Drop;
 public bool Fold;
 public int Page;
}
partial class Rack:Window {
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"晾笺","notes.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(Shelf));
 Shelf model;
 Canvas stage=new Canvas();
 string[] paper={"#FFF0B6","#C9EDE0","#FFD7C7","#D9E8FF","#E8DAF6"};
 string[] clips={"#D88734","#359383","#CC644E","#517DB3","#9573B2"};
 const string ink="#253F40",dark="#203D40",light="#FFFCED";
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
 TextBlock status;
 bool dirty;
 int count;
 List<TextBox> editors=new List<TextBox>();
 static SolidColorBrush B(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
 static DropShadowEffect Shade(double depth){return new DropShadowEffect{Direction=270,ShadowDepth=depth,BlurRadius=depth*2+3,Color=Colors.Black,Opacity=.23};}
 static T Put<T>(Panel p,T e,double x,double y) where T:UIElement{
  Canvas.SetLeft(e,x);Canvas.SetTop(e,y);p.Children.Add(e);return e;
 }
 static Border Box(Canvas p,double x,double y,double w,double h,string color,double radius){
  return Put(p,new Border{Width=w,Height=h,Background=B(color),CornerRadius=new CornerRadius(radius)},x,y);
 }
 static TextBlock Label(Canvas p,string t,double x,double y,double size,string fg){
  return Put(p,new TextBlock{Text=t,Foreground=B(fg),FontSize=size,IsHitTestVisible=false},x,y);
 }
 static Border Btn(Canvas p,string t,double x,double y,double w,string fg,string tip,Action click,double size=14){
  var b=Box(p,x,y,w,26,"#00000000",7);
  b.Child=new TextBlock{Text=t,FontSize=size,Foreground=B(fg),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  b.ToolTip=tip;b.Cursor=Cursors.Hand;
  b.MouseEnter+=(s,e)=>b.Background=B(fg==light?"#33FFFFFF":"#19000000");
  b.MouseLeave+=(s,e)=>b.Background=Brushes.Transparent;
  b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;click();};
  return b;
 }
 static Shelf Read(){
  using(var stream=File.OpenRead(file))return (Shelf)xml.Deserialize(stream);
 }
 void Change(){
  dirty=true;timer.Stop();timer.Start();if(status!=null)status.Text="保存中";
 }
 bool Save(){
  timer.Stop();if(!dirty)return true;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var stream=File.Create(file+".tmp"))xml.Serialize(stream,model);
   if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
   dirty=false;if(status!=null)status.Text="已保存";return true;
  }catch(Exception err){
   if(status!=null)status.Text="未保存";
   MessageBox.Show(this,"保存失败，请保留窗口并检查磁盘。\n"+err.Message,"晾笺");return false;
  }
 }
 Rect Area {get{return SystemParameters.WorkArea;}}
 void Locate(){
  Top=Area.Top+Math.Max(0,Math.Min(model.Drop,Math.Max(0,Area.Height-Height)));
  Left=Area.Left+Math.Round((Area.Width-Width)*model.Position);
 }
 Rack(){
  Title="晾笺";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
  ResizeMode=ResizeMode.NoResize;Topmost=true;ShowInTaskbar=false;Content=stage;
  FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;
  model=File.Exists(file)?Read():new Shelf();
  if(model.Notes.Count==0){for(int i=0;i<3;i++)model.Notes.Add(new Paper{Color=i});Change();}
  timer.Tick+=(s,e)=>Save();
  Closing+=(s,e)=>{if(!Save())e.Cancel=true;};
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){Fold();e.Handled=true;}
   if(e.Key==Key.N && Keyboard.Modifiers==ModifierKeys.Control){Add();e.Handled=true;}
  };
  SystemParameters.StaticPropertyChanged+=(s,e)=>{if(e.PropertyName=="WorkArea")Draw();};
  Draw();
 }
 void Fold(){model.Fold=!model.Fold;Change();Draw();}
 void Add(){
  model.Fold=false;model.Notes.Add(new Paper{Color=model.Notes.Count%paper.Length});
  model.Page=(model.Notes.Count-1)/count; Change();Draw();editors[editors.Count-1].Focus();
 }
 void Draw(){
  stage.Children.Clear();editors.Clear();status=null;
  count=Math.Max(1,Math.Min(3,(int)((Area.Width-32)/242)));
  int pages=(model.Notes.Count-1)/count+1;
  model.Page=Math.Max(0,Math.Min(model.Page,pages-1));
  Width=model.Fold?489:Math.Max(793,242*count+32);Height=model.Fold?49:302;Locate();
  if(!model.Fold){
   double w=Width;
   foreach(string col in new[]{"#755037","#E9C38D"}){
    var rope=new System.Windows.Shapes.Path{Data=Geometry.Parse(String.Format(System.Globalization.CultureInfo.InvariantCulture,"M 12,47 Q {0},79 {1},47",w/2,w-12)),Stroke=B(col),StrokeThickness=col=="#755037"?5:2,IsHitTestVisible=false};
    Put(stage,rope,0,col=="#755037"?0:-1);
   }
   for(int i=0;i<2;i++){
    var stud=Box(stage,i==0?5:w-20,39,15,15,dark,9);stud.Effect=Shade(2);
    Box(stage,i==0?9:w-16,42,6,6,"#F7CF83",4);
   }
   for(int i=0;i<count;i++){
    int j=model.Page*count+i;if(j>=model.Notes.Count)break;
    double x=(w-count*242)/2+i*242+10;
    double f=(x+111-12)/(w-24);
    Card(model.Notes[j],j,x,47+64*f*(1-f));
   }
  }
  var bar=new Canvas{Width=model.Fold?469:773,Height=39};
  var bg=Box(stage,(Width-bar.Width)/2,-2,bar.Width,41,dark,16);bg.Child=bar;bg.Effect=Shade(3);
  var grip=Box(bar,5,4,76,32,"#00000000",8);
  grip.Cursor=Cursors.SizeAll;grip.ToolTip="拖动晾笺";
  Label(bar,"☀",13,5,20,"#FFD17D");Label(bar,"晾笺",40,9,14,light).FontWeight=FontWeights.Bold;
  Point dragStart=new Point();double dragX=0,dragY=0;
  bg.Cursor=Cursors.SizeAll;
  bg.MouseLeftButtonDown+=(s,e)=>{
   if(e.ChangedButton!=MouseButton.Left)return;
   dragStart=PointToScreen(e.GetPosition(this));dragX=Left;dragY=Top;
   bg.CaptureMouse();e.Handled=true;
  };
  bg.MouseMove+=(s,e)=>{
   if(!bg.IsMouseCaptured)return;
   Point p=PointToScreen(e.GetPosition(this));
   Matrix m=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
   double x=dragX+(p.X-dragStart.X)/m.M11,y=dragY+(p.Y-dragStart.Y)/m.M22;
   Left=Math.Max(Area.Left,Math.Min(Area.Right-Width,x));
   Top=Math.Max(Area.Top,Math.Min(Area.Bottom-Height,y));
   model.Position=Math.Max(0,Math.Min(1,(Left-Area.Left)/Math.Max(1,Area.Width-Width)));
   model.Drop=Top-Area.Top;
  };
  bg.MouseLeftButtonUp+=(s,e)=>{
   if(!bg.IsMouseCaptured)return;
   bg.ReleaseMouseCapture();e.Handled=true;Change();
  };
  Meters(bar);var controls=Put(bar,new Canvas{Width=458,Height=39},315,0);
  if(model.Fold){
   Btn(controls,"展开 ﹀",78,7,67,light,"展开便签",Fold,13);return;
  }
  Box(controls,83,12,1,17,"#617779",0);
  Btn(controls,"＋ 新笺",90,7,65,light,"挂一张新笺  Ctrl+N",Add,13);
  Btn(controls,"‹",160,6,28,light,"上一页",()=>{if(model.Page>0){model.Page--;Change();Draw();}},20);
  Label(controls,(model.Page+1)+" / "+pages,191,12,12,light);
  Btn(controls,"›",232,6,28,light,"下一页",()=>{if(model.Page+1<pages){model.Page++;Change();Draw();}},20);
  status=Label(controls,dirty?"保存中":"已保存",268,13,11,"#B5DACD");
  Btn(controls,"收起",315,7,46,light,"收起到顶部  Esc",Fold,13);
  Btn(controls,"×",366,6,30,light,"保存并退出",Close,18);
  Btn(controls,"退出",402,7,46,light,"保存并退出程序",Close,13);
 }
 void Card(Paper n,int j,double x,double y){
  int c=n.Color;
  var card=Put(stage,new Canvas{Width=222,Height=209},x,y+9);
  var sheet=Box(card,0,0,222,207,paper[c],5);sheet.Effect=Shade(4);
  Box(card,0,0,222,8,"#15FFFFFF",4);
  Label(card,"NO. "+(j+1).ToString("00"),14,14,11,ink).FontWeight=FontWeights.SemiBold;
  Btn(card,"×",184,7,28,ink,"摘掉这张便签",()=>{
   if(n.Body.Length>0 && MessageBox.Show(this,"确定删除第 "+(j+1)+" 张便签？","摘下便签",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   model.Notes.Remove(n);if(model.Notes.Count==0)model.Notes.Add(new Paper());
   Change();Draw();
  },17);
  Box(card,13,37,196,1,"#24253F40",0);
  var hint=Label(card,"写点什么…",16,49,16,"#84665555");
  var t=Put(card,new TextBox{Text=n.Body,Background=Brushes.Transparent,Foreground=B(ink),FontSize=16,
   BorderThickness=new Thickness(0),Padding=new Thickness(0,3,0,0),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
   Width=196,Height=119,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=50000},13,44);
  TextBlock.SetLineHeight(t,24); editors.Add(t);
  hint.Visibility=t.Text.Length==0?Visibility.Visible:Visibility.Hidden;
  t.TextChanged+=(s,e)=>{n.Body=t.Text;hint.Visibility=t.Text.Length==0?Visibility.Visible:Visibility.Hidden;Change();};
  if(n.Done){t.TextDecorations=TextDecorations.Strikethrough;t.Opacity=.62;}
  Btn(card,n.Done?"✓  已完成":"○  完成",8,171,74,ink,"切换完成状态",()=>{n.Done=!n.Done;Change();Draw();},13);
  for(int i=0;i<5;i++){
   int k=i;
   var sw=Btn(card,"",100+21*i,171,21,ink,"换成"+new[]{"杏黄","薄荷","蜜桃","晴蓝","丁香"}[i],()=>{n.Color=k;Change();Draw();});
   sw.Child=new Border{Width=14,Height=14,Background=B(clips[i]),CornerRadius=new CornerRadius(8),BorderBrush=B(ink),BorderThickness=new Thickness(i==c?2:0)};
  }
  var peg=Put(card,new Canvas{Width=17,Height=42,RenderTransform=new RotateTransform(j%2==0?-9:8,8,20),Effect=Shade(2)},102,-24);
  Box(peg,0,0,17,42,clips[c],4);Box(peg,3,2,3,36,"#40FFFFFF",2);
  Box(peg,0,15,17,5,"#55000000",1);Box(peg,4,13,9,9,"#FCE6BD",6);Box(peg,6,15,5,5,ink,4);
 }
 [STAThread] static int Main(string[] args){
  bool test=args.Length==1 && args[0]=="--test";
  if(test)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","meter-test.xml");
  bool first;
  using(var mutex=new Mutex(true,test?"LiangJian.Test":"LiangJian.Local.1",out first)){
   if(!first)return 0;
   try{
    var app=new Application();var r=new Rack();
    r.StartMeters();
    if(!test)return app.Run(r);
    r.model=new Shelf();for(int i=0;i<3;i++)r.model.Notes.Add(new Paper{Color=i});r.Draw();r.Show();r.editors[0].Text="周五前整理拍摄清单\r\n带上备用电池";r.Add();
    r.editors[0].Text="第四张";r.Fold();if(Math.Abs(r.Width-489)>1)throw new Exception("fold "+r.Width);
    r.Fold();if(!r.Save() || Read().Notes[3].Body!="第四张" || !Read().Notes[0].Body.Contains("备用电池"))throw new Exception("save");
    var frame=new DispatcherFrame();
    var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2500)};
    wait.Tick+=(s,e)=>{wait.Stop();frame.Continue=false;};wait.Start();Dispatcher.PushFrame(frame);
    if(r.cpu<0 || r.ram<0)throw new Exception("metrics");
    r.model=Read();r.model.Page=0;r.Draw();r.UpdateLayout();
    var bmp=new RenderTargetBitmap((int)r.Width,(int)r.Height,96,96,PixelFormats.Pbgra32);bmp.Render(r.stage);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var f=File.Create(Path.Combine(Path.GetDirectoryName(file),"preview.png")))png.Save(f);
    r.Fold();r.UpdateLayout();
    var small=new RenderTargetBitmap((int)r.Width,(int)r.Height,96,96,PixelFormats.Pbgra32);small.Render(r.stage);
    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(small));
    using(var f=File.Create(Path.Combine(Path.GetDirectoryName(file),"fold.png")))enc.Save(f);
    r.Close();return 0;
   }catch(Exception err){
    if(test)File.WriteAllText(file+".error",err.ToString());
    else MessageBox.Show("无法打开晾笺，原文件已保留。\n"+err.Message,"晾笺");
    return 1;
   }
  }
 }
}


