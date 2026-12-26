using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// 提醒音：铃声 / 八音盒 / 系统提示音 / 静音。波形在内存中合成，不依赖外部文件、不联网。
static class Chime {
 public static readonly string[] Names={"铃声","八音盒","系统音","静音"};
 public static bool Muted;          // 自测时不碰声卡
 public static int LastKind=-1;
 public static int PlayCount;
 public static bool Active;
 static GCHandle pinned;
 static DispatcherTimer repeat;
 static bool previewing;
 const int Rate=22050;
 const uint SND_ASYNC=0x0001,SND_NODEFAULT=0x0002,SND_MEMORY=0x0004,SND_LOOP=0x0008;
 [DllImport("winmm.dll",SetLastError=true)] static extern bool PlaySound(IntPtr pszSound,IntPtr hmod,uint fdwSound);

 public static void Play(int kind){Start(kind,true);}
 public static void Preview(int kind){Start(kind,false);}
 static void Start(int kind,bool loop){
  Stop();
  if(kind<0 || kind>=Names.Length)kind=0;
  LastKind=kind;PlayCount++;previewing=!loop;
  if(kind==3)return;
  Active=true;
  if(Muted)return;
  if(kind==2){
   System.Media.SystemSounds.Asterisk.Play();
   if(loop){
    repeat=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    repeat.Tick+=(s,e)=>{if(Active)System.Media.SystemSounds.Asterisk.Play();};
    repeat.Start();
   }
   return;
  }
  byte[] wav=Build(kind);
  pinned=GCHandle.Alloc(wav,GCHandleType.Pinned);
  bool ok=PlaySound(pinned.AddrOfPinnedObject(),IntPtr.Zero,SND_MEMORY|SND_ASYNC|SND_NODEFAULT|(loop?SND_LOOP:0));
  if(!ok){pinned.Free();pinned=default(GCHandle);Active=false;}
 }
 public static void Stop(){
  Active=false;previewing=false;
  if(repeat!=null){repeat.Stop();repeat=null;}
  if(Muted)return;
  PlaySound(IntPtr.Zero,IntPtr.Zero,0);
  if(pinned.IsAllocated)pinned.Free();
 }
 public static void StopPreview(){if(previewing)Stop();}

 // ---- 波形合成 ----
 public static byte[] BuildWav(int kind){return Build(kind);}
 static byte[] Build(int kind){return kind==1?BuildMusic():BuildBell();}

 static void Note(double[] mix,double start,double freq,double hold,double amp,double decay,bool box){
  int from=(int)(start*Rate);
  int len=Math.Min(mix.Length-from,(int)((hold+1.25)*Rate));
  if(from<0 || len<=0)return;
  double w=2*Math.PI*freq/Rate;
  for(int i=0;i<len;i++){
   double t=i/(double)Rate;
   double env=Math.Exp(-t*decay)*(1-Math.Exp(-t*1000));
   double s;
   if(box)s=Math.Sin(w*i)+0.28*Math.Sin(2*w*i)*Math.Exp(-t*decay*1.3)+0.10*Math.Sin(3*w*i)*Math.Exp(-t*decay*2.2);
   else s=Math.Sin(w*i)+0.30*Math.Sin(2*w*i)*Math.Exp(-t*decay*1.6)+0.10*Math.Sin(2.76*w*i)*Math.Exp(-t*decay*2.4);
   double tail=Math.Min(1,(len-i)/(0.06*Rate));
   mix[from+i]+=amp*env*s*tail;
  }
 }
 // 铃声：G5 → C6 → E6 三连上行，余音收尾后留一小段静默供循环
 static byte[] BuildBell(){
  double[] f={783.99,1046.50,1318.51};
  double[] mix=new double[(int)(2.45*Rate)];
  for(int i=0;i<f.Length;i++)Note(mix,i*0.16,f[i],.30,.30,2.6,false);
  return ToWav(mix,.68);
 }
 // 八音盒：欢乐颂（贝多芬，公有领域）前两句，32 拍循环
 static byte[] BuildMusic(){
  double[] f={261.63,293.66,329.63,349.23,392.00,440.00,493.88,523.25};
  int[] deg={2,2,3,4, 4,3,2,1, 0,0,1,2, 2,1,1,-1, 2,2,3,4, 4,3,2,1, 0,0,1,2, 1,0,0,-1};
  double[] beat={1,1,1,1, 1,1,1,1, 1,1,1,1, 1.5,.5,2,0, 1,1,1,1, 1,1,1,1, 1,1,1,1, 1.5,.5,2,0};
  double b=.29,t=0,total=0;
  for(int i=0;i<beat.Length;i++)total+=beat[i]*b;
  double[] mix=new double[(int)((total+1.5)*Rate)];
  for(int i=0;i<deg.Length;i++){
   if(deg[i]>=0)Note(mix,t,f[deg[i]],beat[i]*b,.27,2.9,true);
   t+=beat[i]*b;
  }
  return ToWav(mix,.62);
 }
 static byte[] ToWav(double[] mix,double gain){
  double peak=0;
  for(int i=0;i<mix.Length;i++){double a=Math.Abs(mix[i]);if(a>peak)peak=a;}
  double k=peak>0?gain/peak:1;
  int n=mix.Length;byte[] w=new byte[44+n*2];
  Ascii(w,0,"RIFF");I32(w,4,36+n*2);Ascii(w,8,"WAVE");Ascii(w,12,"fmt ");I32(w,16,16);
  I16(w,20,1);I16(w,22,1);I32(w,24,Rate);I32(w,28,Rate*2);I16(w,32,2);I16(w,34,16);
  Ascii(w,36,"data");I32(w,40,n*2);
  for(int i=0;i<n;i++){
   double v=mix[i]*k;if(v>1)v=1;else if(v<-1)v=-1;
   int s=(int)Math.Round(v*32000);
   w[44+i*2]=(byte)(s&255);w[45+i*2]=(byte)((s>>8)&255);
  }
  return w;
 }
 static void Ascii(byte[] b,int o,string s){for(int i=0;i<s.Length;i++)b[o+i]=(byte)s[i];}
 static void I32(byte[] b,int o,int v){b[o]=(byte)v;b[o+1]=(byte)(v>>8);b[o+2]=(byte)(v>>16);b[o+3]=(byte)(v>>24);}
 static void I16(byte[] b,int o,int v){b[o]=(byte)v;b[o+1]=(byte)(v>>8);}
}
