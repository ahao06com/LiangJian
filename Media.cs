using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path=System.IO.Path;

partial class Rack {
 // ---- 便签图片 / 视频 ----
 const string ImgPattern="*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.ico";
 const string VidPattern="*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv;*.webm;*.flv;*.mpg;*.mpeg;*.ts";
 static readonly string[] VideoExts={".mp4",".m4v",".wmv",".avi",".mov",".mkv",".webm",".flv",".mpg",".mpeg",".ts",".3gp"};
 const long MaxImageBytes=50L*1024*1024, MaxVideoBytes=500L*1024*1024;
 Dictionary<string,ImageSource> thumbCache=new Dictionary<string,ImageSource>();
 Window mediaWindow;

 string MediaDir{get{return Path.Combine(Path.GetDirectoryName(file),"media");}}
 static bool IsVideoExt(string ext){return Array.IndexOf(VideoExts,ext)>=0;}
 static bool IsImageExt(string ext){
  switch(ext){
   case ".png":case ".jpg":case ".jpeg":case ".gif":case ".bmp":case ".tif":case ".tiff":case ".webp":case ".ico":case ".jfif":return true;
  }
  return false;
 }
 bool IsVideoFile(string path){return IsVideoExt(Path.GetExtension(path).ToLowerInvariant());}
 string ResolveMedia(Paper n){
  string f=(n.Media??"").Trim();
  if(f.Length==0 || f!=Path.GetFileName(f))return null;
  string p=Path.Combine(MediaDir,f);
  return File.Exists(p)?p:null;
 }
 static string NewMediaName(string ext){
  return "m"+DateTime.Now.ToString("yyyyMMddHHmmssfff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+ext;
 }
 void Notify(string msg){
  if(testing)return;
  if(status!=null){status.Text=msg;flash.Stop();flash.Start();}
  else MessageBox.Show(this,msg,"晾笺");
 }
 void Failed(string msg){
  if(testing)return;
  MessageBox.Show(this,msg,"晾笺");
 }
 void RemoveMediaFile(Paper n){
  string f=(n.Media??"").Trim();
  if(f.Length>0 && f==Path.GetFileName(f)){
   string old=Path.Combine(MediaDir,f);
   try{if(File.Exists(old))File.Delete(old);}catch(Exception){}
   thumbCache.Remove(old);
  }
  n.Media="";
 }
 bool AttachMedia(Paper n,string src,bool repaint){
  try{
   if(string.IsNullOrEmpty(src) || !File.Exists(src)){Failed("找不到这个文件：\n"+src);return false;}
   string ext=Path.GetExtension(src).ToLowerInvariant();
   bool video=IsVideoExt(ext);
   if(!video && !IsImageExt(ext)){Failed("只支持图片或视频文件：\n"+Path.GetFileName(src));return false;}
   long max=video?MaxVideoBytes:MaxImageBytes;
   if(new FileInfo(src).Length>max){Failed((video?"视频超过 500 MB":"图片超过 50 MB")+"，未添加。\n可以先用其它工具压缩后再试。");return false;}
   Directory.CreateDirectory(MediaDir);
   string name=NewMediaName(ext);
   string dst=Path.Combine(MediaDir,name);
   File.Copy(src,dst,true);
   RemoveMediaFile(n);
   n.Media=name;
   Change();
   if(repaint)Draw();
   return true;
  }catch(Exception err){
   Failed("添加失败："+err.Message);
   return false;
  }
 }
 void AttachFirstMedia(Paper n,string[] files){
  for(int i=0;i<files.Length;i++){
   string f=files[i];
   if(string.IsNullOrEmpty(f) || !File.Exists(f))continue;
   string ext=Path.GetExtension(f).ToLowerInvariant();
   if(IsImageExt(ext) || IsVideoExt(ext)){AttachMedia(n,f,true);return;}
  }
  Notify("只支持图片或视频文件");
 }
 void RemoveMedia(Paper n,bool repaint){
  RemoveMediaFile(n);Change();
  if(repaint)Draw();
 }

 // ---- 选择、粘贴、拖入 ----
 void PickMedia(Paper n,bool videoOnly){
  var dlg=new System.Windows.Forms.OpenFileDialog();
  dlg.Title=videoOnly?"选择视频":"选择图片";
  dlg.Filter=videoOnly?("视频文件|"+VidPattern+"|所有文件|*.*"):("图片文件|"+ImgPattern+"|所有文件|*.*");
  if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.FileName))AttachMedia(n,dlg.FileName,true);
 }
 void PickMediaNew(){
  var dlg=new System.Windows.Forms.OpenFileDialog();
  dlg.Title="选择图片或视频";
  dlg.Filter="图片和视频|"+ImgPattern+";"+VidPattern+"|图片|"+ImgPattern+"|视频|"+VidPattern+"|所有文件|*.*";
  if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK || string.IsNullOrEmpty(dlg.FileName))return;
  string src=dlg.FileName;
  string ext=Path.GetExtension(src).ToLowerInvariant();
  if(!IsImageExt(ext) && !IsVideoExt(ext)){Failed("只支持图片或视频文件。");return;}
  var p=new Paper{Color=model.Notes.Count%paper.Length};
  model.Fold=false;
  model.Notes.Add(p);
  if(!AttachMedia(p,src,false)){
   model.Notes.Remove(p);Draw();return;
  }
  count=Math.Max(1,Math.Min(3,(int)((Area.Width-32)/242)));
  model.Page=(model.Notes.Count-1)/count;
  Draw();
 }
 string ClipboardMediaFile(){
  try{
   var data=System.Windows.Forms.Clipboard.GetDataObject();
   if(data!=null && data.GetDataPresent(System.Windows.Forms.DataFormats.FileDrop)){
    var files=data.GetData(System.Windows.Forms.DataFormats.FileDrop) as string[];
    if(files!=null)for(int i=0;i<files.Length;i++){
     string ext=Path.GetExtension(files[i]).ToLowerInvariant();
     if(IsImageExt(ext) || IsVideoExt(ext))return files[i];
    }
   }
  }catch(Exception){}
  return null;
 }
 bool ClipboardHasImage(){
  try{
   if(System.Windows.Forms.Clipboard.ContainsImage())return true;
   return ClipboardMediaFile()!=null;
  }catch(Exception){return false;}
 }
 bool ClipboardImageOnly(){
  try{
   if(System.Windows.Forms.Clipboard.ContainsText())return false;
   if(System.Windows.Forms.Clipboard.ContainsImage() || ClipboardMediaFile()!=null)return true;
  }catch(Exception){}
  return false;
 }
 void PasteClipboardMedia(Paper n){
  string f=ClipboardMediaFile();
  if(f!=null){AttachMedia(n,f,true);return;}
  try{
   if(System.Windows.Forms.Clipboard.ContainsImage()){
    var img=System.Windows.Forms.Clipboard.GetImage();
    if(img!=null){
     Directory.CreateDirectory(MediaDir);
     string name=NewMediaName(".png");
     img.Save(Path.Combine(MediaDir,name),System.Drawing.Imaging.ImageFormat.Png);
     img.Dispose();
     RemoveMediaFile(n);
     n.Media=name;Change();Draw();return;
    }
   }
  }catch(Exception err){Failed("无法粘贴图片："+err.Message);return;}
  Notify("剪贴板里没有图片");
 }
 bool HangClipboardMedia(){
  try{
   string f=ClipboardMediaFile();
   if(f!=null){
    var p0=new Paper{Color=model.Notes.Count%paper.Length};
    model.Notes.Add(p0);
    if(AttachMedia(p0,f,false)){FinishHangMedia();return true;}
    model.Notes.Remove(p0);
    return false;
   }
   if(System.Windows.Forms.Clipboard.ContainsImage()){
    var img=System.Windows.Forms.Clipboard.GetImage();
    if(img!=null){
     Directory.CreateDirectory(MediaDir);
     string name=NewMediaName(".png");
     img.Save(Path.Combine(MediaDir,name),System.Drawing.Imaging.ImageFormat.Png);
     img.Dispose();
     model.Fold=false;
     model.Notes.Add(new Paper{Color=model.Notes.Count%paper.Length,Media=name});
     FinishHangMedia();
     return true;
    }
   }
  }catch(Exception err){clipErr=err.Message;}
  return false;
 }
 void FinishHangMedia(){
  model.Fold=false;
  count=Math.Max(1,Math.Min(3,(int)((Area.Width-32)/242)));
  model.Page=(model.Notes.Count-1)/count;
  Change();Draw();
 }

 // ---- 缩略图 ----
 static BitmapSource LoadImage(string path,int decodeWidth){
  var bi=new BitmapImage();
  bi.BeginInit();
  bi.CacheOption=BitmapCacheOption.OnLoad;
  bi.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
  if(decodeWidth>0)bi.DecodePixelWidth=decodeWidth;
  bi.UriSource=new Uri(path,UriKind.Absolute);
  bi.EndInit();
  bi.Freeze();
  return bi;
 }
 ImageSource LoadThumb(string path,bool video){
  if(thumbCache.ContainsKey(path))return thumbCache[path];
  ImageSource src=null;
  if(video)src=VideoThumb(path);
  else{
   try{src=LoadImage(path,220);}catch(Exception){src=null;}
  }
  thumbCache[path]=src;
  return src;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct SIZE{public int cx;public int cy;public SIZE(int x,int y){cx=x;cy=y;}}
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItemImageFactory{
  [PreserveSig] int GetImage(SIZE size,int flags,out IntPtr phbm);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern int SHCreateItemFromParsingName(string path,IntPtr pbc,ref Guid riid,[MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
 static ImageSource VideoThumb(string path){
  try{
   Guid iid=new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
   IShellItemImageFactory factory;
   if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out factory)!=0 || factory==null)return null;
   try{
    IntPtr hbm;
    int hr=factory.GetImage(new SIZE(240,240),0x08,out hbm);
    if(hr!=0 || hbm==IntPtr.Zero)hr=factory.GetImage(new SIZE(240,240),0x00,out hbm);
    if(hr!=0 || hbm==IntPtr.Zero)return null;
    try{
     var src=Imaging.CreateBitmapSourceFromHBitmap(hbm,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
     src.Freeze();
     return src;
    }finally{DeleteObject(hbm);}
   }finally{Marshal.ReleaseComObject(factory);}
  }catch(Exception){return null;}
 }
 void MediaThumb(Canvas card,Paper n,string path,double x,double y,double w,double h){
  bool video=IsVideoFile(path);
  var box=new Border{Width=w,Height=h,CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(1),BorderBrush=B("#33253F40"),Background=B("#EFE5D2"),Cursor=Cursors.Hand,ClipToBounds=true};
  box.ToolTip=video?"点击播放视频\n右键可移除或更换":"点击查看大图\n右键可移除或更换";
  ImageSource src=LoadThumb(path,video);
  if(src!=null){
   box.Background=new ImageBrush(src){Stretch=Stretch.Uniform};
  }else{
   var fb=new Canvas{Width=w,Height=h};
   if(video){
    var circle=new Ellipse{Width=34,Height=34,Stroke=B("#CCFFFFFF"),StrokeThickness=2,Fill=B("#B0203D40")};
    Canvas.SetLeft(circle,(w-34)/2);Canvas.SetTop(circle,(h-46)/2);fb.Children.Add(circle);
    var tri=new Polygon{Points=new PointCollection(new[]{new Point(14,10),new Point(24,17),new Point(14,24)}),Fill=B("#FFFFFF")};
    Canvas.SetLeft(tri,w/2-6);Canvas.SetTop(tri,h/2-7);fb.Children.Add(tri);
    var tag=new TextBlock{Text=Path.GetExtension(path).TrimStart('.').ToUpperInvariant(),FontSize=10,Foreground=B("#66503C"),Width=w,TextAlignment=TextAlignment.Center};
    Canvas.SetTop(tag,h/2+18);fb.Children.Add(tag);
   }else{
    var tag=new TextBlock{Text="图片\n"+Path.GetExtension(path).TrimStart('.').ToUpperInvariant(),FontSize=12,Foreground=B("#66503C"),Width=w,TextAlignment=TextAlignment.Center,LineHeight=18};
    Canvas.SetTop(tag,h/2-18);fb.Children.Add(tag);
   }
   box.Child=fb;
  }
  box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;OpenMediaViewer(n);};
  Put(card,box,x,y);
  if(video && src!=null){
   var play=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(17),Background=B("#B0203D40"),BorderBrush=B("#CCFFFFFF"),BorderThickness=new Thickness(1.5),IsHitTestVisible=false};
   play.Child=new Polygon{Points=new PointCollection(new[]{new Point(13,10),new Point(24,17),new Point(13,24)}),Fill=B("#FFFFFF")};
   Put(card,play,x+(w-34)/2,y+(h-34)/2);
  }
  var del=Btn(card,"×",x+w-23,y+3,21,"#FFFFFF","移除这张便签上的"+(video?"视频":"图片"),()=>{
   if(MessageBox.Show(this,"移除这张便签上的"+(video?"视频":"图片")+"？","晾笺",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   RemoveMedia(n,true);
  },12);
  del.Background=B("#991F2E2E");
 }

 // ---- 右键菜单 ----
 static MenuItem MenuEntry(string header,Action click){
  var mi=new MenuItem{Header=header};
  mi.Click+=(s,e)=>click();
  return mi;
 }
 void AddMediaItems(ItemCollection items,Paper n){
  items.Add(MenuEntry("添加图片…",()=>PickMedia(n,false)));
  items.Add(MenuEntry("添加视频…",()=>PickMedia(n,true)));
  var paste=MenuEntry("粘贴剪贴板图片",()=>PasteClipboardMedia(n));
  paste.IsEnabled=ClipboardHasImage();
  items.Add(paste);
  if(ResolveMedia(n)!=null){
   items.Add(new Separator());
   items.Add(MenuEntry("查看 / 播放",()=>OpenMediaViewer(n)));
   items.Add(MenuEntry("移除图片或视频",()=>RemoveMedia(n,true)));
  }
 }
 ContextMenu BuildCardMenu(Paper n){
  var cm=new ContextMenu();
  AddMediaItems(cm.Items,n);
  return cm;
 }
 ContextMenu BuildTextMenu(TextBox t,Paper n){
  var cm=new ContextMenu();
  cm.Items.Add(new MenuItem{Header="剪切",Command=ApplicationCommands.Cut,CommandTarget=t});
  cm.Items.Add(new MenuItem{Header="复制",Command=ApplicationCommands.Copy,CommandTarget=t});
  cm.Items.Add(new MenuItem{Header="粘贴",Command=ApplicationCommands.Paste,CommandTarget=t});
  cm.Items.Add(new Separator());
  AddMediaItems(cm.Items,n);
  cm.PlacementTarget=t;
  return cm;
 }

 // ---- 查看 / 播放窗口 ----
 static Border TextBtn(string text,string tip,Action click,double size=13){
  var b=new Border{Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,0),CornerRadius=new CornerRadius(7),Background=B("#2E5558"),Cursor=Cursors.Hand,ToolTip=tip};
  b.Child=new TextBlock{Text=text,Foreground=B(light),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
  b.MouseEnter+=(s,e)=>b.Background=B("#3D6C70");
  b.MouseLeave+=(s,e)=>b.Background=B("#2E5558");
  b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;click();};
  return b;
 }
 void OpenExternal(string path){
  if(testing)return;
  try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
  catch(Exception err){MessageBox.Show(this,"无法打开：\n"+path+"\n"+err.Message,"晾笺");}
 }
 void OpenMediaViewer(Paper n){
  string path=ResolveMedia(n);
  if(path==null){Notify("媒体文件已丢失");return;}
  bool video=IsVideoFile(path);
  if(mediaWindow!=null){try{mediaWindow.Close();}catch(Exception){}mediaWindow=null;}
  var w=new Window{Title="晾笺 · "+(video?"视频播放":"图片预览"),Width=video?800:860,Height=video?620:660,MinWidth=380,MinHeight=300,
   WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=B("#162A2C"),FontFamily=new FontFamily("Microsoft YaHei UI"),ShowInTaskbar=true};
  mediaWindow=w;
  if(IsVisible)w.Owner=this;
  var root=new DockPanel{LastChildFill=true};
  var bar=new DockPanel{Height=48,Background=B("#203D40")};
  var left=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
  var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0),HorizontalAlignment=HorizontalAlignment.Right};
  var close=TextBtn("关闭","关闭窗口  Esc",()=>w.Close());
  right.Children.Add(close);
  var content=new Grid{Background=B("#162A2C")};
  MediaElement me=null;
  if(video){
   var toggleText=new TextBlock();
   var toggle=new Border{Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,0),CornerRadius=new CornerRadius(7),Background=B("#2E5558"),Cursor=Cursors.Hand,ToolTip="暂停 / 继续"};
   toggle.Child=toggleText;
   toggleText.Text="暂停";toggleText.Foreground=B(light);toggleText.FontSize=13;toggleText.VerticalAlignment=VerticalAlignment.Center;
   toggle.MouseEnter+=(s,e)=>toggle.Background=B("#3D6C70");
   toggle.MouseLeave+=(s,e)=>toggle.Background=B("#2E5558");
   var element=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Stop,Stretch=Stretch.Uniform,Volume=.8};
   element.Source=new Uri(path,UriKind.Absolute);
   me=element;
   var notice=new TextBlock{Text="",Foreground=B("#FFD9C9"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,FontSize=14,Visibility=Visibility.Collapsed,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(24)};
   var playing=false;
   toggle.MouseLeftButtonDown+=(s,e)=>{
    e.Handled=true;
    if(notice.Visibility==Visibility.Visible){return;}
    if(playing){element.Pause();playing=false;toggleText.Text="播放";}
    else{element.Play();playing=true;toggleText.Text="暂停";}
   };
   element.MediaEnded+=(s,e)=>{playing=false;try{element.Position=TimeSpan.Zero;}catch(Exception){}toggleText.Text="重新播放";};
   element.MediaFailed+=(s,e)=>{
    playing=false;toggleText.Text="播放";
    notice.Text="无法在窗口内播放这个视频（编码不受支持或文件已损坏）。\n可以点「系统播放器打开」用电脑上的播放器观看。"+(e.ErrorException!=null?"\n"+e.ErrorException.Message:"");
    notice.Visibility=Visibility.Visible;
    element.Visibility=Visibility.Collapsed;
   };
   element.Loaded+=(s,e)=>{if(notice.Visibility!=Visibility.Visible){try{element.Play();playing=true;toggleText.Text="暂停";}catch(Exception){}}};
   content.Children.Add(element);
   content.Children.Add(notice);
   left.Children.Add(toggle);
   left.Children.Add(TextBtn("从头播放","从头开始播放",()=>{
    if(notice.Visibility==Visibility.Visible)return;
    try{element.Position=TimeSpan.Zero;}catch(Exception){}
    element.Play();playing=true;toggleText.Text="暂停";
   }));
   left.Children.Add(TextBtn("系统播放器打开","用系统默认播放器打开这个文件",()=>OpenExternal(path)));
   w.Closing+=(s,e)=>{try{element.Stop();element.Close();}catch(Exception){}};
   w.Loaded+=(s,e)=>{try{element.Play();playing=true;toggleText.Text="暂停";}catch(Exception){}};
  }else{
   var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   try{
    var img=new Image{Source=LoadImage(path,0),Stretch=Stretch.Uniform,Margin=new Thickness(14),MaxWidth=4000,MaxHeight=4000};
    stack.Children.Add(img);
   }catch(Exception err){
    var fail=new TextBlock{Text="无法显示这张图片（格式不受支持或文件已损坏）。\n可以点「系统播放器打开」用电脑上的看图软件查看。\n"+err.Message,Foreground=B("#FFD9C9"),TextAlignment=TextAlignment.Center,FontSize=14,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(24)};
    stack.Children.Add(fail);
   }
   content.Children.Add(stack);
   left.Children.Add(TextBtn("用默认程序打开","用系统默认看图软件打开这个图片",()=>OpenExternal(path)));
  }
  DockPanel.SetDock(bar,Dock.Top);
  bar.Children.Add(left);
  bar.Children.Add(right);
  root.Children.Add(bar);
  root.Children.Add(content);
  w.Content=root;
  w.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){w.Close();e.Handled=true;}
  };
  w.Closed+=(s,e)=>{if(mediaWindow==w)mediaWindow=null;};
  w.Show();
  w.Activate();
 }

 // ---- 自测 ----
 void TestMedia(){
  ShowActivated=false;Opacity=0;
  model=new Shelf();
  for(int i=0;i<3;i++)model.Notes.Add(new Paper{Color=i});
  string dir=Path.Combine(Path.GetDirectoryName(file),"media-src");
  Directory.CreateDirectory(dir);
  string img1=Path.Combine(dir,"sample.png");
  using(var bmp=new System.Drawing.Bitmap(180,110)){
   using(var g=System.Drawing.Graphics.FromImage(bmp)){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.Clear(System.Drawing.Color.FromArgb(255,120,170,215));
    using(var br=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255,250,220,130)))g.FillEllipse(br,36,18,100,72);
    using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(255,60,90,110),4))g.DrawRectangle(pen,4,4,171,101);
    using(var fnt=new System.Drawing.Font("Microsoft YaHei",16))g.DrawString("图片",fnt,System.Drawing.Brushes.White,12,38);
   }
   bmp.Save(img1,System.Drawing.Imaging.ImageFormat.Png);
  }
  string img2=Path.Combine(dir,"sample2.jpg");
  using(var bmp2=new System.Drawing.Bitmap(320,120)){
   using(var g=System.Drawing.Graphics.FromImage(bmp2)){
    g.Clear(System.Drawing.Color.FromArgb(255,84,140,120));
    using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(255,240,230,190),5))g.DrawLine(pen,20,90,120,30);
    using(var fnt=new System.Drawing.Font("Microsoft YaHei",18))g.DrawString("第二张图",fnt,System.Drawing.Brushes.White,130,42);
   }
   bmp2.Save(img2,System.Drawing.Imaging.ImageFormat.Jpeg);
  }
  string vid=Path.Combine(dir,"sample.mp4");
  File.WriteAllBytes(vid,new byte[]{0,0,0,0x18,0x66,0x74,0x79,0x70,0x69,0x73,0x6f,0x6d});
  Draw();Show();UpdateLayout();
  // 1. 添加图片：复制到 media 目录并使用新文件名
  if(!AttachMedia(model.Notes[0],img1,true))throw new Exception("attach image");
  UpdateLayout();
  string path0=ResolveMedia(model.Notes[0]);
  if(path0==null || !File.Exists(path0))throw new Exception("media copy");
  if(model.Notes[0].Media==Path.GetFileName(img1))throw new Exception("media renamed");
  if(!Path.GetFullPath(path0).StartsWith(Path.GetFullPath(MediaDir),StringComparison.OrdinalIgnoreCase))throw new Exception("media dir");
  // 2. 替换图片：旧文件被清掉
  string old=model.Notes[0].Media;
  if(!AttachMedia(model.Notes[0],img2,true))throw new Exception("replace image");
  if(File.Exists(Path.Combine(MediaDir,old)))throw new Exception("old media left");
  if(IsVideoFile(ResolveMedia(model.Notes[0])))throw new Exception("replace kind");
  // 3. 添加视频（缩略图失败时走占位卡片）
  if(!AttachMedia(model.Notes[1],vid,true))throw new Exception("attach video");
  if(!IsVideoFile(ResolveMedia(model.Notes[1])))throw new Exception("video ext");
  // 4. 非媒体文件被拒绝
  string txt=Path.Combine(dir,"bad.txt");File.WriteAllText(txt,"x");
  if(AttachMedia(model.Notes[2],txt,true))throw new Exception("reject ext");
  if(model.Notes[2].Media!="")throw new Exception("reject kept media");
  // 5. 剪贴板只有图片时：Ctrl+Alt+H 挂起为带图新便签
  bool hadClip=false;string oldClip=null;
  try{if(System.Windows.Forms.Clipboard.ContainsText()){oldClip=System.Windows.Forms.Clipboard.GetText();hadClip=true;}}catch(Exception){}
  try{
   using(var clipBmp=new System.Drawing.Bitmap(90,64)){
    using(var g=System.Drawing.Graphics.FromImage(clipBmp)){
     g.Clear(System.Drawing.Color.FromArgb(255,210,120,140));
     using(var fnt=new System.Drawing.Font("Microsoft YaHei",14))g.DrawString("截图",fnt,System.Drawing.Brushes.White,10,18);
    }
    System.Windows.Forms.Clipboard.SetImage(clipBmp);
   }
   if(!ClipboardImageOnly())throw new Exception("clip image only");
   int before=model.Notes.Count;
   HangClipboard();
   if(model.Notes.Count!=before+1)throw new Exception("clip image note");
   var hn=model.Notes[model.Notes.Count-1];
   string hp=ResolveMedia(hn);
   if(hp==null || !File.Exists(hp) || Path.GetExtension(hp)!=".png")throw new Exception("clip image save");
   if(hn.Body!="")throw new Exception("clip image body");
  }finally{try{if(hadClip)System.Windows.Forms.Clipboard.SetText(oldClip);else System.Windows.Forms.Clipboard.Clear();}catch(Exception){}}
  // 6. 排版与截图
  model.Notes[0].Body="周三前对完拍摄清单\r\n参考：桌面方案草图";
  model.Notes[1].Body="演示视频\r\n点缩略图播放";
  model.Notes[2].Body="";
  model.Notes[0].Source="";
  model.Page=0;Draw();Show();UpdateLayout();
  UpdateLayout();Snapshot(stage,"media.png");
  // 7. 查看窗口能打开和关闭
  OpenMediaViewer(model.Notes[0]);
  if(mediaWindow==null)throw new Exception("viewer image");
  mediaWindow.Close();mediaWindow=null;
  OpenMediaViewer(model.Notes[1]);
  if(mediaWindow==null)throw new Exception("viewer video");
  mediaWindow.Close();mediaWindow=null;
  // 8. 持久化
  if(!Save())throw new Exception("save media");
  var saved=Read();
  if(saved.Notes[0].Media!=model.Notes[0].Media || saved.Notes[1].Media!=model.Notes[1].Media)throw new Exception("persist media");
  if(saved.Notes[2].Media!="")throw new Exception("persist empty media");
  // 9. 移除媒体会删除文件
  var n0=model.Notes[0];string keepFile=ResolveMedia(n0);
  RemoveMedia(n0,true);
  if(n0.Media!="" || File.Exists(keepFile))throw new Exception("remove media");
  // 10. 缺失的媒体文件不显示缩略图但保留便签
  model.Notes[1].Media="not-exist-"+Guid.NewGuid().ToString("N")+".mp4";
  if(ResolveMedia(model.Notes[1])!=null)throw new Exception("missing media");
  Draw();UpdateLayout();
  Close();
 }
}
