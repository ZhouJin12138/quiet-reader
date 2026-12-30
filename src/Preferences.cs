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
partial class QuietReader {

    static string S(XElement x,string k,string def){return (string)x.Attribute(k)??def;}
    static bool Yes(XElement x,string k,bool def=false){return N(x,k,def?1:0)==1;}
    static XAttribute A(string key,object value){return new XAttribute(key,value is bool?((bool)value?"1":"0"):value??"");}
    XElement custom;
    XElement Look(){
        return new XElement("look",A("paper",paperAlpha),A("ink",inkAlpha),A("font",fontName),A("leading",leading),A("spacing",spacing),A("indent",indent),A("padding",pad),A("size",size),A("rows",rows),A("width",(int)Width),A("theme",theme));
    }
    void LoadLook(XElement e){
        if(e==null)return;
        paperAlpha=Limit(N(e,"paper",paperAlpha),0,100);inkAlpha=Limit(N(e,"ink",100),15,100);
        fontName=S(e,"font","Microsoft YaHei UI");if(!LocalFont(fontName))fontName="Microsoft YaHei UI";
        leading=Limit(N(e,"leading",58),25,100);spacing=Limit(N(e,"spacing",0),0,4);indent=Limit(N(e,"indent",0),0,2);pad=Limit(N(e,"padding",15),4,40);
        size=Limit(N(e,"size",size),12,36);rows=Limit(N(e,"rows",rows),1,12);Width=Limit(N(e,"width",(int)Width),280,1400);theme=Limit(N(e,"theme",theme),0,3);
    }
    static string[] families;
    static bool LocalFont(string font){
        if(families==null)families=Fonts.SystemFontFamilies.Select(x=>x.Source).Distinct().OrderBy(x=>x).ToArray();
        return families.Contains(font);
    }
    XElement Prefs(){
        return new XElement("settings",Look(),A("advance",advance),A("speed",speed),A("smart",smart),A("step",step),A("pass",pass),A("blur",blur),A("leave",leave),A("dock",dock),A("hidden",startHidden),A("key",keyCode),A("mods",mods),A("peek",peekCode),A("peekMods",peekMods),A("today",today),A("time",secondsToday),
            custom==null?null:new XElement("preset",custom),placements.Select(x=>new XElement("screen",A("id",x.Key),A("x",(int)x.Value.X),A("y",(int)x.Value.Y))));
    }
    void ReadPrefs(XElement e){
        paperAlpha=(int)Math.Round(Opacity*100);Opacity=1;
        if(e==null)return;
        LoadLook(e.Element("look"));
        if(e.Element("preset")!=null)custom=e.Element("preset").Element("look");
        advance=Limit(N(e,"advance",0),0,3);speed=Limit(N(e,"speed",400),100,1200);smart=Yes(e,"smart",true);step=Yes(e,"step");
        pass=Yes(e,"pass");blur=Yes(e,"blur");leave=Yes(e,"leave");dock=Yes(e,"dock");startHidden=Yes(e,"hidden");
        keyCode=Limit(N(e,"key",81),1,254);mods=Limit(N(e,"mods",3),1,7);peekCode=Limit(N(e,"peek",69),1,254);peekMods=Limit(N(e,"peekMods",3),1,7);
        if(S(e,"today","")==today)secondsToday=N(e,"time",0);
        foreach(var x in e.Elements("screen"))placements[S(x,"id","")]=new Point(N(x,"x",0),N(x,"y",0));
    }
    static XElement Info(Book b){
        return new XElement("book",A("file",Id(b)),A("pos",b.pos),A("done",b.done),A("name",b.name),A("author",b.author),A("genre",b.genre),A("star",b.star),A("archived",b.archived),A("removed",b.removed),A("seconds",b.seconds),A("last",b.last),A("len",b.length),A("cover",b.cover),b.marks.Select(m=>new XElement("mark",A("pos",m))));
    }
    static void GetInfo(Book b,XElement x){
        b.author=S(x,"author",b.author);b.genre=S(x,"genre",b.genre);b.name=S(x,"name",b.name);
        b.star=Yes(x,"star");b.archived=Yes(x,"archived");b.removed=Yes(x,"removed");b.seconds=N(x,"seconds",0);
        long.TryParse(S(x,"last","0"),out b.last);if(b.text==null)b.length=N(x,"len",0);
        string name=S(x,"cover","");b.cover=Regex.IsMatch(name,@"^[a-f0-9]{32}\.png$")?name:"";
    }
    void Header(string title){
        var t=Label(title,15,dark,true);t.Margin=new Thickness(0,8,0,9);main.Children.Add(t);
    }
    void Note(string text){
        var t=Label(text,12,muted);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=21;t.Margin=new Thickness(0,3,0,8);main.Children.Add(t);
    }
    void Group(params UIElement[] children){
        var wrap=new WrapPanel{Margin=new Thickness(0,3,0,7)};
        foreach(var c in children){var f=c as FrameworkElement;if(f!=null)f.Margin=new Thickness(0,0,6,4);wrap.Children.Add(c);}main.Children.Add(wrap);
    }
    static ComboBox Picker(IEnumerable<string> labels,int index,Action<int> change,double width=138){
        var select=new ComboBox{ItemsSource=labels.ToArray(),Width=width,Height=29,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(7,3,5,3),SelectedIndex=index,FontSize=13,Margin=new Thickness(0,0,6,0)};
        select.SelectionChanged+=(s,e)=>{if(select.SelectedIndex>=0)change(select.SelectedIndex);};return select;
    }
    void Switch(string title,bool enabled,Action<bool> change){
        var box=new CheckBox{Content=title,IsChecked=enabled,FontSize=13,Foreground=B(dark),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(1,7,0,7)};
        box.Click+=(s,e)=>{change(box.IsChecked==true);Later();};main.Children.Add(box);
    }
    int section;
    void Options(){
        Group(new[]{"外观排版","翻页速度","小窗与快捷键","数据与版本"}.Select((v,i)=>(UIElement)Btn(v,()=>{section=i;Refresh();},section==i?"#D7EBE1":"#EDF1EE",section==i?green:muted)).ToArray());
        if(section==1){
            Header("阅读方式");
            Group(Picker(new[]{"按秒翻页","按字数翻页","逐行推进","平滑滚动"},advance,n=>{advance=n;Paint();Refresh();},180),Btn("开始自动阅读",()=>{Dismiss();Play();},green,"#FFFFFF"));
            if(advance==0)SliderRow("每页停留",2,60,1,interval," 秒",n=>interval=n);
            else SliderRow("阅读速度",100,1200,25,speed," 字/分",n=>speed=n);
            Switch("鼠标滚轮每次只移动一行",step,b=>step=b);
            Switch("优先在标点处断行",smart,b=>{smart=b;Reflow();});
            Note("按 A 开始或暂停。按字数阅读会给句末和换行留出停顿。打开面板或隐藏小窗时自动暂停。");
            Header("阅读小窗快捷键");
            Note("空格 / ← →　翻页　　 ↑ ↓　逐行　　 Home / End　首尾\nCtrl + F　查找正文　　 Alt + ←　回退　　 B　切换书签\nCtrl + 滚轮　字号　　 Shift + 滚轮　背景透明度");
            return;
        }
        if(section==2){Privacy();return;}
        if(section==3){Maintenance();return;}
        Header("场景预设    ·    Ctrl + 1 至 6");
        var mine=Btn("我的预设",()=>{LoadLook(custom);Reflow();Refresh();});mine.IsEnabled=custom!=null;
        Group(Btn("办公",()=>Preset(0)),Btn("字幕",()=>Preset(1)),Btn("日常",()=>Preset(2)),Btn("深读",()=>Preset(3)),Btn("便签",()=>Preset(4)),Btn("极简",()=>Preset(5)),mine,Btn("保存当前",()=>{var before=custom;custom=Look();if(!Save()){custom=before;return;}Refresh();Tell("已保存到我的预设");},"#D7EBE1",green));
        var visual=new Border{Padding=new Thickness(12,8,12,8),CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,6,8),ClipToBounds=true};
        var example=Label("夜色渐深，远处的山谷安静下来。");visual.Child=example;
        Action preview=()=>{var brush=B(papers[theme]).Clone();brush.Opacity=paperAlpha/100d;visual.Background=brush;example.Foreground=B(inks[theme]);example.Opacity=inkAlpha/100d;example.FontSize=size;example.FontFamily=new FontFamily(fontName);example.LineHeight=HeightOf(size);example.Text=String.Join(new String('\u200A',spacing),"夜色渐深，远处的山谷安静下来。".Select(c=>c.ToString()));};
        preview();main.Children.Add(new Border{Background=B("#8B989B"),CornerRadius=new CornerRadius(7),Child=visual,Margin=new Thickness(0,0,6,8)});
        visual.Margin=new Thickness(0);
        var list=new List<UIElement>();for(int i=0;i<4;i++){int n=i;list.Add(Btn((theme==i?"✓ ":"")+modes[i],()=>{theme=n;Paint();Refresh();},papers[i],inks[i]));}
        LocalFont(fontName);
        var fonts=new[]{"Microsoft YaHei UI","Microsoft YaHei","SimSun","KaiTi","FangSong","SimHei"}.Where(LocalFont).Concat(families).Distinct().ToArray();
        list.Add(Picker(fonts.Select(f=>f=="SimSun"?"宋体":f=="KaiTi"?"楷体":f=="Microsoft YaHei UI"?"微软雅黑 UI":f=="Microsoft YaHei"?"微软雅黑":f),Array.IndexOf(fonts,fontName),i=>{fontName=fonts[i];Paint();preview();Later();},193));Group(list.ToArray());
        Slider rowSlider=null;
        Action fitRows=()=>{rowSlider.Maximum=RowLimit(availableHeight,size);rowSlider.Value=rows;};
        SliderRow("字号",12,36,1,size,"",n=>{size=n;Reflow();preview();fitRows();});
        rowSlider=SliderRow("显示行数",1,RowLimit(availableHeight,size),1,rows," 行",SetRows);
        SliderRow("窗口宽度",280,1400,10,(int)Width," px",n=>{Width=n;Reflow();});
        SliderRow("背景不透明度",0,100,1,paperAlpha,"%",n=>{paperAlpha=n;Paint();preview();});
        SliderRow("文字不透明度",15,100,1,inkAlpha,"%",n=>{inkAlpha=n;Paint();preview();});
        SliderRow("额外行距",25,100,1,leading,"%",n=>{leading=n;Reflow();preview();fitRows();});
        SliderRow("字间距",0,4,1,spacing," 档",n=>{spacing=n;Reflow();preview();});
        SliderRow("左右留白",4,40,1,pad," px",n=>{pad=n;Reflow();});
        SliderRow("首行缩进",0,2,1,indent," 字",n=>{indent=n;Reflow();});
        Group(Btn("恢复默认外观",()=>{LoadLook(new XElement("look",A("width",490),A("size",16),A("rows",3),A("theme",0),A("paper",90)));Reflow();Refresh();}));
    }
    void Preset(int n){
        size=new[]{13,16,18,20,15,12}[n];rows=new[]{1,2,4,12,6,1}[n];paperAlpha=new[]{0,45,90,100,98,80}[n];Width=new[]{460,640,560,740,300,320}[n];inkAlpha=n==5?74:100;theme=new[]{1,0,0,2,2,1}[n];leading=58;pad=n==5?7:15;spacing=0;indent=n==3?2:0;Reflow();Refresh();
    }
    void KeyPick(bool second){
        int key=second?peekCode:keyCode,m=second?peekMods:mods;
        var opts=new[]{3,6,5,7,2,1};var letters=Enumerable.Range(65,26).Concat(Enumerable.Range(112,12)).ToList();
        Group(Label(second?"按住预览　":"隐藏恢复　"),Picker(new[]{"Ctrl + Alt","Ctrl + Shift","Alt + Shift","Ctrl + Alt + Shift","Ctrl","Alt"},Array.IndexOf(opts,m),i=>m=opts[i],165),
            Picker(letters.Select(n=>KeyInterop.KeyFromVirtualKey(n).ToString()),letters.IndexOf(key),i=>key=letters[i],76),Btn("应用",()=>{bool ok=Bind(second,m,key);if(!Save())return;Refresh();Tell(ok?"已设置 "+Combo(m,key):"组合键已占用，请换一个");}));
    }
    void Privacy(){
        Header("全局快捷键");
        KeyPick(false);KeyPick(true);
        Note("小窗隐藏后按住预览键查看，松开即隐藏。双击托盘图标也可以恢复。");
        if(!testing&&(!registered||!peekRegistered))Note((registered?"预览":"隐藏")+"快捷键注册失败，请改用其他组合。");
        Header("小窗行为");
        Switch("始终置顶",Topmost,b=>Topmost=b);
        Switch("鼠标穿透小窗（从托盘菜单可随时关闭）",pass,b=>{pass=b;PassThrough();});
        Switch("鼠标移出小窗时隐藏",leave,b=>{leave=b;hovered=false;});
        Switch("切换到其他应用时隐藏",blur,b=>blur=b);
        Switch("拖到屏幕边缘后自动收纳，移回边缘展开",dock,b=>{dock=b;Snap();});
        Switch("启动时隐藏到托盘",startHidden,b=>startHidden=b);
        Switch("登录 Windows 时启动轻阅",StartupEnabled(),b=>{Startup(b);Refresh();});
        Group(Btn("移动至下一块屏幕",OtherMonitor),Btn("恢复正常操作",()=>{pass=leave=blur=dock=startHidden=false;PassThrough();Snap();Save();Refresh();}));
    }

}
