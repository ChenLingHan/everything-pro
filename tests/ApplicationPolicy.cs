using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using EverythingPro;

public static class ApplicationPolicy {
 static readonly StringBuilder Report=new StringBuilder();
 static void Expect(bool value,string name){if(!value)throw new Exception(name);Report.AppendLine("PASS "+name);}
 [STAThread]public static void Main(){
  string root=AppDomain.CurrentDomain.BaseDirectory,fixtures=Path.Combine(root,"application-fixtures");
  try{
   var method=typeof(Engine).Assembly.GetType("EverythingPro.ApplicationShortcuts").GetMethod("IsApplication",BindingFlags.Static|BindingFlags.Public);
   Func<string,bool> application=name=>(bool)method.Invoke(null,new object[]{Path.Combine(fixtures,name)});
   string query="parent:\""+fixtures+"\"";uint total=0;
   var rows=Task.Run(()=>Engine.Search(query,out total,true)).Result;
   Expect(total==3&&rows.Count==3,"Application count excludes document, folder, broken and unreadable shortcuts");
   Expect(rows.Exists(row=>row.Name=="z-app.lnk")&&rows.Exists(row=>row.Name=="direct.exe"),"Applications beyond the first shortcut page remain discoverable");
   Expect(!rows.Exists(row=>row.Name.StartsWith("a")||row.Name.StartsWith("b")),"Non-application shortcuts do not leak into application results");
   Expect(application("z-app.lnk"),"An executable shortcut is classified as an application");
   Expect(!application("a000-doc.lnk")&&!application("b-folder.exe.lnk"),"Shortcut names cannot turn documents or folders into applications");
   Expect(!application("b-missing.lnk")&&!application("b-unreadable.lnk"),"Broken or unreadable targets are skipped without breaking search");
   var links=Engine.Search(query+" lnk",out total,true);
   Expect(total==2&&links.Count==2,"Searching lnk in Applications returns only application shortcuts");
   Expect(application("z-cached.lnk"),"Application classification is cached");
   File.WriteAllText(Path.Combine(fixtures,"z-cached.lnk"),"changed shortcut");
   Expect(!application("z-cached.lnk"),"Changing a shortcut invalidates its classification cache");
   var all=Engine.Search(query,out total);
   Expect(total>=275&&all.Count==100,"All-files search remains unfiltered and resets pagination");
  }catch(Exception error){Report.AppendLine("FAIL "+error);Environment.ExitCode=1;}
  finally{File.WriteAllText(Path.Combine(root,"application-policy-result.txt"),Report.ToString());}
 }
}
