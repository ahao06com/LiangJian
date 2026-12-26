using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using System.Windows.Media;
using System.Windows.Markup;

partial class Rack {
 Zones zones;
 void OpenZones(){
  if(zones==null){
   zones=new Zones(Path.Combine(Path.GetDirectoryName(file),testing?"zones-test.tsv":"zones.tsv"));
   zones.Closed+=(s,e)=>zones=null;
   zones.Show();
  }else{
   if(zones.WindowState==WindowState.Minimized)zones.WindowState=WindowState.Normal;
   zones.Activate();
  }
 }
 void TestZones(){
  ShowActivated=false;Opacity=0;model=new Shelf();model.Notes.Add(new Paper());Draw();Show();UpdateLayout();
  Snapshot(stage,"zones-notes.png");
  Fold();UpdateLayout();Snapshot(stage,"zones-fold.png");
  OpenZones();var z=zones;OpenZones();
  if(z!=zones)throw new Exception("reuse");
  z.Test(this);z.Close();Close();
 }
}

class Zones:Window {
 static readonly string[] Names={"AI 工具","办公通讯","设计剪辑","编程开发","浏览器","系统工具","其他"};
 static readonly string[][] Words={
  new[]{"GPT","豆包","Claw","WorkBuddy","Skills Hub","MOSS","Claude","Gemini","DeepSeek","Copilot"},
  new[]{"钉钉","飞书","会议","微信","坚果云","学习通","直聘","经营","获客","Obsidian","TraceMemo","晾笺","Office","WPS","Excel","Word","PowerPoint"},
  new[]{"剪映","设计","Blender","视频","直播","OpenDesign","拾帧","Photoshop","Premiere","DaVinci","Illustrator"},
  new[]{"ZCode","EDA","堡塔","Visual Studio","PyCharm","GitHub","Cursor","Python","VS Code","IntelliJ"},
  new[]{"Chrome","浏览器","Edge","Firefox"},
  new[]{"Clash","ToDesk","远程","向日葵","AnyDesk","应用商店","分类收纳","整理器","Installer","安装包"}
 };
 static string Guess(string name){
  if(name.IndexOf("Installer",StringComparison.OrdinalIgnoreCase)>=0)return Names[5];
  if(name.Equals("QQ",StringComparison.OrdinalIgnoreCase))return Names[1];
  for(int i=0;i<Words.Length;i++)if(Words[i].Any(k=>name.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0))return Names[i];
  return Names.Last();
 }
 readonly string settings;
 readonly Dictionary<string,string> prefs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly List<string> links=new List<string>();

