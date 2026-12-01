using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace EverythingPro {
public class Result {
 public string Name {get;set;} public string Directory {get;set;} public string FullPath {get;set;} public bool Folder {get;set;}
 public string Badge {get;set;} public string Tint {get;set;} public string Ink {get;set;}
 public ImageSource Icon {get;set;}
 public string Location {get {if(String.IsNullOrEmpty(Directory))return "";string label=Path.GetFileName(Directory.TrimEnd('\\'));return String.IsNullOrEmpty(label)?Directory:label;}}
}
public static class Engine {
 [DllImport("Everything64.dll",CharSet=CharSet.Unicode)] static extern void Everything_SetSearchW(string s);
 [DllImport("Everything64.dll")] static extern void Everything_SetMax(uint n);
 [DllImport("Everything64.dll")] static extern void Everything_SetOffset(uint n);
 [DllImport("Everything64.dll")] static extern void Everything_SetRequestFlags(uint flags);
 [DllImport("Everything64.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool Everything_QueryW(bool wait);
 [DllImport("Everything64.dll")] static extern uint Everything_GetNumResults();
 [DllImport("Everything64.dll")] public static extern uint Everything_GetTotResults();
 [DllImport("Everything64.dll")] public static extern uint Everything_GetLastError();
 [DllImport("Everything64.dll",CharSet=CharSet.Unicode)] static extern uint Everything_GetResultFullPathNameW(uint i,StringBuilder s,uint n);
 [DllImport("Everything64.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool Everything_IsFolderResult(uint i);
 static object gate=new object();
 static string ResultPath(uint index){var path=new StringBuilder(32768);Everything_GetResultFullPathNameW(index,path,(uint)path.Capacity);return path.ToString();}
 static void Query(string query,uint offset,uint maximum){
  Everything_SetSearchW(query);Everything_SetOffset(offset);Everything_SetMax(maximum);Everything_SetRequestFlags(3);
  if(!Everything_QueryW(true))throw new Exception("无法连接 Everything（错误 "+Everything_GetLastError()+"），请确认 Everything 已启动且与本程序使用相同权限。");
 }
 static Result CreateResult(string path,bool folder){return new Result{Name=Path.GetFileName(path),Directory=Path.GetDirectoryName(path),FullPath=path,Folder=folder,Icon=ShellIcons.Get(path,folder)};}
 public static List<Result> Search(string query,out uint total){return Search(query,out total,false);}
 public static List<Result> Search(string query,out uint total,bool applicationsOnly) {
  lock(gate) {
   if(applicationsOnly)return SearchApplications(query,out total);
   Query(query,0,100);
   total=Everything_GetTotResults(); var list=new List<Result>();
   for(uint i=0;i<Everything_GetNumResults();i++) {
    string p=ResultPath(i); bool folder=Everything_IsFolderResult(i);
    string ext=Path.GetExtension(p).TrimStart('.').ToUpperInvariant(); string badge=folder?"DIR":(ext.Length==0?"FILE":ext.Substring(0,Math.Min(4,ext.Length)));
    string tint="#EEF1FA",ink="#667BC0";
    if(folder){tint="#FFF2D9";ink="#BC8B31";} else if(ext=="PDF"){tint="#FDEBE9";ink="#CB6E62";} else if(ext=="DOCX"||ext=="DOC"){tint="#E7EFFD";ink="#5C87C3";} else if(ext=="XLSX"||ext=="XLS"){tint="#E2F3EC";ink="#4A9C7C";}
    list.Add(new Result{Name=Path.GetFileName(p),Directory=Path.GetDirectoryName(p),FullPath=p,Folder=folder,Badge=badge,Tint=tint,Ink=ink,Icon=ShellIcons.Get(p,folder)});
   } return list;
  }
 }
 static List<Result> SearchApplications(string query,out uint total){
  string suffix=String.IsNullOrWhiteSpace(query)?"":" <"+query+">";
  Query("file: ext:exe"+suffix,0,100);total=Everything_GetTotResults();
  var paths=new List<string>();for(uint i=0;i<Everything_GetNumResults();i++)paths.Add(ResultPath(i));
  // Filter every shortcut candidate before truncating, so folders cannot hide app matches
  // after the first page and the displayed count includes only actual applications.
  try{
   for(uint offset=0;;offset+=256){
    Query("file: ext:lnk"+suffix,offset,256);uint candidates=Everything_GetTotResults(),count=Everything_GetNumResults();
    for(uint i=0;i<count;i++){string path=ResultPath(i);if(ApplicationShortcuts.IsApplication(path)){total++;paths.Add(path);}}
    if(count==0||offset+count>=candidates)break;
   }
  }finally{Everything_SetOffset(0);}
  paths.Sort((left,right)=>StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(left),Path.GetFileName(right)));
  var results=new List<Result>();foreach(string path in paths){if(results.Count==100)break;results.Add(CreateResult(path,false));}return results;
 }
 public static void Start() {
  foreach(var process in Process.GetProcessesByName("Everything")){try{if(process.SessionId==Process.GetCurrentProcess().SessionId)return;}catch{}}
  foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}) {
   string exe=Path.Combine(root,"Everything","Everything.exe"); if(File.Exists(exe)){Process.Start(new ProcessStartInfo(exe,"-startup"){WindowStyle=ProcessWindowStyle.Hidden});return;}
  }
 }
}
}
