using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace EverythingPro {
static class ApplicationShortcuts {
 [ComImport,Guid("00021401-0000-0000-C000-000000000046"),ClassInterface(ClassInterfaceType.None)]class ShellLink {}
 // Only the first two vtable entries are needed; never Resolve or launch the target.
 [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellLink {
  [PreserveSig]int GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count,IntPtr data,uint flags);
  [PreserveSig]int GetIDList(out IntPtr list);
 }
 [DllImport("ole32.dll")]static extern int CoInitializeEx(IntPtr reserved,uint mode);
 [DllImport("ole32.dll")]static extern void CoUninitialize();
 [DllImport("shell32.dll")]static extern int SHGetNameFromIDList(IntPtr list,uint kind,out IntPtr name);
 sealed class Entry {public long Modified,Length;public bool Application;}
 static readonly Dictionary<string,Entry> Cache=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
 static readonly object Gate=new object();
 static bool Executable(string path){
  switch(Path.GetExtension(path).ToLowerInvariant()){
   case ".exe":case ".com":case ".bat":case ".cmd":case ".ps1":case ".msc":case ".cpl":case ".appref-ms":return File.Exists(path);
   default:return false;
  }
 }
 public static bool IsApplication(string path){
  try{
   if(!String.Equals(Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase))return Executable(path);
   lock(Gate){
    var file=new FileInfo(path);if(!file.Exists)return false;
    Entry cached;if(Cache.TryGetValue(path,out cached)&&cached.Modified==file.LastWriteTimeUtc.Ticks&&cached.Length==file.Length)return cached.Application;
    bool application=ReadTarget(path,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    if(Cache.Count>=2048)Cache.Clear();Cache[path]=new Entry{Modified=file.LastWriteTimeUtc.Ticks,Length=file.Length,Application=application};return application;
   }
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(COMException){return false;}catch(ArgumentException){return false;}
 }
 static bool ReadTarget(string path,HashSet<string> visited){
  if(visited.Count>=8||!visited.Add(path))return false;
  int initialized=CoInitializeEx(IntPtr.Zero,0);object link=null;
  try{
   link=new ShellLink();((IPersistFile)link).Load(path,0);var shell=(IShellLink)link;
   var buffer=new StringBuilder(32768);shell.GetPath(buffer,buffer.Capacity,IntPtr.Zero,4);
   string target=Environment.ExpandEnvironmentVariables(buffer.ToString());
   if(target.Length>0){
    if(!Path.IsPathRooted(target))target=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path),target));
    return String.Equals(Path.GetExtension(target),".lnk",StringComparison.OrdinalIgnoreCase)?ReadTarget(target,visited):Executable(target);
   }
   // Packaged applications use an AppsFolder shell item instead of an executable path.
   IntPtr list;if(shell.GetIDList(out list)<0||list==IntPtr.Zero)return false;
   try{
    IntPtr name;if(SHGetNameFromIDList(list,0x80028000,out name)<0||name==IntPtr.Zero)return false;
    try{string item=Marshal.PtrToStringUni(name);return item!=null&&(item.StartsWith("shell:AppsFolder\\",StringComparison.OrdinalIgnoreCase)||item.StartsWith("::{4234D49B-0245-4DF3-B780-3893943456E1}\\",StringComparison.OrdinalIgnoreCase));}
    finally{Marshal.FreeCoTaskMem(name);}
   }finally{Marshal.FreeCoTaskMem(list);}
  }finally{if(link!=null)Marshal.FinalReleaseComObject(link);if(initialized>=0)CoUninitialize();}
 }
}
}
