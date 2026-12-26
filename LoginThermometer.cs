using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;

class LoginThermometer {
 static bool NeedsReader(int pid){
  using(var map=MemoryMappedFile.OpenExisting("LiangJianTemp"+pid,MemoryMappedFileRights.Read))
  using(var view=map.CreateViewAccessor(0,8,MemoryMappedFileAccess.Read)){
   int temp=view.ReadInt32(0);
   return temp<=0 || temp>=130 || unchecked((uint)(Environment.TickCount-view.ReadInt32(4)))>=6500;
  }
 }
 static void Main(){
  int session=Process.GetCurrentProcess().SessionId;
  while(true){
   foreach(string name in new[]{"晾笺","LiangJian"}){
    foreach(var app in Process.GetProcessesByName(name)){
     using(app){
      try{
       if(app.SessionId==session && NeedsReader(app.Id)) Thermometer.Measure(app.Id);
      }catch(System.IO.IOException){} // Window is starting or closing.
       catch(InvalidOperationException){}
       catch(UnauthorizedAccessException){}
     }
    }
   }
   Thread.Sleep(3000);
  }
 }
}
