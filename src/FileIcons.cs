using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EverythingPro {
// Keep registered Windows icons. Replace missing/generic ones with a file-type icon.
static class ShellIcons {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Info {public IntPtr icon;public int index;public uint attributes;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attrs,out Info info,uint size,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
 [DllImport("ole32.dll")]static extern int CoInitializeEx(IntPtr reserved,uint mode);
 [DllImport("ole32.dll")]static extern void CoUninitialize();
 [DllImport("shell32.dll")]static extern int SHGetImageList(int size,ref Guid iid,out IImageList images);
 [ComImport,Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IImageList {
  [PreserveSig]int Add(IntPtr image,IntPtr mask,out int index);
  [PreserveSig]int ReplaceIcon(int index,IntPtr icon,out int replaced);
  [PreserveSig]int SetOverlayImage(int image,int overlay);
  [PreserveSig]int Replace(int index,IntPtr image,IntPtr mask);
  [PreserveSig]int AddMasked(IntPtr image,uint mask,out int index);
  [PreserveSig]int Draw(IntPtr parameters);
  [PreserveSig]int Remove(int index);
  [PreserveSig]int GetIcon(int index,uint flags,out IntPtr icon);
 }
 static BitmapSource HighResolutionIcon(int index,bool shortcut){
  IImageList images=null;IntPtr icon=IntPtr.Zero;
  try{
   Guid iid=typeof(IImageList).GUID;
   // 48px Shell assets cover the 22x24 DIP row icon at 150% and 200% scaling.
   if(SHGetImageList(2,ref iid,out images)<0||images==null)return null;
   uint overlay=shortcut?(uint)((index>>24)&0xff):0;
   if(images.GetIcon(index&0xffffff,1u|(overlay<<8),out icon)<0||icon==IntPtr.Zero)return null;
   var bitmap=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());bitmap.Freeze();return bitmap;
  }catch(COMException){return null;}
  finally{if(icon!=IntPtr.Zero)DestroyIcon(icon);if(images!=null)Marshal.ReleaseComObject(images);}
 }
 static readonly object Gate=new object();
 static readonly Dictionary<string,ImageSource> Cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
 static int? genericIndex,linkIndex;
 static BitmapSource Read(string path,bool folder,bool attributes,bool shortcut,out int index){
  int initialized=CoInitializeEx(IntPtr.Zero,0);Info info=new Info();index=0;
  try{
   SHGetFileInfo(path,folder?16u:128u,out info,(uint)Marshal.SizeOf(typeof(Info)),0x100u|(attributes?0x10u:0u)|(shortcut?0x60u:0u));index=info.index&0xffffff;
   if(info.icon==IntPtr.Zero)return null;
   var highResolution=HighResolutionIcon(info.index,shortcut);if(highResolution!=null)return highResolution;
   var bitmap=Imaging.CreateBitmapSourceFromHIcon(info.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());bitmap.Freeze();return bitmap;
  }finally{if(info.icon!=IntPtr.Zero)DestroyIcon(info.icon);if(initialized>=0)CoUninitialize();}
 }
 public static ImageSource Get(string path,bool folder){
  lock(Gate){
   string extension=Path.GetExtension(path).ToLowerInvariant();bool shortcut=extension==".lnk";
   bool perFile=shortcut||extension==".exe"||extension==".ico"||extension==".url";
   string key=folder?"<folder>":(perFile?"path:"+path:"type:"+FileIcons.TypeKey(path));ImageSource image;
   if(Cache.TryGetValue(key,out image))return image;
   if(!genericIndex.HasValue){int index;Read("file.everythingpro-unregistered-type",false,true,false,out index);genericIndex=index;Read("file.lnk",false,true,false,out index);linkIndex=index;}
   int nativeIndex;
   image=Read(folder?"folder":(perFile?path:"file"+extension),folder,!perFile,false,out nativeIndex);
   if(image==null||(!folder&&(nativeIndex==genericIndex.Value||(shortcut&&nativeIndex==linkIndex.Value)))){
    image=FileIcons.Create(path,folder,shortcut);
   }else if(shortcut){
    // Ask the Shell for the target icon and its shortcut overlay, using this .lnk path.
    int overlayIndex;image=Read(path,false,false,true,out overlayIndex)??image;
   }
   // Per-file icons must not leak between shortcuts or grow unbounded over a long session.
   if(Cache.Count>=512)Cache.Clear();Cache[key]=image;return image;
  }
 }
}

static class FileIcons {
 sealed class Spec {public string Label,Color,Kind;public Spec(string label,string color,string kind){Label=label;Color=color;Kind=kind;}}
 static readonly Dictionary<string,Spec> Types=new Dictionary<string,Spec>(StringComparer.OrdinalIgnoreCase);
 static FileIcons(){
  Add("pdf","PDF","#D85252","page");Add("doc docx rtf odt","W","#4285CD","page");
  Add("xls xlsx csv ods","X","#399E78","page");Add("ppt pptx odp","P","#D97943","page");
  Add("js jsx mjs cjs","JS","#BD922C","code");Add("ts tsx","TS","#3E91CE","code");
  Add("py pyw ipynb","PY","#468EB5","code");Add("c h cpp cc cxx hpp","C","#558CC7","code");
  Add("cs fs","C#","#9670CD","code");Add("java kt kts","J","#CB7651","code");
  Add("go","GO","#399FAF","code");Add("rs","RS","#B58064","code");Add("html htm xml svg vue","</>","#D78151","code");
  Add("css scss sass less","#","#6895CE","code");Add("json jsonc yaml yml toml ini cfg config env","{}","#B79340","code");
  Add("md markdown rst","M","#568FC4","page");Add("txt log out","TXT","#6C8DA7","text");
  Add("png jpg jpeg gif webp bmp tif tiff heic avif psd ai","","#4A9BA7","image");
  Add("zip 7z rar tar gz bz2 xz cab iso","","#B78C3D","archive");
  Add("mp3 wav flac aac ogg m4a wma qrc lrc","","#9B75C5","audio");
  Add("mp4 mkv mov avi webm wmv m4v","","#BB72A8","video");
  Add("exe msi bat cmd ps1 sh dll","APP","#658BC1","code");Add("db sqlite sqlite3 sql","DB","#B99550","page");
 }
 static void Add(string extensions,string label,string color,string kind){foreach(string extension in extensions.Split(' '))Types[extension]=new Spec(label,color,kind);}
 public static string TypeKey(string path){
  string name=Path.GetFileName(path).ToLowerInvariant();if(name.EndsWith(".lnk"))name=Path.GetFileNameWithoutExtension(name);
  if(name=="dockerfile")return "dockerfile";if(name==".gitignore"||name==".gitattributes")return "git";
  if(name=="license"||name=="license.txt")return "license";
  return Path.GetExtension(name).TrimStart('.');
 }
 static Brush Brush(string color){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));}
 static void Shape(DrawingContext dc,string path,Brush fill,Pen pen){dc.DrawGeometry(fill,pen,Geometry.Parse(path));}
 public static ImageSource Create(string path,bool folder,bool shortcut){
  string key=TypeKey(path);Spec spec;
  if(key=="dockerfile")spec=new Spec("D","#468EB5","code");
  else if(key=="git")spec=new Spec("G","#CC7657","code");
  else if(key=="license")spec=new Spec("L","#B79340","page");
  else if(!Types.TryGetValue(key,out spec))spec=new Spec(key.Length>0&&key.Length<=3?key.ToUpperInvariant():"","#718AA2","text");
  Brush ink=Brush(spec.Color);var pen=new Pen(ink,1.5){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
  var drawing=new DrawingGroup();using(var dc=drawing.Open()){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
   if(folder){Shape(dc,"M2,6 L9,6 11,8 22,8 22,20 2,20 Z",Brush("#DDB85B"),new Pen(Brush("#B18A3D"),1));}
   else{
    Color tint=((SolidColorBrush)ink).Color;tint.A=28;
    Shape(dc,"M5,2.5 L14,2.5 19.5,8 19.5,21.5 5,21.5 Z",new SolidColorBrush(tint),pen);
    Shape(dc,"M14,2.5 L14,8 19.5,8",null,pen);
    if(spec.Kind=="image"){
     dc.DrawEllipse(ink,null,new Point(9,11),1.3,1.3);Shape(dc,"M7,18 L11,14 13,16 15,13 18,18 Z",ink,null);
    }else if(spec.Kind=="audio"){
     Shape(dc,"M14,10 L14,17 M14,10 L17,9 17,12",null,pen);dc.DrawEllipse(ink,null,new Point(12.3,17.5),2.2,1.5);
    }else if(spec.Kind=="video")Shape(dc,"M10,10 L17,14 10,18 Z",ink,null);
    else if(spec.Kind=="archive"){
     for(int i=0;i<5;i++)dc.DrawRectangle(ink,null,new Rect(11+(i%2),9+i*1.6,1.8,1.2));
     dc.DrawRoundedRectangle(null,pen,new Rect(10.5,17,4,3),0.7,0.7);
    }else if(spec.Label.Length>0){
     var text=new FormattedText(spec.Label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),spec.Label.Length>=3?6.4:8.5,ink,1.0);
     dc.DrawText(text,new Point(12.3-text.Width/2,12.8-text.Height/2));
    }else{Shape(dc,"M8,11 L16,11 M8,14 L16,14 M8,17 L13,17",null,pen);}
   }
   if(shortcut){
    dc.DrawRoundedRectangle(Brush("#F0F7FF"),new Pen(Brush("#83A5C4"),0.7),new Rect(1,15,9,8),1.5,1.5);
    Shape(dc,"M3,21 L8,17 M4,17 L8,17 8,20",null,new Pen(Brush("#418CCA"),1.2));
   }
  }
  var image=new DrawingImage(drawing);image.Freeze();return image;
 }
}
}
