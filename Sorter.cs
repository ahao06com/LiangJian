using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Rack {
 Border sorterButton;
 internal void UpdateSorterButton(){
  if(sorterButton==null)return;
  var text=(TextBlock)sorterButton.Child;
  text.Text=Sorter.Automatic?"自动整理中":"文件整理";
  text.Foreground=B(Sorter.Automatic?"#99E9CF":light);
  text.FontSize=Sorter.Automatic?12:13;
 }
 internal void OpenSorter(){
  if(!IsVisible || Dispatcher.HasShutdownStarted)return;
  try{Sorter.Open(this);}
  catch(Exception err){
   if(testing)throw;
   MessageBox.Show(this,err.Message,"晾笺 · 文件整理",MessageBoxButton.OK,MessageBoxImage.Information);
  }
 }
}

public class Entry {
 public bool Pick {get;set;}
 public string Name {get;set;}
 public string Group {get;set;}
 public string Target {get;set;}
 public string Size {get;set;}
 public long Bytes,Time;
 public string Record;
}
class Sorter {
 // The legacy mutex excludes standalone instances. It is recursive on this UI thread.
 static Sorter current;
 readonly Rack rack;
 Mutex lease;
 Sorter(Rack owner){rack=owner;}
 internal static bool Automatic {get{return current!=null && current.timer.IsEnabled;}}
 internal static void Open(Rack rack){
  if(current!=null){
   var existing=current.w;
   if(existing.WindowState==WindowState.Minimized)existing.WindowState=WindowState.Normal;
   if(existing.IsEnabled)existing.Activate();
   return;
  }
  var panel=new Sorter(rack);
  var gate=new Mutex(false,testRoot==null?"ShiZhenSorter.Local":null);
  try{
   bool acquired;
   try{acquired=gate.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
   if(!acquired)throw new InvalidOperationException("旧版文件自动整理器正在运行。请先关闭旧窗口，再点「文件整理」。");
   panel.lease=gate;
   current=panel;
   panel.Show();
  }catch{
   if(panel.lease!=null)panel.Release();
   else gate.Dispose();
   throw;
  }
 }
 void Release(){
  if(lease==null)return;
  timer.Stop();
  current=null;
  lease.ReleaseMutex();lease.Dispose();lease=null;
  rack.UpdateSorterButton();
 }
 static readonly Dictionary<string,string> groups=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static Sorter(){
  foreach(string line in new[]{"图片 jpg jpeg png heic webp bmp gif tif tiff avif","视频 mp4 mov m4v mkv avi webm flv wmv","音频 mp3 wav aac m4a flac ogg wma","文档 pdf doc docx txt md rtf odt epub","表格 xls xlsx csv ods","演示 ppt pptx odp","压缩包 zip rar 7z tar gz bz2","安装包 exe msi msix apk","设计素材 psd ai svg eps","字幕 srt ass vtt"}){
   var parts=line.Split(' ');foreach(var ext in parts.Skip(1))groups.Add("."+ext,parts[0]);
  }
 }
 const string Shelf="分类收纳";
 const FileAttributes Ignore=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Temporary;
 static string Dir(string root,string group){return Path.Combine(root,Shelf,group);}
 static bool SafeDir(string path){
  var d=new DirectoryInfo(path);
  while(d!=null){
   if((d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   d=d.Parent;
  }
  return true;
 }
 static string testRoot;
 static bool Valid(string root){
  if(!Directory.Exists(root)||Path.GetPathRoot(root)==root||root.StartsWith(@"\\")||!SafeDir(root))return false;
  if(root==testRoot)return true;
  foreach(var p in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),AppDomain.CurrentDomain.BaseDirectory}){
   if(p.Length>0 && (root+"\\").StartsWith(p.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))return false;
  }
  return true;
 }
 static bool Same(string path,Entry e){
  var f=new FileInfo(path);
  return f.Exists && (f.Attributes&Ignore)==0 && f.Length==e.Bytes && f.LastWriteTimeUtc.Ticks==e.Time;
 }
 static bool Free(string p){return !File.Exists(p)&&!Directory.Exists(p);}
 static List<Entry> Scan(string root,out int skipped){
  if(!Valid(root))throw new IOException("请选择普通本地文件夹，避开系统目录、程序目录和链接。");
  var result=new List<Entry>();skipped=0;
  foreach(var f in new DirectoryInfo(root).EnumerateFiles()){
   skipped++;
   try{
    string group;
    if(!groups.TryGetValue(f.Extension,out group)||f.Name.StartsWith("~")||f.Name.StartsWith(".")||(f.Attributes&Ignore)!=0||f.Length==0||f.LastWriteTimeUtc>DateTime.UtcNow.AddSeconds(-60))continue;
    string dir=Dir(root,group),name=f.Name;
    if((Directory.Exists(dir)&&!SafeDir(dir))||File.Exists(dir))continue;
    for(int i=2;!Free(Path.Combine(dir,name));i++)name=Path.GetFileNameWithoutExtension(f.Name)+" ("+i+")"+f.Extension;
    result.Add(new Entry{Name=f.Name,Target=Path.Combine(group,name),Group=group,Time=f.LastWriteTimeUtc.Ticks,Bytes=f.Length,Size=f.Length>=1048576?(f.Length/1048576.0).ToString("0.0")+" MB":Math.Ceiling(f.Length/1024.0)+" KB",Pick=true});
    skipped--;
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return result.OrderBy(e=>e.Group).ThenBy(e=>e.Name).ToList();
 }
 static string history=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShiZhenSorter");
 static string LogPath(string root){
  using(var h=System.Security.Cryptography.SHA256.Create())
   return Path.Combine(history,BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(root.ToUpperInvariant())))+".log");
 }
 // Write intent before renaming. Only a matching destination can be restored.
 static int Move(string root,List<Entry> rows,bool undo){
  if(!Valid(root))throw new IOException("目录状态已改变");
  Directory.CreateDirectory(history);
  int done=0;
  string id=Guid.NewGuid().ToString("N");
  using(var log=new StreamWriter(LogPath(root),true)){
   foreach(var e in rows){
    var src=Path.Combine(root,e.Name);var dst=Path.Combine(root,Shelf,e.Target);
    var top=Path.Combine(root,Shelf);var dir=Dir(root,e.Group);
    try{
     if(!undo){
      if(!Same(src,e)||!Free(dst))continue;
      Directory.CreateDirectory(top);
      if(!SafeDir(top))continue;
      Directory.CreateDirectory(dir);
     }
     if(!SafeDir(dir))continue;
     if(undo){var swap=src;src=dst;dst=swap;}
     if(!Same(src,e)||!Free(dst))continue;
     using(File.Open(src,FileMode.Open,FileAccess.Read,FileShare.None)){}
    }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
    if(!undo){
     e.Record=String.Join("\t",id,e.Name,e.Target,e.Bytes.ToString(),e.Time.ToString());
     log.WriteLine(e.Record);log.Flush();
    }
    bool moved=false;
    try{File.Move(src,dst);done++;moved=true;}
    catch(IOException){}catch(UnauthorizedAccessException){}
    if(undo==moved){log.WriteLine("-"+e.Record);log.Flush();}
   }
  }
  return done;
 }
 static List<Entry> Last(string root){
  var rows=new List<Entry>();string batch=null;
  if(!File.Exists(LogPath(root)))return rows;
  var closed=new HashSet<string>();
  foreach(var line in File.ReadLines(LogPath(root)).Reverse()){
   if(line.StartsWith("-")){closed.Add(line.Substring(1));continue;}
   if(closed.Contains(line))continue;
   var p=line.Split('\t');long len,time;string group;
   if(p.Length!=5||!long.TryParse(p[3],out len)||!long.TryParse(p[4],out time)||p[1].IndexOfAny(Path.GetInvalidFileNameChars())>=0||!groups.TryGetValue(Path.GetExtension(p[1]),out group))continue;
   string name=Path.GetFileName(p[2]);
   if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Path.Combine(group,name)!=p[2]||Path.GetExtension(name)!=Path.GetExtension(p[1]))continue;
   var e=new Entry{Record=line,Name=p[1],Group=group,Target=p[2],Bytes=len,Time=time};
   if(!Same(Path.Combine(root,Shelf,e.Target),e))continue;
   if(batch!=null && batch!=p[0])break;
   batch=p[0];rows.Add(e);
  }
  return rows;
 }
 Window w;
 T Get<T>(string key) where T:FrameworkElement{return (T)w.FindName(key);}
 DataGrid grid;
 string root;
 List<Entry> rows=new List<Entry>();
 HashSet<string> before;
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
 void Status(string s){Get<TextBlock>("Info").Text=s;}
 void Stop(){
  timer.Stop();before=null;
  Get<Button>("Auto").Content="自动整理新文件";Get<Button>("Go").IsEnabled=true;
  rack.UpdateSorterButton();
 }
 void Refresh(string msg){
  grid.ItemsSource=null;rows.Clear();
  Get<TextBlock>("Empty").Visibility=Visibility.Collapsed;
  int skip;rows=Scan(root,out skip);
  grid.ItemsSource=rows;
  if(rows.Count==0)Get<TextBlock>("Empty").Visibility=Visibility.Visible;
  Status(msg+"可整理 "+rows.Count+" 个，跳过 "+skip+" 个   ·   "+(timer.IsEnabled?"只自动整理新文件，关闭此窗口即停止":"仅扫描当前层，跳过快捷方式和最近 60 秒写入的文件"));
 }
 void SetRoot(string path){
  Stop();root=Path.GetFullPath(path);Get<TextBlock>("Folder").Text=root;
  Refresh("");
 }
 bool Ask(string msg){return MessageBox.Show(w,msg,"晾笺 · 文件整理",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes && current==this;}
 void Run(Action action){
  try{action();}catch(Exception ex){Stop();Status("操作中断，请刷新核对文件。"+ex.Message);}
 }
 void Wire(string key,Action a){Get<Button>(key).Click+=(s,e)=>Run(a);}
 void Execute(bool undo){
  Stop();grid.CommitEdit();grid.CommitEdit();
  var selected=undo?Last(root):rows.Where(e=>e.Pick).ToList();
  if(selected.Count==0){Status(undo?"此目录没有可撤销的记录":"请勾选要整理的文件");return;}
  if(!Ask((undo?"恢复最近一批文件到原位置":"移动勾选文件到当前目录下的「分类收纳」")+"\n"+root+"\n共 "+selected.Count+" 个，重名不会覆盖。\n"+String.Join("\n",selected.Take(5).Select(e=>e.Name))+(selected.Count>5?"\n…":"")+(undo?"":"\n移动可能影响剪映项目、拾帧选片集等已有引用。")))return;
  int done=Move(root,selected,undo);
  Refresh((undo?"已恢复 ":"已移动 ")+done+" 个，冲突、占用或变更 "+(selected.Count-done)+" 个。  ");
 }
 void Auto(){
  if(timer.IsEnabled){Stop();Refresh("已停止。  ");return;}
  if(!Valid(root))throw new IOException("请选择可整理目录");
  if(!Ask("仅在本窗口运行期间，每 30 秒检查一次以下目录\n"+root+"\n自动移动新出现且已停止写入至少 60 秒的已知类型文件，不再逐次询问。已有文件保留。移动可能导致项目引用失效。建议仅用于下载目录。"))return;
  StartAuto();
 }
 void StartAuto(){
  before=new HashSet<string>(Directory.GetFiles(root),StringComparer.OrdinalIgnoreCase);
  Get<Button>("Go").IsEnabled=false;
  Get<Button>("Auto").Content="停止自动整理";
  timer.Start();rack.UpdateSorterButton();Status("自动整理中 · 已有文件保留，仅整理新文件。关闭窗口即停止。");
 }
 void Tick(){
  if(!timer.IsEnabled || current!=this)return;
  Refresh("自动整理中。  ");
  var fresh=rows.Where(e=>!before.Contains(Path.Combine(root,e.Name))).ToList();
  if(fresh.Count>0){
   int done=Move(root,fresh,false);
   Refresh("自动移动 "+done+" 个。  ");
  }
 }
 void Show(){
  w=(Window)XamlReader.Parse(@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='晾笺 · 文件整理' Width='890' Height='610' MinWidth='795' MinHeight='460' WindowStartupLocation='CenterScreen' FontFamily='Microsoft YaHei UI' FontSize='14' Background='#F4F7F6' Foreground='#203D40' UseLayoutRounding='True'>
  <Window.Resources>
   <Style TargetType='Button'>
    <Setter Property='Padding' Value='13,8'/><Setter Property='Margin' Value='0,0,8,0'/>
    <Setter Property='Foreground' Value='#203D40'/><Setter Property='Background' Value='White'/>
    <Setter Property='BorderBrush' Value='#CCDAD6'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
     <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='7' Padding='{TemplateBinding Padding}'>
      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter Property='BorderBrush' Value='#167568'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.7'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
   </Style>
   <Style TargetType='DataGridColumnHeader'><Setter Property='Background' Value='#E1EDE9'/><Setter Property='Padding' Value='8,0'/><Setter Property='Foreground' Value='#375F59'/></Style>
   <Style TargetType='DataGridCell'><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Padding' Value='8,0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='DataGridCell'>
     <Border Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}'><ContentPresenter VerticalAlignment='Center'/></Border>
    </ControlTemplate></Setter.Value></Setter>
   </Style>
  </Window.Resources>
  <Border Padding='24' Background='#F4F7F6'><DockPanel>
   <StackPanel DockPanel.Dock='Top'>
    <DockPanel Margin='0,0,0,15'>
     <Button Name='Auto' DockPanel.Dock='Right' Margin='0' Background='#FFF0B6' BorderBrush='#E5CE83'>自动整理新文件</Button>
     <StackPanel>
      <TextBlock FontSize='23' FontWeight='Bold'>文件整理</TextBlock>
      <TextBlock Margin='0,5,0,0' Foreground='#56716C'>勾选并确认后移入当前目录的「分类收纳」。同名文件会自动编号。</TextBlock>
     </StackPanel>
    </DockPanel>
    <StackPanel Orientation='Horizontal'><Button Name='Downloads'>下载</Button><Button Name='Desktop'>桌面</Button><Button Name='Choose'>选择文件夹…</Button><Button Name='Refresh'>刷新预览</Button><Button Name='All'>全选 / 取消全选</Button></StackPanel>
    <TextBlock Name='Folder' Margin='0,14' FontWeight='SemiBold' TextTrimming='CharacterEllipsis' ToolTip='{Binding Text, RelativeSource={RelativeSource Self}}'/>
   </StackPanel>
   <StackPanel DockPanel.Dock='Bottom'>
    <TextBlock Name='Info' Margin='0,12' TextWrapping='Wrap' Foreground='#375F59'/>
    <StackPanel Orientation='Horizontal'><Button Name='Go' Foreground='White' Background='#14675B' FontWeight='Bold'>整理勾选文件</Button><Button Name='Undo'>撤销最近一批</Button><Button Name='Open'>打开分类收纳</Button></StackPanel>
   </StackPanel>
   <Grid>
   <DataGrid Name='Grid' AutoGenerateColumns='False' CanUserAddRows='False' CanUserDeleteRows='False' HeadersVisibility='Column' RowHeight='34' ColumnHeaderHeight='34' GridLinesVisibility='None' BorderBrush='#D4E2DF' Background='White' AlternatingRowBackground='#F2F8F6'>
    <DataGrid.Columns>
     <DataGridTemplateColumn Header='选择' Width='55'><DataGridTemplateColumn.CellTemplate><DataTemplate><CheckBox HorizontalAlignment='Center' VerticalAlignment='Center' IsChecked='{Binding Pick,Mode=TwoWay,UpdateSourceTrigger=PropertyChanged}'/></DataTemplate></DataGridTemplateColumn.CellTemplate></DataGridTemplateColumn>
     <DataGridTextColumn Header='文件名' Binding='{Binding Name}' Width='*' MinWidth='180' IsReadOnly='True'/>
     <DataGridTextColumn Header='大小' Binding='{Binding Size}' Width='98' IsReadOnly='True'/>
     <DataGridTextColumn Header='分类收纳内的位置' Binding='{Binding Target}' Width='1.2*' MinWidth='220' IsReadOnly='True'/>
    </DataGrid.Columns>
   </DataGrid>
   <TextBlock Name='Empty' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center' TextAlignment='Center' Foreground='#56716C' IsHitTestVisible='False' Margin='0,32,0,0'>当前目录没有可整理的文件<LineBreak/>可切换到桌面，或选择其他文件夹</TextBlock>
   </Grid>
  </DockPanel></Border></Window>");
  w.Closed+=(s,e)=>Release();
  grid=Get<DataGrid>("Grid");
  Wire("Desktop",()=>SetRoot(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
  Action download=()=>SetRoot((string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null)??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
  Wire("Downloads",download);
  Wire("Choose",()=>{Stop();using(var pick=new Forms.FolderBrowserDialog()){if(pick.ShowDialog()==Forms.DialogResult.OK)SetRoot(pick.SelectedPath);}});
  Wire("Refresh",()=>Refresh(""));
  Wire("All",()=>{bool pick=rows.Any(e=>!e.Pick);foreach(var e in rows)e.Pick=pick;grid.Items.Refresh();});
  Wire("Go",()=>Execute(false));Wire("Undo",()=>Execute(true));Wire("Auto",Auto);
  Wire("Open",()=>{string folder=Path.Combine(root,Shelf);if(Directory.Exists(folder)&&SafeDir(folder))System.Diagnostics.Process.Start(folder);else Status("整理后即可打开分类收纳目录");});
  timer.Tick+=(s,e)=>Run(Tick);
  if(testRoot==null)Run(download);
  else{w.ShowActivated=false;w.ShowInTaskbar=false;w.Opacity=0;SetRoot(testRoot);}
  w.Show();
 }
 internal static void Test(Rack rack,string path){
  testRoot=path;
  Directory.CreateDirectory(path);history=Path.Combine(path,"journal");
  Action<string> put=name=>{var f=Path.Combine(path,name);File.WriteAllText(f,"sample");File.SetLastWriteTimeUtc(f,DateTime.UtcNow.AddMinutes(-3));};
  put("已有.txt");put("图.png");put("不动.lnk");put("临时.crdownload");put("修改.pdf");
  File.WriteAllText(Path.Combine(path,"新.txt"),"new");
  Directory.CreateDirectory(Dir(path,"图片"));put(@"分类收纳\图片\图.png");
  int skip;var rows=Scan(path,out skip);
  if(rows.Count!=3||skip!=3)throw new Exception("scan");
  File.AppendAllText(Path.Combine(path,"修改.pdf"),"changed");
  if(Move(path,rows,false)!=2||!File.Exists(Path.Combine(Dir(path,"图片"),"图 (2).png")))throw new Exception("conflict");
  put("已有.txt");
  if(Move(path,Last(path),true)!=1)throw new Exception("undo blocked");
  File.Move(Path.Combine(path,"已有.txt"),Path.Combine(path,"另一份.txt"));
  if(Move(path,Last(path),true)!=1||Last(path).Count!=0)throw new Exception("undo retry");
  rack.OpenSorter();
  var ui=current;
  if(ui==null||!ui.w.IsVisible||ui.grid.Items.Count==0||Automatic)throw new Exception("preview");
  // WPF resolves star-sized columns after the first layout pass.
  ui.w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
  ui.w.UpdateLayout();
  if(ui.grid.Columns[1].ActualWidth<180||ui.grid.Columns[3].ActualWidth<220)throw new Exception("preview columns");
  rack.Snapshot((FrameworkElement)ui.w.Content,"sorter.png");
  ui.w.WindowState=WindowState.Minimized;
  rack.OpenSorter();
  if(current!=ui||ui.w.WindowState!=WindowState.Normal)throw new Exception("reuse");
  ui.StartAuto();
  put("自动.mp3");ui.Tick();
  if(!File.Exists(Path.Combine(Dir(path,"音频"),"自动.mp3"))||!File.Exists(Path.Combine(path,"已有.txt")))throw new Exception("auto");
  rack.CheckSorterButton(true);
  ui.w.Close();
  put("停止后.mp3");ui.Tick();
  if(current!=null||ui.timer.IsEnabled||!File.Exists(Path.Combine(path,"停止后.mp3")))throw new Exception("close");
  rack.CheckSorterButton(false);
  rack.OpenSorter();
  if(current==null||current==ui||Automatic||Last(path).Count!=1)throw new Exception("reopen");
  current.w.Close();
 }
}

partial class Rack {
 internal void Snapshot(FrameworkElement element,string name){
  var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
  image.Render(element);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
  png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
  using(var stream=File.Create(Path.Combine(Path.GetDirectoryName(file),name)))png.Save(stream);
 }
 internal void CheckSorterButton(bool active){
  if(model.Fold)Fold();
  UpdateLayout();
  if(sorterButton==null)throw new Exception("sorter missing");
  var hit=InputHitTest(new Point(444,17)) as DependencyObject;
  if(hit==null || (hit!=sorterButton&&!sorterButton.IsAncestorOf(hit)))throw new Exception("sorter hit");
  if(((TextBlock)sorterButton.Child).Text!=(active?"自动整理中":"文件整理"))throw new Exception("sorter status");
  Fold();UpdateLayout();
  if(sorterButton!=null)throw new Exception("sorter folded");
 }
 void TestSorter(){
  ShowActivated=false;Opacity=0;
  model=new Shelf();
  for(int i=0;i<3;i++)model.Notes.Add(new Paper{Color=i});
  Draw();Show();editors[0].Text="周五前核对拍摄清单";
  UpdateLayout();Snapshot(stage,"sorter-notes.png");
  CheckSorterButton(false);
  Snapshot(stage,"sorter-fold.png");
  Sorter.Test(this,Path.Combine(Path.GetTempPath(),"sort-"+Guid.NewGuid()));
  if(!model.Fold||!Save()||Read().Notes[0].Body!="周五前核对拍摄清单")throw new Exception("notes lost");
  Close();
 }
}
