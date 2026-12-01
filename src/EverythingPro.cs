using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace EverythingPro {
public sealed class Program {
 const int HotkeyId=7081, ShowMessage=0x8051, QuitMessage=0x8052;
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string type,string title);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int message,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll",SetLastError=true)] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
 [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int ellipseWidth,int ellipseHeight);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
 [StructLayout(LayoutKind.Sequential)] struct Margins {public int Left,Right,Top,Bottom;}
 [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);
 [StructLayout(LayoutKind.Sequential)] struct Accent {public int State,Flags;public uint Color;public int Animation;}
 [StructLayout(LayoutKind.Sequential)] struct CompositionData {public int Attribute;public IntPtr Data;public int Size;}
 [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h,ref CompositionData data);
 Window window;
 TextBox search;
 ListBox results;
 HwndSource source;
 IntPtr handle;
 DispatcherTimer debounce;
 string filter="",hotkey="Alt+Space",pending;
 int generation,transparency=35;
 bool background,ready,busy,quitting,dark=true,pendingApplications;
 readonly string root=AppDomain.CurrentDomain.BaseDirectory;
 T Get<T>(string name) where T:class {return window.FindName(name) as T;}
 void SetText(string name,string value){Get<TextBlock>(name).Text=value;}

 [STAThread] public static void Main(string[] args){
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>{try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"error.log"),DateTime.Now+" "+e.ExceptionObject+Environment.NewLine);}catch{}};
  if(args.Length>0&&args[0]=="--check"){Check(args);return;}
  if(Array.IndexOf(args,"--quit")>=0){PostMessage(FindWindow(null,"Everything Pro"),QuitMessage,IntPtr.Zero,IntPtr.Zero);return;}
  bool first;
  using(var mutex=new Mutex(true,@"Local\EverythingPro.Spotlight",out first)){
   if(!first){if(Array.IndexOf(args,"--background")<0)PostMessage(FindWindow(null,"Everything Pro"),ShowMessage,IntPtr.Zero,IntPtr.Zero);return;}
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var program=new Program{background=Array.IndexOf(args,"--background")>=0};
   program.Initialize();app.Run();
  }
 }
 static void Check(string[] args){
  try{uint total;var rows=Engine.Search(args.Length>1?args[1]:"Everything.exe",out total);var report="OK total="+total+" returned="+rows.Count+Environment.NewLine;foreach(var row in rows)report+=row.FullPath+Environment.NewLine;File.WriteAllText("check-result.txt",report);}
  catch(Exception e){File.WriteAllText("check-result.txt","FAIL "+e);Environment.ExitCode=1;}
 }
 void Initialize(){
  Engine.Start();
  using(var stream=File.OpenRead(Path.Combine(root,"SearchWindow.xaml")))window=(Window)XamlReader.Load(stream);
  try{if(File.Exists(Path.Combine(root,"theme.txt")))dark=File.ReadAllText(Path.Combine(root,"theme.txt")).Trim()!="light";}catch{}
  try{int saved;if(Int32.TryParse(File.ReadAllText(Path.Combine(root,"transparency.txt")),out saved))transparency=Math.Max(10,Math.Min(85,saved));}catch{}
  ApplyTheme(false);
  window.ShowInTaskbar=false;window.Topmost=true;
  search=Get<TextBox>("Search");results=Get<ListBox>("Results");
  debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(130)};
  debounce.Tick+=(s,e)=>{debounce.Stop();QueueSearch();};
  search.TextChanged+=(s,e)=>SearchChanged();
  window.PreviewKeyDown+=KeyDown;
  results.SelectionChanged+=(s,e)=>UpdateDetails();
  window.CommandBindings.Add(new CommandBinding((ICommand)window.Resources["RowOpenCommand"],(s,e)=>{Execute(e.Parameter as Result,false);e.Handled=true;},(s,e)=>{e.CanExecute=e.Parameter is Result;e.Handled=true;}));
  window.CommandBindings.Add(new CommandBinding((ICommand)window.Resources["RowRevealCommand"],(s,e)=>{Execute(e.Parameter as Result,true);e.Handled=true;},(s,e)=>{e.CanExecute=e.Parameter is Result;e.Handled=true;}));
  // Pointer selection must not scroll the focused row away from the click.
  // Keyboard navigation keeps the explicit ScrollIntoView call below.
  results.AddHandler(FrameworkElement.RequestBringIntoViewEvent,new RequestBringIntoViewEventHandler((s,e)=>{if(Mouse.LeftButton==MouseButtonState.Pressed)e.Handled=true;}));
  results.MouseDoubleClick+=(s,e)=>{if(!FromButton(e.OriginalSource as DependencyObject)&&ItemsControl.ContainerFromElement(results,e.OriginalSource as DependencyObject) is ListBoxItem)Execute(results.SelectedItem as Result,false);};
  results.PreviewMouseRightButtonDown+=(s,e)=>{
   var item=ItemsControl.ContainerFromElement(results,e.OriginalSource as DependencyObject) as ListBoxItem;
   if(item==null)return;results.SelectedItem=item.DataContext;ShowActions(item);e.Handled=true;
  };
  Get<Button>("OpenButton").Click+=(s,e)=>Execute(results.SelectedItem as Result,false);
  Get<Button>("RevealButton").Click+=(s,e)=>Execute(results.SelectedItem as Result,true);
  Get<Button>("Settings").Click+=(s,e)=>ShowSettings();
  Get<Button>("HideButton").Click+=(s,e)=>window.Hide();
  foreach(Button button in Get<StackPanel>("Filters").Children){button.Click+=(s,e)=>{filter=(string)button.Tag;PaintFilters();generation++;QueueSearch();search.Focus();};}
  window.Deactivated+=(s,e)=>KeepOnTop();
  window.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;window.Hide();}};
  window.SizeChanged+=(s,e)=>window.Dispatcher.BeginInvoke(new Action(ApplyShape),DispatcherPriority.Loaded);
  window.DpiChanged+=(s,e)=>window.Dispatcher.BeginInvoke(new Action(()=>{Layout(false);ApplyShape();}),DispatcherPriority.Loaded);
  
  window.SourceInitialized+=(s,e)=>{
   handle=new WindowInteropHelper(window).Handle;source=HwndSource.FromHwnd(handle);source.AddHook(WindowMessage);ConfigureFloatingWindow();ApplyGlass();
   try{if(File.Exists(Path.Combine(root,"hotkey.txt")))hotkey=File.ReadAllText(Path.Combine(root,"hotkey.txt")).Trim();}catch{}
   if(!SetHotkey(hotkey,false)&&!SetHotkey("Ctrl+Alt+E",false))Get<TextBlock>("HotkeyLabel").Text="快捷键被占用";
  };
  if(background)window.Opacity=0;
  window.Show();
  ready=true;PaintFilters();Layout(true);
  if(background){window.Hide();window.Opacity=1;}else{window.Dispatcher.BeginInvoke(new Action(Show));}
 }
 void SearchChanged(){
  generation++;debounce.Stop();Get<FrameworkElement>("Placeholder").Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
  results.SelectedIndex=-1;UpdateDetails();
  if(search.Text.Trim().Length==0){filter="";PaintFilters();pending=null;results.ItemsSource=null;SetText("Count","");UpdateDetails();Layout(false);return;}
  if(results.Items.Count==0)Empty("正在搜索…",null);
  Layout(false);debounce.Start();
 }
 void PaintFilters(){
  foreach(Button button in Get<StackPanel>("Filters").Children)System.Windows.Controls.Primitives.Selector.SetIsSelected(button,(string)button.Tag==filter);
 }
 void ApplyTheme(bool save){
  Action<string,string> brush=(key,value)=>window.Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  brush("Text",dark?"#EDF3FC":"#1F3248");brush("Muted",dark?"#A8B6C9":"#677C94");brush("Accent",dark?"#AFD7FF":"#226DA9");brush("Line",dark?"#24FFFFFF":"#3580A1BF");brush("Subtle",dark?"#0AFFFFFF":"#24FFFFFF");brush("Hover",dark?"#18FFFFFF":"#55FFFFFF");brush("Selection",dark?"#354D9DDF":"#608FC3EF");brush("Primary",dark?"#B7D9F6":"#357FB8");brush("PrimaryText",dark?"#18354D":"#FFFFFF");brush("PrimaryHover",dark?"#CAE5FF":"#438DC7");brush("PrimaryPressed",dark?"#99C4E9":"#226DA4");
  byte alpha=(byte)Math.Round(255*(1-transparency/100.0));
  Color tint=(Color)ColorConverter.ConvertFromString(dark?"#222222":"#F5F5F5");tint.A=alpha;
  window.Resources["Glass"]=new SolidColorBrush(tint);
  brush("Rim",dark?"#50FFFFFF":"#50808080");
  if(source!=null)ApplyGlass();if(ready)PaintFilters();if(save)File.WriteAllText(Path.Combine(root,"theme.txt"),dark?"dark":"light");
 }
 void QueueSearch(){
  if(!ready)return;pendingApplications=filter=="ext:exe;lnk";pending=((pendingApplications?"":filter)+" "+search.Text.Trim()).Trim();if(pending.Length==0&&!pendingApplications){pending=null;Layout(false);return;}if(!busy)SearchNext();
 }
 async void SearchNext(){
  if(pending==null)return;
  busy=true;string query=pending;bool applicationsOnly=pendingApplications;pending=null;int version=generation;
  try{
   uint total=0;var rows=await Task.Run(()=>Engine.Search(query,out total,applicationsOnly));
   if(version==generation){results.ItemsSource=rows;SetText("Count",total.ToString("N0")+" 个结果");Get<TextBlock>("Count").ToolTip=total>100?"显示前 100 项":null;
    Get<StackPanel>("Empty").Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
    results.SelectedIndex=-1;UpdateDetails();
    if(rows.Count==0)Empty("未找到匹配项",null);
    Layout(false);
   }
  }catch(Exception e){if(version==generation){results.ItemsSource=null;Empty("Everything 暂未连接",e.Message);Layout(false);}}
  finally{busy=false;if(pending!=null)SearchNext();}
 }
 void Empty(string text,string tooltip){Get<StackPanel>("Empty").Visibility=Visibility.Visible;SetText("EmptyTitle",text);Get<TextBlock>("EmptyTitle").ToolTip=tooltip;}
 void Layout(bool relocate){
  if(!ready)return;
  bool expanded=search.Text.Trim().Length>0||filter.Length>0;int count=results.Items.Count;
  bool hasRows=expanded&&count>0;
  Get<RowDefinition>("ToolsRow").Height=new GridLength(expanded?34:0);
  Get<RowDefinition>("ResultsRow").Height=expanded?new GridLength(1,GridUnitType.Star):new GridLength(0);
  Get<RowDefinition>("FooterRow").Height=new GridLength(hasRows?36:0);
  Get<Grid>("TitleBar").Visibility=Get<Grid>("Body").Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
  Get<Border>("Footer").Visibility=hasRows?Visibility.Visible:Visibility.Collapsed;
  Get<Border>("Surface").CornerRadius=new CornerRadius(16);
  var screen=(relocate?Forms.Screen.FromPoint(Forms.Cursor.Position):Forms.Screen.FromHandle(handle)).WorkingArea;
  var matrix=source.CompositionTarget.TransformToDevice;double sx=matrix.M11,sy=matrix.M22;
  // Grow by complete rows, then scroll once the screen-relative height limit is reached.
  double heightLimit=Math.Min(420,Math.Max(56,screen.Height/sy-48));
  int visibleRows=Math.Max(1,(int)Math.Floor((heightLimit-126-8)/38));
  double body=hasRows?Math.Min(count,visibleRows)*38+8:44;
  window.Width=Math.Min(520,screen.Width/sx-20);
  window.Height=Math.Min(expanded?body+(hasRows?126:90):56,screen.Height/sy-20);
  if(relocate||!window.IsVisible){window.Left=screen.Left/sx+(screen.Width/sx-window.Width)/2;window.Top=screen.Top/sy+Math.Min(24,Math.Max(0,screen.Height/sy-window.Height));}
 }
 void ApplyGlass(){
  source.CompositionTarget.BackgroundColor=Colors.Transparent;source.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
  int light=dark?1:0,rounded=1,none=1,noBorder=unchecked((int)0xFFFFFFFE);DwmSetWindowAttribute(handle,20,ref light,4);DwmSetWindowAttribute(handle,33,ref rounded,4);DwmSetWindowAttribute(handle,38,ref none,4);DwmSetWindowAttribute(handle,2,ref none,4);DwmSetWindowAttribute(handle,34,ref noBorder,4);
  if(!window.AllowsTransparency){var margins=new Margins{Left=-1,Right=-1,Top=-1,Bottom=-1};DwmExtendFrameIntoClientArea(handle,ref margins);}
  // The system acrylic layer was filling this HWND opaquely, unlike WPF popups.
  // Disable it so all surfaces use the same per-pixel alpha as the settings menu.
  var accent=new Accent{State=0,Flags=0,Color=0};IntPtr memory=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Accent)));
  try{Marshal.StructureToPtr(accent,memory,false);var data=new CompositionData{Attribute=19,Data=memory,Size=Marshal.SizeOf(typeof(Accent))};if(SetWindowCompositionAttribute(handle,ref data)==0)Get<Border>("Surface").Background=(Brush)window.Resources["Glass"];}finally{Marshal.FreeHGlobal(memory);}
 }
 void ApplyShape(){
  if(handle==IntPtr.Zero||source==null)return;
  var matrix=source.CompositionTarget.TransformToDevice;int width=(int)Math.Ceiling(window.Width*matrix.M11),height=(int)Math.Ceiling(window.Height*matrix.M22);
  int radius=(int)Math.Ceiling(16*matrix.M11);

  IntPtr region=CreateRoundRectRgn(0,0,width+1,height+1,radius*2,radius*2);
  if(region==IntPtr.Zero)return;
  int result=SetWindowRgn(handle,region,true);if(result==0)DeleteObject(region);

 }
 void ConfigureFloatingWindow(){
  // WS_EX_TOOLWINDOW keeps this launcher out of the taskbar and Alt+Tab.
  long style=GetWindowLongPtr(handle,-20).ToInt64();
  SetWindowLongPtr(handle,-20,new IntPtr((style|0x80L)&~0x40000L));
  KeepOnTop();
 }
 void KeepOnTop(){if(handle!=IntPtr.Zero)SetWindowPos(handle,new IntPtr(-1),0,0,0,0,0x13);}
 void Show(){window.ShowInTaskbar=false;window.Topmost=true;Layout(true);window.Show();ShowWindow(handle,5);KeepOnTop();window.Activate();SetForegroundWindow(handle);search.Focus();search.SelectAll();window.Dispatcher.BeginInvoke(new Action(ApplyShape),DispatcherPriority.Loaded);}
 IntPtr WindowMessage(IntPtr h,int message,IntPtr wp,IntPtr lp,ref bool handled){
  if(message==0x312&&wp.ToInt32()==HotkeyId){if(window.IsVisible)window.Hide();else Show();handled=true;}
  if(message==ShowMessage){Show();handled=true;}if(message==QuitMessage){Quit();handled=true;}return IntPtr.Zero;
 }
 void KeyDown(object sender,KeyEventArgs e){
  if(e.Key==Key.F6){dark=!dark;ApplyTheme(true);e.Handled=true;}
  else if(e.Key==Key.F7||e.Key==Key.F8){transparency=Math.Max(10,Math.Min(85,transparency+(e.Key==Key.F8?5:-5)));ApplyTheme(false);File.WriteAllText(Path.Combine(root,"transparency.txt"),transparency.ToString());e.Handled=true;}
  else if(e.Key==Key.Escape){e.Handled=true;}
  else if(e.Key==Key.Down||e.Key==Key.Up){if(results.Items.Count>0){results.SelectedIndex=results.SelectedIndex<0?(e.Key==Key.Down?0:results.Items.Count-1):Math.Max(0,Math.Min(results.Items.Count-1,results.SelectedIndex+(e.Key==Key.Down?1:-1)));results.ScrollIntoView(results.SelectedItem);}e.Handled=true;}
  else if(e.Key==Key.Enter){Execute(results.SelectedItem as Result,(Keyboard.Modifiers&ModifierKeys.Control)!=0);e.Handled=true;}
  else if(e.Key==Key.OemComma&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){ShowSettings();e.Handled=true;}
  else if(e.Key==Key.K&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){ShowActions(Get<Button>("OpenButton"));e.Handled=true;}
  else if(e.Key==Key.L&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){search.Focus();search.SelectAll();e.Handled=true;}
 }
 void Execute(Result row,bool reveal){
  if(row==null)return;
  try{if(reveal)Process.Start("explorer.exe","/select,\""+row.FullPath+"\"");else Process.Start(new ProcessStartInfo(row.FullPath){UseShellExecute=true});KeepOnTop();}
  catch(Exception e){var menu=new ContextMenu();menu.Items.Add(new MenuItem{Header="无法打开文件",IsEnabled=false});menu.Items.Add(new MenuItem{Header=e.Message,IsEnabled=false});menu.PlacementTarget=Get<Button>("OpenButton");menu.IsOpen=true;}
 }
 void UpdateDetails(){bool selected=results.SelectedItem!=null;Get<Button>("OpenButton").IsEnabled=Get<Button>("RevealButton").IsEnabled=selected;}
 static bool FromButton(DependencyObject element){
  while(element!=null){if(element is Button)return true;var content=element as FrameworkContentElement;element=content!=null?content.Parent:VisualTreeHelper.GetParent(element);}return false;
 }
 bool SetHotkey(string value,bool save){
  uint modifier,key;switch(value){case "Alt+Space":modifier=1;key=32;break;case "Ctrl+Shift+S":modifier=6;key=0x53;break;case "Ctrl+Alt+E":modifier=3;key=0x45;break;default:return false;}
  UnregisterHotKey(handle,HotkeyId);if(!RegisterHotKey(handle,HotkeyId,modifier|0x4000,key))return false;
  hotkey=value;SetText("HotkeyLabel",value.Replace("+"," + "));if(save)File.WriteAllText(Path.Combine(root,"hotkey.txt"),value);return true;
 }
 bool StartupEnabled(){using(var key=Registry.CurrentUser.OpenSubKey(RunKey)){return key!=null&&Convert.ToString(key.GetValue("EverythingPro")).IndexOf(typeof(Program).Assembly.Location,StringComparison.OrdinalIgnoreCase)>=0;}}
 void SetStartup(bool enabled){using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){if(enabled)key.SetValue("EverythingPro","\""+typeof(Program).Assembly.Location+"\" --background");else key.DeleteValue("EverythingPro",false);}}
 void ShowSettings(){
  var menu=new ContextMenu();foreach(string value in new[]{"Alt+Space","Ctrl+Shift+S","Ctrl+Alt+E"}){var item=new MenuItem{Header=value,IsCheckable=true,IsChecked=value==hotkey};item.Click+=(s,e)=>{string old=hotkey;try{if(!SetHotkey(value,true)){SetHotkey(old,false);Get<TextBlock>("HotkeyLabel").ToolTip="该快捷键被其他程序占用";}}catch(Exception error){Get<TextBlock>("HotkeyLabel").ToolTip=error.Message;}};menu.Items.Add(item);}
  menu.Items.Add(new Separator());foreach(bool useDark in new[]{true,false}){var theme=new MenuItem{Header=useDark?"深色玻璃":"浅色玻璃",InputGestureText="F6",IsCheckable=true,IsChecked=useDark==dark};theme.Click+=(s,e)=>{dark=useDark;ApplyTheme(true);};menu.Items.Add(theme);}
  menu.Items.Add(new Separator());
  var transparencyBox=new StackPanel{Width=176,Margin=new Thickness(2,3,2,3)};
  var transparencyLabel=new TextBlock{Text="透明度  "+transparency+"%",FontSize=11,Margin=new Thickness(0,0,0,7)};
  var slider=new Slider{Minimum=10,Maximum=85,Value=transparency,Width=176,SmallChange=5,LargeChange=10,TickFrequency=5,IsSnapToTickEnabled=true,ToolTip="调节玻璃透明度"};
  slider.ValueChanged+=(s,e)=>{transparency=(int)e.NewValue;transparencyLabel.Text="透明度  "+transparency+"%";ApplyTheme(false);};
  slider.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,new System.Windows.Controls.Primitives.DragCompletedEventHandler((s,e)=>File.WriteAllText(Path.Combine(root,"transparency.txt"),transparency.ToString())));
  slider.PreviewKeyUp+=(s,e)=>File.WriteAllText(Path.Combine(root,"transparency.txt"),transparency.ToString());
  transparencyBox.Children.Add(transparencyLabel);transparencyBox.Children.Add(slider);menu.Items.Add(new MenuItem{Header=transparencyBox,StaysOpenOnClick=true});
  menu.Closed+=(s,e)=>File.WriteAllText(Path.Combine(root,"transparency.txt"),transparency.ToString());
  menu.Items.Add(new Separator());var startup=new MenuItem{Header="开机启动",IsCheckable=true,IsChecked=StartupEnabled()};startup.Click+=(s,e)=>{try{SetStartup(startup.IsChecked);}catch(Exception error){startup.ToolTip=error.Message;}};menu.Items.Add(startup);
  menu.Items.Add(new Separator());var exit=new MenuItem{Header="退出 Everything Pro"};exit.Click+=(s,e)=>Quit();menu.Items.Add(exit);menu.PlacementTarget=Get<Button>("Settings");menu.IsOpen=true;
 }
 void ShowActions(FrameworkElement anchor){
  var row=results.SelectedItem as Result;if(row==null)return;var menu=new ContextMenu();var open=new MenuItem{Header="打开",InputGestureText="Enter"};open.Click+=(s,e)=>Execute(row,false);menu.Items.Add(open);var reveal=new MenuItem{Header="在文件夹中显示",InputGestureText="Ctrl+Enter"};reveal.Click+=(s,e)=>Execute(row,true);menu.Items.Add(reveal);var copy=new MenuItem{Header="复制路径"};copy.Click+=(s,e)=>Clipboard.SetText(row.FullPath);menu.Items.Add(copy);menu.PlacementTarget=anchor;menu.IsOpen=true;
 }
 void Quit(){if(quitting)return;quitting=true;debounce.Stop();UnregisterHotKey(handle,HotkeyId);source.RemoveHook(WindowMessage);window.Close();Application.Current.Shutdown();}
}
}
