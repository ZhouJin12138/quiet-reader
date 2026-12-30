using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Xml;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using System.Reflection;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Windows.Media.Animation;
using Microsoft.Win32;
[assembly: AssemblyTitle("轻阅")]
[assembly: AssemblyProduct("轻阅")]
[assembly: AssemblyVersion("4.0.0.0")]
partial class QuietReader:Window {
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    static string Local(string f){return Path.Combine(root,f);}
    static int Limit(int n,int a,int b){return Math.Max(a,Math.Min(b,n));}
    static int CoverIndex(string name){
        uint h=2166136261;
        foreach(char c in name??"")h=(h^c)*16777619;
        return (int)(h%4);
    }
    static readonly string[] papers={"#222529","#F5F5F2","#F4E9D1","#172D2A"};
    static readonly string[] inks={"#E8EBED","#242830","#483929","#D7EBE3"};
    static readonly string[] modes={"石墨","雾白","暖纸","松绿"};
    static readonly string[] tabs={"书架","目录与书签","设置","统计","帮助"};
    const string green="#216F5B",dark="#192F2C",muted="#60736F";
    static SolidColorBrush B(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
    class Book {
        public string name,path,error;
        public BookText text;
        public int pos,length,seconds;
        public string author="本地文档",genre="未分类",cover="";
        public long last;
        public bool star,archived,removed;
        public SortedSet<int> marks=new SortedSet<int>();
        public int Percent{get{return length==0||pos==0?0:Math.Min(99,(int)(pos*100.0/length));}}
        public bool done;
        public string Status{get{return error!=null?"待修复":done?"已读完":pos==0?"未读":Percent+"%";}}
    }
    List<Book> books=new List<Book>();
    Book current;
    int size=16,rows=3,theme=0,interval=7,line=0,tab=0;
    bool saving,testing,failed,recovered,didLaunch;
    readonly Dictionary<string,XElement> history=new Dictionary<string,XElement>(StringComparer.OrdinalIgnoreCase);
    string hint="Ctrl + Alt + Q",notice="";
    IntPtr hwnd;
    Border card=new Border();
    Border flag=new Border{Width=4,Height=14,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,9,0),CornerRadius=new CornerRadius(0,0,2,2),IsHitTestVisible=false};
    StackPanel rowsPanel=new StackPanel();
    List<int> offsets=new List<int>();
    TextBlock[] texts=new TextBlock[13];
    Viewbox[] views=new Viewbox[13];
    Window manager;
    StackPanel main;
    TextBlock foot;
    Forms.NotifyIcon tray;
    System.Threading.EventWaitHandle reopen;
    DispatcherTimer auto=new DispatcherTimer(),delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)},watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    IntPtr Receive(IntPtr w,int msg,IntPtr id,IntPtr arg,ref bool handled){
        if(msg==0x312){if(id.ToInt32()==731){Toggle();handled=true;}else if(id.ToInt32()==732){PeekStart();handled=true;}}return IntPtr.Zero;
    }

    static string ReadTxt(string path){
        var file=new FileInfo(path);
        if(!file.Exists||file.Length>MaxText)throw new Exception("请选择 64 MB 以内的文本");
        string t;
        try{t=File.ReadAllText(path,new UTF8Encoding(false,true));}
        catch(DecoderFallbackException){t=File.ReadAllText(path,Encoding.GetEncoding(936));}
        if(t.Contains("\0")||String.IsNullOrWhiteSpace(t))throw new Exception("未找到可阅读的文字");
        return t.Replace("\r\n","\n").Replace('\r','\n').Replace("\t","    ").Trim();
    }
    static void Read(Book b){
        b.error=null;b.text=null;
        try{
            b.text=BookText.Open(b.path);
            b.length=b.text.Length;b.pos=Limit(b.pos,0,b.text.Length-1);
        }catch(Exception ex){b.error=ex.Message;b.text=null;}
    }
    void Recall(Book b){
        XElement x;
        if(!history.TryGetValue(Id(b),out x))return;
        GetInfo(b,x);b.pos=Math.Max(0,N(x,"pos",0));b.done=N(x,"done",0)==1;
        if(b.text!=null)b.pos=Limit(b.pos,0,b.text.Length-1);
        foreach(var m in x.Elements("mark")){int n=N(m,"pos",-1);if(n>=0&&(b.text==null||n<b.text.Length))b.marks.Add(n);}
    }
    void Collect(){
        if(File.Exists(Local("阅读.txt")))books.Add(NewLocal(Local("阅读.txt")));
        if(Directory.Exists(Local("Books")))foreach(var file in Directory.GetFiles(Local("Books"),"*.txt").OrderBy(x=>x))
            books.Add(NewLocal(file));
        if(books.Count==0){
            string sample=Local("轻阅入门.txt");
            if(!File.Exists(sample))File.WriteAllText(sample,
                "第一章 快速上手\n欢迎使用轻阅。双击正文或按 F2 打开书架，直接把 TXT、EPUB、PDF、Markdown 或 HTML 文件拖进来即可开始阅读。\n按住鼠标左键拖动正文可以移动小窗，右键正文可打开快捷菜单。\n\n第二章 隐蔽与快捷操作\n按 Ctrl + Alt + Q 可随时全局隐藏或恢复小窗，按 Esc 也能快速收起。\n小窗隐藏时，按住 Ctrl + Alt + E 可临时预览，松开即隐藏。\n按 Ctrl + 1 到 6 可在办公、字幕、日常、深读、便签、极简六种预设之间切换。\n\n第三章 阅读与书签\n空格或左右方向键翻页，上下方向键逐行移动，Ctrl + 滚轮调字号，Shift + 滚轮调背景不透明度。\n按 B 可在当前行添加或移除书签，按 F3 查看目录与搜索正文，按 A 开启或暂停自动阅读，按 F4 打开全部设置。",
                new UTF8Encoding(true));
            var guide=NewLocal(sample);guide.author="轻阅";guide.genre="使用指南";books.Add(guide);
        }
        foreach(var b in books)if(Id(b)=="轻阅入门.txt")Read(b);
    }
    static string Id(Book b){return b.path.Substring(root.Length);}
    static int N(XElement e,string key,int alt){int n;return Int32.TryParse((string)e.Attribute(key),out n)?n:alt;}
    void Restore(){
        current=books[0];
        var area=SystemParameters.WorkArea;Left=area.Right-Width-22;Top=area.Bottom-140;
        foreach(var path in new[]{"reader.xml","reader.bak"}){
            if(!File.Exists(Local(path)))continue;
            try{
                XElement e;
                using(var reader=XmlReader.Create(Local(path),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4194304}))e=XElement.Load(reader);
                if(e.Name!="reader")continue;
                size=Limit(N(e,"size",size),12,32);rows=Limit(N(e,"rows",rows),1,12);
                Left=N(e,"x",(int)Left);Top=N(e,"y",(int)Top);Width=Limit(N(e,"width",490),280,1100);
                Topmost=N(e,"pin",1)==1;Opacity=Limit(N(e,"opacity",90),25,100)/100d;
                theme=Limit(N(e,"theme",theme),0,3);interval=Limit(N(e,"seconds",7),2,60);
                ReadPrefs(e.Element("settings"));
                foreach(var x in e.Elements("book")){
                    string key=(string)x.Attribute("file");if(String.IsNullOrEmpty(key))continue;
                    history[key]=new XElement(x);
                    var b=books.Find(z=>Id(z)==key);if(b==null)continue;
                    Recall(b);
                }
                current=books.Find(z=>Id(z)==(string)e.Attribute("last"))??current;
                if(path=="reader.bak"){notice="已从备份恢复进度";recovered=true;}
                break;
            }catch{notice="进度文件损坏，尝试恢复备份";}
        }
        if(Opacity!=1){paperAlpha=(int)Math.Round(Opacity*100);Opacity=1;}
        if(current.removed)current=books.FirstOrDefault(x=>!x.removed)??current;
        if(current.text==null)Read(current);
        if(current.error!=null){notice=current.name+" · "+current.error;current=books.FirstOrDefault(b=>b.text!=null&&!b.removed)??current;}
        foreach(var b in books)if(b.text!=null)b.pos=Limit(b.pos,0,b.text.Length-1);
        Fit();
    }
    double availableHeight=9999;
    void Fit(){
        if(testing){Left=Top=-12000;return;}
        var scale=PresentationSource.FromVisual(this);
        double d=scale==null?1:scale.CompositionTarget.TransformToDevice.M11;
        var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)((Left+Width/2)*d),(int)((Top+30)*d))).WorkingArea;
        availableHeight=screen.Height/d;
        rows=Math.Min(rows,RowLimit(availableHeight,size));
        Width=Math.Min(Width,screen.Width/d);
        Left=Math.Max(screen.Left/d,Math.Min(Left,screen.Right/d-Width));
        Top=Math.Max(screen.Top/d,Math.Min(Top,screen.Bottom/d-rows*HeightOf(size)-18));
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool MoveFileEx(string source,string destination,int flags);
    bool Save(){
        delay.Stop();if(!saving||current==null)return false;
        try{
            var e=new XElement("reader",new XAttribute("last",Id(current)),new XAttribute("x",(int)Left),new XAttribute("y",(int)Top),new XAttribute("width",(int)Width),new XAttribute("size",size),new XAttribute("rows",rows),new XAttribute("opacity",(int)Math.Round((double)paperAlpha)),new XAttribute("pin",Topmost?1:0),new XAttribute("theme",theme),new XAttribute("seconds",interval));
            foreach(var b in books)history[Id(b)]=Info(b);
            e.Add(Prefs());
            e.Add(history.Values);
            string file=Local("reader.xml"),temp=file+".tmp";
            e.Save(temp);
            string backup=Local("reader.bak");
            if(File.Exists(file)){
                if(!recovered)File.Copy(file,backup,true);
                if(!MoveFileEx(temp,file,9)){File.Copy(temp,file,true);File.Delete(temp);}
            }else File.Move(temp,file);
            recovered=false;
            failed=false;return true;
        }catch{if(!failed||manager!=null)Tell("保存失败，请检查文件夹写入权限后重试");failed=true;return false;}
    }
    void Later(){delay.Stop();if(saving)delay.Start();}
    void Tell(string s){
        notice=s;if(foot!=null){foot.Text=s;foot.ToolTip=s;notice="";}
        if(tray!=null&&manager==null&&IsVisible){tray.ShowBalloonTip(2400,"轻阅",s,Forms.ToolTipIcon.Info);notice="";}
    }

    // 记录字符位置。窗口宽度变化时重新找到包含该位置的一行。
    static void Typeset(TextBlock label,Book b,string row){
        label.Inlines.Clear();
        label.Text=row;
    }
    int At(int pos){int n=offsets.BinarySearch(pos);return n<0?Math.Max(0,~n-1):n;}
    void UpdateFlag(){
        flag.Background=B(theme==0||theme==3?"#E8C38C":"#A35B38");
        flag.Visibility=current.marks.Any(x=>At(x)==line)?Visibility.Visible:Visibility.Collapsed;
    }
    void Go(int n){
        if(offsets.Count==0)return;
        line=Limit(n,0,offsets.Count-1);current.pos=offsets[line];current.done=line+rows>=offsets.Count;Paint();
        if(current.done)Pause();
    }
    void Next(int amount){
        if(amount>0&&line+rows>=offsets.Count){Pause();current.done=true;Paint();return;}
        Go(line+amount);
    }
    void Choose(Book b,int? target=null,bool record=true){
        if(b.error!=null||b.text==null)Read(b);
        if(b.error!=null){Tell(b.name+" · "+b.error);return;}
        Pause();notice="";if(record&&(target.HasValue||current!=b))Remember();Save();
        if(current!=b&&current.text!=null){current.text.Dispose();current.text=null;}
        if(current!=b){find="";navMode=0;}
        current=b;current.last=DateTime.UtcNow.Ticks;
        if(target.HasValue){b.pos=Limit(target.Value,0,b.text.Length-1);b.done=false;}
        Reflow();if(target.HasValue&&record&&line+rows>=offsets.Count)Go(Math.Max(0,offsets.Count-rows));Save();Dismiss();if(!IsVisible)Show();Activate();
    }
    void Bookmark(){
        if(offsets.Count==0)return;
        int n=offsets[line];var mark=current.marks.FirstOrDefault(x=>At(x)==line);
        if(current.marks.Contains(mark)&&At(mark)==line){current.marks.Remove(mark);if(manager!=null)Tell("已移除本行书签");}
        else{current.marks.Add(n);if(manager!=null)Tell("已添加书签");}
        UpdateFlag();Save();
    }
    void Toggle(){
        folded=false;hovered=false;peek=false;PassThrough();Touch();
        if(IsVisible){Dismiss();Pause();ContextMenu.IsOpen=false;if(tray!=null)tray.ContextMenuStrip.Close();Hide();Save();}
        else{Show();Activate();}
    }

    // 书架和设置只在需要时显示。
    static TextBlock Label(string value,double sz=13,string color=dark,bool bold=false){
        return new TextBlock{Text=value,FontSize=sz,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    }
    static StackPanel Horizontal(){return new StackPanel{Orientation=Orientation.Horizontal};}
    static void Put(DockPanel p,UIElement item,Dock d){DockPanel.SetDock(item,d);p.Children.Add(item);}
    static readonly ControlTemplate rounded=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
        <Border x:Name='surface' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
        <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#75AB9A'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#3B8970'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.72'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    static Button Btn(object content,Action run,string bg="#EDF1EE",string fg=dark){
        var b=new Button{Template=rounded,Content=content,FontSize=13,Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,5,0),Background=B(bg),Foreground=B(fg),Cursor=Cursors.Hand,BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        b.Click+=(s,e)=>run();return b;
    }
    static System.Windows.Shapes.Path Shape(string path,string color,string fill=null,double w=1){
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=B(color),StrokeThickness=w,Fill=fill==null?null:B(fill)};
    }
    static Border Cover(int i){
        var c=new Canvas{Width=56,Height=70,ClipToBounds=true};
        var colors=new[]{"#1B4B4B","#353D6C","#9C4D32","#455B66"};
        c.Background=B(colors[Math.Abs(i)%colors.Length]);
        const string gold="#F9DCA8";
        if(i==0){
            c.Children.Add(Shape("M-2 54 L14 35 22 44 39 27 57 49 V72 H-2Z","#38706C","#38706C"));
            c.Children.Add(Shape("M0 56 L13 47 29 59 46 42 57 45 V71 H0Z","#103637","#103637"));
            c.Children.Add(Shape("M15 61 V52 L22 47 29 52 V61 Z M20 61 V56 H23 V61",gold));
            c.Children.Add(Shape("M38 9 V21 M32 15 H44 M9 23 H11 M25 8 H27 M16 30 H18",gold));
        }else if(i==1){
            c.Children.Add(Shape("M12 35 A16 16 0 1 1 44 35 A16 16 0 1 1 12 35",gold,"#E8C393"));
            for(int j=0;j<5;j++){var g=Shape("M-4 44 Q14 30 26 39 T62 32","#A2BBD8","#353D6C");Canvas.SetTop(g,j*5);c.Children.Add(g);}
            c.Children.Add(Shape("M13 11 V17 M10 14 H16 M44 10 H46",gold));
        }else if(i==2){
            c.Children.Add(Shape("M8 44 A20 20 0 0 1 48 44Z",gold,gold));
            for(int j=0;j<4;j++){var g=Shape("M3 48 Q28 40 54 48",gold);Canvas.SetTop(g,j*5);c.Children.Add(g);}
            c.Children.Add(Shape("M28 8 V17 M8 16 L14 22 M48 16 L42 22",gold));
        }else c.Children.Add(Shape("M12 22 H44 M12 30 H40 M12 38 H44 M12 46 H32",gold));
        c.Children.Add(Shape("M4 0 V70","#40FFFFFF"));
        return new Border{Child=c,Margin=new Thickness(0,0,17,0),VerticalAlignment=VerticalAlignment.Center};
    }
    Button importButton;
    void Open(int page){
        folded=false;hovered=false;editing=null;if(!IsVisible)Show();
        Pause();tab=page;
        if(manager!=null){Refresh();manager.Activate();return;}
        var area=SystemParameters.WorkArea;
        manager=new Window{Owner=this,Title="轻阅",ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=Math.Min(620,area.Width-12),Height=Math.Min(696,area.Height-14),Topmost=true,WindowStartupLocation=WindowStartupLocation.Manual,Background=Brushes.Transparent,AllowsTransparency=true,FontFamily=FontFamily};
        var trans=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
        var scr=Forms.Screen.FromPoint(new System.Drawing.Point((int)(Left*trans.M11),(int)(Top*trans.M22))).WorkingArea;
        manager.Width=Math.Min(manager.Width,scr.Width/trans.M11-8);manager.Height=Math.Min(manager.Height,scr.Height/trans.M22-8);
        manager.Left=Math.Max(scr.Left/trans.M11,Math.Min(Left,scr.Right/trans.M11-manager.Width));
        manager.Top=Math.Max(scr.Top/trans.M22,Math.Min(Top-60,scr.Bottom/trans.M22-manager.Height));
        if(Left+Width+12+manager.Width<=scr.Right/trans.M11)manager.Left=Left+Width+12;
        else if(Left-12-manager.Width>=scr.Left/trans.M11)manager.Left=Left-12-manager.Width;
        else if(Top+ActualHeight+12+manager.Height<=scr.Bottom/trans.M22)manager.Top=Top+ActualHeight+12;
        else if(Top-12-manager.Height>=scr.Top/trans.M22)manager.Top=Top-12-manager.Height;
        manager.Closed+=(s,e)=>{manager=null;main=null;foot=null;editing=null;hovered=false;Touch();Snap();Save();};
        manager.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;Toggle();}else if(e.Key==Key.F2){e.Handled=true;Dismiss();}
            else if(e.Key==Key.F3||e.Key==Key.F4){e.Handled=true;Open(e.Key==Key.F3?1:2);}
            else if(e.OriginalSource is TextBox||e.OriginalSource is ComboBox)return;
            else if(e.Key==Key.B&&tab==1){e.Handled=true;if(!e.IsRepeat){Bookmark();navMode=0;Refresh();}}
            else if(e.Key==Key.A&&tab==2){e.Handled=true;if(!e.IsRepeat){Dismiss();Play();}}};
        manager.AllowDrop=true;manager.Drop+=DropText;
        if(testing)manager.Left=manager.Top=-12000;
        Refresh();manager.Show();manager.Activate();
    }
    void Dismiss(){if(manager!=null)manager.Close();}
    void Refresh(){
        if(manager==null)return;
        var wrap=new DockPanel();
        manager.Content=new Border{Child=wrap,Background=B("#F7F8F5"),CornerRadius=new CornerRadius(15),BorderBrush=B("#B2C3BC"),BorderThickness=new Thickness(1),Padding=new Thickness(22,16,17,15)};
        var top=new DockPanel{Margin=new Thickness(0,0,0,18)};
        var close=Btn("返回阅读  ×",Dismiss,"#E9EEEA");close.ToolTip="收起面板  F2";Put(top,close,Dock.Right);
        var brand=Horizontal();brand.Background=Brushes.Transparent;
        brand.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)manager.DragMove();};
        brand.Children.Add(new Border{Background=B(green),Child=Shape("M0 0 Q4 -1 9 3 Q14 -1 18 0 V14 Q14 13 9 17 Q4 13 0 14 Z M9 3 V17","#FFFFFF",null,1.35),Padding=new Thickness(7,8,7,6),CornerRadius=new CornerRadius(9),Margin=new Thickness(0,0,10,0)});
        brand.Children.Add(Label("轻阅",19,dark,true));brand.Children.Add(Label("    4.0",12,muted));top.Children.Add(brand);Put(wrap,top,Dock.Top);
        var nav=new DockPanel{Margin=new Thickness(0,0,0,14)};
        if(tab==0&&editing==null){importButton=Btn(importing?"停止导入":"＋ 导入书籍",ImportDialog,"#E3EFE9",green);Put(nav,importButton,Dock.Right);}
        var titles=new WrapPanel();
        for(int i=0;i<tabs.Length;i++){int n=i;titles.Children.Add(Btn(tabs[i],()=>{editing=null;tab=n;Refresh();},tab==i?green:"#F7F8F5",tab==i?"#FFFFFF":muted));}
        nav.Children.Add(titles);Put(wrap,nav,Dock.Top);
        foot=Label(notice.Length>0?notice:tab==0?"点击书名阅读，或拖入 TXT、EPUB、PDF、HTML 和文件夹":tab==1?"按 B 添加或移除书签，点击摘录返回原处":"设置会自动保存，按 Esc 可隐藏全部窗口",12,muted);
        foot.Margin=new Thickness(0,12,0,0);foot.ToolTip=foot.Text;notice="";Put(wrap,foot,Dock.Bottom);
        main=new StackPanel{Margin=new Thickness(0,0,4,0)};
        wrap.Children.Add(new ScrollViewer{Content=main,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        if(tab==0)Shelf();else if(tab==1)Navigation();else if(tab==2)Options();else if(tab==3)Statistics();else Help();
    }
    void Marks(){
        var jump=new DockPanel{Margin=new Thickness(0,10,0,16)};
        var control=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=current.done?100:current.Percent,VerticalAlignment=VerticalAlignment.Center};
        var pct=Label(control.Value+"%",13,green);pct.Width=50;control.ValueChanged+=(s,e)=>pct.Text=control.Value+"%";
        Put(jump,Btn("跳转",()=>{if(current.text!=null)Choose(current,(int)((current.text.Length-1)*control.Value/100));}),Dock.Right);
        Put(jump,pct,Dock.Left);jump.Children.Add(control);main.Children.Add(jump);
        var mark=Btn(current.marks.Any(p=>At(p)==line)?"移除当前位置的书签":"＋ 在当前位置添加书签",()=>{Bookmark();Refresh();},"#E3EFE9",green);
        mark.IsEnabled=offsets.Count>0;mark.Margin=new Thickness(0,0,0,14);main.Children.Add(mark);
        if(current.marks.Count==0)main.Children.Add(Label("本书暂无书签",13,muted));
        foreach(int p in current.marks.ToArray()){
            if(current.text==null||p>=current.text.Length)continue;
            var item=new DockPanel{Margin=new Thickness(0,0,0,7)};
            Put(item,Btn("移除",()=>{current.marks.Remove(p);UpdateFlag();Save();Refresh();}),Dock.Right);
            var preview=Label("",14);Typeset(preview,current,current.text.Substring(p,Math.Min(32,current.text.Length-p)).Replace('\n',' '));
            var button=Btn(preview,()=>Choose(current,p),"#FFFFFF");button.HorizontalContentAlignment=HorizontalAlignment.Stretch;item.Children.Add(button);main.Children.Add(item);
        }
    }
    Slider SliderRow(string key,int low,int high,int step,int value,string suffix,Action<int> change){
        var d=new DockPanel{Margin=new Thickness(0,6,0,6),Height=24};var label=Label(key);label.Width=83;Put(d,label,Dock.Left);
        var num=Label(value+suffix,13,green,true);num.Width=74;num.TextAlignment=TextAlignment.Right;Put(d,num,Dock.Right);
        var slider=new Slider{Minimum=low,Maximum=high,Value=value,IsSnapToTickEnabled=true,TickFrequency=step,SmallChange=step,LargeChange=step,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        slider.ValueChanged+=(s,e)=>{num.Text=(int)slider.Value+suffix;change((int)slider.Value);Later();};d.Children.Add(slider);main.Children.Add(d);return slider;
    }

    void Browse(){
        try{Directory.CreateDirectory(Local("Books"));System.Diagnostics.Process.Start("explorer.exe","\""+Local("Books")+"\"");}
        catch(Exception ex){Tell(ex.Message);}
    }
    void Reload(){
        Pause();Save();if(failed)return;
        var old=books;
        try{
            string last=Id(current);books=new List<Book>();Collect();foreach(var b in books)Recall(b);
            current=books.Find(b=>Id(b)==last)??books.FirstOrDefault(b=>!b.removed)??books[0];
            if(current.text==null)Read(current);trace.Clear();
        }catch(Exception ex){books=old;Tell(ex.Message);return;}
        Reflow();Refresh();Tell("书架已刷新");
    }
    void ChangeSize(int delta){size=Limit(size+delta,12,36);Reflow();}
    void Alpha(int delta){paperAlpha=Limit(paperAlpha+delta,0,100);Paint();}
    void SetRows(int n){rows=n;Fit();Paint();}
    void KeyInput(object sender,KeyEventArgs e){
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key>=Key.D1&&e.Key<=Key.D6){Preset((int)e.Key-(int)Key.D1);e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){navMode=2;Open(1);e.Handled=true;return;}
        if(e.Key==Key.System&&e.SystemKey==Key.Left){Back();e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.O){ImportDialog();e.Handled=true;return;}
        switch(e.Key){
            case Key.Escape:Toggle();break;
            case Key.F2:Open(0);break;
            case Key.F3:navMode=0;Open(1);break;
            case Key.F4:Open(2);break;
            case Key.B:if(!e.IsRepeat)Bookmark();break;
            case Key.A:if(!e.IsRepeat)Play();break;
            case Key.Left:case Key.PageUp:Next(-rows);break;
            case Key.Right:case Key.Space:case Key.PageDown:Next(rows);break;
            case Key.Up:Next(-1);break;
            case Key.Down:Next(1);break;
            case Key.Home:if(current.text!=null)Jump(0);break;
            case Key.End:if(current.text!=null)Jump(current.text.Length-1);break;
            case Key.OemPlus:case Key.Add:ChangeSize(1);break;
            case Key.OemMinus:case Key.Subtract:ChangeSize(-1);break;
            default:return;
        }
        e.Handled=true;
    }
    void Item(string title,string key,Action run){
        var item=new MenuItem{Header=title,InputGestureText=key,Padding=new Thickness(7,5,7,5)};
        item.Click+=(s,e)=>run();ContextMenu.Items.Add(item);
    }
    void BuildMenu(){
        ContextMenu.Items.Clear();
        Item("隐藏小窗","Esc",Toggle);
        Item("书架","F2",()=>Open(0));Item("书签与进度","F3",()=>Open(1));Item("阅读设置","F4",()=>Open(2));
        ContextMenu.Items.Add(new Separator());
        Item(auto.IsEnabled?"暂停翻页":"自动翻页 · "+interval+" 秒","A",Play);
        Item(current.marks.Any(p=>At(p)==line)?"移除书签":"添加书签","B",Bookmark);
        Item("查找正文","Ctrl + F",()=>{navMode=2;Open(1);});Item("回到跳转前","Alt + ←",Back);Item("回到开头","Home",()=>Jump(0));
        Item(pass?"关闭鼠标穿透":"开启鼠标穿透","",()=>{pass=!pass;PassThrough();Save();});
        var quick=new MenuItem{Header="快速调整",Padding=new Thickness(7,5,7,5)};
        foreach(var k in new[]{1,2,3,6,9,12}){
            if(k>RowLimit(availableHeight,size))continue;
            var row=new MenuItem{Header="显示 "+k+" 行",IsChecked=rows==k};
            row.Click+=(s,e)=>SetRows(k);quick.Items.Add(row);
        }
        quick.Items.Add(new Separator());
        foreach(var k in new[]{0,1,2,3}){
            var entry=new MenuItem{Header=modes[k],IsChecked=theme==k};
            entry.Click+=(s,e)=>{theme=k;Paint();};quick.Items.Add(entry);
        }
        ContextMenu.Items.Add(quick);ContextMenu.Items.Add(new Separator());
        Item("导入书籍","Ctrl + O",ImportDialog);
        Item("退出轻阅","",Close);
    }
    void InitTray(){
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)??System.Drawing.SystemIcons.Application,Text="轻阅",Visible=true};
        tray.DoubleClick+=(s,e)=>Toggle();
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("显示或隐藏    "+hint,null,(s,e)=>Toggle());
        menu.Items.Add("书架",null,(s,e)=>Open(0));menu.Items.Add("开始或暂停自动阅读",null,(s,e)=>{if(!IsVisible)Toggle();Play();});menu.Items.Add("阅读设置",null,(s,e)=>Open(2));
        var click=menu.Items.Add("鼠标穿透",null,(s,e)=>{pass=!pass;PassThrough();Save();});
        menu.Opening+=(s,e)=>click.Text=pass?"关闭鼠标穿透":"开启鼠标穿透";
        menu.Items.Add("恢复正常操作",null,(s,e)=>{pass=leave=blur=dock=folded=startHidden=false;PassThrough();if(!IsVisible)Show();Activate();Save();});
        menu.Items.Add("退出轻阅",null,(s,e)=>Close());tray.ContextMenuStrip=menu;
        reopen=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"Local\\QuietReaderEvent");
        watch.Tick+=(s,e)=>{if(reopen.WaitOne(0)){if(!IsVisible)Toggle();else (manager??this).Activate();}};watch.Start();
    }
    QuietReader(bool test){
        testing=test;Title="轻阅";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;Topmost=true;AllowsTransparency=true;Background=Brushes.Transparent;
        WindowStartupLocation=WindowStartupLocation.Manual;Width=490;SizeToContent=SizeToContent.Height;
        FontFamily=new FontFamily("Microsoft YaHei UI");Opacity=.90;
        card.Padding=new Thickness(15,7,15,7);card.CornerRadius=new CornerRadius(9);
        var frame=new Grid();frame.Children.Add(card);frame.Children.Add(flag);
        Content=frame;var clip=new Grid{ClipToBounds=true};card.Child=clip;clip.Children.Add(rowsPanel);rowsPanel.VerticalAlignment=VerticalAlignment.Top;rowsPanel.RenderTransform=motion;
        for(int i=0;i<13;i++){
            var t=texts[i]=new TextBlock{LineStackingStrategy=LineStackingStrategy.BlockLineHeight};
            var v=views[i]=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=t};rowsPanel.Children.Add(v);
        }
        Collect();Restore();Reflow();delay.Tick+=(s,e)=>Save();auto.Tick+=(s,e)=>Next(advance>=2?1:rows);
        pulse.Tick+=(s,e)=>Pulse();
        Deactivated+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(blur&&!IsActive&&IsVisible&&manager==null&&!ContextMenu.IsOpen&&!peek&&!pass&&!testing&&!importing)Toggle();}));
        ContextMenu=new ContextMenu{FontFamily=FontFamily,FontSize=13};BuildMenu();
        ContextMenuOpening+=(s,e)=>BuildMenu();
        AllowDrop=true;Drop+=DropText;
        Point? start=null;
        MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){start=null;Open(0);}else start=e.GetPosition(this);};
        MouseLeftButtonUp+=(s,e)=>start=null;
        MouseMove+=(s,e)=>{
            if(start==null||e.LeftButton!=MouseButtonState.Pressed)return;
            if((start.Value-e.GetPosition(this)).Length>=4){start=null;DragMove();Fit();Snap();Later();}
        };
        MouseWheel+=(s,e)=>{
            int d=Math.Sign(e.Delta);
            if((Keyboard.Modifiers&ModifierKeys.Control)!=0)ChangeSize(d);
            else if((Keyboard.Modifiers&ModifierKeys.Shift)!=0)Alpha(5*d);
            else Next(-(step?1:rows)*d);e.Handled=true;
        };
        KeyDown+=KeyInput;
        SourceInitialized+=(s,e)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            if(test)return;
            HwndSource.FromHwnd(hwnd).AddHook(Receive);
            if(!Bind(false,mods,keyCode))hint="双击托盘图标";Bind(true,peekMods,peekCode);PassThrough();pulse.Start();
            InitTray();
        };
        Loaded+=(s,e)=>{saving=true;Reflow();Snap();if(!test&&startHidden&&!didLaunch){didLaunch=true;Hide();}else if(current.error!=null&&!test)Open(0);};
        Closed+=(s,e)=>{
            cancelImport=true;Pause();pulse.Stop();watch.Stop();Save();saving=false;
            if(!test){UnregisterHotKey(hwnd,731);UnregisterHotKey(hwnd,732);}if(reopen!=null)reopen.Dispose();
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();}
        };
    }

}
