using System;
using System.Management;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
class Thermometer {
 static int Main(string[] args){
  int pid;
  if(args.Length!=1 || !int.TryParse(args[0],out pid)) return 1;
  return Measure(pid);
 }
 internal static int Measure(int pid){
  try{
   using(var parent=Process.GetProcessById(pid))
   using(var map=MemoryMappedFile.OpenExisting("LiangJianTemp"+pid,MemoryMappedFileRights.Write))
   using(var data=map.CreateViewAccessor(0,8,MemoryMappedFileAccess.Write))
   using(var query=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM LENOVO_OTHER_METHOD"))
   using(var results=query.Get()){
    foreach(ManagementObject item in results){
     using(item){
      using(var argsIn=item.GetMethodParameters("GetFeatureValue")){
      argsIn["IDs"]=0x05040000u;
      int invalid=0;
      do{
       using(var value=item.InvokeMethod("GetFeatureValue",argsIn,null)){
        int degrees=Convert.ToInt32(value["value"]);
        if(degrees<1 || degrees>=130){if(++invalid>=3)return 3;}else invalid=0;
        data.Write(0,degrees);
        data.Write(4,Environment.TickCount);
       }
      }while(!parent.WaitForExit(2000));}
     }
     return 0;
    }
   }
   return 2;
  }catch(Exception err){return err.HResult;}
 }
}
