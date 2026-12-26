using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Rack {
 const string format="yyyy-MM-dd HH:mm";
 Window notice;
 Paper current;
 bool configuring;
 static int Number(string s){
  int value;
  if(int.TryParse(s,out value))return value;
  if(s=="半")return 30;
  int i=s.IndexOf('十');
  if(i>=0)return (i==0?1:Number(s.Substring(0,i)))*10+Number(s.Substring(i+1));
  return s==""?0:"零一二三四五六七八九".IndexOf(s.Replace("两","二"));
 }
 static DateTime? Suggest(string text,DateTime now){
  var relative=Regex.Match(text,@"(?<!\d)(\d{1,4}|半|[一二两三四五六七八九十]{1,3})\s*(分钟|小时)后");
  if(relative.Success){
   int minutes=Number(relative.Groups[1].Value)*(relative.Groups[2].Value=="小时"?60:1);
   if(minutes>0)return now.AddMinutes(minutes);
  }
  var m=Regex.Match(text,@"(?<![\d十])(?<day>今天|明天|后天)?\s*(?<part>凌晨|早上|上午|中午|下午|晚上)?\s*(?<h>\d{1,2}|[零一二两三四五六七八九十]{1,3})(?:[:：](?<min>\d{2})|点(?:(?<min>半|\d{1,2}|[一二两三四五六七八九十]{1,3})分?)?)(?!\d)");
  if(!m.Success)return null;
  int hour=Number(m.Groups["h"].Value), minute=Number(m.Groups["min"].Value);
  if(hour>23 || minute>59 || minute<0)return null;
  string part=m.Groups["part"].Value, day=m.Groups["day"].Value;
  if(hour<12 && (part=="下午" || part=="晚上" || (part=="中午" && hour<11)))hour+=12;
  else if(hour==12 && (part=="凌晨" || part=="上午"))hour=0;
  var due=now.Date.AddDays(day=="明天"?1:day=="后天"?2:0).AddHours(hour).AddMinutes(minute);
  if(due<=now && day=="")due=due.AddDays(1);
  return due;
 }
 void ReminderButton(Canvas card,Paper n){
  bool set=n.DueTicks>0;
  DateTime date=set?new DateTime(n.DueTicks):DateTime.MinValue;
  var b=Btn(card,set?date.ToString("MM/dd HH:mm",CultureInfo.InvariantCulture):"定时",120,8,66,
   set?"#803711":ink,set?date.ToString(format)+" · 修改或取消提醒":"从正文识别时间，或手动设置提醒",()=>Configure(n),set?10:12);
  if(set)((TextBlock)b.Child).FontWeight=FontWeights.SemiBold;
 }
 Window PanelWindow(string title,StackPanel content){
  return new Window{Title=title,Owner=this,Topmost=true,ShowInTaskbar=false,
   Width=366,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterScreen,FontFamily=FontFamily,
   Background=B(light),Foreground=B(ink),FontSize=14,Content=content};
 }
 static Button Choice(Panel panel,string title,Action act,bool primary=false){
  var b=new Button{Content=title,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,6,0),
    Background=B(primary?dark:"#E3ECE5"),Foreground=B(primary?light:ink),BorderThickness=new Thickness(0)};
  panel.Children.Add(b);b.Click+=(s,e)=>act();return b;
 }
 static StackPanel Row(StackPanel parent){
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
  parent.Children.Add(row);return row;
 }
 void Configure(Paper n){
  if(current==n){notice.Activate();return;}
  var panel=new StackPanel{Margin=new Thickness(18)};
  var win=PanelWindow("晾笺 · 定时提醒",panel);
  var now=DateTime.Now;
  var guess=Suggest(n.Body,now);
  string title=n.DueTicks>0?"修改提醒时间":guess.HasValue?"从正文识别到时间，请确认":"设置提醒时间";
  panel.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.Bold,FontSize=16});
  var input=new TextBox{FontSize=18,Padding=new Thickness(6),Margin=new Thickness(0,10,0,0)};
  panel.Children.Add(input);
  DateTime selected=now;
  Action<DateTime> fill=d=>{selected=d;input.Text=d.ToString(format,CultureInfo.InvariantCulture);};
  fill(n.DueTicks>0?new DateTime(n.DueTicks):guess??now.AddMinutes(30));
  var quick=Row(panel);
  Choice(quick,"10 分钟后",()=>fill(DateTime.Now.AddMinutes(10)));
  Choice(quick,"1 小时后",()=>fill(DateTime.Now.AddHours(1)));
  Choice(quick,"明早 9 点",()=>fill(DateTime.Today.AddDays(1).AddHours(9)));
  int sound=Math.Max(0,Math.Min(Chime.Names.Length-1,n.Sound));
  var soundRow=Row(panel);
  soundRow.Margin=new Thickness(0,10,0,0);
  soundRow.Children.Add(new TextBlock{Text="提醒音",FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),Foreground=B("#80502C")});
  var soundButtons=new List<Button>();
  Action refreshSound=()=>{
   for(int i=0;i<soundButtons.Count;i++){
    soundButtons[i].Background=B(i==sound?dark:"#E3ECE5");
    soundButtons[i].Foreground=B(i==sound?light:ink);
   }
  };
  for(int i=0;i<Chime.Names.Length;i++){
   int k=i;
   var sb=Choice(soundRow,Chime.Names[i],()=>{sound=k;refreshSound();Chime.Preview(sound);},false);
   sb.Padding=new Thickness(8,4,8,4);sb.Margin=new Thickness(0,0,5,0);
   soundButtons.Add(sb);
  }
  refreshSound();
  var help=new TextBlock{Text="点提醒音可试听。到点会弹窗并循环响铃，弹窗里可停止；时间格式 "+format,FontSize=12,Margin=new Thickness(0,10,0,0),Foreground=B("#80502C"),TextWrapping=TextWrapping.Wrap};
  panel.Children.Add(help);
  var actions=Row(panel);
  Choice(actions,"保存提醒",()=>{
   DateTime due;
   if(input.Text.Trim()==selected.ToString(format,CultureInfo.InvariantCulture))due=selected;
   else if(!DateTime.TryParseExact(input.Text.Trim(),format,CultureInfo.InvariantCulture,DateTimeStyles.None,out due))due=DateTime.MinValue;
   if(due<=DateTime.Now){
    help.Text="请输入未来时间，例如 "+DateTime.Today.AddDays(1).AddHours(9).ToString(format);return;
   }
   n.Done=false;n.DueTicks=due.Ticks;n.Sound=sound;Change();Draw();win.Close();
  },true).IsDefault=true;
  if(n.DueTicks>0)Choice(actions,"取消提醒",()=>{CancelNotice(n);Change();Draw();win.Close();});
  Choice(actions,"返回",()=>win.Close()).IsCancel=true;
  win.Closed+=(s,e)=>Chime.StopPreview();
  configuring=true;
  try{win.ShowDialog();}finally{configuring=false;}
 }
 void StartReminders(){
  var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  clock.Tick+=(s,e)=>CheckDue(DateTime.Now);
  Closed+=(s,e)=>clock.Stop();
  clock.Start();
 }
 void CancelNotice(Paper n){
  n.DueTicks=0;
  if(current==n)notice.Close();
 }
 void CheckDue(DateTime now){
  if(notice!=null || configuring || !IsVisible)return;
  Paper n=null;
  foreach(var p in model.Notes)
   if(!p.Done && p.DueTicks>0 && p.DueTicks<=now.Ticks && (n==null || p.DueTicks<n.DueTicks))n=p;
  if(n==null)return;
  var panel=new StackPanel{Margin=new Thickness(18)};
  var win=PanelWindow("晾笺 · 到时间了",panel);
  win.Width=400;
  win.ShowActivated=false;
  panel.Children.Add(new TextBlock{Text="定时提醒   "+new DateTime(n.DueTicks).ToString("MM/dd HH:mm")+(n.Sound==3?"": "　·　"+Chime.Names[Math.Max(0,Math.Min(3,n.Sound))]),FontWeight=FontWeights.Bold});
  panel.Children.Add(new ScrollViewer{MaxHeight=200,Margin=new Thickness(0,10,0,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Content=new TextBlock{Text=string.IsNullOrWhiteSpace(n.Body)?"第 "+(Ordered().IndexOf(n)+1)+" 张便签":n.Body,TextWrapping=TextWrapping.Wrap,FontSize=17}});
  var actions=Row(panel);
  Choice(actions,"知道了",()=>win.Close(),true);
  Button stopBtn=null;
  stopBtn=Choice(actions,"停止响铃",()=>{Chime.Stop();stopBtn.IsEnabled=false;stopBtn.Opacity=.45;});
  Choice(actions,"10 分钟后再提醒",()=>{n.DueTicks=DateTime.Now.AddMinutes(10).Ticks;win.Close();});
  Choice(actions,"完成",()=>{n.Done=true;win.Close();});
  long original=n.DueTicks;
  win.Closed+=(s,e)=>{
   Chime.Stop();
   current=null;notice=null;
   if(!IsVisible)return;
   if(n.DueTicks==original)n.DueTicks=0;
   Change();Draw();
  };
  current=n;notice=win;win.Show();
  Chime.Play(n.Sound);
}
 void TestReminders(){
  var now=new DateTime(2026,12,31,16,0,0);
  if(Suggest("明天下午三点开会",now)!=now.Date.AddDays(1).AddHours(15) ||
     Suggest("晚上七点半",now)!=now.Date.AddHours(19.5) ||
     Suggest("10分钟后喝水",now)!=now.AddMinutes(10) ||
     Suggest("09:30",now)!=now.Date.AddDays(1).AddHours(9.5) ||
     Suggest("25:00",now)!=null)throw new Exception("time parsing");
  model=new Shelf{Fold=true};
  model.Notes.Add(new Paper{Body="开会",DueTicks=now.Ticks});
  model.Notes.Add(new Paper{Body="喝水",DueTicks=now.AddMinutes(1).Ticks});
  model.Notes.Add(new Paper{Done=true,DueTicks=now.Ticks});
  Change();if(!Save())throw new Exception("save");
  model=Read();Draw();Show();
  for(int kind=0;kind<2;kind++){
   byte[] wav=Chime.BuildWav(kind);
   if(wav==null || wav.Length<40000 || wav[0]!=(byte)'R' || wav[8]!=(byte)'W' || wav[24]!=0x22 || wav[25]!=0x56)throw new Exception("wav header "+kind);
   bool any=false;for(int i=44;i<wav.Length-1;i+=2){if(wav[i]!=0 || wav[i+1]!=0){any=true;break;}}
   if(!any)throw new Exception("wav silent "+kind);
  }
  Chime.Play(3);if(Chime.Active || Chime.LastKind!=3)throw new Exception("mute kind");
  CheckDue(now.AddSeconds(-1));if(current!=null)throw new Exception("early");
  int plays=Chime.PlayCount;
  CheckDue(now.AddMinutes(2));if(current!=model.Notes[0])throw new Exception("missed");
  if(Chime.PlayCount!=plays+1 || Chime.LastKind!=0 || !Chime.Active)throw new Exception("chime play");
  var buttons=(StackPanel)((StackPanel)notice.Content).Children[2];
  ((Button)buttons.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(Chime.Active)throw new Exception("chime stop");
  ((Button)buttons.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(model.Notes[0].DueTicks<DateTime.Now.AddMinutes(9).Ticks)throw new Exception("snooze");
  CancelNotice(model.Notes[0]);
  plays=Chime.PlayCount;
  CheckDue(now.AddMinutes(2));if(current!=model.Notes[1])throw new Exception("queue");
  if(Chime.PlayCount!=plays+1 || !Chime.Active)throw new Exception("queue chime");
  notice.Close();if(Chime.Active)throw new Exception("close stop");
  CheckDue(now.AddMinutes(2));if(current!=null)throw new Exception("repeat");
  var sample=model.Notes[0];sample.Body="明天下午三点开会";
  Dispatcher.BeginInvoke(new Action(()=>{
   foreach(Window w in OwnedWindows){
    var panel=(StackPanel)w.Content;
    var srow=(StackPanel)panel.Children[3];
    ((Button)srow.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    var row=(StackPanel)panel.Children[5];
    ((Button)row.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    break;
   }
  }));
  Configure(sample);
  if(sample.DueTicks!=DateTime.Today.AddDays(1).AddHours(15).Ticks || sample.Sound!=1)throw new Exception("dialog");
  if(Chime.LastKind!=1)throw new Exception("preview");
  if(Chime.Active)throw new Exception("preview stop");
  if(!Save() || Read().Notes[0].Sound!=1)throw new Exception("sound save");
  Close();
 }
}
