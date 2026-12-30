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

    int filter,order,navMode,pageNo;string query="",find="",category="全部分类";
    Book editing;
    static TextBox Field(string value,string hint,double width=200){
        var box=new TextBox{Text=value,ToolTip=hint,Width=width,Height=30,Padding=new Thickness(8,3,6,3),VerticalContentAlignment=VerticalAlignment.Center,FontSize=13,BorderBrush=B("#B7CBC1"),Foreground=B(dark),MaxLength=160};
        box.GotKeyboardFocus+=(s,e)=>box.SelectAll();return box;
    }
    static string Duration(int sec){return sec>=3600?sec/3600+" 小时 "+sec/60%60+" 分":sec>=60?sec/60+" 分钟":sec+" 秒";}
    string Remain(Book b){return b.done?(b.seconds>0?"用时 "+Duration(b.seconds):"可从头阅读"):b.length<=0?"未开始":"约余 "+Math.Max(1,(int)Math.Ceiling((b.length-b.pos)/(double)speed))+" 分钟";}
    static bool ContainsKey(string str,string key){return (str??"").IndexOf(key,StringComparison.CurrentCultureIgnoreCase)>=0;}
    void Shelf(){
        if(editing!=null){EditBook(editing);return;}
        var search=Field(query,"书名、作者或分类",181);
        Action submit=()=>{query=search.Text.Trim();pageNo=0;Refresh();};
        search.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;submit();}};
        Group(search,Btn("搜索",submit),Picker(new[]{"在架","收藏","未读","阅读中","已读完","归档","回收站"},filter,n=>{filter=n;pageNo=0;Refresh();},93),
            Picker(new[]{"最近阅读","按书名","按作者","按进度"},order,n=>{order=n;pageNo=0;Refresh();},113),Btn("重置",()=>{filter=pageNo=order=0;category="全部分类";query="";Refresh();}));
        var genres=new[]{"全部分类"}.Concat(books.Where(b=>!b.removed).Select(x=>x.genre).Distinct()).ToArray();
        if(!genres.Contains(category))category=genres[0];
        var src=books.Where(b=>filter==6?b.removed:!b.removed&&(filter==5?b.archived:!b.archived&&(filter==0||filter==1&&b.star||filter==2&&b.pos==0&&!b.done||filter==3&&b.pos>0&&!b.done||filter==4&&b.done)))
            .Where(b=>(category==genres[0]||b.genre==category)&&ContainsKey(b.name+" "+b.author+" "+b.genre,query));
        var results=(order==1?src.OrderBy(b=>b.name):order==2?src.OrderBy(b=>b.author):order==3?src.OrderByDescending(b=>b.done?100:b.Percent):src.OrderByDescending(b=>b==current).ThenByDescending(b=>b.last)).ToList();
        Group(Picker(genres,Array.IndexOf(genres,category),i=>{category=genres[i];pageNo=0;Refresh();},128),Btn("导入文件夹",ImportFolder),Btn("在线书库",()=>OpenUrl("https://www.gutenberg.org/ebooks/search/?query=l.zh")),Btn("刷新",Reload),Label("  共 "+results.Count+" 本",12,muted));
        if(results.Count==0)Note(filter==6?"回收站为空":"没有匹配的书籍，试试重置筛选或导入新书。");
        pageNo=Math.Min(pageNo,Math.Max(0,(results.Count-1)/30));
        foreach(var b in results.Skip(pageNo*30).Take(30)){
            var row=new DockPanel();bool active=current==b;
            var art=Cover(CoverIndex(b.name));
            if(b.cover!="")try{art.Child=new Image{Source=Bitmap(Local(@"Covers\"+b.cover),112),Width=56,Height=70,Stretch=Stretch.UniformToFill};}catch{}
            Put(row,art,Dock.Left);
            var right=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Width=85};
            var state=Label(b.Status,12,active?green:muted,true);state.TextAlignment=TextAlignment.Right;right.Children.Add(state);
            var track=new Grid{Height=4,Margin=new Thickness(4,10,0,1)};
            track.Children.Add(new Border{Background=B("#DCE5E0"),CornerRadius=new CornerRadius(2)});
            track.Children.Add(new Border{Background=B(green),CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left,Width=b.done?81:81*b.Percent/100d});
            right.Children.Add(track);Put(row,right,Dock.Right);
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0)};
            info.Children.Add(Label((b.star?"★  ":"")+b.name+(active?"   ·   当前":""),16,active?green:dark,true));
            var meta=Label(b.author+"   /   "+b.genre+(b.length>0?"   /   "+b.length.ToString("N0")+" 字符":""),12,muted);meta.Margin=new Thickness(0,5,0,4);info.Children.Add(meta);
            info.Children.Add(Label(b.error??(Remain(b)+"    ·    "+b.marks.Count+" 枚书签"),12,muted));row.Children.Add(info);
            var group=new DockPanel{Margin=new Thickness(0,0,0,9)};
            var more=Btn(b.removed?"恢复":"管理",()=>{if(b.removed){b.removed=false;b.archived=false;if(!Save()){b.removed=true;return;}Refresh();Tell("已恢复到书架");}else{editing=b;Refresh();}});
            more.VerticalAlignment=VerticalAlignment.Center;Put(group,more,Dock.Right);
            var open=Btn(row,()=>Choose(b),active?"#E6F2EB":"#FFFFFF");open.IsEnabled=!b.removed;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;open.Padding=new Thickness(13,10,14,10);open.BorderBrush=B(active?"#89B7A5":"#E3E8E4");open.ToolTip=b.name+" · "+b.Status;group.Children.Add(open);main.Children.Add(group);
        }
        if(results.Count>30)Group(Btn("上一页",()=>{pageNo=Math.Max(0,pageNo-1);Refresh();}),Label("第 "+(pageNo+1)+" 页"),Btn("下一页",()=>{pageNo++;Refresh();}));
        Group(Btn("打开书籍文件夹",Browse),Btn("导入说明",()=>{tab=4;Refresh();}));
    }
    static BitmapImage Bitmap(string path,int width){
        var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=width;
        using(var stream=File.OpenRead(path)){bmp.StreamSource=stream;bmp.EndInit();}bmp.Freeze();return bmp;
    }
    void EditBook(Book b){
        Header("管理书籍");
        var title=Field(b.name,"书名",335);var author=Field(b.author,"作者",335);var genre=Field(b.genre,"分类",335);
        Group(Label("书名　"),title);Group(Label("作者　"),author);Group(Label("分类　"),genre);
        var star=new CheckBox{Content="加入收藏",IsChecked=b.star,VerticalAlignment=VerticalAlignment.Center};
        string cover=b.cover;var image=new Image{Height=72,Width=56,Stretch=Stretch.UniformToFill};
        if(cover!="")try{image.Source=Bitmap(Local(@"Covers\"+cover),112);}catch{}
        Group(image,Btn("选择封面",()=>{
            var d=new Microsoft.Win32.OpenFileDialog{Filter="封面|*.png;*.jpg;*.jpeg;*.bmp"};
            if(d.ShowDialog(manager)==true)try{
                var pic=Bitmap(d.FileName,340);if(pic.PixelHeight>4000)throw new Exception("封面过长");
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));Directory.CreateDirectory(Local("Covers"));string dest=Guid.NewGuid().ToString("N")+".png";
                using(var fs=File.Create(Local(@"Covers\"+dest)))enc.Save(fs);cover=dest;image.Source=pic;
            }catch(Exception ex){Tell(ex.Message);}
        }),Btn("恢复默认封面",()=>{cover="";image.Source=null;}),star);
        Group(Btn("保存修改",()=>{
            if(title.Text.Trim()==""){Tell("请输入书名");return;}
            var previous=Info(b);b.name=title.Text.Trim();b.author=author.Text.Trim();b.genre=genre.Text.Trim()==""?"未分类":genre.Text.Trim();
            b.star=star.IsChecked==true;b.cover=cover;if(!Save()){GetInfo(b,previous);return;}editing=null;Refresh();
        },green,"#FFFFFF"),Btn("取消",()=>{editing=null;Refresh();}));
        Header("书籍状态");
        Group(Btn(b.archived?"取消归档":"归档",()=>{b.archived=!b.archived;if(!Save()){b.archived=!b.archived;return;}editing=null;Refresh();}),
            Btn("从头阅读",()=>{editing=null;Choose(b,0);}),
            Btn("移到回收站",()=>{
                if(b==current){Tell("请先切换到另一本书，再移除此书");return;}
                b.removed=true;if(!Save()){b.removed=false;return;}editing=null;Refresh();Tell("已移到回收站，可随时恢复");
            },"#F7E8E4","#983E31"));
        Note("已阅读 "+Duration(b.seconds)+"。移到回收站会保留书籍文件、进度和书签。");
    }
    static IEnumerable<KeyValuePair<int,string>> Chapters(Book b){
        string text=b.text==null?null:b.text.Full;
        if(text==null)yield break;
        yield return new KeyValuePair<int,string>(0,"开篇");
        foreach(Match m in Regex.Matches(text,@"(?im)^[ \t]*(?:第[ \t]*[0-9零〇一二三四五六七八九十百千两万壹贰叁]+[ \t]*[章卷篇部节回页集幕]|chapter\s+[0-9ivxlc]+|#{1,5} |序言|序章|尾声|后记|楔子)[^\n]{0,84}$"))
            yield return new KeyValuePair<int,string>(m.Index,m.Value.Trim());
    }
    void Navigation(){
        Header(current.name+"   ·   "+current.Status);
        var input=Field(find,"输入书中关键词后回车",240);input.Name="SearchBook";if(navMode==2)input.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
        Action search=()=>{find=input.Text.Trim();navMode=2;Refresh();};
        input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;search();}};
        Group(input,Btn("查找正文",search,green,"#FFFFFF"),Btn("回到跳转前",()=>{if(trace.Count>0){Dismiss();Back();}else Tell("暂无跳转记录");}));
        Group(new[]{"书签与进度","章节目录","搜索结果"}.Select((s,i)=>(UIElement)Btn(s,()=>{navMode=i;Refresh();},navMode==i?"#D7EBE1":"#EDF1EE")).ToArray());
        if(current.text==null){Note("请在书架中选择一本书");return;}
        if(navMode==0){Marks();return;}
        var list=new StackPanel();main.Children.Add(list);
        if(navMode==1){
            var headings=Chapters(current).GetEnumerator();Action load=null;
            load=()=>{int count=0;while(count++<80&&headings.MoveNext()){var pair=headings.Current;PlaceLink(list,pair.Key,pair.Value);}
                if(count>80)More(list,load);else if(list.Children.Count==1)list.Children.Add(Label("正文没有分章，可通过进度或关键词定位。",12,muted));};
            load();return;
        }
        if(find.Length==0){Note("输入关键词即可搜索当前书籍");return;}
        string body=current.text.Full;int cursor=0;Action next=null;
        next=()=>{int n=0;while(n++<40&&cursor<body.Length){
            int pos=body.IndexOf(find,cursor,StringComparison.OrdinalIgnoreCase);if(pos<0){cursor=body.Length;break;}
            int first=Math.Max(0,pos-10);
            PlaceLink(list,pos,(first==0?"":"…")+current.text.Substring(first,Math.Min(current.text.Length-first,45)).Replace('\n',' '));
            cursor=pos+find.Length;
        }
        if(cursor<body.Length)More(list,next);
        if(list.Children.Count==0)list.Children.Add(Label("未找到匹配的段落",13,muted));};next();
    }
    void More(StackPanel p,Action action){Button b=null;b=Btn("显示更多",()=>{p.Children.Remove(b);action();});p.Children.Add(b);}
    void PlaceLink(StackPanel p,int pos,string value){
        var panel=new DockPanel();Put(panel,Label((int)(pos*100d/current.text.Length)+"%",12,green),Dock.Right);
        var t=Label("",14);Typeset(t,current,value);panel.Children.Add(t);
        var btn=Btn(panel,()=>Jump(pos),"#FFFFFF");btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Margin=new Thickness(0,0,5,5);p.Children.Add(btn);
    }
    void Statistics(){
        Header("阅读记录");
        var total=books.Where(b=>!b.removed).ToList();
        Group(Label("今天   "+Duration(secondsToday),15,green,true),Label("      累计   "+Duration(total.Sum(b=>b.seconds)),15,green,true));
        Note("共 "+total.Count+" 本书    ·    已读完 "+total.Count(b=>b.done)+" 本    ·    "+total.Sum(b=>b.marks.Count)+" 枚书签");
        foreach(var b in total.OrderByDescending(x=>x.seconds).Take(30)){
            var row=new DockPanel{Margin=new Thickness(0,9,8,9)};Put(row,Label(Duration(b.seconds)+"     "+b.Status,13,green),Dock.Right);row.Children.Add(Label(b.name,14,dark,true));main.Children.Add(row);
        }
        Note("仅统计阅读小窗可见的时间。手动阅读连续两分钟无操作时暂停计时，自动阅读时持续计时。");
    }
    void Help(){
        Header("快速开始");
        Note("双击正文或按 F2 打开书架，拖动正文移动小窗。Esc 隐藏，"+hint+" 恢复。开启鼠标穿透后，用托盘菜单恢复操作。");
        Header("导入书籍");
        Note("支持 TXT、Markdown、EPUB、HTML 和 PDF。可一次选择多本，或把文件夹拖入书架。只读取文件夹第一层。书籍以本地文字副本保存，源文件保持原样。");
        Note("EPUB 依照阅读顺序提取文字。PDF 由本机 Windows 识别，复杂排版和扫描件可能有错字。加密书籍请先使用原阅读软件打开。");
        Group(Btn("访问古腾堡中文书库",()=>OpenUrl("https://www.gutenberg.org/ebooks/search/?query=l.zh")),Btn("导入下载的书籍",ImportDialog));
        Header("便携与迁移");
        Note("书籍、封面与阅读进度随软件目录保存。换电脑前在设置中导出备份，或复制完整目录。卸载独立安装版时默认保留阅读数据。");
    }

}