 readonly TextBox query;
 readonly StackPanel list;
 readonly TextBlock status;
 string warning="";
 public Zones(string path){
  settings=path;
  Title="晾笺 · 桌面分区";Width=Math.Min(940,SystemParameters.WorkArea.Width);
  Height=Math.Min(800,SystemParameters.WorkArea.Height-45);MinWidth=400;MinHeight=320;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
  var root=(DockPanel)XamlReader.Parse(@"<DockPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Background='#F2F6F5'>
   <DockPanel.Resources>
    <Style TargetType='Button'><Setter Property='Padding' Value='11,5'/><Setter Property='Margin' Value='4,0'/><Setter Property='Background' Value='#E4F2EE'/><Setter Property='Foreground' Value='#193D3B'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Cursor' Value='Hand'/></Style>
   </DockPanel.Resources>
   <WrapPanel DockPanel.Dock='Top' Background='#203F40'>
    <TextBlock Text='桌面分区' FontSize='20' FontWeight='Bold' Foreground='White' Margin='22,15,20,15'/>
    <TextBlock Text='搜索' Foreground='#B9D9D4' VerticalAlignment='Center' Margin='0,0,9,0'/>
    <TextBox Name='Query' Width='205' Padding='8,5' Margin='0,12,12,12' VerticalContentAlignment='Center' />
    <Button Name='Refresh' Content='刷新' VerticalAlignment='Center'/>
    <Button Name='Expand' Content='全部展开' VerticalAlignment='Center'/>
    <Button Name='Fold' Content='全部收起' VerticalAlignment='Center'/>
    <CheckBox Name='Pin' Content='置顶' Foreground='White' VerticalAlignment='Center' Margin='15,0'/>
   </WrapPanel>
   <TextBlock Name='Status' DockPanel.Dock='Bottom' Margin='22,9' Foreground='#425F5E' TextWrapping='Wrap'/>
   <ScrollViewer VerticalScrollBarVisibility='Auto' Padding='14,4,14,8'><StackPanel Name='List'/></ScrollViewer>
  </DockPanel>");
  Content=root;query=(TextBox)root.FindName("Query");list=(StackPanel)root.FindName("List");status=(TextBlock)root.FindName("Status");
  try{
   if(File.Exists(path))foreach(var line in File.ReadAllLines(path)){
    var pair=line.Split('\t');if(pair.Length==2)prefs[pair[0]]=pair[1];
   }
  }catch(Exception ex){warning="分区设置读取失败，"+ex.Message;}
  query.TextChanged+=(s,e)=>Render();
  ((Button)root.FindName("Refresh")).Click+=(s,e)=>Scan();
  ((Button)root.FindName("Fold")).Click+=(s,e)=>SetAll(false);
  ((Button)root.FindName("Expand")).Click+=(s,e)=>SetAll(true);
  ((CheckBox)root.FindName("Pin")).Click+=(s,e)=>Topmost=((CheckBox)s).IsChecked==true;
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){if(query.Text.Length>0)query.Clear();else Close();e.Handled=true;}
   if(e.Key==Key.F5){Scan();e.Handled=true;}
  };
  Scan();
 }
 void SavePrefs(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(settings));
   File.WriteAllLines(settings,prefs.Select(k=>k.Key+"\t"+k.Value));
  }catch(Exception ex){warning="无法保存分区，"+ex.Message;status.Text=warning;}
 }
 void SetAll(bool expand){
  foreach(var name in Names)CollapsedGroup(name,!expand);
  query.Clear();SavePrefs();Render();
 }
 void CollapsedGroup(string name,bool collapsed){
  if(collapsed)prefs[name]="closed";else prefs.Remove(name);
 }
 void Scan(){
  links.Clear();
  foreach(var folder in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
   var dir=Environment.GetFolderPath(folder);
   if(string.IsNullOrEmpty(dir))continue;
   try{
    foreach(var item in new DirectoryInfo(dir).GetFiles("*.lnk")){
     if(!item.Extension.Equals(".lnk",StringComparison.OrdinalIgnoreCase)||(item.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
     if(!links.Contains(item.FullName,StringComparer.OrdinalIgnoreCase))links.Add(item.FullName);
    }
   }catch(Exception ex){warning="部分桌面未能读取，"+ex.Message;}
  }
  Render();
 }
 string Group(string path){
  string g;return prefs.TryGetValue(path,out g)&&Names.Contains(g)?g:Guess(Path.GetFileNameWithoutExtension(path));
 }
 void Assign(string path,string group){
  if(group==null)prefs.Remove(path);else prefs[path]=group;
  CollapsedGroup(Group(path),false);SavePrefs();query.Clear();Render();
 }
 void Render(){
  list.Children.Clear();string key=query.Text.Trim();int count=0;
  foreach(var name in Names){
   var match=links.Where(p=>Group(p)==name&&(Path.GetFileNameWithoutExtension(p).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(p=>Path.GetFileName(p)).ToList();
   if(match.Count==0)continue;
   count+=match.Count;
   var tiles=new WrapPanel{Margin=new Thickness(0,6,0,0)};
   var section=new Expander{IsExpanded=key.Length>0||!prefs.ContainsKey(name),Content=tiles,Header=new TextBlock{Text=name+"   ·   "+match.Count,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=Brushes.DarkSlateGray}};
   RoutedEventHandler toggle=(s,e)=>{if(key.Length==0){CollapsedGroup(name,!section.IsExpanded);SavePrefs();}};
   section.Expanded+=toggle;section.Collapsed+=toggle;
   foreach(var path in match)tiles.Children.Add(Tile(path));
   list.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(9),Padding=new Thickness(12,8,8,8),Margin=new Thickness(0,7,0,0),Child=section});
  }
  if(count==0)list.Children.Add(new TextBlock{Text=key.Length>0?"没有匹配的快捷方式，换个关键词试试。":"个人桌面和公共桌面暂无可显示的快捷方式。",Margin=new Thickness(18)});
  status.Text=count+" / "+links.Count+" 个快捷方式     单击打开   ·   右键调整分区   ·   保留桌面原图标     "+warning;
 }
 Button Tile(string path){
  string title=Path.GetFileNameWithoutExtension(path);
  if(links.Count(p=>string.Equals(Path.GetFileName(path),Path.GetFileName(p),StringComparison.OrdinalIgnoreCase))>1)
   title+=Path.GetDirectoryName(path)==Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)?"（公共）":"（个人）";
  var row=new DockPanel();
  var colors=new[]{"#286962","#356392","#8C5165","#665897","#327486","#826034","#586866"};
  var color=(Color)ColorConverter.ConvertFromString(colors[Array.IndexOf(Names,Group(path))]);
  var badge=new TextBlock{Text=System.Globalization.StringInfo.GetNextTextElement(title).ToUpperInvariant(),FontWeight=FontWeights.Bold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  row.Children.Add(new Border{Child=badge,CornerRadius=new CornerRadius(7),Background=new SolidColorBrush(color),Width=26,Height=26,Margin=new Thickness(0,0,9,0)});
  row.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
  var button=new Button{Width=201,Height=40,Padding=new Thickness(9,2,6,2),Margin=new Thickness(3),Background=new SolidColorBrush(Color.FromRgb(241,247,246)),HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=row,ToolTip=path};
  System.Windows.Automation.AutomationProperties.SetName(button,title);
  button.Click+=(s,e)=>{
   try{
    if(!File.Exists(path))throw new FileNotFoundException("快捷方式已移除，请刷新。");
    Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
   }catch(Exception ex){MessageBox.Show(this,ex.Message,"无法打开快捷方式");}
  };
  var menu=new ContextMenu();
  foreach(var group in Names){
   var item=new MenuItem{Header=group,IsChecked=Group(path)==group};
   item.Click+=(s,e)=>Assign(path,group);menu.Items.Add(item);
  }
  var reset=new MenuItem{Header="恢复自动分类"};reset.Click+=(s,e)=>Assign(path,null);
  menu.Items.Add(new Separator());menu.Items.Add(reset);button.ContextMenu=menu;
  return button;
 }
 internal void Test(Rack rack){
  if(Guess("Clash Verge")!="系统工具"||Guess("Blender")!="设计剪辑")throw new Exception("group");
  UpdateLayout();rack.Snapshot((FrameworkElement)Content,"zones.png");
  if(links.Count==0)return;
  string p=links[0];Assign(p,"其他");SetAll(false);
  var check=new Zones(settings);
  if(check.Group(p)!="其他"||check.list.Children.Cast<Border>().Any(b=>((Expander)b.Child).IsExpanded))throw new Exception("persistence");
  check.Close();query.Text="no-match-"+Guid.NewGuid();
  if(!(list.Children[0] is TextBlock))throw new Exception("search");
  Assign(p,null);SetAll(true);
  if(Group(p)!=Guess(Path.GetFileNameWithoutExtension(p)))throw new Exception("reset");
 }
}
