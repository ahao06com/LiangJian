using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Interop;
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
public class Paper { public string Body=""; public string Source=""; public string Media=""; public int Color; public bool Done; public long DueTicks; public long Pin; public int Sound; }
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
 const double FoldWidth=489,OpenWidth=1013;
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
 TextBlock status;
 bool dirty;
 int count;
 List<TextBox> editors=new List<TextBox>();
 // ---- 一键挂起 / 链接回溯 ----
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint mods,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);
 const uint WM_HOTKEY=0x0312; const int HotkeyId=0x4C4A;
 static bool testing;
 static readonly Regex UrlRx=new Regex(@"https?://[^\s<>""'，。；：！？、（）()【】\[\]《》]+",RegexOptions.Compiled);
 bool hotkey; IntPtr hotkeyWnd; HwndSource hotkeyHook; string opened;
 static string clipErr="";
 DispatcherTimer flash=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2000)};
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
  if(!testing)StartReminders();
  Closing+=(s,e)=>{if(!Save())e.Cancel=true;};
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){Fold();e.Handled=true;}
   if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;FindNotes();return;}
   if(e.Key==Key.D && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;OpenZones();return;}
   if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;OpenSorter();return;}
   if(e.Key==Key.N && Keyboard.Modifiers==ModifierKeys.Control){Add();e.Handled=true;}
  };
  SourceInitialized+=(s,e)=>{
   hotkeyWnd=new WindowInteropHelper(this).Handle;
   hotkeyHook=HwndSource.FromHwnd(hotkeyWnd);
   if(hotkeyHook!=null)hotkeyHook.AddHook(HotkeyProc);
   hotkey=RegisterHotKey(hotkeyWnd,HotkeyId,0x0001|0x0002|0x4000,0x48);
  };
  Closed+=(s,e)=>{Chime.Stop();if(hotkey){UnregisterHotKey(hotkeyWnd,HotkeyId);hotkey=false;}if(hotkeyHook!=null)hotkeyHook.RemoveHook(HotkeyProc);};
  flash.Tick+=(s,e)=>{flash.Stop();if(status!=null)status.Text=dirty?"保存中":"已保存";};
  SystemParameters.StaticPropertyChanged+=(s,e)=>{if(e.PropertyName=="WorkArea")Draw();};
  Draw();
 }
 IntPtr HotkeyProc(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
  if(msg==WM_HOTKEY && wParam.ToInt32()==HotkeyId){handled=true;HangClipboard();}
  return IntPtr.Zero;
 }
 static string ClipRead(out string html){
  html="";
  for(int attempt=0;attempt<3;attempt++){
   try{
    var data=System.Windows.Forms.Clipboard.GetDataObject();
    if(data==null)continue;
    string text="";
    if(data.GetDataPresent("UnicodeText"))text=(data.GetData("UnicodeText") as string)??"";
    if(text.Length==0 && data.GetDataPresent("Text"))text=(data.GetData("Text") as string)??"";
    if(data.GetDataPresent("HTML Format")){
     object h=data.GetData("HTML Format");
     if(h is string)html=(string)h;
     else if(h is MemoryStream)html=new StreamReader((Stream)h,Encoding.UTF8).ReadToEnd();
     else if(h is byte[])html=Encoding.UTF8.GetString((byte[])h);
    }
    return text;
   }catch(Exception ex){clipErr=ex.GetType().Name+": "+ex.Message;Thread.Sleep(80);}
  }
  return "";
 }
 static string ClipText(out string source){
  source="";string html="";
  string text=ClipRead(out html);
  if(html.Length>0){var m=Regex.Match(html,"(?im)^SourceURL:\\s*(\\S+)");if(m.Success)source=m.Groups[1].Value;}
  if(source.Length==0 && Regex.IsMatch(text.Trim(),@"^https?://\S+$"))source=text.Trim();
  return text;
 }
 static string CleanSource(string s){
  s=(s??"").Trim();
  if(s.Length>2000 || s.IndexOf(' ')>0 || s.IndexOf('\n')>=0)return "";
  return s.StartsWith("http://")||s.StartsWith("https://")?s:"";
 }
 static string FirstUrl(string body){
  if(string.IsNullOrEmpty(body))return "";
  var m=UrlRx.Match(body);
  return m.Success?m.Value:"";
 }
 void HangText(string text,string source){
  text=(text??"").Trim();
  if(text.Length==0)return;
  if(text.Length>2000)text=text.Substring(0,2000).TrimEnd()+"…";
  model.Fold=false;
  model.Notes.Add(new Paper{Color=model.Notes.Count%paper.Length,Body=text,Source=CleanSource(source)});
  model.Page=(model.Notes.Count-1)/Math.Max(1,count);
  Change();Draw();
 }
