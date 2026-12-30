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

    // 小窗状态和输入
    int paperAlpha=92,inkAlpha=100,leading=58,spacing=0,pad=15,indent=0,speed=400,advance=0;
    bool pass,blur,leave,dock,startHidden,step,smart=true,peek,peekHide,hovered,folded;
    string fontName="Microsoft YaHei UI";
    int keyCode=81,mods=3,peekCode=69,peekMods=3;bool registered,peekRegistered;
    long lastAction=DateTime.UtcNow.Ticks;
    int ticks,secondsToday;string today=DateTime.Now.ToString("yyyyMMdd");
    readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
    readonly TranslateTransform motion=new TranslateTransform();
    readonly Stack<Tuple<Book,int>> trace=new Stack<Tuple<Book,int>>();
    readonly Dictionary<string,Point> placements=new Dictionary<string,Point>();
    string displayId="";
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int StyleOf(IntPtr h,int n);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr h,int n,int flags);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int k);
    static string Combo(int mod,int key){return ((mod&2)>0?"Ctrl + ":"")+((mod&1)>0?"Alt + ":"")+((mod&4)>0?"Shift + ":"")+KeyInterop.KeyFromVirtualKey(key);}
    bool Bind(bool second,int mod,int key){
        if(key==0||mod==0)return false;
        if((second?keyCode:peekCode)==key&&(second?mods:peekMods)==mod)return false;
        int id=second?732:731,old=second?peekCode:keyCode,om=second?peekMods:mods;
        if(!testing){
            if(second?peekRegistered:registered)UnregisterHotKey(hwnd,id);
            if(!RegisterHotKey(hwnd,id,(uint)(0x4000|mod),(uint)key)){
                bool restored=RegisterHotKey(hwnd,id,(uint)(0x4000|om),(uint)old);
                if(second)peekRegistered=restored;else registered=restored;
                return false;
            }
        }
        if(second){peekMods=mod;peekCode=key;peekRegistered=true;}
        else{mods=mod;keyCode=key;registered=true;hint=Combo(mod,key);if(tray!=null)tray.ContextMenuStrip.Items[0].Text="显示或隐藏    "+hint;}
        return true;
    }
    void PassThrough(){
        if(hwnd==IntPtr.Zero)return;
        int style=StyleOf(hwnd,-20);SetStyle(hwnd,-20,pass||peek?style|32:style&~32);
    }
    void PeekStart(){
        if(manager!=null||peek)return;
        peek=true;peekHide=!IsVisible;PassThrough();
        if(peekHide){ShowActivated=false;Show();ShowActivated=true;}
    }
    void PeekEnd(){
        if(!peek)return;peek=false;
        if(peekHide&&IsVisible){Pause();Hide();Save();}
        peekHide=false;PassThrough();
    }
    void Touch(){lastAction=DateTime.UtcNow.Ticks;}
    void Pulse(){
        if(peek&&((GetAsyncKeyState(peekCode)&0x8000)==0||((peekMods&2)!=0&&GetAsyncKeyState(17)>=0)||((peekMods&1)!=0&&GetAsyncKeyState(18)>=0)||((peekMods&4)!=0&&GetAsyncKeyState(16)>=0)))PeekEnd();
        if(folded&&!IsVisible){
            if(!edgeHit.IsEmpty&&edgeHit.Contains(Forms.Cursor.Position)){folded=false;Show();Activate();hovered=true;Touch();}
            return;
        }
        if(!IsVisible||manager!=null||ContextMenu.IsOpen||peek||Mouse.LeftButton==MouseButtonState.Pressed)return;
        if(++ticks%4==0){
            var pt=PointFromScreen(new Point(Forms.Cursor.Position.X,Forms.Cursor.Position.Y));
            bool inside=pt.X>=0&&pt.X<ActualWidth&&pt.Y>=0&&pt.Y<ActualHeight;
            if(inside)hovered=true;
            if(!inside&&hovered&&(leave||(dock&&!edgeHit.IsEmpty))){
                hovered=false;folded=dock&&!edgeHit.IsEmpty;Pause();Hide();Save();return;
            }
        }
        if(ticks%20==0&&(auto.IsEnabled||DateTime.UtcNow.Ticks-lastAction<TimeSpan.TicksPerSecond*120)){
            string d=DateTime.Now.ToString("yyyyMMdd");if(today!=d){today=d;secondsToday=0;}
            secondsToday++;current.seconds++;if(secondsToday%30==0)Later();
        }
    }
    System.Drawing.Rectangle edgeHit;
    void Snap(){
        edgeHit=System.Drawing.Rectangle.Empty;
        if(testing||hwnd==IntPtr.Zero)return;
        var screen=Forms.Screen.FromHandle(hwnd);var r=screen.WorkingArea;
        displayId=screen.DeviceName;
        double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        if(dock){
            if(Math.Abs(Left-r.Left/scale)<18){Left=r.Left/scale;edgeHit=new System.Drawing.Rectangle(r.Left,(int)(Top*scale),5,(int)(ActualHeight*scale));}
            else if(Math.Abs(Left+Width-r.Right/scale)<18){Left=r.Right/scale-Width;edgeHit=new System.Drawing.Rectangle(r.Right-5,(int)(Top*scale),5,(int)(ActualHeight*scale));}
            else if(Math.Abs(Top-r.Top/scale)<18){Top=r.Top/scale;edgeHit=new System.Drawing.Rectangle((int)(Left*scale),r.Top,(int)(Width*scale),5);}
            else if(Math.Abs(Top+ActualHeight-r.Bottom/scale)<18){Top=r.Bottom/scale-ActualHeight;edgeHit=new System.Drawing.Rectangle((int)(Left*scale),r.Bottom-5,(int)(Width*scale),5);}
        }
        placements[displayId]=new Point(Left,Top);
    }
    void OtherMonitor(){
        var screens=Forms.Screen.AllScreens;int n=Array.FindIndex(screens,x=>x.DeviceName==displayId);
        var next=screens[(n+1)%screens.Length];var a=next.WorkingArea;
        double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        Point pt;if(!placements.TryGetValue(next.DeviceName,out pt))pt=new Point((a.Left+24)/scale,(a.Top+48)/scale);
        Left=pt.X;Top=pt.Y;Fit();Snap();Dismiss();Later();
    }
    double HeightOf(int s){return Math.Ceiling(s*(100+leading)/100d);}
    int RowLimit(double h,int s){return Limit((int)((h-16)/HeightOf(s)),1,12);}
    void Remember(){if(current==null||current.text==null)return;trace.Push(Tuple.Create(current,current.pos));}
    void Back(){
        while(trace.Count>0){var item=trace.Pop();if(!books.Contains(item.Item1)||item.Item1.removed)continue;Choose(item.Item1,item.Item2,false);return;}
        Tell("已回到最早的位置");
    }
    void Jump(int pos){Choose(current,pos);}
    static List<int> Breaks(BookText text,int cols,int indent,bool smart){
        cols=Math.Max(4,cols);var result=new List<int>();int i=0;
        while(i<text.Length){
            int start=i,used=i==0||text[i-1]=='\n'?Math.Min(cols-2,indent)*2:0,split=-1;
            result.Add(i);
            while(i<text.Length&&text[i]!='\n'){
                int w=text[i]<128?1:2;if(used+w>cols*2)break;
                used+=w;char c=text[i];i+=Char.IsHighSurrogate(c)&&i+1<text.Length&&Char.IsLowSurrogate(text[i+1])?2:1;
                if(smart&&used>=cols*1.6&&"。！？；，、：.!? ".IndexOf(c)>=0)split=i;
            }
            if(i<text.Length&&text[i]!='\n'){
                if("。！？；：、，）》」”’】".IndexOf(text[i])>=0)i++;
                else if(split>start&&smart)i=split;
                else if(i>start+1&&"《（“‘【".IndexOf(text[i-1])>=0)i--;
            }
            if(i<text.Length&&text[i]=='\n')i++;
            if(i==start)i++;
        }
        return result;
    }
    string RowText(int i){
        int a=offsets[i],b=i+1<offsets.Count?offsets[i+1]:current.text.Length;
        string s=current.text.Substring(a,b-a).TrimEnd('\n');
        if(spacing>0){
            var builder=new StringBuilder();string gap=new String('\u200a',spacing);
            foreach(char c in s){if(builder.Length>0&&!Char.IsLowSurrogate(c))builder.Append(gap);builder.Append(c);}s=builder.ToString();
        }
        if(indent>0&&(a==0||current.text[a-1]=='\n'))s=new string('　',indent)+s;
        return s;
    }
    void Reflow(){
        Fit();
        offsets=current.text==null?new List<int>():Breaks(current.text,(int)((Width-2*pad-12)/(size*(1+spacing*.1))),indent,smart);
        line=At(current.pos);Paint();
    }
    void Paint(){
        Touch();motion.BeginAnimation(TranslateTransform.YProperty,null);motion.Y=0;
        var paper=B(papers[theme]).Clone();paper.Opacity=Math.Max(.004,paperAlpha/100d);card.Background=paper;
        card.Padding=new Thickness(pad,7,pad,7);rowsPanel.Opacity=inkAlpha/100d;Foreground=B(inks[theme]);
        var font=new FontFamily(fontName);double lh=HeightOf(size);
        ((Grid)rowsPanel.Parent).Height=rows*lh;
        for(int i=0;i<13;i++){
            var t=texts[i];bool show=i<rows||(i==rows&&advance==3);
            views[i].Visibility=show?Visibility.Visible:Visibility.Collapsed;
            t.FontSize=size;t.LineHeight=lh;t.FontFamily=font;
            views[i].Height=lh;t.Inlines.Clear();
            if(show&&line+i<offsets.Count)Typeset(t,current,RowText(line+i));
        }
        if(current.text==null)texts[0].Text="双击打开书架，选择或导入一本书";
        UpdateFlag();if(tray!=null)tray.Text="轻阅  ·  "+current.Status+"  ·  "+hint;
        if(auto.IsEnabled)Schedule();Later();
    }
    void Schedule(){
        if(line+rows>=offsets.Count){Pause();return;}
        int end=Math.Min(line+(advance>=2?1:rows),offsets.Count);
        int start=offsets[line],stop=end==offsets.Count?current.text.Length:offsets[end];
        var part=current.text.Substring(start,stop-start);
        double time=advance==0?interval:Math.Max(.65,60.0*(part.Length+.7*part.Count(c=>"。！？；，\n".Contains(c)))/speed);
        auto.Stop();auto.Interval=TimeSpan.FromSeconds(time);auto.Start();
        if(advance==3)motion.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-HeightOf(size),TimeSpan.FromSeconds(time)));
    }
    void Pause(){auto.Stop();motion.BeginAnimation(TranslateTransform.YProperty,null);motion.Y=0;}
    void Play(){if(auto.IsEnabled)Pause();else if(line+rows<offsets.Count)Schedule();else Tell("已经到达末页");}

}
