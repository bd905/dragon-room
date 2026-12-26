using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;

partial class Dragon {
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int ReadStyle(IntPtr hwnd,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int WriteStyle(IntPtr hwnd,int index,int style);
 const int Passive=0x08000000|0x00000020|0x00000080;
 Window season;
 IntPtr skyHandle,skyOwner;
 Border art;
 static readonly double[] opacityLevels={0.0,.135,.235,.34,.46};
 int theme=2;
 bool focusReading=true;
 readonly static string[] scenes={"晨曦","白昼","暮色","夜晚"};
 int manualScene=-1,shownScene=-1;
 DateTime retryTime=DateTime.MinValue;
 Border lastPicture;
 static int phase(int hour){return hour<6||hour>=19?3:hour<9?0:hour<17?1:2;}
 static int pick(int choice,int hour){return choice<0?phase(hour):choice;}
 static ImageBrush picture(int which,int outfit){
  var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
  bmp.CreateOptions=BitmapCreateOptions.IgnoreImageCache;
  bmp.UriSource=new Uri(Path.Combine(root,"四时",places[outfit]+"-"+scenes[which]+".png"));bmp.EndInit();bmp.Freeze();
  if(bmp.PixelWidth<1200||bmp.PixelHeight<650||bmp.PixelHeight>=bmp.PixelWidth)throw new InvalidDataException();
  var wallpaper=new ImageBrush(bmp){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right,AlignmentY=AlignmentY.Center};
  wallpaper.Freeze();return wallpaper;
 }
 static void checkTime(bool images){
  int[] hours={3,3,3,3,3,3,0,0,0,1,1,1,1,1,1,1,1,2,2,3,3,3,3,3};
  for(int m=0;m<1440;m++){
   if(pick(-1,m/60)!=hours[m/60])throw new Exception("hour");
   for(int i=0;i<4;i++)if(pick(i,m/60)!=i)throw new Exception("fixed scene");
  }
  if(images)for(int i=0;i<4;i++)for(int j=0;j<6;j++)picture(i,j);
 }
 int dressed=-1;
 bool coordinate=true;
 static readonly string[] palettes={"#B59CEB","#F5A740","#E87678","#34BCB0","#AC3760","#F4C661"};
 static readonly string[] places={"星轨天文台","日光车间","雪山小屋","潮汐实验室","绯月古堡","浮空云殿"};
 void syncScene(){
  var now=DateTime.Now;
  int wanted=pick(manualScene,now.Hour);
  int style=coordinate?idx:0;
  if(shownScene==wanted&&dressed==style&&(retryTime==DateTime.MinValue||now<retryTime))return;
  Brush image;int actual=wanted;
  try{image=picture(wanted,style);retryTime=DateTime.MinValue;}
  catch(IOException){
   image=Brushes.Transparent;retryTime=now.AddSeconds(15);
   for(int delta=1;delta<4;delta++){
    actual=(wanted+delta)%4;
    try{image=picture(actual,style);break;}catch(IOException){}
   }
   if(shownScene==wanted&&dressed==style&&art.Background!=null&&image!=Brushes.Transparent)return;
  }

  var old=art.Background;
  art.Background=image;shownScene=wanted;dressed=style;
  if(old!=null&&season.IsVisible&&SystemParameters.ClientAreaAnimation){
   lastPicture.BeginAnimation(UIElement.OpacityProperty,null);
   lastPicture.Background=old;lastPicture.OpacityMask=art.OpacityMask;
   var fade=new System.Windows.Media.Animation.DoubleAnimation(art.Opacity,0,TimeSpan.FromMilliseconds(1250));
   fade.Completed+=(sender,e)=>{if(ReferenceEquals(lastPicture.Background,old))lastPicture.Background=null;};
   lastPicture.BeginAnimation(UIElement.OpacityProperty,fade);
  }
  try{File.WriteAllText(Path.Combine(dir,"scene.txt"),scenes[actual]+" / "+places[style]+(image==Brushes.Transparent?" (缺图)":"")+" / "+(manualScene<0?"自动":"固定")+" / "+now.ToString("s"));}catch{}
 }
 void themeMenu(){
  var group=new MenuItem{Header="四时工坊   ·   壁纸"};
  string[] clocks={"跟随本地时间","晨曦    06:00 – 09:00","白昼    09:00 – 17:00","暮色    17:00 – 19:00","夜晚    19:00 – 06:00"};
  for(int i=0;i<clocks.Length;i++){
   int n=i-1;var opt=new MenuItem{Header=clocks[i],IsChecked=n==manualScene};
   opt.Click+=(sender,e)=>{manualScene=n;retryTime=DateTime.MinValue;if(theme==0)theme=2;choose(idx);paint();follow();};
   group.Items.Add(opt);
  }
  group.Items.Add(new Separator());
  var match=new MenuItem{Header="换装联动 · "+places[coordinate?idx:0],IsChecked=coordinate};
  match.Click+=(sender,e)=>{coordinate=!coordinate;retryTime=DateTime.MinValue;choose(idx);follow();};group.Items.Add(match);
  string[] names={"关闭壁纸","薄雾   ·   淡","清晰   ·   标准","星光   ·   浓","极光   ·   特浓"};
  for(int i=0;i<names.Length;i++){
   int n=i;var it=new MenuItem{Header=names[i],IsChecked=theme==i};
   it.Click+=(sender,e)=>{theme=n;save();choose(idx);paint();follow();};
   group.Items.Add(it);
  }
  group.Items.Add(new Separator());
  var focus=new MenuItem{Header="淡化正文区域",IsChecked=focusReading};
  focus.Click+=(sender,e)=>{focusReading=!focusReading;save();choose(idx);paint();};
  group.Items.Add(focus);menu.Items.Add(group);
 }
 void paint(){
  if(art==null)return;
  art.Opacity=opacityLevels[theme];
  var mask=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
  byte faint=focusReading?(byte)41:(byte)177;
  var middle=Color.FromArgb(faint,0,0,0);
  mask.GradientStops.Add(new GradientStop(Colors.Black,0));
  mask.GradientStops.Add(new GradientStop(Color.FromArgb(210,0,0,0),.105));
  mask.GradientStops.Add(new GradientStop(middle,.31));
  mask.GradientStops.Add(new GradientStop(middle,.68));
  mask.GradientStops.Add(new GradientStop(Colors.Black,.905));
  mask.GradientStops.Add(new GradientStop(Colors.Black,1));
  mask.Freeze();art.OpacityMask=mask;
 }
 void conceal(){if(season!=null&&season.IsVisible){if(IsWindow(host))new WindowInteropHelper(this).Owner=host;season.Hide();skyOwner=IntPtr.Zero;}}
 void backdrop(RectI b){
  if(theme==0||SystemParameters.HighContrast||b.R-b.L<520||b.B-b.T<340){conceal();return;}
  if(season==null){
   art=new Border{CornerRadius=new CornerRadius(8),IsHitTestVisible=false};
   lastPicture=new Border{CornerRadius=new CornerRadius(8),IsHitTestVisible=false,Opacity=0};
   var border=new LinearGradientBrush(colorValue("#7969D5ED"),colorValue("#83F7C78A"),22);
   border.GradientStops.Add(new GradientStop(colorValue("#758F87F3"),.6));border.Freeze();
   var panel=new Grid{IsHitTestVisible=false};
   panel.Children.Add(art);panel.Children.Add(lastPicture);
   panel.Children.Add(new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1.5),BorderBrush=border});
   season=new Window{Title="龙娘小站 · 四时工坊",WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Content=panel,Focusable=false,IsHitTestVisible=false};
   skyHandle=new WindowInteropHelper(season).EnsureHandle();
   WriteStyle(skyHandle,-20,ReadStyle(skyHandle,-20)|Passive);
   if((ReadStyle(skyHandle,-20)&Passive)!=Passive)throw new InvalidOperationException("Click-through unavailable");
   paint();
  }
  syncScene();
  if(skyOwner!=host){
   new WindowInteropHelper(season).Owner=host;
   new WindowInteropHelper(this).Owner=skyHandle;
   skyOwner=host;
  }
  season.Left=b.L/scale;season.Top=b.T/scale;
  season.Width=(b.R-b.L)/scale;season.Height=(b.B-b.T)/scale;
  if(!season.IsVisible){
   season.Show();
   try{File.WriteAllText(Path.Combine(dir,"theme.txt"),scenes[shownScene]+" / "+DateTime.Now.ToString("s")+" / opacity="+art.Opacity+" / visible="+IsWindowVisible(skyHandle)+" / clickThrough="+((ReadStyle(skyHandle,-20)&Passive)==Passive)+" / "+(b.R-b.L)+"x"+(b.B-b.T));}catch{}
  }
 }
 static Color colorValue(string s){return (Color)ColorConverter.ConvertFromString(s);}
}








