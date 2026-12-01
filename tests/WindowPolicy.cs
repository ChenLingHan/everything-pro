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
 [DllImport("user32.dll")]static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
 [DllImport("user32.dll")]static extern bool AreDpiAwarenessContextsEqual(IntPtr first,IntPtr second);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr window);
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
 static T Find<T>(DependencyObject root,string name) where T:FrameworkElement {
  var element=root as T;if(element!=null&&element.Name==name)return element;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var found=Find<T>(VisualTreeHelper.GetChild(root,i),name);if(found!=null)return found;}return null;
 }
 [STAThread] public static void Main(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var program=new Program();
  typeof(Program).GetField("background",Private).SetValue(program,true);
  try{Call(program,"Initialize");}catch(Exception error){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window-policy-result.txt"),"FAIL Initialization: "+error);Environment.ExitCode=1;return;}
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
    Expect(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle),new IntPtr(-4)),"Window uses Per-Monitor V2 DPI awareness");
    Expect(Math.Abs(PresentationSource.FromVisual(window).CompositionTarget.TransformToDevice.M11*96-GetDpiForWindow(handle))<1,"WPF render resolution matches the window native DPI");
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
    var placeholder=(TextBox)window.FindName("Placeholder");
    window.UpdateLayout();
    var emptyCaret=search.GetRectFromCharacterIndex(0);var hintCaret=placeholder.GetRectFromCharacterIndex(0);
    Point emptyPoint=search.TranslatePoint(emptyCaret.TopLeft,window),hintPoint=placeholder.TranslatePoint(hintCaret.TopLeft,window);
    Expect(Math.Abs(emptyPoint.Y-hintPoint.Y)<0.6&&Math.Abs(emptyCaret.Height-hintCaret.Height)<0.6,"Empty caret and placeholder use matching line metrics");
    Expect(hintPoint.X-emptyPoint.X>=2,"Placeholder leaves a visible gap after the input caret");
    foreach(string sample in new[]{"南京","Everything","南京 Pro"}){
     search.Text=sample;((DispatcherTimer)typeof(Program).GetField("debounce",Private).GetValue(program)).Stop();window.UpdateLayout();
     var rect=search.GetRectFromCharacterIndex(0);var point=search.TranslatePoint(rect.TopLeft,window);
     Expect(Math.Abs(point.X-emptyPoint.X)<0.6&&Math.Abs(point.Y-emptyPoint.Y)<0.6&&Math.Abs(rect.Height-emptyCaret.Height)<0.6,"Caret alignment remains stable for "+sample);
     Expect(placeholder.Visibility==Visibility.Collapsed,"Typing hides the placeholder");
    }
    search.Clear();window.UpdateLayout();
    Expect(placeholder.Visibility==Visibility.Visible&&search.FontSize==14,"Clearing restores the aligned hint without changing text size");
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
    var actions=Find<StackPanel>(container,"RowActions");
    Expect(actions!=null&&actions.Visibility==Visibility.Collapsed,"Inline actions are hidden and reserve no space before hover");
    container.SetValue(mouseOverKey,true);await Dispatcher.Yield(DispatcherPriority.DataBind);
    window.UpdateLayout();
    Expect(fileName.Text==one[0].FullPath,"Hover replaces the file name with its path in the same row");
    var reveal=Find<Button>(container,"RowReveal");var open=Find<Button>(container,"RowOpen");
    Expect(actions.Visibility==Visibility.Visible&&reveal.IsEnabled&&open.IsEnabled,"Hover exposes both row actions without requiring selection");
    Expect(fileName.ActualWidth+actions.ActualWidth<results.ActualWidth&&window.Height==oneHeight,"Hover actions fit beside the path without resizing the window");
    container.SetValue(mouseOverKey,false);await Dispatcher.Yield(DispatcherPriority.DataBind);
    window.UpdateLayout();
    Expect(fileName.Text==one[0].Name&&window.Height==oneHeight,"Leaving the row restores its name without resizing");
    Expect(actions.Visibility==Visibility.Collapsed&&fileName.ActualWidth>results.ActualWidth-70,"Leaving the row restores the full name width");
    results.ItemsSource=Rows(2);Call(program,"Layout",false);window.UpdateLayout();double twoHeight=window.Height;
    var second=(ListBoxItem)results.ItemContainerGenerator.ContainerFromIndex(1);second.SetValue(mouseOverKey,true);await Dispatcher.Yield(DispatcherPriority.DataBind);window.UpdateLayout();
    results.SelectedIndex=0;var expected=(Result)second.DataContext;
    Result actedOn=null;ICommand actionCommand=null;
    ExecutedRoutedEventHandler intercept=(s,e)=>{if(e.Command==window.Resources["RowOpenCommand"]||e.Command==window.Resources["RowRevealCommand"]){actedOn=e.Parameter as Result;actionCommand=e.Command;e.Handled=true;}};
    CommandManager.AddPreviewExecutedHandler(window,intercept);
    try{
     foreach(string action in new[]{"RowOpen","RowReveal"}){
      var button=Find<Button>(second,action);typeof(Button).GetMethod("OnClick",Private).Invoke(button,null);
      Expect(Object.ReferenceEquals(actedOn,expected)&&actionCommand==window.Resources[action+"Command"],action+" click acts on the hovered row instead of the selected row");
      Expect(results.SelectedIndex==0,"Inline action leaves the previous selection unchanged");
      Expect((bool)typeof(Program).GetMethod("FromButton",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{button}),"Inline button sources are excluded from row double-click opening");
     }
    }finally{CommandManager.RemovePreviewExecutedHandler(window,intercept);second.SetValue(mouseOverKey,false);}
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
