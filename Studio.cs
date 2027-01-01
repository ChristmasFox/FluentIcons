using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.Xml.Linq;
using F=System.Windows.Forms;
using P=System.IO.Path;
partial class Studio {
 static string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),folder=P.Combine(desk,"Software"),lib=P.Combine(AppDomain.CurrentDomain.BaseDirectory,"Icons"),data=P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FluentIconsRedraw");
 static dynamic shell;
 static Window win;static WrapPanel grid;static TextBox search;static TextBlock info,status;static CheckBox watch;static bool busy;
 static List<string> files=new List<string>();static List<Item> items=new List<Item>();
 static Dictionary<string,string> map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>();
 class Item {public string autoTarget;public string path,name,old,icon,next,reason;public bool selected,game,queued;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern void SHChangeNotify(int e,int f,string p,IntPtr z);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint PrivateExtractIcons(string file,int index,int w,int h,out IntPtr icon,IntPtr ids,uint count,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 static int themeMode=0; static bool Night(){return themeMode==0?!Flag("AppsUseLightTheme"):themeMode==2;} static int transparency=80;
 static bool contrast=true,shadows=true;
 static string LookFile(){return P.Combine(data,"appearance.txt");}
 static void LoadLook(){
 if(!File.Exists(LookFile()))return;
 var s=File.ReadAllLines(LookFile());int v;
 if(s.Length>=4&&int.TryParse(s[3],out v)&&v>=0&&v<=2)themeMode=v; if(s.Length>=3&&int.TryParse(s[0],out v)){transparency=Math.Max(0,Math.Min(100,v));contrast=s[1]=="True";shadows=s[2]=="True";}}
 static void SaveLook(){File.WriteAllLines(LookFile(),new[]{transparency.ToString(),contrast.ToString(),shadows.ToString(),themeMode.ToString()});}
 static string Tint(string key){
 if(!glass)return key=="card"?(dark?"#393939":"#FFFFFF"):key=="rail"?(dark?"#242932":"#E7EFF9"):(dark?"#202020":"#F6F7F9");
 int alpha=255-transparency*255/100;
 if(key=="card")alpha=(dark?48:72)+alpha*(dark?148:168)/255;
 return "#"+alpha.ToString("X2")+(key=="card"?(dark?"484D58":"FFFFFF"):key=="rail"?(dark?"12151B":"EFF5FF"):(dark?"202126":"F9FAFF"));}
 static System.Windows.Controls.Primitives.Popup fly;
 static void Look(){
 if(fly!=null&&fly.IsOpen){fly.IsOpen=false;return;}
 var pop=new System.Windows.Controls.Primitives.Popup{PlacementTarget=materialButton,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=6,HorizontalOffset=materialButton.ActualWidth-320};
 fly=pop;
 var p=new StackPanel();var title=Label("外观",18);title.FontWeight=FontWeights.SemiBold;p.Children.Add(title);
 var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};var caption=Label("应用主题",13,"#536574");caption.Margin=new Thickness(0,16,0,8);p.Children.Add(caption);
 string[] names={"跟随系统","浅色","深色"};
 Action repaint=()=>{for(int i=0;i<tabs.Children.Count;i++){Button b=(Button)tabs.Children[i];b.Background=Color(i==themeMode?"#0067C0":"#FFFFFF");b.Foreground=Color(i==themeMode?"primaryText":"#202020");b.BorderBrush=Color(i==themeMode?"#0067C0":"#19000000");}};
 Action<int> chooseTheme=i=>{themeMode=i;RefreshTheme(true);repaint();SaveLook();};
 for(int j=0;j<3;j++){int index=j;var button=Btn(names[j],()=>chooseTheme(index));button.Padding=new Thickness(4,6,4,6);button.Margin=new Thickness(j==0?0:4,0,j==2?0:4,0);tabs.Children.Add(button);}
 repaint();p.Children.Add(tabs);
 var sub=Label("窗口材质",13,"#536574");sub.Margin=new Thickness(0,16,0,8);p.Children.Add(sub);var modes=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,0,0,20)};
 Action<bool> mode=v=>{acrylic=v;RefreshTheme(true);File.WriteAllText(data+"/material.txt",v?"acrylic":"mica");};
 Action paint=null;paint=()=>{modes.Children.Clear();foreach(bool ac in new[]{true,false}){var m=Btn(ac?"桌面亚克力":"云母",()=>{mode(ac);paint();},acrylic==ac);m.Margin=new Thickness(ac?0:4,0,ac?4:0,0);modes.Children.Add(m);}};paint();p.Children.Add(modes);
 var line=new DockPanel();var val=Label(transparency+"%",14,"#0067C0");DockPanel.SetDock(val,Dock.Right);line.Children.Add(val);line.Children.Add(Label("背景透明度",14));p.Children.Add(line);
 var slider=new Slider{Minimum=0,Maximum=100,Value=transparency,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,12,0,12),Height=24,Foreground=Color("#0067C0")};
 System.Windows.Automation.AutomationProperties.SetName(slider,"背景透明度");
 slider.ValueChanged+=(o,e)=>{transparency=(int)Math.Round(slider.Value);val.Text=transparency+"%";foreach(string k in new[]{"surface","card","rail"})Color(k).Color=Value(k);};p.Children.Add(slider);
 var note=Label("保留系统模糊，文字和图标始终清晰",12,"#60656A");p.Children.Add(note);
 var auto=new CheckBox{Content="根据背景自动切换黑白文字",Foreground=Color("#202020"),IsChecked=contrast,Margin=new Thickness(0,20,0,0)};
 var shade=new CheckBox{Content="动态文字阴影",Foreground=Color("#202020"),IsChecked=shadows,Margin=new Thickness(0,16,0,20)};
 auto.Click+=(o,e)=>{contrast=auto.IsChecked==true;ResetText();};shade.Click+=(o,e)=>{shadows=shade.IsChecked==true;ResetText();};p.Children.Add(auto);p.Children.Add(shade);
 var actions=new DockPanel();var done=Btn("完成",()=>pop.IsOpen=false,true);done.Margin=new Thickness(0);done.Width=88;DockPanel.SetDock(done,Dock.Right);actions.Children.Add(done);
 var reset=Btn("恢复默认",()=>{chooseTheme(0);mode(true);paint();slider.Value=80;contrast=shadows=true;auto.IsChecked=shade.IsChecked=true;Adapt();});reset.HorizontalAlignment=HorizontalAlignment.Left;actions.Children.Add(reset);p.Children.Add(actions);
 pop.Child=new Border{Background=Color("#F6F7F9"),Width=320,Padding=new Thickness(20),BorderBrush=Color("#C0C6CB"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Child=p};
 pop.Closed+=(o,e)=>Safe(SaveLook);pop.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Escape)pop.IsOpen=false;};pop.IsOpen=true;slider.Focus();
 if(Environment.GetCommandLineArgs().Contains("--preview"))pop.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{double last=slider.Value;slider.Value=15;if(Color("surface").Color.A<210)throw new Exception("opacity");slider.Value=95;if(Color("surface").Color.A>15)throw new Exception("opacity");slider.Value=last;
 var b=new RenderTargetBitmap(320,(int)Math.Ceiling(pop.Child.RenderSize.Height),96,96,PixelFormats.Pbgra32);b.Render(pop.Child);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));using(var st=File.Create("work/look.png"))enc.Save(st);}));}
 [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point p);
 static List<WeakReference> tracked=new List<WeakReference>();
 static TextBlock Track(TextBlock t){tracked.Add(new WeakReference(t));return t;}
 static double Lin(double v){return Math.Pow((v/255+.055)/1.055,2.4);}
 static bool White(double lum,bool white){return lum<(white?.212:.152);}
 static DateTime settle;
 static void RestoreText(TextBlock t){
 if(t==null)return;
 t.Foreground=Color((string)t.Tag);t.Effect=null;}
 static void ResetText(){
 settle=DateTime.UtcNow.AddMilliseconds(450);
 tracked.RemoveAll(r=>!r.IsAlive);
 foreach(var r in tracked)RestoreText(r.Target as TextBlock);}
 static void Adapt(){
 if(win==null||!win.IsVisible||win.WindowState==WindowState.Minimized||DateTime.UtcNow<settle)return;
 tracked.RemoveAll(r=>!r.IsAlive);
 if(!glass||!acrylic||transparency<35||(!contrast&&!shadows)){foreach(var r in tracked)RestoreText(r.Target as TextBlock);return;}
 foreach(Window w in Application.Current.Windows){
 if(!w.IsVisible||!w.IsActive)continue;
 var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;
 var dc=GetDC(IntPtr.Zero);if(dc==IntPtr.Zero)continue;
 try{foreach(var r in tracked){
 var t=r.Target as TextBlock;if(t==null||!t.IsVisible||t.ActualWidth<2||Window.GetWindow(t)!=w)continue;
 var pt=t.PointToScreen(new Point(t.ActualWidth/2,t.ActualHeight+2));
 int x=(int)pt.X,y=(int)pt.Y;
 if(WindowFromPoint(new System.Drawing.Point(x,y))!=h){RestoreText(t);continue;}
 uint rgb=GetPixel(dc,x,y);if(rgb==uint.MaxValue){RestoreText(t);continue;}
 double l=.2126*Lin(rgb&255)+.7152*Lin((rgb>>8)&255)+.0722*Lin((rgb>>16)&255);
 bool white=contrast?White(l,t.Foreground==Brushes.White||t.Foreground!=Brushes.Black&&dark):dark;
 t.Foreground=white==dark?Color((string)t.Tag):(white?Brushes.White:Brushes.Black);
 double strength=Math.Round(Math.Max(0,1-Math.Abs(l-.18)*5)*transparency/100,1);
 if(!shadows||strength==0||!white){t.Effect=null;continue;}
 var fx=t.Effect as System.Windows.Media.Effects.DropShadowEffect;
 if(fx==null){fx=new System.Windows.Media.Effects.DropShadowEffect{Direction=270,ShadowDepth=.8,Color=Colors.Black,BlurRadius=2};t.Effect=fx;}
 fx.Opacity=strength*.34;
 }}finally{ReleaseDC(IntPtr.Zero,dc);}
 }}
 static bool dark=false,glass=false;
 static Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
 static string Tone(string s){
 if(s=="hover")return dark?"#667ED0FF":"#6680B9EE";if(s=="surface")return Tint(s);
 if(s=="rail")return Tint(s);
 if(s=="card")return Tint(s);
 if(s=="primaryText")return dark?"#00243E":"#FFFFFF";
 if(!dark)return s;
 switch(s){
 case "White":case "#FFFFFF":return "#3D3D3D";
 case "#F6F7F9":return "#202020";
 case "#0067C0":return "#60CDFF";
 case "#D8E8F9":return "#35495D";
 case "#EAF4FF":return "#23455D";
 case "#E1E5EA":case "#19000000":return "#20FFFFFF";
 case "#C0C6CB":return "#707070";
 case "#535D68":case "#536574":case "#60656A":case "#606974":case "#626970":return "#C4C9D0";
 case "Transparent":return s;
 default:return "#F5F5F5";}}
 static System.Windows.Media.Color Value(string key){return (System.Windows.Media.Color)ColorConverter.ConvertFromString(Tone(key));}
 static SolidColorBrush Color(string s){SolidColorBrush b;if(!palette.TryGetValue(s,out b))palette[s]=b=new SolidColorBrush(Value(s));return b;}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int value,int bytes);
 [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);
 [StructLayout(LayoutKind.Sequential)]struct Margins{public int left,right,top,bottom;}
 static bool Flag(string key){return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",key,1))!=0;}
 static bool ApplyFrame(Window w,bool mica){
 var hwnd=new System.Windows.Interop.WindowInteropHelper(w).Handle;if(hwnd==IntPtr.Zero)return false;
 int mode=dark?1:0;DwmSetWindowAttribute(hwnd,20,ref mode,4);
 var src=System.Windows.Interop.HwndSource.FromHwnd(hwnd);if(src==null||src.CompositionTarget==null)return false;
 int clear=unchecked((int)0xFFFFFFFE);DwmSetWindowAttribute(hwnd,35,ref clear,4);DwmSetWindowAttribute(hwnd,34,ref clear,4);int material=mica?(acrylic?3:2):1;bool ok=DwmSetWindowAttribute(hwnd,38,ref material,4)==0&&mica;
 var m=new Margins{left=ok?-1:0};ok=DwmExtendFrameIntoClientArea(hwnd,ref m)==0&&ok;
 src.CompositionTarget.BackgroundColor=ok?Colors.Transparent:Value("#F6F7F9");w.Background=ok?Brushes.Transparent:Color("#F6F7F9");return ok;}
 static void Resources(){var r=Application.Current.Resources;r["Soft"]=new SolidColorBrush(Value("#60656A"));r["Accent"]=new SolidColorBrush(Value("#0067C0"));r["Tick"]=new SolidColorBrush(Value("primaryText"));} static bool lastMica;static bool acrylic=true;static Button materialButton;
 static void UpdateMaterialButton(){if(materialButton!=null){materialButton.ToolTip="主题、材质与文字效果";}}
 static void Theme(bool night,bool mica,bool force){
 if(!force&&night==dark&&lastMica==mica)return;
 dark=night;lastMica=mica;glass=false;
 foreach(Window w in Application.Current.Windows)if(w==win||w.Owner==win)glass|=ApplyFrame(w,mica);
 foreach(var pair in palette)pair.Value.Color=Value(pair.Key);Resources();ResetText();UpdateMaterialButton();}
 static void RefreshTheme(bool force){Theme(Night(),Flag("EnableTransparency")&&!SystemParameters.HighContrast&&!SystemParameters.IsRemoteSession,force);}
 static void BindTheme(Window w){
 w.Activated+=(o,e)=>ResetText();w.Deactivated+=(o,e)=>ResetText();w.Foreground=Color("#202020");w.SourceInitialized+=(o,e)=>{RefreshTheme(true);var src=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(w).Handle);src.AddHook(ThemeMessage);};}
 static IntPtr ThemeMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
 if(msg==26||msg==794)Application.Current.Dispatcher.BeginInvoke(new Action(()=>RefreshTheme(false)));return IntPtr.Zero;}


 static TextBlock Label(string s,double size,string color="#17263D"){return new TextBlock{Tag=color,Text=s,FontSize=size,Foreground=Color(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 static Button Btn(string s,Action act,bool blue=false){
 var b=new Button{Content=s,Background=Color(blue?"#0067C0":"#FFFFFF"),Foreground=Color(blue?"primaryText":"#202020"),Padding=new Thickness(12,6,12,6),MinHeight=32,Margin=new Thickness(0,0,8,0),Cursor=System.Windows.Input.Cursors.Hand,BorderBrush=Color(blue?"#0067C0":"#19000000")};
 b.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border Background='{TemplateBinding Background}' CornerRadius='5' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}'><Border x:Name='face' CornerRadius='4' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='Background' Value='#15808080'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='face' Property='Background' Value='#32808080'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='#005BA8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.52'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 b.Click+=(o,e)=>Safe(act);return b;}
 static TextBlock Glyph(string code,int n=16){var g=Label(code,n,"#303C47");g.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return g;}
 static Button Cmd(string code,string title,Action act){
 var b=Btn("",act);var p=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(Glyph(code));if(title!=""){var l=Label(title,13,"#252525");l.Margin=new Thickness(8,0,0,0);p.Children.Add(l);}b.Content=p;b.ToolTip=title;return b;}
 static Border SearchBox(TextBox tb,string hint){
 var p=new Grid();var ph=Label(hint,14,"#60656A");ph.IsHitTestVisible=false;ph.Margin=new Thickness(0,0,24,0);p.Children.Add(ph);tb.Foreground=Color("#202020");tb.CaretBrush=Color("#202020");tb.BorderThickness=new Thickness(0);tb.Background=Brushes.Transparent;tb.VerticalContentAlignment=VerticalAlignment.Center;tb.Padding=new Thickness(0);tb.Margin=new Thickness(0,0,24,0);p.Children.Add(tb);
 var x=Btn("",()=>{tb.Clear();tb.Focus();});x.Padding=new Thickness(3);x.Margin=new Thickness(0);x.HorizontalAlignment=HorizontalAlignment.Right;x.Background=x.BorderBrush=Brushes.Transparent;x.Content=Glyph("\uE721",14);x.ToolTip="搜索";p.Children.Add(x);
 tb.TextChanged+=(o,e)=>{ph.Visibility=tb.Text==""?Visibility.Visible:Visibility.Hidden;x.Content=Glyph(tb.Text==""?"\uE721":"\uE711",14);x.ToolTip=tb.Text==""?"搜索":"清空";};
 var border=new Border{Height=36,Background=Color("#FFFFFF"),BorderBrush=Color("#C0C6CB"),BorderThickness=new Thickness(1,1,1,1),CornerRadius=new CornerRadius(5),Padding=new Thickness(10,0,4,0),Child=p};
 tb.GotKeyboardFocus+=(o,e)=>border.BorderBrush=Color("#0067C0");tb.LostKeyboardFocus+=(o,e)=>border.BorderBrush=Color("#C0C6CB");return border;}
 static void Safe(Action a){try{a();}catch(Exception ex){MessageBox.Show(ex.Message,"Fluent Icons");}}
 static BitmapSource Bitmap(string file,int size){
 if(string.IsNullOrEmpty(file))return null;string key=file+"|"+size;BitmapSource src;
 if(cache.TryGetValue(key,out src))return src;
 try{
 int ix=0;int pos=file.LastIndexOf(',');if(pos>0&&int.TryParse(file.Substring(pos+1),out ix))file=file.Substring(0,pos);
 file=Environment.ExpandEnvironmentVariables(file.Trim('"'));
 if(file.EndsWith(".ico",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)){
 using(var f=File.OpenRead(file)){var dec=BitmapDecoder.Create(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);src=dec.Frames.OrderByDescending(x=>x.PixelWidth).ThenByDescending(x=>x.Format.BitsPerPixel).First();}
 }else{
 IntPtr h;PrivateExtractIcons(file,ix,256,256,out h,IntPtr.Zero,1,0);if(h==IntPtr.Zero)return null;
 try{src=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}finally{DestroyIcon(h);}}
 if(src.PixelWidth>size)src=new TransformedBitmap(src,new ScaleTransform(size/(double)src.PixelWidth,size/(double)src.PixelWidth));
 src.Freeze();if(cache.Count>650)cache.Clear();cache[key]=src;return src;
 }catch{return null;}}
 static Image Pic(string f,int n){return new Image{Source=Bitmap(f,n*2),Height=n,Width=n,Stretch=Stretch.Uniform,ToolTip=f};}
 static void Library(){
 files=Directory.Exists(lib)?Directory.GetFiles(lib,"*.ico",SearchOption.AllDirectories).ToList():new List<string>();
 AppendOnline();
 map.Clear();


 foreach(var f in files){var k=P.GetFileNameWithoutExtension(f).Replace(".icon","");if(!map.ContainsKey(k))map[k]=f;}
 if(File.Exists(data+"/rules.xml"))foreach(var x in XElement.Load(data+"/rules.xml").Elements())map[(string)x.Attribute("name")]=UpdatedPath((string)x.Attribute("file"));
 }
 static string Read(string path,out string display){
 dynamic l=shell.CreateShortcut(path);try{string old=l.IconLocation;display=string.IsNullOrWhiteSpace(old)||old.StartsWith(",")?(string)l.TargetPath:old;return old;}finally{Marshal.ReleaseComObject(l);}}
 static Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static Dictionary<string,string> learned=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);



















 static void PrepareMatches(){
 aliases.Clear();learned.Clear();
 string groups="微信=Weixin,WeChat|网易云音乐=cloudmusic|百度网盘=BaiduNetdisk|哔哩哔哩=bilibili|向日葵远程控制=SunloginClient|WPS Office=ksolaunch,wps|Google Chrome=chrome,谷歌浏览器|QQ音乐=QQMusic|搜狗输入法=SogouPY|爱思助手=i4Tools|Geek Uninstaller=geek,Geek 卸载|腾讯会议=wemeetapp|企业微信=WXWork|钉钉=DingTalk|飞书=Feishu|Visual Studio Code=Code,VS Code|Adobe Photoshop=Photoshop|7-Zip=7zFM|VLC=VLC media player|PotPlayer=PotPlayerMini64|CPU-Z=cpuz,cpuz_x64|GPU-Z=gpuz|火狐=Firefox";
 groups+="|HWiNFO=HWiNFO®,HWiNFO64,HWiNFO32|Keeper Password Manager=Keeper® Password Manager|火绒安全软件=HipsMain,Huorong|雷神加速器=Leigod,Leigod Accelerator|AK加速器=AKAccelerator|Geek Uninstaller=Geek 卸载,geek";foreach(string group in groups.Split('|')){var pair=group.Split('=');foreach(var alias in pair[1].Split(','))aliases[alias]=pair[0];}
 foreach(var rule in Rules().Elements()){
 string target=(string)rule.Attribute("target"),icon=(string)rule.Attribute("file");
 if(!string.IsNullOrEmpty(target)&&!P.GetFileName(target).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(icon))learned[target]=UpdatedPath(icon);}}
 static string Lookup(string key){
 if(string.IsNullOrWhiteSpace(key))return null;string icon,alias;key=key.Trim();
 if(aliases.TryGetValue(key,out alias)&&map.TryGetValue(alias,out icon)&&File.Exists(icon))return icon;
 return map.TryGetValue(key,out icon)&&File.Exists(icon)?icon:null;}
 static string Match(Item a){
 dynamic l=shell.CreateShortcut(a.path);
 try{string target=l.TargetPath??"",args=l.Arguments??"";
 if(P.GetFileName(target).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))target=args.Trim().Trim('"');
 if(target.Length>3&&target[1]==':'&&target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&target.IndexOf('"')<0){
 string icon;if(learned.TryGetValue(target,out icon)){a.reason="已记住的程序路径";return icon;}
 var stem=P.GetFileNameWithoutExtension(target);
 string product="";try{product=System.Diagnostics.FileVersionInfo.GetVersionInfo(target).ProductName??"";}catch{}
 if(product.Trim().Equals("AK加速器",StringComparison.OrdinalIgnoreCase))stem=product.Trim();
 icon=Lookup(stem);
 if(icon!=null){a.reason="程序名 · "+stem;return icon;}
 if(product!="clash"&&stem.ToLowerInvariant()!="flclash"){icon=Lookup(product);if(icon!=null){a.reason="产品名 · "+product;return icon;}}
 }}catch{}finally{Marshal.ReleaseComObject(l);}
 a.reason="快捷方式名称";return Lookup(a.name);}
 static void Scan(){
 Library();PrepareMatches();items.Clear();int errors=0;
 foreach(var p in Directory.GetFiles(folder,"*.lnk")){
 try{var a=new Item{path=p,name=P.GetFileNameWithoutExtension(p)};a.old=Read(p,out a.icon);
 a.game=Game(a);a.queued=a.game&&File.Exists(OverrideFile(a)+".pending");string m=a.game?null:Artwork(a);if(m!=null&&File.Exists(m)&&!string.Equals(m+",0",a.old,StringComparison.OrdinalIgnoreCase)&&!File.Exists(a.old.Split(',')[0].EndsWith(".ico",StringComparison.OrdinalIgnoreCase)?a.old.Split(',')[0]:""))a.next=m;
 SuggestVersion(a);items.Add(a);}catch{errors++;}}
 items=items.OrderByDescending(a=>a.next!=null).ThenBy(a=>a.name).ToList();
 info.Text=folder+"     ·     "+items.Count+" 个快捷方式     ·     "+files.Count.ToString("N0")+" 个本地图标"+(errors>0?"     ·     "+errors+" 个读取失败":"");Draw();
 }
 static int filter=0;static StackPanel nav;static Button apply,select;static TextBlock heading,libcount;static ScrollViewer scroll;
 static bool Custom(Item a){return a.old.IndexOf(".ico,",StringComparison.OrdinalIgnoreCase)>=0;}
 static bool InGroup(Item a,int f){return f==0||f==1&&a.next!=null||f==2&&(!a.game||a.queued)&&a.next==null&&!Custom(a)||f==3&&a.game;}
 static IEnumerable<Item> Visible(){return items.Where(x=>InGroup(x,filter)&&x.name.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);}
 static void Count(){
 int n=items.Count(x=>x.selected);status.Text="已选择 "+n+" 项";apply.IsEnabled=n>0;apply.Content=n>0?"应用所选 ("+n+")":"应用所选";select.IsEnabled=Visible().Any(x=>x.next!=null);select.Content=select.IsEnabled&&Visible().Where(x=>x.next!=null).All(x=>x.selected)?"取消全选":"选择匹配项";}
 static void Draw(){
 string[] titles={"全部应用","待应用","待重绘","游戏"};string[] icons={"\uECAA","\uE823","\uE73E","\uE8A5"};
 nav.Children.Clear();heading.Text=titles[filter];info.Text=P.GetFileName(folder)+"   ·   "+Visible().Count()+" 个快捷方式";info.ToolTip=folder;libcount.Text=files.Count==0?"请选择图标库目录":files.Count.ToString("N0")+" 个本地图标";libcount.ToolTip=lib;
 for(int i=0;i<4;i++){int j=i;var b=Cmd(icons[i],titles[i],()=>{filter=j;scroll.ScrollToTop();Draw();});var panel=new DockPanel();var count=Label(items.Count(x=>InGroup(x,j)).ToString(),12,"#536574");DockPanel.SetDock(count,Dock.Right);panel.Children.Add(count);var left=(StackPanel)b.Content;Track((TextBlock)left.Children[1]);Track(count);b.Content=null;panel.Children.Add(left);b.Content=panel;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Height=40;b.Margin=new Thickness(0,0,0,4);b.Background=Color(i==filter?"#D8E8F9":"Transparent");b.BorderBrush=Brushes.Transparent;
 var box=new Grid();box.Children.Add(b);if(i==filter)box.Children.Add(new Border{Background=Color("#0067C0"),Width=3,Height=18,Margin=new Thickness(0,0,0,4),HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false,CornerRadius=new CornerRadius(2)});nav.Children.Add(box);}
 grid.Children.Clear();
 foreach(var a in Visible()){
 var frame=new Grid();var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,0)};
 var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Height=64};
 if(a.next!=null){row.Children.Add(Pic(a.icon,40));row.Children.Add(Label("  →  ",14,"#0067C0"));}
 var pic=Pic(a.next??a.icon,a.next==null?64:48);if(pic.Source==null)row.Children.Add(Glyph("\uE8A5",40));else row.Children.Add(pic);panel.Children.Add(row);
 var name=Track(Label(a.name+(a.game?(a.queued&&a.next==null?" · 待重绘":" · 游戏"):a.next==null&&!Custom(a)?" · 待重绘":""),14,"#202124"));name.TextAlignment=TextAlignment.Center;name.Margin=new Thickness(4,6,4,0);panel.Children.Add(name);
 var edit=Btn("",()=>{});edit.Click+=async(o,e)=>{busy=true;try{await StudioPreview(a,win);}catch(Exception ex){status.Text=ex.Message;}finally{busy=false;Draw();}};edit.Content=panel;edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;edit.ToolTip=a.name+" · 更换图标"+(a.next!=null?"\n匹配依据 · "+a.reason:"");edit.Background=edit.BorderBrush=Brushes.Transparent;edit.Margin=edit.Padding=new Thickness(0);frame.Children.Add(edit);
 var edge=new Border{Margin=new Thickness(0,0,12,12),Height=136,CornerRadius=new CornerRadius(10),Child=frame,BorderThickness=new Thickness(1)};
 Action paint=()=>{edge.Background=Color(a.selected?"#EAF4FF":"card");edge.BorderBrush=Color(a.selected?"#0067C0":"#E1E5EA");};paint();
 if(a.next!=null){var ck=new CheckBox{Foreground=Color("#202020"),IsChecked=a.selected,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(8),ToolTip="选择此项"};ck.Click+=(o,e)=>{a.selected=ck.IsChecked==true;paint();Count();};frame.Children.Add(ck);}
 var pen=Glyph("\uE70F",13);pen.Margin=new Thickness(10);pen.HorizontalAlignment=HorizontalAlignment.Right;pen.VerticalAlignment=VerticalAlignment.Top;pen.IsHitTestVisible=false;pen.Visibility=Visibility.Hidden;frame.Children.Add(pen);frame.MouseEnter+=(o,e)=>{pen.Visibility=Visibility.Visible;if(!a.selected)edge.BorderBrush=Color("hover");};frame.MouseLeave+=(o,e)=>{pen.Visibility=Visibility.Hidden;paint();};
 grid.Children.Add(edge);}
 if(grid.Children.Count==0)grid.Children.Add(Label(search.Text!=""?"没有匹配的应用":filter==1?"暂无待应用的图标":"此分类暂无应用",14,"#606974"));Count();}
 static string Normalize(string src){return EncodeIcon(Bitmap(src,256));} static string EncodeIcon(BitmapSource image){
 var b=new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0);int w=b.PixelWidth,h=b.PixelHeight;byte[] pix=new byte[w*h*4];b.CopyPixels(pix,w*4,0);
 int l=w,r=-1,t=h,d=-1;for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(pix[(y*w+x)*4+3]>100){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);}
 if(r<0)throw new Exception("无法识别图标轮廓");
 var crop=new CroppedBitmap(b,new Int32Rect(l,t,r-l+1,d-t+1));var sizes=new[]{16,20,24,32,40,48,64,96,128,256};var blobs=new List<byte[]>();
 foreach(int n in sizes){
 double k=n*234.0/256/Math.Max(crop.PixelWidth,crop.PixelHeight);double x=crop.PixelWidth*k,y=crop.PixelHeight*k;
 var v=new DrawingVisual();RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);using(var dc=v.RenderOpen())dc.DrawImage(crop,new Rect((n-x)/2,(n-y)/2,x,y));
 var img=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);img.Render(v);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using(var m=new MemoryStream()){enc.Save(m);blobs.Add(m.ToArray());}}
 string dest=P.Combine(data,Guid.NewGuid()+".ico");using(var bw=new BinaryWriter(File.Create(dest))){bw.Write((short)0);bw.Write((short)1);bw.Write((short)sizes.Length);int off=6+16*sizes.Length;
 for(int j=0;j<sizes.Length;j++){bw.Write((byte)sizes[j]);bw.Write((byte)sizes[j]);bw.Write((short)0);bw.Write((short)1);bw.Write((short)32);bw.Write(blobs[j].Length);bw.Write(off);off+=blobs[j].Length;}foreach(var bytes in blobs)bw.Write(bytes);}
 return dest;}
 static bool openDemo=false;static void Pick(Item a){
 var dlg=new Window{Title="Fluent Icons   ·   更换图标",Owner=win.IsVisible?win:null,Width=Math.Min(864,SystemParameters.WorkArea.Width),Height=Math.Min(684,SystemParameters.WorkArea.Height),MinWidth=600,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Color("#F6F7F9"),FontFamily=win.FontFamily,FontSize=14,UseLayoutRounding=true};
 BindTheme(dlg);var root=new DockPanel{Margin=new Thickness(24),Background=Color("surface")};dlg.Content=root;var q=new TextBox();var list=new WrapPanel();var header=new StackPanel();
 var head=new DockPanel();var current=Pic(a.icon,40);current.Margin=new Thickness(0,0,12,0);head.Children.Add(current);var title=Track(Label(a.name,22));title.FontWeight=FontWeights.SemiBold;head.Children.Add(title);header.Children.Add(head);
 var norm=new CheckBox{Foreground=Color("#202020"),Content="统一留白至 91%",VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)};
 Action<string> choose=f=>{if(Bitmap(f,128)==null)throw new Exception("图标不可用");a.reason="手动选择";a.next=norm.IsChecked==true||f.EndsWith(".png",StringComparison.OrdinalIgnoreCase)?Normalize(f):f;a.selected=true;dlg.Close();};
 var opts=new DockPanel{Margin=new Thickness(0,20,0,16)};
 var import=Cmd("\uE8E5","导入 ICO / PNG",()=>{var f=new Microsoft.Win32.OpenFileDialog{Filter="图标|*.ico;*.png"};if(f.ShowDialog()==true)choose(f.FileName);});
 import.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(import,Dock.Right);opts.Children.Add(import);opts.Children.Add(SearchBox(q,"搜索重绘图标或软件名称"));header.Children.Add(opts);
 DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
 var bottom=new WrapPanel{Margin=new Thickness(0,16,0,0)};bottom.Children.Add(norm);
 var cancel=Btn("取消此项更改",()=>{a.next=null;a.selected=false;dlg.Close();});cancel.IsEnabled=a.next!=null;bottom.Children.Add(cancel);
 DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
 var pager=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(pager,Dock.Bottom);root.Children.Add(pager);
 var sv=Scroller(list);root.Children.Add(sv);
 sv.SizeChanged+=(o,e)=>{double width=sv.ActualWidth-20;list.ItemWidth=Math.Max(96,Math.Floor(width/Math.Max(1,Math.Floor(width/112))));};
 int page=0;Action draw=null;draw=()=>{list.Children.Clear();string s=q.Text.Trim();var matches=map.Where(x=>x.Key.IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0).Select(x=>x.Value).Concat(files.Where(x=>P.GetFileName(x).IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 pager.Children.Clear();var next=Btn("下一页",()=>{page++;draw();});next.IsEnabled=(page+1)*60<matches.Count;var prev=Btn("上一页",()=>{page--;draw();});prev.IsEnabled=page>0;
 foreach(var b in new[]{next,prev}){DockPanel.SetDock(b,Dock.Right);pager.Children.Add(b);}pager.Children.Add(Label(matches.Count+" 个图标     ·     第 "+(page+1)+" / "+Math.Max(1,(matches.Count+59)/60)+" 页",13,"#536574"));
 foreach(string file in matches.Skip(page*60).Take(60)){
 var p=new StackPanel();p.Children.Add(Pic(file,48));var text=Label(P.GetFileNameWithoutExtension(file).Replace(".icon",""),12);text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,8,0,0);p.Children.Add(text);var b=Btn("",()=>choose(file));b.Content=p;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=file;b.Margin=new Thickness(0,0,8,8);b.Padding=new Thickness(8,12,8,12);list.Children.Add(b);}
 if(matches.Count==0)list.Children.Add(Label("没有匹配的图标",13));sv.ScrollToTop();};
 q.TextChanged+=(o,e)=>{page=0;draw();};busy=true;try{draw();if(!win.IsVisible){Shot(dlg,"work/picker.png");q.Text="微信";if(list.Children.Count<1)throw new Exception("search");return;}dlg.ContentRendered+=async(o,e)=>{q.Focus();if(openDemo){openDemo=false;try{await StudioPreview(a,dlg);}catch(Exception ex){status.Text=ex.Message;}}};dlg.ShowDialog();}finally{busy=false;}Draw();}
 static void Write(string path,string expected,string value,string originalTarget=null,bool refresh=true){
 if(SpecialLink(path)){ShellWrite(path,expected,value,refresh);return;}
 dynamic l=shell.CreateShortcut(path);try{
 if(!File.Exists(path)||l.IconLocation!=expected)throw new Exception("快捷方式已变化，请重新扫描");
 string target=l.TargetPath,arg=l.Arguments,wd=l.WorkingDirectory;
 if(originalTarget!=null&&(target!=originalTarget||!string.IsNullOrEmpty(arg)))throw new Exception("启动目标已变化");l.IconLocation=value;l.Save();dynamic check=shell.CreateShortcut(path);
 try{if(check.TargetPath!=target||check.Arguments!=arg||check.WorkingDirectory!=wd||check.IconLocation!=value)throw new Exception("保存后校验失败");}finally{Marshal.ReleaseComObject(check);}
 if(refresh)SHChangeNotify(8192,5,path,IntPtr.Zero);
 }finally{Marshal.ReleaseComObject(l);}}
 static string rules=data+"/rules.xml";
 static XElement Rules(){return File.Exists(rules)?XElement.Load(rules):new XElement("icons");}
 static void Apply(bool auto){
 var todo=items.Where(a=>a.selected&&a.next!=null).ToList();if(todo.Count==0){Count();return;}
 var xml=Rules();string dir=P.Combine(data,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(dir);var log=new XElement("changes");var errors=new List<string>();
 foreach(var a in todo)try{
 if(!File.Exists(a.next)||Bitmap(a.next,128)==null)throw new Exception("图标不存在");
 string backup=P.Combine(dir,P.GetFileName(a.path));File.Copy(a.path,backup);
 var e=new XElement("item",new XAttribute("path",a.path),new XAttribute("old",a.old),new XAttribute("new",a.next+",0"));log.Add(e);log.Save(dir+"/log.xml");
 Write(a.path,a.old,a.next+",0",a.autoTarget);e.SetAttributeValue("ok",1);log.Save(dir+"/log.xml");
 if(!auto){xml.Elements().Where(x=>(string)x.Attribute("path")==a.path).Remove();xml.Add(new XElement("rule",new XAttribute("name",a.name),new XAttribute("path",a.path),new XAttribute("target",(string)shell.CreateShortcut(a.path).TargetPath),new XAttribute("file",a.next)));}
 }catch(Exception ex){errors.Add(a.name+"  "+ex.Message);}
 xml.Save(rules);Scan();status.Text="已应用 "+(todo.Count-errors.Count)+" 项   ·   已备份到 "+dir;
 if(errors.Count>0){swap.IsChecked=fitUnknown.IsChecked=watch.IsChecked=false;MessageBox.Show(string.Join("\n",errors));}}
 static void Undo(){
 string f=Directory.GetDirectories(data).OrderByDescending(x=>x).Select(x=>x+"/log.xml").FirstOrDefault(File.Exists);if(f==null){status.Text="还没有可撤销的记录";return;}
 var log=XElement.Load(f);var xml=Rules();swap.IsChecked=fitUnknown.IsChecked=watch.IsChecked=false;int n=0;
 if(log.Name=="store"){UndoStore(f,log);return;}if(log.Name=="sync"){UndoSync(f,log,xml);return;}foreach(var e in log.Elements().Where(x=>x.Attribute("ok")!=null)){
 string p=(string)e.Attribute("path");string tmp;if(!File.Exists(p)||Read(p,out tmp)!=(string)e.Attribute("new"))continue;
 Write(p,(string)e.Attribute("new"),(string)e.Attribute("old"));xml.Elements().Where(x=>(string)x.Attribute("path")==p).Remove();n++;}
 xml.Save(rules);File.Move(f,f+".done");Scan();status.Text="已撤销 "+n+" 项，跳过已被其他程序更改的图标。自动修复已关闭。";}
 static CheckBox swap,fitUnknown;







































 static void Monitor(){
 if(busy||win.OwnedWindows.Count>0||items.Any(x=>x.selected))return;if(watch.IsChecked!=true)return;
 RepairSync();var ruleset=Rules().Elements().Where(z=>z.Attribute("sync")==null).ToArray();var changes=new List<Item>();
 foreach(var x in ruleset){string p=(string)x.Attribute("path"),m=(string)x.Attribute("file");if(!File.Exists(p)||!File.Exists(m)||P.GetDirectoryName(p)!=folder)continue;if((string)shell.CreateShortcut(p).TargetPath!=(string)x.Attribute("target"))continue;string tmp;string old=Read(p,out tmp);
 if(old!=m+",0"&&old.IndexOf(".ico,",StringComparison.OrdinalIgnoreCase)<0)changes.Add(new Item{path=p,name=P.GetFileNameWithoutExtension(p),old=old,next=m,selected=true});}
 if(changes.Count>0){items=changes;Apply(true);}}
 static ScrollViewer Scroller(Panel panel){
 var sv=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 var style=new Style(typeof(System.Windows.Controls.Primitives.ScrollBar));
 style.Setters.Add(new Setter(FrameworkElement.WidthProperty,12.0));style.Setters.Add(new Setter(Control.ForegroundProperty,new DynamicResourceExtension("Soft")));
 style.Setters.Add(new Setter(Control.TemplateProperty,(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'><Grid Background='Transparent'><Grid.Resources><Style TargetType='RepeatButton'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style></Grid.Resources><Track Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton><Track.Thumb><Thumb Foreground='{TemplateBinding Foreground}'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='{TemplateBinding Foreground}' Width='5' CornerRadius='3' Opacity='0.6' MinHeight='12'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate>")));
 sv.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=style;return sv;}
 static void Checks(){
 var style=new Style(typeof(CheckBox));
 style.Setters.Add(new Setter(Control.BorderBrushProperty,new DynamicResourceExtension("Soft")));style.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Accent")));
 style.Setters.Add(new Setter(Control.TemplateProperty,(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Border Width='16' Height='16' CornerRadius='4' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}'><Border x:Name='fill' CornerRadius='3' Background='{TemplateBinding Background}' Visibility='Hidden'><Path Stroke='{DynamicResource Tick}' StrokeThickness='1.8' Data='M2,7 L6,11 L12,3'/></Border></Border><ContentPresenter Margin='8,0,0,0' VerticalAlignment='Center'/></StackPanel><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='fill' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.75'/></Trigger></ControlTemplate.Triggers></ControlTemplate>")));
 Application.Current.Resources[typeof(CheckBox)]=style;}


 static void UI(){Checks();
 win=new Window{Title="Fluent Icons",Width=Math.Min(1220,SystemParameters.WorkArea.Width),Height=Math.Min(824,SystemParameters.WorkArea.Height),MinWidth=640,MinHeight=556,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Color("#F6F7F9"),FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"),FontSize=14,UseLayoutRounding=true};
 BindTheme(win);var root=new DockPanel{Background=Brushes.Transparent};win.Content=root;
 var side=new DockPanel{LastChildFill=false,Margin=new Thickness(12,24,12,16)};var bg=new Border{Width=212,Background=Color("rail"),Child=side};DockPanel.SetDock(bg,Dock.Left);root.Children.Add(bg);
 var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,0,0,28)};
 var logo=(Viewbox)XamlReader.Parse(@"<Viewbox xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='36' Height='36'><Canvas Width='36' Height='36'><Rectangle Width='23' Height='23' RadiusX='6' RadiusY='6' Fill='#484CCD' Canvas.Left='2' Canvas.Top='11'/><Rectangle Width='23' Height='23' RadiusX='6' RadiusY='6' Canvas.Left='11' Canvas.Top='2'><Rectangle.Fill><LinearGradientBrush StartPoint='0,0' EndPoint='0.7,1'><GradientStop Color='#39D8EF' Offset='0'/><GradientStop Color='#0878EF' Offset='1'/></LinearGradientBrush></Rectangle.Fill></Rectangle><Path Fill='White' Data='M22,6 L24,11 29,13 24,15 22,20 20,15 15,13 20,11 Z'/></Canvas></Viewbox>");
 mark=logo;brand.Children.Add(logo);var title=Track(Label("Fluent Icons",19));title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(8,0,0,0);brand.Children.Add(title);DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
 nav=new StackPanel();DockPanel.SetDock(nav,Dock.Top);side.Children.Add(nav);
 var settings=new StackPanel();DockPanel.SetDock(settings,Dock.Bottom);side.Children.Add(settings);
 Action<bool> browse=islib=>{using(var dialog=new F.FolderBrowserDialog{SelectedPath=islib?lib:folder})if(dialog.ShowDialog()==F.DialogResult.OK){swap.IsChecked=fitUnknown.IsChecked=watch.IsChecked=false;if(islib)ChooseLibrary(dialog.SelectedPath);else folder=dialog.SelectedPath;Scan();}};
 libcount=Track(Label("",12,"#536574"));libcount.Margin=new Thickness(12,0,0,8);settings.Children.Add(libcount);
 foreach(var b in new[]{Cmd("\uE8B7","快捷方式目录",()=>browse(false)),Cmd("\uE91B","图标库目录",()=>browse(true))}){b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,4);b.Background=b.BorderBrush=Brushes.Transparent;settings.Children.Add(b);}
 watch=new CheckBox{Foreground=Color("#202020"),Content="自动修复图标",VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(12,12,0,4),ToolTip="运行时每 30 秒检查一次，仅修复本工具已应用的图标。"};swap=new CheckBox();fitUnknown=new CheckBox();settings.Children.Add(Btn("全局同步",GlobalSync,true));settings.Children.Add(Btn("重绘图标库",Gallery));settings.Children.Add(Btn("在线图库",OnlineGallery));settings.Children.Add(Btn("导出待重绘素材",()=>ExportArt(items.Where(x=>InGroup(x,2)))));settings.Children.Add(watch);
 var main=new DockPanel();root.Children.Add(new Border{Background=Color("surface"),CornerRadius=new CornerRadius(8,0,0,0),Child=main});var top=new StackPanel{Margin=new Thickness(0,0,12,20)};DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
 var head=new DockPanel();materialButton=Cmd("\uE790","外观",Look);materialButton.Height=36;materialButton.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(materialButton,Dock.Right);head.Children.Add(materialButton);var refresh=Cmd("\uE72C","",()=>{cache.Clear();Scan();});refresh.ToolTip="重新扫描";refresh.Height=36;refresh.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(refresh,Dock.Right);head.Children.Add(refresh);
 search=new TextBox();search.TextChanged+=(o,e)=>{scroll.ScrollToTop();Draw();};var box=SearchBox(search,"搜索应用");DockPanel.SetDock(box,Dock.Right);head.Children.Add(box);
 heading=Track(Label("",28,"#1C1C1C"));heading.FontWeight=FontWeights.SemiBold;head.Children.Add(heading);top.Children.Add(head);
 info=Track(Label("",13,"#626970"));info.Margin=new Thickness(0,4,0,0);top.Children.Add(info);
 var foot=new DockPanel{Margin=new Thickness(0,16,12,16)};DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
 apply=Btn("应用所选",()=>Apply(false),true);apply.Margin=new Thickness(0);apply.MinWidth=104;
 select=Btn("选择匹配项",()=>{var v=Visible().Where(x=>x.next!=null).ToList();bool check=!v.All(x=>x.selected);foreach(var a in v)a.selected=check;Draw();});
 var undo=Cmd("\uE7A7","撤销上一批",Undo);
 foreach(var b in new[]{apply,select,undo,Btn("游戏预览",Suggest),Btn("AI 接口",()=>ApiSettings(win))}){DockPanel.SetDock(b,Dock.Right);foot.Children.Add(b);}
 status=Track(Label("",13,"#535D68"));status.MouseEnter+=(o,e)=>status.ToolTip=status.Text;DockPanel.SetDock(status,Dock.Bottom);status.Margin=new Thickness(0,0,0,6);main.Children.Add(status);foot.LastChildFill=false;
 grid=new WrapPanel();scroll=Scroller(grid);main.Children.Add(scroll);
 Action adapt=()=>{double width=win.IsVisible?win.ActualWidth:win.Width;int m=width>=1366?32:width>=1024?24:16;main.Margin=new Thickness(m,m,m-12,0);bg.Width=width>=1024?212:180;undo.Width=width<760?44:Double.NaN;((StackPanel)undo.Content).Children[1].Visibility=width<760?Visibility.Collapsed:Visibility.Visible;box.Width=width>=1024?260:width>=810?152:108;materialButton.Padding=new Thickness(width>=810?12:4,4,width>=810?12:4,4);heading.FontSize=width>=1024?28:22;};
 resize=adapt;adapt();win.SizeChanged+=(o,e)=>adapt();scroll.SizeChanged+=(o,e)=>Fit();scroll.ScrollChanged+=(o,e)=>{if(e.ViewportWidthChange!=0)Fit();};
 win.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.F&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}};
 Scan();}
 static Action resize;static Viewbox mark;
 static void MakeLogo(){
 var visual=new DrawingVisual();using(var c=visual.RenderOpen())c.DrawRectangle(new VisualBrush(mark),null,new Rect(0,0,256,256));
 var b=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);b.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));using(var f=File.Create("work/mark.png"))png.Save(f);
 File.Copy(Normalize("work/mark.png"),"work/App.ico",true);}
 static void Fit(){double w=scroll.ViewportWidth;if(w<100)return;int n=Math.Max(1,(int)(w/170));grid.ItemWidth=Math.Floor(w/n);}
 static void Shot(Window w,string file){if(w==win)win.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
 if(w==win){swap.IsChecked=fitUnknown.IsChecked=watch.IsChecked=false;resize();}w.Measure(new Size(w.Width,w.Height));w.Arrange(new Rect(0,0,w.Width,w.Height));w.UpdateLayout();var v=(FrameworkElement)w.Content;v.Measure(new Size(w.Width,w.Height));v.Arrange(new Rect(0,0,w.Width,w.Height));v.UpdateLayout();Fit();v.UpdateLayout();
 var b=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);var dv=new DrawingVisual();using(var dc=dv.RenderOpen()){dc.DrawRectangle(w.Background,null,new Rect(0,0,w.Width,w.Height));dc.DrawRectangle(new VisualBrush(v),null,new Rect(v.Margin.Left,v.Margin.Top,v.ActualWidth,v.ActualHeight));}b.Render(dv);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));using(var stream=File.Create(file))enc.Save(stream);}



 [STAThread]static int Main(string[] args){
 try{
 shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));if(args.Length==3&&args[0]=="--public-icons")return AdminWrite(args[1],args[2]);bool test=args.Contains("--test");if(test)Directory.CreateDirectory("work");if(test){data=P.Combine(P.GetTempPath(),"FI-"+Guid.NewGuid().ToString("N"));folder=data;rules=data+"/rules.xml";}
 Directory.CreateDirectory(data);if(!test)LoadLibraryPath();if(!Directory.Exists(folder))folder=desk;
 acrylic=!File.Exists(data+"/material.txt")||File.ReadAllText(data+"/material.txt")!="mica";LoadLook();var app=new Application();dark=Night();app.DispatcherUnhandledException+=(sender,evt)=>{if(test){File.WriteAllText("work/test-result.txt",evt.Exception.ToString());Environment.Exit(1);}MessageBox.Show(evt.Exception.Message);evt.Handled=true;};
 if(test){dynamic l=shell.CreateShortcut(P.Combine(folder,"Steam.lnk"));l.TargetPath=Environment.SystemDirectory+@"\notepad.exe";l.Arguments="test.txt";l.Save();}
 UI();
 if(test){if(files.Count==0||map.Count==0||Lookup("Fishing Funds")==null||Lookup("HWiNFO®")==null||Lookup("雷神加速器")==null||Lookup("网易云音乐")==null||Lookup("WeChat")==null)throw new Exception("index");if(!White(.03,false)||White(.81,true))throw new Exception("contrast");for(int i=0;i<30;i++){heading.Foreground=i%2==0?Brushes.Black:Brushes.White;heading.Effect=new System.Windows.Media.Effects.DropShadowEffect();Theme(i%2==0,false,true);if(heading.Foreground!=Color("#1C1C1C")||heading.Effect!=null)throw new Exception("Stale text");}int originalMode=themeMode;for(int k=0;k<3;k++){themeMode=k;RefreshTheme(true);if(dark!=(k==0?!Flag("AppsUseLightTheme"):k==2))throw new Exception("switch");SaveLook();themeMode=-1;LoadLook();if(themeMode!=k)throw new Exception("restore");}themeMode=originalMode;transparency=37;SaveLook();transparency=0;LoadLook();if(transparency!=37)throw new Exception("settings");transparency=80;var a=items.Single();if(a.next==null)throw new Exception("match");a.next=Normalize(a.next);a.selected=true;Apply(false);if(items.Single().old!=a.next+",0")throw new Exception("apply");Undo();if(items.Single().old!=a.old)throw new Exception("undo");
 items.Single().selected=true;Apply(false);var cur=items.Single();Write(cur.path,cur.old,a.old);watch.IsChecked=true;Monitor();if(items.Single().old!=cur.old)throw new Exception("monitor");SetGame(cur,true);if(!Game(cur)||cur.next!=null)throw new Exception("game");SetGame(cur,false);if(Game(cur)||cur.next==null)throw new Exception("app");Gallery();GlobalSync();Scan();Theme(true,false,true);Pick(items.First());Shot(win,"work/dark.png");Theme(false,false,true);Shot(win,"work/full.png");Theme(true,false,true);if(Color("#202020").Color!=Colors.White && Color("#202020").Color.R!=245)throw new Exception("Theme");MakeLogo();win.Width=760;win.Height=580;Shot(win,"work/narrow.png");File.WriteAllText("work/test-result.txt","OK "+items.Count+" links, "+files.Count+" icons, "+items.Count(z=>Bitmap(z.icon,112)!=null)+" previews");return 0;}
 win.Closed+=(o,e)=>Safe(SaveLook);var adaptTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(480)};adaptTimer.Tick+=(o,e)=>Adapt();adaptTimer.Start();if(args.Contains("--sync"))win.ContentRendered+=(o,e)=>GlobalSync();if(args.Contains("--preview"))win.ContentRendered+=(o,e)=>Look();var themes=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};themes.Tick+=(o,e)=>RefreshTheme(false);themes.Start();var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};timer.Tick+=(o,e)=>Safe(Monitor);timer.Start();if(args.Contains("--demo"))win.ContentRendered+=(o,e)=>{var demo=items.FirstOrDefault(z=>z.name=="Rockstar");if(demo!=null&&!openDemo){openDemo=true;Safe(()=>Pick(demo));}};if(args.Contains("--sync"))win.ContentRendered+=(o,e)=>Safe(GlobalSync);if(args.Contains("--gallery"))win.ContentRendered+=(o,e)=>Safe(Gallery);app.Run(win);return 0;
 }catch(Exception ex){if(args.Contains("--test"))File.WriteAllText("work/test-result.txt",ex.ToString());else MessageBox.Show(ex.Message);return 1;}}
}
