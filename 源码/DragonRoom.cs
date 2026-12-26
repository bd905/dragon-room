using System;
using System.Windows.Media.Animation;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Linq;
using D=System.Collections.Generic.Dictionary<string,object>;
partial class Dragon : Window {
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DragonRoom");
 static string pref=Path.Combine(dir,"prefs.txt");
 static string hostPath="";
 static JavaScriptSerializer Json(){return new JavaScriptSerializer();}
 static object get(object obj,string k){var d=obj as D;return d!=null&&d.ContainsKey(k)?d[k]:null;}
 static string cli(){
  var paths=new List<string>();
  if(hostPath!="")paths.Add(Path.Combine(Path.GetDirectoryName(hostPath),"resources","codex.exe"));
  foreach(var proc in Process.GetProcessesByName("ChatGPT"))using(proc)try{paths.Add(Path.Combine(Path.GetDirectoryName(proc.MainModule.FileName),"resources","codex.exe"));}catch{}
  foreach(var path in Environment.GetEnvironmentVariable("PATH").Split(';'))if(path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0)paths.Add(Path.Combine(path,"codex.exe"));
  return paths.FirstOrDefault(f=>f.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps","OpenAI.Codex_"),StringComparison.OrdinalIgnoreCase)&&File.Exists(f));
 }
 static string parse(object r){
  var pools=get(r,"rateLimitsByLimitId");var limit=pools==null?get(r,"rateLimits"):get(pools,"codex");
  var lines=new List<string>();
  foreach(var k in new[]{"primary","secondary"}){
   var a=get(limit,k);if(get(a,"usedPercent")==null)continue;
   int m=Convert.ToInt32(get(a,"windowDurationMins"));
   string label=m<=0?(k=="primary"?"主周期":"次周期"):m==10080?"每周":m%1440==0?m/1440+" 天":m%60==0?m/60+" 小时":m+" 分钟";
   var left=Math.Max(0,Math.Min(100,100-Convert.ToDouble(get(a,"usedPercent"))));
   string reset=get(a,"resetsAt")==null?"":DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(get(a,"resetsAt"))).LocalDateTime.ToString("M/d HH:mm");
   lines.Add(label+"|"+left.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"|"+reset);
  }
  return lines.Count==0?"暂无额度窗口":String.Join("\n",lines);
 }
 static string query(){
  string file=cli();if(file==null)return "请先打开 Codex";
  var si=new ProcessStartInfo(file,"app-server --stdio"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
  si.EnvironmentVariables["DRAGON_ROOM_QUERY"]="1";
  try{var proxy=System.Net.WebRequest.GetSystemWebProxy().GetProxy(new Uri("https://chatgpt.com"));
   if(proxy.IsLoopback&&proxy.Scheme=="http"&&String.IsNullOrEmpty(si.EnvironmentVariables["HTTPS_PROXY"]))si.EnvironmentVariables["HTTPS_PROXY"]=proxy.AbsoluteUri;
  }catch{}
  using(var p=new Process{StartInfo=si}){
   p.Start();p.ErrorDataReceived+=(s,e)=>{};p.BeginErrorReadLine();
   using(var timeout=new System.Threading.Timer(o=>{try{if(!p.HasExited)p.Kill();}catch{}},null,35000,Timeout.Infinite)){
    try{
     p.StandardInput.WriteLine(Json().Serialize(new{id=1,method="initialize",@params=new{clientInfo=new{name="dragon_room",title="Dragon Room",version="1.0.0"}}}));
     string line;
     while((line=p.StandardOutput.ReadLine())!=null){
      var msg=Json().DeserializeObject(line);string id=""+get(msg,"id");
      if(id=="1"){
       if(get(msg,"error")!=null)return "连接 Codex 失败";
       p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
       p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
      }
      if(id=="2")return get(msg,"error")==null?parse(get(msg,"result")):"查询失败，请检查网络或登录";
     }
     return "连接超时，请稍后重试";
    }finally{try{p.StandardInput.Close();if(!p.WaitForExit(1800))p.Kill();}catch{}}
   }
  }
 }
 static DateTime stamp=DateTime.MinValue;
 static string result="";
 static object gate=new object();
 static string usage(){
  lock(gate){
   if((DateTime.Now-stamp).TotalSeconds<(result.Contains("|")?60:8))return result;
   try{result=query();}catch{result="额度暂不可用，请稍后重试";}
   stamp=DateTime.Now;return result;
  }
 }
 static string summary(string raw){
  return String.Join("；",raw.Split('\n').Select(x=>{var a=x.Split('|');return a.Length<3?x:a[0]+" 剩余 "+a[1]+"% "+a[2]+" 重置";}));
 }
 static void serve(){
  using(var input=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8))
  using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true}){
   string line;
   while((line=input.ReadLine())!=null){
    try{
     var m=Json().DeserializeObject(line);var id=get(m,"id");if(id==null)continue;
     object body=null;
     switch(""+get(m,"method")){
      case "initialize":body=new{protocolVersion=get(get(m,"params"),"protocolVersion")??"2024-11-05",capabilities=new{tools=new{}},serverInfo=new{name="dragon-room",version="1.0.0"}};break;
      case "ping":body=new{};break;
      case "tools/list":body=new{tools=new[]{new{name="dragon_room_quota",description="读取本机 Codex 剩余额度及重置时间。",inputSchema=new{type="object",properties=new{},additionalProperties=false},annotations=new{readOnlyHint=true}}}};break;
      case "tools/call":if(""+get(get(m,"params"),"name")=="dragon_room_quota"){var raw=usage();body=new{content=new[]{new{type="text",text=summary(raw)}},isError=!raw.Contains("|")};}break;
     }
     if(body!=null)output.WriteLine(Json().Serialize(new{jsonrpc="2.0",id,result=body}));
     else output.WriteLine(Json().Serialize(new{jsonrpc="2.0",id,error=new{code=-32601,message="Unknown method"}}));
    }catch{output.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":null,\"error\":{\"code\":-32700,\"message\":\"Invalid request\"}}");}
   }
  }
 }
 [StructLayout(LayoutKind.Sequential)] struct RectI{public int L,T,R,B;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectI rect);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out PointI p);
 [StructLayout(LayoutKind.Sequential)] struct PointI{public int X,Y;}
 IntPtr host,handle;int missing=0,idx=1,size=208,mode=0,quote=-1;
 double dx=6,dy=0;bool drag,moved,auto=false,showing=false;
 PointI start;double ox,oy,scale=1;
 string[][] words;
 Image face=new Image();
 StackPanel lines=new StackPanel();
 Border card=new Border();
 Grid grid=new Grid();
 DateTime hide,next;
 Random rng=new Random();
 ContextMenu menu=new ContextMenu();
 static Brush color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static TextBlock txt(string s,int z,string c){return new TextBlock{Text=s,FontSize=z,Foreground=color(c),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,2)};}
 BitmapImage pic(int n,int w){var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;im.DecodePixelWidth=w;im.UriSource=new Uri(Path.Combine(root,"角色",words[n][0]+".png"));im.EndInit();im.Freeze();return im;}
 void save(){try{Directory.CreateDirectory(dir);File.WriteAllLines(pref,new[]{idx+"",size+"",((int)dx)+"",((int)dy)+"",auto+"",theme+"",focusReading+"",manualScene+"",coordinate+""});}catch{}}
 void load(){
  words=File.ReadAllLines(Path.Combine(root,"语录.txt")).Where(x=>x.Contains("|")).Select(x=>x.Split('|')).ToArray();
  try{var a=File.ReadAllLines(pref);idx=int.Parse(a[0]);size=int.Parse(a[1]);dx=int.Parse(a[2]);dy=int.Parse(a[3]);auto=bool.Parse(a[4]);if(a.Length>5)theme=Math.Max(0,Math.Min(opacityLevels.Length-1,int.Parse(a[5])));if(a.Length>6)focusReading=bool.Parse(a[6]);if(a.Length>7)manualScene=Math.Max(-1,Math.Min(3,int.Parse(a[7])));if(a.Length>8)coordinate=bool.Parse(a[8]);}catch{}
  idx=Math.Max(0,Math.Min(idx,words.Length-1));size=Math.Max(76,Math.Min(320,size));
 }
 void item(string name,Action action,int n=-1){
  var mi=new MenuItem{Header=name,Padding=new Thickness(6,4,8,4)};
  if(n>=0)mi.Icon=new Image{Source=pic(n,60),Width=24,Height=24};
  mi.Click+=(s,e)=>action();menu.Items.Add(mi);
 }
 void choose(int n){
  idx=n;face.Source=pic(n,450);if(coordinate&&puff!=null){puff.Stroke=tiny.Stroke=color(palettes[n]);}else{puff.Stroke=tiny.Stroke=color("#745A98");}face.ToolTip=words[n][0]+"  ·  单击额度 / 再点语录 / 右键换装";save();menu.Items.Clear();
  for(int i=0;i<words.Length;i++){int k=i;item(words[i][0]+(k==idx?"   ✓":""),()=>{choose(k);say();},k);}
  menu.Items.Add(new Separator());themeMenu();item("查额度",quota);item("换一句",say);
  item(auto?"关闭定时语录":"每 30 分钟一句",()=>{auto=!auto;next=DateTime.Now.AddMinutes(30);choose(idx);});
  item("恢复位置和大小",()=>{dx=6;dy=0;size=208;save();follow();});
  item("暂时隐藏 15 分钟",()=>{collapse();Hide();showing=false;resume=DateTime.Now.AddMinutes(15);});
 }
 DateTime resume=DateTime.MinValue;
 Grid cloud=new Grid{Width=276,Height=184,VerticalAlignment=VerticalAlignment.Bottom,Cursor=Cursors.Hand};
 System.Windows.Shapes.Ellipse puff=new System.Windows.Shapes.Ellipse(),tiny=new System.Windows.Shapes.Ellipse();
 TranslateTransform floaty=new TranslateTransform();
 int request=0;
 void motion(DependencyObject obj,DependencyProperty prop,double from,double to,int ms,int delay=0,bool pop=false){
  if(!SystemParameters.ClientAreaAnimation)return;
  ((IAnimatable)obj).BeginAnimation(prop,null);
  obj.SetValue(prop,from);
  var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.HoldEnd};
  a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
  if(delay>0)a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
  var ease=pop?(IEasingFunction)new BackEase{Amplitude=0.42,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut};
  a.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+ms)),ease));
  ((IAnimatable)obj).BeginAnimation(prop,a);
 }
 void prepare(){
  var shape=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 7,91 C 7,38 65,7 138,7 C 215,7 269,42 269,91 C 269,131 234,159 185,170 C 174,182 153,180 144,174 C 65,177 7,144 7,91 Z"),Stroke=color("#745A98"),Fill=Brushes.White,StrokeThickness=4};
  cloud.Children.Add(shape);cloud.ContextMenu=menu;
  card.Width=178;card.VerticalAlignment=VerticalAlignment.Center;card.Margin=new Thickness(0,0,0,4);card.Child=lines;
  cloud.Children.Add(card);grid.Children.Add(cloud);
  cloud.MouseLeftButtonUp+=(s,e)=>{if(mode==1)say();else collapse();};
  cloud.RenderTransformOrigin=new Point(.55,.85);
  foreach(var dot in new[]{puff,tiny}){
   dot.Width=dot==puff?25:17;dot.Height=dot==puff?18:12;dot.Fill=Brushes.White;dot.Stroke=color("#745A98");dot.StrokeThickness=3.5;
   dot.VerticalAlignment=VerticalAlignment.Bottom;dot.RenderTransformOrigin=new Point(.5,.5);dot.IsHitTestVisible=false;grid.Children.Add(dot);
  }
  grid.Children.Add(face);
  if(SystemParameters.ClientAreaAnimation){
   var breathe=new DoubleAnimation(0,-3.5,TimeSpan.FromSeconds(2.25)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
   floaty.BeginAnimation(TranslateTransform.YProperty,breathe);
  }
  cloud.RenderTransform=new TransformGroup{Children={new ScaleTransform(),floaty}};
  face.RenderTransformOrigin=new Point(.5,1);face.RenderTransform=new ScaleTransform();
  face.MouseEnter+=(s,e)=>{if(!drag)face.Opacity=.97;};
  face.MouseLeave+=(s,e)=>{if(!drag)face.Opacity=1;};
 }
 void bounce(){
  var st=(ScaleTransform)face.RenderTransform;
  motion(st,ScaleTransform.ScaleXProperty,1.04,1,360,0,true);
  motion(st,ScaleTransform.ScaleYProperty,.92,1,360,0,true);
 }
 void layout(bool west,bool high){
  var align=west?HorizontalAlignment.Right:HorizontalAlignment.Left;
  cloud.HorizontalAlignment=align;puff.HorizontalAlignment=align;tiny.HorizontalAlignment=align;
  double shift=high?Math.Max(0,size*.94-130):size+8;
  double bottom=high?size-9:0;
  cloud.Margin=new Thickness(west?0:shift,0,west?shift:0,bottom);
  double f=high?size*1.04:size+8;
  puff.Margin=new Thickness(west?0:f,0,west?f:0,high?size-38:55);
  f=high?size*.92:size-4;
  tiny.Margin=new Thickness(west?0:f,0,west?f:0,high?size-62:32);
 }
 void collapse(){request++;mode=0;cloud.Visibility=puff.Visibility=tiny.Visibility=Visibility.Collapsed;}
 void begin(int m,int seconds){
  bool opening=mode==0;mode=m;hide=DateTime.Now.AddSeconds(seconds);lines.Children.Clear();
  if(!opening)return;
  cloud.Visibility=puff.Visibility=tiny.Visibility=Visibility.Visible;
  int delay=0;
  foreach(var dot in new[]{tiny,puff}){
   var t=new ScaleTransform();dot.RenderTransform=t;
   motion(t,ScaleTransform.ScaleXProperty,0,1,180,delay,true);motion(t,ScaleTransform.ScaleYProperty,0,1,180,delay,true);delay+=55;
  }
  var sc=(ScaleTransform)((TransformGroup)cloud.RenderTransform).Children[0];
  motion(sc,ScaleTransform.ScaleXProperty,.72,1,330,85,true);motion(sc,ScaleTransform.ScaleYProperty,.62,1,330,85,true);
  motion(cloud,UIElement.OpacityProperty,0,1,190,65);
 }
 TextBlock center(string s,int z,string c){
  var t=txt(s,z,c);t.TextAlignment=TextAlignment.Center;t.FontWeight=FontWeights.Bold;t.Margin=new Thickness(0);return t;
 }
 void say(){
  request++;begin(2,8);int count=words[idx].Length-1;
  int q=rng.Next(1,count+1);if(q==quote)q=q%count+1;quote=q;
  string[] ink={"#73588F","#795122","#9A4059","#187369","#8F3358","#896020"};
  var msg=center(words[idx][q],19,ink[idx%ink.Length]);msg.LineHeight=28;lines.Children.Add(msg);

 }
 void renderQuota(string raw){
  lines.Children.Clear();
  var header=new Grid{Height=19};header.Children.Add(center("剩余额度",12,"#7D6B91"));
  var refresh=center("↻",16,"#745A98");refresh.HorizontalAlignment=HorizontalAlignment.Right;refresh.Margin=new Thickness(0,-3,15,0);refresh.ToolTip="重新查询";
  refresh.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;stamp=DateTime.MinValue;quota();};
  header.Children.Add(refresh);lines.Children.Add(header);
  foreach(var row in raw.Split('\n')){
   var a=row.Split('|');if(a.Length!=3){lines.Children.Add(center(row,14,"#764055"));continue;}
   var pair=new Grid{Height=26};var label=txt(a[0],13,"#76638D");label.VerticalAlignment=VerticalAlignment.Center;
   var num=center(a[1]+"%",23,"#745A98");num.FontFamily=new FontFamily("Segoe UI");num.HorizontalAlignment=HorizontalAlignment.Right;num.Margin=new Thickness(0,-3,0,0);
   pair.Children.Add(label);pair.Children.Add(num);lines.Children.Add(pair);
   var bar=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=color("#EAE4F3"),Margin=new Thickness(0,1,0,1)};
   double val=double.Parse(a[1],System.Globalization.CultureInfo.InvariantCulture);
   var fill=new Border{Width=val*1.78,CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left,Background=color(val<15?"#D06760":"#AA95CD")};
   bar.Child=fill;lines.Children.Add(bar);motion(fill,FrameworkElement.WidthProperty,0,fill.Width,480,110);
   if(a[2]!=""){var reset=txt(a[2]+" 重置",11,"#7D6B91");reset.Margin=new Thickness(0);lines.Children.Add(reset);}
  }
 }
 async void quota(){
  int seq=++request;begin(1,45);lines.Children.Add(center("正在读取额度…",15,"#745A98"));
  var raw=await System.Threading.Tasks.Task.Run(()=>usage());
  if(mode!=1||seq!=request)return;hide=DateTime.Now.AddSeconds(15);renderQuota(raw);
 }
 static IntPtr find(){
  foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p)try{
   if(p.MainWindowHandle!=IntPtr.Zero&&p.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0){hostPath=p.MainModule.FileName;return p.MainWindowHandle;}
  }catch{}
  return IntPtr.Zero;
 }
 void follow(){
  if(host==IntPtr.Zero||!IsWindow(host)){
   host=find();if(host==IntPtr.Zero){conceal();if(showing){Hide();showing=false;}if(++missing>60)Close();return;}
   missing=0;new WindowInteropHelper(this).Owner=host;
  }
  RectI b;
  if(DateTime.Now<resume||IsIconic(host)||!IsWindowVisible(host)||!GetWindowRect(host,out b)){
   conceal();if(showing){Hide();showing=false;}return;
  }
  RectI visibleBounds;if(DwmGetWindowAttribute(host,9,out visibleBounds,16)==0)b=visibleBounds;
  var source=HwndSource.FromHwnd(handle);
  if(source==null||source.CompositionTarget==null)return;
  scale=source.CompositionTarget.TransformToDevice.M11;
  try{backdrop(b);}catch(Exception ex){conceal();theme=0;try{File.WriteAllText(Path.Combine(dir,"theme-error.txt"),ex.Message);}catch{}}
  double w=(b.R-b.L)/scale,h=(b.B-b.T)/scale;
  double x=Math.Max(0,Math.Min(w-size,w-size-dx)),y=Math.Max(0,Math.Min(h-size,h-size-dy));
  bool west=x>w/2-size/2;
  face.Width=face.Height=size;face.HorizontalAlignment=west?HorizontalAlignment.Right:HorizontalAlignment.Left;
  bool high=y>182;layout(west,high);
  Width=size+300;Height=size+190;
  Left=b.L/scale+x-(west?300:0);Top=b.T/scale+y-(Height-size);
  if(!showing){Show();showing=true;
   try{File.WriteAllText(Path.Combine(dir,"window.txt"),"pid="+Process.GetCurrentProcess().Id+" visible="+IsWindowVisible(handle)+" host="+host+" size="+size+" right="+(w-x-size)+" bottom="+(h-y-size)+" "+DateTime.Now.ToString("s"));}catch{}
  }
  if(mode!=0&&DateTime.Now>hide)collapse();
  if(auto&&DateTime.Now>next&&mode==0&&GetForegroundWindow()==host){next=DateTime.Now.AddMinutes(30);say();}
 }
 public Dragon(){
  load();Title="龙娘小站";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
  AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
  FontFamily=new FontFamily("Microsoft YaHei UI");
  Content=grid;prepare();
  face.VerticalAlignment=VerticalAlignment.Bottom;face.Cursor=Cursors.Hand;face.ContextMenu=menu;
  menu.FontSize=14;menu.FontFamily=FontFamily;menu.Padding=new Thickness(5);
  face.MouseWheel+=(s,e)=>{size=Math.Max(76,Math.Min(320,size+(e.Delta>0?10:-10)));save();follow();};
  face.MouseLeftButtonDown+=(s,e)=>{
   if(e.ClickCount==2){drag=false;say();return;}
   drag=true;moved=false;GetCursorPos(out start);ox=dx;oy=dy;face.CaptureMouse();face.Opacity=0.9;var press=(ScaleTransform)face.RenderTransform;
   press.BeginAnimation(ScaleTransform.ScaleXProperty,null);press.BeginAnimation(ScaleTransform.ScaleYProperty,null);
   press.ScaleX=1.04;press.ScaleY=.92;
  };
  face.MouseMove+=(s,e)=>{
   if(!drag||e.LeftButton!=MouseButtonState.Pressed)return;
   PointI t;GetCursorPos(out t);if(Math.Abs(t.X-start.X)+Math.Abs(t.Y-start.Y)>5)moved=true;
   if(!moved)return;RectI b;if(!GetWindowRect(host,out b))return;
   dx=Math.Max(0,Math.Min((b.R-b.L)/scale-size,ox-(t.X-start.X)/scale));
   dy=Math.Max(0,Math.Min((b.B-b.T)/scale-size,oy-(t.Y-start.Y)/scale));follow();
  };
  face.MouseLeftButtonUp+=(s,e)=>{if(!drag)return;drag=false;face.ReleaseMouseCapture();face.Opacity=1;if(moved){save();return;}bounce();if(mode==0)quota();else if(mode==1)say();else collapse();};
  face.LostMouseCapture+=(s,e)=>{drag=false;face.Opacity=1;var st=(ScaleTransform)face.RenderTransform;st.ScaleX=st.ScaleY=1;};
  choose(idx);collapse();next=DateTime.Now.AddMinutes(30);
 }
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out RectI bounds,int n);
 [StructLayout(LayoutKind.Sequential)] struct StartupInfo {
  public int cb;public IntPtr reserved,desktop,title;public int x,y,cx,cy,cols,rows,fill,flags;public short show,n;public IntPtr extra,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)] struct ProcInfo {public IntPtr process,thread;public uint pid,tid;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string file,StringBuilder cmd,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string cwd,ref StartupInfo si,out ProcInfo info);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 static void display(){
  var file=Path.Combine(root,"DragonRoom.exe");var si=new StartupInfo();si.cb=Marshal.SizeOf(si);ProcInfo info;
  // The window never inherits the MCP client's input and output streams.
  if(CreateProcess(file,new StringBuilder("\""+file+"\" --follow"),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,root,ref si,out info)){
    CloseHandle(info.thread);CloseHandle(info.process);
  }
 }
 static Mutex single;
 static void run(){
  bool fresh;single=new Mutex(true,@"Local\DragonRoom_Desktop_1",out fresh);if(!fresh)return;
  var app=new Application();var d=new Dragon();app.MainWindow=d;app.ShutdownMode=ShutdownMode.OnMainWindowClose;d.handle=new WindowInteropHelper(d).EnsureHandle();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};timer.Tick+=(s,e)=>d.follow();timer.Start();
  d.follow();if(d.showing)d.say();app.Run();GC.KeepAlive(single);
 }
 [STAThread]public static void Main(string[] args){
  if(Environment.GetEnvironmentVariable("DRAGON_ROOM_QUERY")=="1")return;
  try{
   if(args.Contains("--mcp")){
    
    if(find()!=IntPtr.Zero){
     bool running=false;Mutex other;
     if(Mutex.TryOpenExisting(@"Local\DragonRoom_Desktop_1",out other)){running=true;other.Dispose();}
     if(!running)display();
    }
    serve();return;
   }
   if(args.Contains("--clock-test")){checkTime(args.Contains("--images"));return;}
   if(args.Contains("--verify-pop")){
    var d=new Dragon();d.begin(1,45);var t=d.puff.RenderTransform;
    if(SystemParameters.ClientAreaAnimation && (d.cloud.Opacity>.01 || ((ScaleTransform)t).ScaleX>.01))throw new Exception("animation first frame "+d.cloud.Opacity+" "+((ScaleTransform)t).ScaleX);
    d.say();if(t!=d.puff.RenderTransform)throw new Exception("quote replay");
    d.begin(1,45);if(t!=d.puff.RenderTransform)throw new Exception("refresh replay");
    d.collapse();d.begin(1,45);if(t==d.puff.RenderTransform)throw new Exception("reopen");
    return;
   }
   if(args.Contains("--preview")){
    var d=new Dragon();d.Width=508;d.Height=398;d.face.Width=d.face.Height=208;d.face.HorizontalAlignment=HorizontalAlignment.Right;
    d.layout(true,true);d.begin(1,40);d.renderQuota("5 小时|68|12/25 02:12\\n每周|40|12/27 10:14".Replace("\\n","\n"));
    var app=new Application();var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
    clock.Tick+=(s,e)=>{clock.Stop();var dims=new Size(508,398);d.grid.Measure(dims);d.grid.Arrange(new Rect(dims));d.grid.UpdateLayout();
    var bmp=new RenderTargetBitmap(508,398,96,96,PixelFormats.Pbgra32);bmp.Render(d.grid);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(Path.Combine(root,"bubble.png")))enc.Save(stream);app.Shutdown();};
    clock.Start();app.Run();return;
   }
   if(args.Contains("--test")){
    var d=new Dragon();int old=d.idx;for(int i=0;i<d.words.Length;i++){d.choose(i);d.say();}
    d.choose(old);var check=parse(Json().DeserializeObject("{\"rateLimitsByLimitId\":{\"codex\":{\"primary\":{\"usedPercent\":18,\"windowDurationMins\":300},\"secondary\":{\"usedPercent\":60,\"windowDurationMins\":10080}}}}"));
    if(check!="5 小时|82|\n每周|40|")throw new Exception(check);
    File.WriteAllText(Path.Combine(dir,"test.txt"),"OK "+d.words.Length+" "+summary(check));return;
   }
   if(args.Contains("--probe")){Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"probe.txt"),summary(usage()));return;}
   run();
  }catch(Exception e){try{Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"error.txt"),e.GetType().Name+" "+e.Message);}catch{} Environment.ExitCode=1;}
 }
}
