using System;
using System.Diagnostics;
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
 void StartMeters(){
  view=map.CreateViewAccessor();
  pulse.Tick+=(s,e)=>Sample();pulse.Start();Dispatcher.BeginInvoke(new Action(Sample));
  Closed+=(s,e)=>{pulse.Stop();view.Dispose();map.Dispose();};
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
  temp=t>0 && t<130 && unchecked((uint)(Environment.TickCount-view.ReadInt32(4)))<6500?t:-1;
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
  cpuHit.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;Enable();};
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
  Paint();
 }
 void Paint(){
  if(usage==null)return;
  usage.Text=cpu<0?"—":cpu+"%";
  memory.Text=ram<0?"—":ram+"%";
  memHit.ToolTip=ram<0?"内存暂不可用":detail;
  graphics.Text=gpu<0?"—":gpu+"°C";
  bool waiting=busy || (probe!=null && !probe.HasExited);
  heat.Text=temp>0?temp+"°C":waiting?"…":failed?"重试":"测温";
  cpuHit.Cursor=waiting?Cursors.Arrow:Cursors.Hand;
  cpuHit.ToolTip=temp>0?"CPU 占用率 · 联想 CPU 温度":waiting?"等待 CPU 温度读数":"点击授权读取 CPU 温度，仅测温程序需要管理员权限";
 }
}

