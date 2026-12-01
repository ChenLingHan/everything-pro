using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EverythingPro;

public static class IconPolicy {
 static readonly StringBuilder Report=new StringBuilder();
 static MethodInfo Get,Create;
 static void Expect(bool value,string name){if(!value)throw new Exception(name);Report.AppendLine("PASS "+name);}
 static ImageSource Icon(string path,bool folder){return (ImageSource)Get.Invoke(null,new object[]{path,folder});}
 static ImageSource Fallback(string path,bool folder,bool link){return (ImageSource)Create.Invoke(null,new object[]{path,folder,link});}
 static RenderTargetBitmap Render(ImageSource source){
  var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawImage(source,new Rect(0,0,32,32));
  var bitmap=new RenderTargetBitmap(32,32,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);return bitmap;
 }
 static string Pixels(ImageSource source){var bitmap=Render(source);var bytes=new byte[32*32*4];bitmap.CopyPixels(bytes,128,0);return Convert.ToBase64String(bytes);}
 [STAThread]public static void Main(){
  string root=AppDomain.CurrentDomain.BaseDirectory;try{
   var assembly=typeof(Engine).Assembly;
   Get=assembly.GetType("EverythingPro.ShellIcons").GetMethod("Get",BindingFlags.Static|BindingFlags.Public);
   Create=assembly.GetType("EverythingPro.FileIcons").GetMethod("Create",BindingFlags.Static|BindingFlags.Public);
   var unknown=Icon("file.unregistered-icon-policy-type",false);
   Expect(unknown!=null&&unknown.IsFrozen,"Unregistered files always receive a thread-safe fallback icon");
   var code=Fallback("file.ts",false,false);var config=Fallback("file.json",false,false);var image=Fallback("file.png",false,false);
   Expect(Pixels(code)!=Pixels(config)&&Pixels(config)!=Pixels(image),"Code, configuration and image fallback icons are distinct");
   Expect(Pixels(Fallback("file.TS",false,false))==Pixels(code),"File type mapping ignores extension case");
   Expect(Pixels(Fallback("Dockerfile",false,false))!=Pixels(unknown),"Extensionless known file names get a dedicated icon");
   Expect(Pixels(Fallback("report.pdf.lnk",false,true))!=Pixels(Fallback("file.unknown.lnk",false,true)),"Missing shortcuts infer their target type from compound extensions");
   var pdf=Icon(Path.Combine(root,"icon-fixtures","report.pdf.lnk"),false);
   var app=Icon(Path.Combine(root,"icon-fixtures","app.lnk"),false);
   Expect(pdf!=null&&app!=null&&Pixels(pdf)!=Pixels(app),"Two real shortcuts retain different target icons");
   Expect(Object.ReferenceEquals(Icon(Path.Combine(root,"icon-fixtures","report.pdf.lnk"),false),pdf),"Shortcut cache is keyed by full path");
   var folder=Icon("folder",true) as BitmapSource;
   Expect(folder!=null&&folder.PixelWidth>=48&&folder.PixelHeight>=48,"Native folder icon has enough pixels for 200 percent display scaling");
   string[] names={"file.ts","file.js","file.py","file.cs","file.json","Dockerfile","file.md","file.log","file.png","file.zip","file.mp3","file.mp4","file.pdf","file.docx","file.xyz","file.unknown","report.pdf.lnk"};
   var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){
    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(245,245,245)),null,new Rect(0,0,680,140));
    for(int i=0;i<names.Length;i++){
     int x=8+(i%9)*75,y=8+(i/9)*65;dc.DrawImage(Fallback(names[i],false,names[i].EndsWith(".lnk")),new Rect(x+17,y,32,32));
     var text=new FormattedText(names[i].Replace("file.",""),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,Brushes.DimGray,1.0);dc.DrawText(text,new Point(x,y+36));
    }
   }
   var preview=new RenderTargetBitmap(680,140,96,96,PixelFormats.Pbgra32);preview.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(preview));
   using(var output=File.Create(Path.Combine(root,"icon-preview.png")))encoder.Save(output);
  }catch(Exception error){Report.AppendLine("FAIL "+error);Environment.ExitCode=1;}
  finally{File.WriteAllText(Path.Combine(root,"icon-policy-result.txt"),Report.ToString());}
 }
}
