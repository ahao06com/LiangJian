using System;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

public class HeatEvent {
 public DateTime Start,Sample;
 public int Peak,Seconds;
 public string Processes="",End="采样中断";
}
partial class Rack {
 List<HeatEvent> history=new List<HeatEvent>();
 HeatEvent activeHeat;
 int startStamp,pendingPeak;
 Window historyWindow;
 StackPanel cards;
 string historyError="";
 bool unreadable;
 static readonly XmlSerializer historyXml=new XmlSerializer(typeof(List<HeatEvent>));
 string HistoryPath {get{return Path.Combine(Path.GetDirectoryName(file),"heat-history.xml");}}
 void LoadHistory(){
  if(!File.Exists(HistoryPath))return;
  try{
   using(var stream=File.OpenRead(HistoryPath))history=(List<HeatEvent>)historyXml.Deserialize(stream);
   history.RemoveAll(item=>item==null);
  }catch(Exception){
   unreadable=true;historyError="无法读取旧记录，本次仅在内存中记录。";
  }
 }
 void SaveHistory(){
  if(!unreadable){
   try{
    var path=HistoryPath;
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    using(var stream=File.Create(path+".tmp"))historyXml.Serialize(stream,history);
    if(File.Exists(path))File.Replace(path+".tmp",path,null);
    else File.Move(path+".tmp",path);
    historyError="";
   }catch(Exception){historyError="记录暂未写入磁盘，请检查可用空间和权限。";}
  }
  RefreshHistory();
 }
 void EndHeat(string reason){
  pendingPeak=0;
  if(activeHeat==null)return;
  generation++;topProcess=null;
  activeHeat.End=reason;
  activeHeat=null;SaveHistory();
 }
 void TrackHeat(int degrees,int stamp){
  if(level==0){
   if(activeHeat!=null)EndHeat("已降温");
   pendingPeak=degrees>=95?Math.Max(pendingPeak,degrees):0;
   return;
  }
  if(activeHeat==null){
   startStamp=hotSince??stamp;
   var elapsed=unchecked((uint)(stamp-startStamp));
   activeHeat=new HeatEvent{Start=DateTime.Now.AddMilliseconds(-elapsed),Peak=Math.Max(pendingPeak,degrees),Seconds=(int)(elapsed/1000)};
   history.Insert(0,activeHeat);
   if(history.Count>50)history.RemoveRange(50,history.Count-50);
   SaveHistory();return;
  }
  int seconds=(int)(unchecked((uint)(stamp-startStamp))/1000);
  bool persist=degrees>activeHeat.Peak || seconds/15!=activeHeat.Seconds/15;
  activeHeat.Peak=Math.Max(activeHeat.Peak,degrees);
  activeHeat.Seconds=seconds;
  if(persist)SaveHistory();else RefreshHistory();
 }
 void ShowHistory(){
  if(historyWindow!=null){historyWindow.Activate();return;}
  var panel=new StackPanel{Margin=new Thickness(16)};
  panel.Children.Add(new TextBlock{Text="CPU 高温记录",FontSize=20,FontWeight=FontWeights.Bold});
  panel.Children.Add(new TextBlock{Text="本机最近 50 次 · 时长从首次达标到最后一次预警采样\n进程按采样时的 CPU 占用排序，仅供排查。",FontSize=12,Margin=new Thickness(0,6,0,12)});
  cards=new StackPanel();
  panel.Children.Add(new ScrollViewer{MaxHeight=Math.Min(440,Area.Height*.55),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=cards});
  historyWindow=PanelWindow("晾笺 · 高温溯源",panel);
  historyWindow.Width=420;
  historyWindow.Closed+=(s,e)=>{historyWindow=null;cards=null;};
  RefreshHistory();historyWindow.Show();
 }
 void RefreshHistory(){
  if(cards==null)return;
  cards.Children.Clear();
  if(historyError!="")cards.Children.Add(new TextBlock{Text=historyError,Foreground=B("#A63427")});
  if(history.Count==0)cards.Children.Add(new TextBlock{Text="暂无高温记录",Margin=new Thickness(0,12,0,16)});
  foreach(var item in history){
   bool live=item==activeHeat;
   var stack=new StackPanel{Margin=new Thickness(12)};
   var time=item.Seconds==0?"单次读数":TimeSpan.FromSeconds(item.Seconds).ToString();
   stack.Children.Add(new TextBlock{Text=String.Format("峰值 {0}°C    {1}    {2}",item.Peak,time,live?"预警中":item.End),FontWeight=FontWeights.Bold,Foreground=B(item.Peak>=100?"#A12A25":"#87470B")});
   stack.Children.Add(new TextBlock{Text=item.Start.ToString("yyyy-MM-dd HH:mm:ss")+" 开始",FontSize=12,Margin=new Thickness(0,4,0,6)});
   string summary=String.IsNullOrEmpty(item.Processes)?(live?"正在采样…":"未取得完整进程样本"):item.Sample.ToString("HH:mm:ss")+"  进程采样结束\n"+item.Processes;
   stack.Children.Add(new TextBlock{Text=summary,TextWrapping=TextWrapping.Wrap,FontSize=13});
   cards.Children.Add(new Border{Child=stack,Background=B(item.Peak>=100?"#FFE1D4":"#FFF0BF"),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,6,8)});
  }
 }
}