void HangClipboard(){
  string source;string text=ClipText(out source);
  if(string.IsNullOrWhiteSpace(text)){
   if(HangClipboardMedia())return;
   if(status!=null){status.Text="剪贴板里没有文字或图片";flash.Stop();flash.Start();}
   return;
  }
  HangText(text,source);
}
 void OpenLink(string url){
  url=(url??"").Trim().TrimEnd('.',',',';',':','!');
  if(!(url.StartsWith("http://")||url.StartsWith("https://")))return;
  opened=url;
  if(testing)return;
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
  catch(Exception err){MessageBox.Show(this,"无法打开链接：\n"+url+"\n"+err.Message,"晾笺");}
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
  Width=model.Fold?FoldWidth:OpenWidth;Height=model.Fold?49:302;Locate();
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
   var ordered=Ordered();
   for(int i=0;i<count;i++){
    int j=model.Page*count+i;if(j>=model.Notes.Count)break;
    double x=(w-count*242)/2+i*242+10;
    double f=(x+111-12)/(w-24);
    Card(ordered[j],j,x,47+64*f*(1-f));
   }
  }
  var bar=new Canvas{Width=Width-20,Height=39};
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
  Meters(bar);
  if(model.Fold){
   sorterButton=null;
   var folded=Put(bar,new Canvas{Width=154,Height=39},315,0);
   Btn(folded,"展开 ﹀",85,7,64,light,"展开便签和顶栏工具",Fold,13);return;
  }
  sorterButton=Btn(bar,"文件整理",400,7,68,light,"预览、整理或撤销文件移动  Ctrl+O",OpenSorter,13);
  UpdateSorterButton();
  Box(bar,470,12,1,17,"#617779",0);
  Btn(bar,"桌面分区",473,7,66,light,"按用途查找桌面快捷方式  Ctrl+D",OpenZones,13);
  Box(bar,540,12,1,17,"#617779",0);
  var controls=Put(bar,new Canvas{Width=532,Height=39},457,0);
  Btn(controls,"＋ 新笺",85,7,54,light,"挂一张新笺  Ctrl+N",Add,13);
  Btn(controls,"粘贴挂起",139,7,58,light,"把剪贴板里的文字或图片挂成新便签  全局热键 Ctrl+Alt+H",HangClipboard,12);
  Btn(controls,"＋ 媒体",197,7,56,light,"选一张图片或视频挂成新便签；也可右键便签添加，或把文件拖到便签上",PickMediaNew,12);
  Btn(controls,"搜索",255,7,44,light,"搜索全部便签  Ctrl+F",FindNotes,12);
  Btn(controls,"‹",299,6,22,light,"上一页",()=>{if(model.Page>0){model.Page--;Change();Draw();}},20);
  Label(controls,(model.Page+1)+" / "+pages,323,12,11,light);
  Btn(controls,"›",363,6,22,light,"下一页",()=>{if(model.Page+1<pages){model.Page++;Change();Draw();}},20);
  status=Label(controls,dirty?"保存中":"已保存",387,13,11,"#B5DACD");
  Btn(controls,"收起",429,7,46,light,"收起到顶部  Esc",Fold,13);
  Btn(controls,"退出",480,7,46,light,"保存并退出程序",Close,13);
}
 void Card(Paper n,int j,double x,double y){
  int c=n.Color;
  var card=Put(stage,new Canvas{Width=222,Height=209},x,y+9);
  card.ContextMenu=BuildCardMenu(n);
  card.AllowDrop=true;
  card.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  card.Drop+=(s,e)=>{
   var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(files!=null && files.Length>0){e.Handled=true;AttachFirstMedia(n,files);}
  };
  var sheet=Box(card,0,0,222,207,paper[c],5);sheet.Effect=Shade(4);
  Box(card,0,0,222,8,"#15FFFFFF",4);
  ReminderButton(card,n);
  if(string.IsNullOrEmpty(n.Source))Label(card,"NO. "+(j+1).ToString("00"),14,14,11,ink).FontWeight=FontWeights.SemiBold;
  if(!string.IsNullOrEmpty(n.Source)){
   string host;
   try{host=new Uri(n.Source).Host;}catch{host="来源";}
   if(host.StartsWith("www."))host=host.Substring(4);
   if(host.Length>15)host=host.Substring(0,14)+"…";
   var chip=Btn(card,"↗ "+host,8,8,88,ink,"来源："+n.Source+"\n点一下在浏览器里打开（回溯到原文）",()=>OpenLink(n.Source),11);
   ((TextBlock)chip.Child).TextTrimming=TextTrimming.CharacterEllipsis;
   chip.Background=B("#18253F40");
  }
  Btn(card,"×",184,7,28,ink,"摘掉这张便签",()=>{
   if((n.Body.Length>0 || n.DueTicks!=0) && MessageBox.Show(this,"确定删除第 "+(j+1)+" 张便签？","摘下便签",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   CancelNotice(n);
   RemoveMediaFile(n);
   model.Notes.Remove(n);if(model.Notes.Count==0)model.Notes.Add(new Paper());
   Change();Draw();
  },17);
  Box(card,13,37,196,1,"#24253F40",0);
  string mediaPath=ResolveMedia(n);
  bool hasMedia=mediaPath!=null;
  double textW=hasMedia?95:196;
  if(hasMedia)MediaThumb(card,n,mediaPath,115,44,95,119);
  var hint=Label(card,"写点什么…",15,49,hasMedia?14:16,"#84665555");
  var t=Put(card,new TextBox{Text=n.Body,Background=Brushes.Transparent,Foreground=B(ink),FontSize=16,
   BorderThickness=new Thickness(0),Padding=new Thickness(0,3,0,0),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
   Width=textW,Height=119,AllowDrop=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=50000},13,44);
  TextBlock.SetLineHeight(t,24); editors.Add(t);
  t.ContextMenu=BuildTextMenu(t,n);
  t.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.V && (Keyboard.Modifiers&ModifierKeys.Control)!=0 && ClipboardImageOnly()){
    e.Handled=true;PasteClipboardMedia(n);
   }
  };
  hint.Visibility=t.Text.Length==0?Visibility.Visible:Visibility.Hidden;
  t.TextChanged+=(s,e)=>{n.Body=t.Text;hint.Visibility=t.Text.Length==0?Visibility.Visible:Visibility.Hidden;Change();};
  if(FirstUrl(n.Body).Length>0){
   t.ToolTip="按住 Ctrl 点击文字里的链接即可打开";
   t.PreviewMouseLeftButtonUp+=(s,e)=>{
    if((Keyboard.Modifiers&ModifierKeys.Control)==0)return;
    int at=t.CaretIndex;
    foreach(Match m in UrlRx.Matches(t.Text))if(at>=m.Index && at<=m.Index+m.Length){OpenLink(m.Value);e.Handled=true;break;}
   };
  }
  if(n.Done){t.TextDecorations=TextDecorations.Strikethrough;t.Opacity=.62;}
  Btn(card,n.Done?"✓ 完成":"○ 完成",4,171,56,ink,"完成后取消提醒",()=>{n.Done=!n.Done;CancelNotice(n);Change();Draw();},12);
  Btn(card,n.Pin>0?"已置顶":"↑ 置顶",60,171,57,n.Pin>0?"#8C3E17":ink,n.Pin>0?"取消置顶":"移到第一张",()=>TogglePin(n),12);
  for(int i=0;i<5;i++){
   int k=i;
   var sw=Btn(card,"",118+19*i,171,19,ink,"换成"+new[]{"杏黄","薄荷","蜜桃","晴蓝","丁香"}[i],()=>{n.Color=k;Change();Draw();});
   sw.Child=new Border{Width=14,Height=14,Background=B(clips[i]),CornerRadius=new CornerRadius(8),BorderBrush=B(ink),BorderThickness=new Thickness(i==c?2:0)};
  }
  var peg=Put(card,new Canvas{Width=17,Height=42,RenderTransform=new RotateTransform(j%2==0?-9:8,8,20),Effect=Shade(2)},102,-24);
  Box(peg,0,0,17,42,clips[c],4);Box(peg,3,2,3,36,"#40FFFFFF",2);
  Box(peg,0,15,17,5,"#55000000",1);Box(peg,4,13,9,9,"#FCE6BD",6);Box(peg,6,15,5,5,ink,4);
 }
 [STAThread] static int Main(string[] args){
  bool heatTest=args.Length==1 && args[0]=="--test-heat";
  bool reminderTest=args.Length==1 && args[0]=="--test-reminder";
  bool findTest=args.Length==1 && args[0]=="--test-find";
  bool sorterTest=args.Length==1 && args[0]=="--test-sorter";
  bool startSorter=args.Length==1 && args[0]=="--sorter";
  bool zoneTest=args.Length==1 && args[0]=="--test-zones";
  bool mediaTest=args.Length==1 && args[0]=="--test-media";
  bool test=zoneTest || sorterTest || findTest || heatTest || reminderTest || mediaTest || (args.Length==1 && args[0]=="--test");
  testing=test;
  Chime.Muted=test;
  if(test)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","meter-test.xml");
  if(zoneTest)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","zones-test.xml");
  if(findTest)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","find-test.xml");
  if(reminderTest)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","reminder-test.xml");
  if(sorterTest)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","sorter-test.xml");
  if(mediaTest)file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data","media-test.xml");
  bool first;
  using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,test?null:"LiangJian.OpenSorter.1"))
  using(var mutex=new Mutex(true,test?"LiangJian.Test":"LiangJian.Local.1",out first)){
   if(!first){if(startSorter)wake.Set();return test?2:0;}
   try{
    if(test)Directory.CreateDirectory(Path.GetDirectoryName(file));
    var app=new Application();var r=new Rack();
    if(zoneTest){r.TestZones();return 0;}
    if(mediaTest){r.TestMedia();return 0;}
    if(sorterTest){r.TestSorter();return 0;}
    if(findTest){r.TestFind();return 0;}
    if(reminderTest){r.TestReminders();return 0;}
    if(heatTest){r.TestHeat();return 0;}
    r.StartMeters();
    if(!test && args.Length==1 && args[0]=="--measure")r.Loaded+=(s,e)=>r.Enable();
    if(!test){
     app.ShutdownMode=ShutdownMode.OnMainWindowClose;
     if(args.Length==1 && args[0]=="--zones")r.Loaded+=(s,e)=>r.OpenZones();
     if(startSorter)r.Loaded+=(s,e)=>r.OpenSorter();
     var listener=ThreadPool.RegisterWaitForSingleObject(wake,(s,t)=>{
      if(!r.Dispatcher.HasShutdownStarted)r.Dispatcher.BeginInvoke(new Action(r.OpenSorter));
     },null,Timeout.Infinite,false);
     try{return app.Run(r);}finally{listener.Unregister(null);}
    }
    r.model=new Shelf();for(int i=0;i<3;i++)r.model.Notes.Add(new Paper{Color=i});r.Draw();r.Show();r.editors[0].Text="周五前整理拍摄清单\r\n带上备用电池";r.Add();
    r.editors[0].Text="第四张";r.Fold();if(Math.Abs(r.Width-FoldWidth)>1)throw new Exception("fold "+r.Width);
    r.Fold();if(!r.Save() || Read().Notes[3].Body!="第四张" || !Read().Notes[0].Body.Contains("备用电池"))throw new Exception("save");
    if(!r.hotkey)throw new Exception("hotkey Ctrl+Alt+H");
    if(Rack.CleanSource("javascript:alert(1)")!="" || Rack.CleanSource("https://a.example/x y")!="" || Rack.CleanSource("https://a.example/x")!="https://a.example/x")throw new Exception("source filter");
    if(Rack.FirstUrl("参考 https://example.com/a。后面")!="https://example.com/a")throw new Exception("url regex");
    r.OpenLink("https://example.com/open");if(r.opened!="https://example.com/open")throw new Exception("open");
    string oldClip=null;bool hadClip=false;
    try{if(System.Windows.Forms.Clipboard.ContainsText()){oldClip=System.Windows.Forms.Clipboard.GetText();hadClip=true;}}catch(Exception){}
    try{
     System.Windows.Forms.Clipboard.SetText("摘录：截图里那段话");
     r.HangClipboard();
     System.Windows.Forms.Clipboard.SetText("https://example.com/post?id=7");
     r.HangClipboard();
    }catch(Exception){}
    finally{try{if(hadClip)System.Windows.Forms.Clipboard.SetText(oldClip);}catch(Exception){}}
    bool viaClip=r.model.Notes.Count==6;
    if(viaClip){
     // 网页复制：HTML 剪贴板里的 SourceURL 应记作来源
     string fake="Version:0.9\r\nStartHTML:0000000105\r\nEndHTML:0000000220\r\nStartFragment:0000000141\r\nEndFragment:0000000180\r\nSourceURL:https://example.org/page\r\n<html><body><!--StartFragment-->网页正文摘录<!--EndFragment--></body></html>";
     var dobj=new System.Windows.Forms.DataObject();
     dobj.SetData("UnicodeText","网页正文摘录");
     dobj.SetData("HTML Format",fake);
     System.Windows.Forms.Clipboard.SetDataObject(dobj,true);
     r.HangClipboard();
     var web=r.model.Notes[r.model.Notes.Count-1];
     if(web.Body!="网页正文摘录" || web.Source!="https://example.org/page")throw new Exception("web source: "+web.Source);
     try{if(hadClip)System.Windows.Forms.Clipboard.SetText(oldClip);}catch(Exception){}
    }
    if(!viaClip && r.model.Notes.Count==4){
     r.HangText("摘录：截图里那段话","");
     r.HangText("https://example.com/post?id=7","https://example.com/post?id=7");
    }
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(file),"hang-via.txt"),viaClip?"clipboard":"fallback | "+clipErr);
    var hung=r.model.Notes;
    if(hung.Count<6 || hung[4].Body!="摘录：截图里那段话" || hung[4].Source!="" || hung[5].Body!="https://example.com/post?id=7" || hung[5].Source!="https://example.com/post?id=7")throw new Exception("hang "+hung.Count+" src="+(hung.Count>5?hung[5].Source:"?"));
    if(!r.Save())throw new Exception("save hang");
    var saved=Read();
    if(saved.Notes[5].Source!="https://example.com/post?id=7")throw new Exception("persist source");
    var frame=new DispatcherFrame();
    var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2500)};
    wait.Tick+=(s,e)=>{wait.Stop();frame.Continue=false;};wait.Start();Dispatcher.PushFrame(frame);
    if(r.cpu<0 || r.ram<0)throw new Exception("metrics");
    r.model=Read();r.model.Page=0;
    r.model.Notes[0].Source="https://example.com/article";r.model.Notes[0].Body="周三前对完拍摄清单\r\n参考 https://example.com/article";
    r.model.Notes[1].Source="https://example.org/guide";
    r.model.Notes[2].Body="摘录：挂衣绳便签的原型\r\nhttps://example.com/post?id=7";
    r.Draw();r.UpdateLayout();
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


