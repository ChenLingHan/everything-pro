using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using EverythingPro;

// Exercise the real WPF window lifecycle without showing test windows.
public static class WindowPolicy {
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]
 static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
 const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
 static readonly StringBuilder Report=new StringBuilder();
 static void Expect(bool condition,string name){if(!condition)throw new Exception(name);Report.AppendLine("PASS "+name);}
 static object Call(Program program,string method,params object[] args){return typeof(Program).GetMethod(method,Private).Invoke(program,args);}
 static TextBlock FindFileName(DependencyObject root,string name){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var child=VisualTreeHelper.GetChild(root,i);var text=child as TextBlock;
   if(text!=null&&text.Text==name)return text;
   var found=FindFileName(child,name);if(found!=null)return found;
  }
  return null;
 }
 static List<Result> Rows(int count){
  var rows=new List<Result>();for(int i=0;i<count;i++)rows.Add(new Result{Name="A long file name used to verify the available row width "+i,FullPath=@"D:\Fixture\Complete folder\File "+i+".pdf"});return rows;
 }
 [STAThread] public static void Main(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var program=new Program();
  typeof(Program).GetField("background",Private).SetValue(program,true);
  Call(program,"Initialize");
  var window=(Window)typeof(Program).GetField("window",Private).GetValue(program);
  Window other=null;
  app.Dispatcher.BeginInvoke(new Action(async()=>{
   try{
    Expect(!window.IsVisible,"Background startup does not display a window");
    window.Opacity=0;
    Call(program,"Show");
    await Task.Delay(60);
    IntPtr handle=new WindowInteropHelper(window).Handle;
    long style=GetWindowLongPtr(handle,-20).ToInt64();
    Expect(window.IsVisible&&window.Topmost&&(style&8)!=0,"Search is a native topmost window");
    Expect(!window.ShowInTaskbar&&(style&0x80)!=0&&(style&0x40000)==0,"No taskbar or Alt+Tab application icon");
    other=new Window{Opacity=0,ShowInTaskbar=false,Width=1,Height=1,WindowStyle=WindowStyle.None};
    other.Show();other.Activate();
    await Task.Delay(80);
    Expect(!window.IsActive,"Another window receives focus");
    Expect(window.IsVisible&&window.Topmost,"Switching applications leaves search visible and topmost");
    var escape=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent};
    window.RaiseEvent(escape);
    Expect(window.IsVisible,"Escape does not hide search");
    object[] message={handle,0x312,new IntPtr(7081),IntPtr.Zero,false};
    Call(program,"WindowMessage",message);
    Expect(!window.IsVisible,"Hotkey hides an inactive but visible search window");
    Call(program,"WindowMessage",message);
    Expect(window.IsVisible,"Hotkey shows the hidden search window");
    var search=(TextBox)window.FindName("Search");var results=(ListBox)window.FindName("Results");
    double originalWidth=window.Width,originalLeft=window.Left;
    search.Text="layout fixture";
    ((DispatcherTimer)typeof(Program).GetField("debounce",Private).GetValue(program)).Stop();
    var one=Rows(1);results.ItemsSource=one;Call(program,"Layout",false);window.UpdateLayout();
    double oneHeight=window.Height;
    var container=(ListBoxItem)results.ItemContainerGenerator.ContainerFromIndex(0);
    Expect(container!=null&&!ToolTipService.GetIsEnabled(container),"File rows do not display floating path tooltips");
    var fileName=FindFileName(container,one[0].Name);
    Expect(fileName!=null&&fileName.ActualWidth>results.ActualWidth-70,"File name uses the former folder and action column space");
    var mouseOverKey=(DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
    container.SetValue(mouseOverKey,true);await Dispatcher.Yield(DispatcherPriority.DataBind);
    Expect(fileName.Text==one[0].FullPath,"Hover replaces the file name with its path in the same row");
    container.SetValue(mouseOverKey,false);await Dispatcher.Yield(DispatcherPriority.DataBind);
    Expect(fileName.Text==one[0].Name&&window.Height==oneHeight,"Leaving the row restores its name without resizing");
    results.ItemsSource=Rows(2);Call(program,"Layout",false);window.UpdateLayout();double twoHeight=window.Height;
    results.ItemsSource=Rows(60);Call(program,"Layout",false);window.UpdateLayout();double manyHeight=window.Height;
    results.ItemsSource=Rows(100);Call(program,"Layout",false);window.UpdateLayout();
    Expect(twoHeight>oneHeight&&manyHeight>twoHeight,"Window grows with the number of search results");
    Expect(window.Height==manyHeight&&manyHeight<=420,"Large result sets use a bounded scrolling viewport");
    Expect(window.Width==originalWidth&&window.Left==originalLeft,"Result count does not move or widen the search box");
    var empty=(StackPanel)window.FindName("Empty");var emptyText=(TextBlock)window.FindName("EmptyTitle");
    Expect(empty.Children.Count==1&&emptyText.FontSize==fileName.FontSize,"Empty state has no icon and matches file name text size");
    search.Clear();window.UpdateLayout();
    Expect(window.Height==56&&window.Width==originalWidth&&window.Left==originalLeft,"Clearing search restores the compact bar without horizontal movement");
    var darkField=typeof(Program).GetField("dark",Private);bool originalDark=(bool)darkField.GetValue(program);
    foreach(bool dark in new[]{false,true}){
     darkField.SetValue(program,dark);Call(program,"ApplyTheme",false);
     var surface=(Border)window.FindName("Surface");var glass=surface.Background as SolidColorBrush;var rim=surface.BorderBrush as SolidColorBrush;
     Expect(glass!=null&&rim!=null&&surface.BorderThickness==new Thickness(1),"Single color glass and uniform thin border in "+(dark?"dark":"light")+" theme");
     Expect(glass.Color.R==glass.Color.G&&glass.Color.G==glass.Color.B&&rim.Color.R==rim.Color.G&&rim.Color.G==rim.Color.B,"Glass and border have neutral tones in "+(dark?"dark":"light")+" theme");
    }
    darkField.SetValue(program,originalDark);Call(program,"ApplyTheme",false);
    search.Text="Everything.exe";((DispatcherTimer)typeof(Program).GetField("debounce",Private).GetValue(program)).Stop();Call(program,"QueueSearch");
    var busyField=typeof(Program).GetField("busy",Private);
    for(int i=0;i<100&&(bool)busyField.GetValue(program);i++)await Task.Delay(50);
    Expect(!(bool)busyField.GetValue(program)&&results.Items.Count>0&&results.SelectedIndex==-1,"Real search results arrive without a preselected first row");
    Expect(!((Button)window.FindName("OpenButton")).IsEnabled&&!((Button)window.FindName("RevealButton")).IsEnabled,"File actions wait for an explicit selection");
    var down=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),Environment.TickCount,Key.Down){RoutedEvent=Keyboard.PreviewKeyDownEvent};window.RaiseEvent(down);
    Expect(results.SelectedIndex==0&&((Button)window.FindName("OpenButton")).IsEnabled,"Down arrow explicitly selects the first result and enables opening");
    search.Text="Everything";((DispatcherTimer)typeof(Program).GetField("debounce",Private).GetValue(program)).Stop();
    Expect(results.SelectedIndex==-1&&!((Button)window.FindName("OpenButton")).IsEnabled,"Editing a query clears the previous selection");
    search.Text="lnk";((DispatcherTimer)typeof(Program).GetField("debounce",Private).GetValue(program)).Stop();
    foreach(Button button in ((StackPanel)window.FindName("Filters")).Children)if(Convert.ToString(button.Content)=="应用")button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    for(int i=0;i<400&&(bool)busyField.GetValue(program);i++)await Task.Delay(50);
    Expect(!(bool)busyField.GetValue(program)&&results.Items.Count>0,"Applications tab completes a real shortcut search");
    var classify=typeof(Engine).Assembly.GetType("EverythingPro.ApplicationShortcuts").GetMethod("IsApplication",BindingFlags.Public|BindingFlags.Static);
    bool onlyApplications=true;foreach(Result row in results.Items)if(!(bool)classify.Invoke(null,new object[]{row.FullPath}))onlyApplications=false;
    Expect(onlyApplications&&results.SelectedIndex==-1,"Applications tab excludes non-app shortcuts without preselecting a result");
    ((Button)window.FindName("HideButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Expect(!window.IsVisible,"Close button hides search");
    Expect(((Border)window.FindName("Surface")).CornerRadius.TopLeft==16,"Outer corner radius is 16");
   }catch(Exception error){Report.AppendLine("FAIL "+error);Environment.ExitCode=1;}
   finally{
    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window-policy-result.txt"),Report.ToString());
    if(other!=null)other.Close();Call(program,"Quit");
   }
  }));
  app.Run();
 }
}
