using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;
partial class Rack {
 [StructLayout(LayoutKind.Sequential)]
 struct Memory {public uint size,load;public ulong total,free,page,freePage,virt,freeVirt,extended;}
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);
 [DllImport("C:\\Windows\\System32\\nvml.dll")] static extern int nvmlInit_v2();
 [DllImport("C:\\Windows\\System32\\nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
 [DllImport("C:\\Windows\\System32\\nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr device,uint type,out uint value);
 [DllImport("C:\\Windows\\System32\\nvml.dll")] static extern int nvmlShutdown();
 long lastIdle,lastTotal;
 int cpu=-1,ram=-1,gpu=-1,temp=-1;
 string detail="物理内存";
 static int pid=Process.GetCurrentProcess().Id;
 MemoryMappedFile map=MemoryMappedFile.CreateNew("LiangJianTemp"+pid,8);
 MemoryMappedViewAccessor view;
 Process probe;
 bool busy,nv,failed;
 DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 TextBlock usage,heat,memory,graphics;
 Border cpuHit,memHit;
 Border alarm;
 TextBlock warning,leader;
 int level,previousStamp;
 int? hotSince;
 string topProcess;
 bool ranking;
 int generation;

 void CheckHeat(int degrees,int stamp){
  bool gap=degrees<1 || unchecked((uint)(stamp-previousStamp))>6500;
  if(gap){
   EndHeat("采样中断");
   hotSince=null;level=0;
  }
  previousStamp=stamp;
  if(degrees<95)hotSince=null;
  else if(!hotSince.HasValue)hotSince=stamp;
  if(degrees<90)level=0;
  else if(degrees>=100)level=2;
  else if(level!=0 || (hotSince.HasValue && unchecked((uint)(stamp-hotSince.Value))>=10000))level=1;
  TrackHeat(degrees,stamp);
 }

 // Compare CPU time over a recent interval, excluding inaccessible processes and Idle.
 static Dictionary<int,Tuple<string,long>> CpuTimes(){
  var result=new Dictionary<int,Tuple<string,long>>();
  foreach(var p in Process.GetProcesses()){
   using(p){
    try{
     if(p.Id!=0)result[p.Id]=Tuple.Create(p.ProcessName,p.TotalProcessorTime.Ticks);
    }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
   }
  }
  return result;
 }
 async void RankProcesses(){
  if(ranking)return;
  ranking=true;
  int session=generation;
  try{
   var start=Stopwatch.StartNew();
   var before=await Task.Run(()=>CpuTimes());
   await Task.Delay(3000);
   if(session!=generation)return;
   var after=await Task.Run(()=>CpuTimes());
   if(session!=generation)return;
   var ranks=new List<Tuple<string,long>>();
   foreach(var pair in after){
    Tuple<string,long> old;
    if(!before.TryGetValue(pair.Key,out old) || old.Item1!=pair.Value.Item1)continue;
    long delta=pair.Value.Item2-old.Item2;
    if(delta>0)ranks.Add(Tuple.Create(old.Item1,delta));
   }
   double scale=100.0/start.Elapsed.Ticks/Environment.ProcessorCount;
   var leaders=ranks.OrderByDescending(r=>r.Item2).Take(3)
    .Select(r=>String.Format("{0}  {1:F1}%",r.Item1,r.Item2*scale)).ToArray();
   topProcess=leaders.FirstOrDefault()??"暂无活跃进程";
   if(activeHeat!=null && leaders.Length>0 && activeHeat.Processes==""){
    activeHeat.Processes=String.Join("\n",leaders);
    activeHeat.Sample=DateTime.Now;
    SaveHistory();
   }
  }catch(SystemException){if(session==generation)topProcess="进程信息不可用";}
  finally{ranking=false;}
 }
 void StartMeters(){
  LoadHistory();
  view=map.CreateViewAccessor();
  pulse.Tick+=(s,e)=>Sample();pulse.Start();Dispatcher.BeginInvoke(new Action(Sample));
  Closed+=(s,e)=>{pulse.Stop();EndHeat("退出晾笺");view.Dispose();map.Dispose();};
 }
 async void Enable(){
  if(temp>0 || busy || (probe!=null && !probe.HasExited))return;
  busy=true;failed=false;Paint();
  try{
   var start=new ProcessStartInfo(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Thermometer.exe"),pid.ToString()){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
   probe=await Task.Run(()=>Process.Start(start));
  }catch(Exception){failed=true;}
  finally{busy=false;Paint();}
 }
 int ReadGPU(){
  try{
   if(!nv)nv=nvmlInit_v2()==0;
   IntPtr device;uint value;
   if(nv && nvmlDeviceGetHandleByIndex_v2(0,out device)==0 && nvmlDeviceGetTemperature(device,0,out value)==0 && value>0 && value<130)return (int)value;
   if(nv){nvmlShutdown();nv=false;}
  }catch(ExternalException){}catch(EntryPointNotFoundException){}catch(TypeLoadException){}catch(BadImageFormatException){}
  return -1;
 }
 bool reading;
 async void Sample(){
  long idle,k,u;
  cpu=-1;
  if(GetSystemTimes(out idle,out k,out u)){
   long total=k+u,delta=total-lastTotal;
   if(lastTotal>0 && delta>0)cpu=(int)Math.Round(100.0*Math.Max(0,Math.Min(delta,delta-idle+lastIdle))/delta);
   lastTotal=total;lastIdle=idle;
  }
  Memory m=new Memory{size=(uint)Marshal.SizeOf(typeof(Memory))};
  ram=-1;
  if(GlobalMemoryStatusEx(ref m)){
   ram=(int)m.load;
   detail=String.Format("已用 {0:F1} GB / 共 {1:F1} GB\n可用 {2:F1} GB",(m.total-m.free)/1073741824.0,m.total/1073741824.0,m.free/1073741824.0);
  }
  int t=view.ReadInt32(0);
  int stamp=view.ReadInt32(4);
  temp=t>0 && t<130 && unchecked((uint)(Environment.TickCount-stamp))<6500?t:-1;
  CheckHeat(temp,stamp);
  if(level>0)RankProcesses();
  else{generation++;topProcess=null;}
  if(probe!=null && probe.HasExited)failed=true;
  Paint();
  if(reading)return;
  reading=true;
  try{gpu=await Task.Run(()=>ReadGPU());Paint();}
  finally{reading=false;}
 }
 void Meters(Canvas bar){
  double x=82;
  Box(bar,x,12,1,17,"#416364",0);
  cpuHit=Box(bar,x+4,5,131,30,"#00000000",6);
  cpuHit.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;if(temp>0)ShowHistory();else Enable();};
  cpuHit.MouseRightButtonDown+=(s,e)=>{e.Handled=true;ShowHistory();};
  Label(bar,"CPU",x+13,11,12,"#B9CDC9");
  usage=Label(bar,"",x+44,9,14,light);
  heat=Label(bar,"",x+87,10,13,"#FFD17D");
  Box(bar,x+138,12,1,17,"#416364",0);
  memHit=Box(bar,x+140,5,84,30,"#00000000",6);
  Label(bar,"内存",x+150,11,12,"#B9CDC9");
  memory=Label(bar,"",x+181,9,14,"#99E9CF");
  Box(bar,x+224,12,1,17,"#416364",0);
  Label(bar,"GPU",x+235,11,12,"#B9CDC9");
  graphics=Label(bar,"",x+267,10,13,"#FFD17D");
  Box(bar,x+315,12,1,17,"#416364",0);
  alarm=Box(bar,x+4,5,305,30,"#963E08",8);
  var strip=new Canvas();
  alarm.Child=strip;
  warning=Label(strip,"",10,5,14,"#FFFFFF");
  warning.FontWeight=FontWeights.Bold;
  leader=Label(strip,"",148,6,12,"#FFFFFF");
  leader.Width=150;leader.TextTrimming=TextTrimming.CharacterEllipsis;
  alarm.Cursor=Cursors.Hand;
  alarm.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;ShowHistory();};
  ToolTipService.SetInitialShowDelay(alarm,150);
  Paint();
 }
 void Paint(){
  if(usage==null)return;
  usage.Text=cpu<0?"—":cpu+"%";
  memory.Text=ram<0?"—":ram+"%";
  memHit.ToolTip=ram<0?"内存暂不可用":detail;
  graphics.Text=gpu<0?"—":gpu+"°C";
  alarm.Visibility=level>0?Visibility.Visible:Visibility.Collapsed;
  if(level>0){
   alarm.Background=B(level==2?"#B52032":"#963E08");
   warning.Text=(level==2?"！CPU 高温  ":"！CPU 偏热  ")+temp+"°C";
   leader.Text=topProcess??"正在统计进程…";
   alarm.ToolTip="建议暂停高负载任务，检查通风\n近期 CPU 占用最高的可读进程  "+leader.Text+
    "\nCPU "+usage.Text+"   内存 "+memory.Text+"   GPU "+graphics.Text+"\n低于 90°C 自动解除提醒 · 点击查看高温记录";
  }
  bool waiting=busy || (probe!=null && !probe.HasExited);
  heat.Text=temp>0?temp+"°C":waiting?"…":failed?"重试":"测温";
  cpuHit.Cursor=waiting?Cursors.Arrow:Cursors.Hand;
  cpuHit.ToolTip=temp>0?"点击查看高温记录\n连续 10 秒 ≥95°C 提醒，≥100°C 立即预警":waiting?"等待 CPU 温度读数":"点击授权读取 CPU 温度 · 右键查看高温记录";
 }
 void TestHeat(){
  System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
  timer.Stop();
  Action<int,int,int> check=(value,time,expected)=>{
   temp=value;CheckHeat(value,time);Paint();
   if(level!=expected ||
      (alarm.Visibility==Visibility.Visible)!=(expected!=0))throw new Exception("heat at "+time);
  };
  check(95,0,0);check(95,5000,0);check(94,9000,0);
  check(96,10000,0);check(95,16000,0);check(95,16000,0);check(95,20000,1);
  check(100,22000,2);check(91,24000,1);check(89,26000,0);
  check(102,28000,2);check(-1,28000,0);check(97,30000,0);check(97,41000,0);
  check(102,43000,2);
  if(history.Count!=3 || history[2].Peak!=100 || history[2].Seconds!=14 ||
     history[2].End!="已降温" || history[1].End!="采样中断")throw new Exception("history grouping");
  RankProcesses();
  var frame=new DispatcherFrame();
  var wait=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
  wait.Tick+=(s,e)=>{wait.Stop();frame.Continue=false;};wait.Start();Dispatcher.PushFrame(frame);
  if(topProcess==null || !topProcess.Contains("%"))throw new Exception("ranking");
  LoadHistory();
  if(history.Count!=3 || !history[0].Processes.Contains(topProcess))throw new Exception("history reload");
  activeHeat=history[0];
  foreach(bool folded in new[]{true,false}){
   model.Fold=folded;Draw();
   stage.Measure(new Size(Width,Height));stage.Arrange(new Rect(0,0,Width,Height));
   if(warning.ActualWidth>138 || alarm.Visibility!=Visibility.Visible)throw new Exception("layout");
   if(folded){
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Width,(int)Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    bmp.Render(stage);
    var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
    using(var f=System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file),"heat.png")))enc.Save(f);
   }
  }
  for(int i=0;i<51;i++){check(101,45000+i*4000,2);check(87,47000+i*4000,0);}
  LoadHistory();
  if(history.Count!=50 || history[0].End!="已降温")throw new Exception("history limit");
  Opacity=0;Show();ShowHistory();
  if(cards.Children.Count!=50)throw new Exception("history window");
  historyWindow.Close();Close();
 }
}

