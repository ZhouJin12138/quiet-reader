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

    static void AddTestEntry(ZipArchive zip,string name,string txt){using(var stream=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))stream.Write(txt);}
    static void WriteSamplePdf(string path){
        const string pdf="%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n2 0 obj\n<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>\nendobj\n4 0 obj\n<< /Length 49 >>\nstream\nBT /F1 32 Tf 50 680 Td (Quiet Reader 2026) Tj ET\nendstream\nendobj\n5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\nxref\n0 6\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000241 00000 n \n0000000339 00000 n \ntrailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n409\n%%EOF\n";
        File.WriteAllText(path,pdf,Encoding.ASCII);
    }
    static void FullTest(List<string> log){
        var dir=Local("sandbox-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{
            var html=Path.Combine(dir,"check.html");
            File.WriteAllText(html,"<html><head><title>skip</title></head><body><p>第一章</p><script>secret</script><p>阅读 &amp; 测试</p></body></html>",Encoding.UTF8);
            Check(ConvertBook(html,s=>{}).GetAwaiter().GetResult()=="第一章\n阅读 & 测试","HTML");

            var md=Path.Combine(dir,"note.md");
            File.WriteAllText(md,"# 第一节\n轻阅支持 Markdown 纯文本导入。",Encoding.UTF8);
            Check(ConvertBook(md,s=>{}).GetAwaiter().GetResult().Contains("Markdown"),"Markdown");

            string epub=Path.Combine(dir,"book.epub");
            using(var zip=ZipFile.Open(epub,ZipArchiveMode.Create)){
                AddTestEntry(zip,"META-INF/container.xml","<container><rootfiles><rootfile full-path=\"OEBPS/entry.opf\"/></rootfiles></container>");
                AddTestEntry(zip,"OEBPS/entry.opf","<package><manifest><item id=\"s1\" href=\"a.html\"/><item id=\"s2\" href=\"b.html\"/></manifest><spine><itemref idref=\"s2\"/><itemref idref=\"s1\"/></spine></package>");
                AddTestEntry(zip,"OEBPS/a.html","<p>第二章 文字</p>");AddTestEntry(zip,"OEBPS/b.html","<p>第一章 章节</p>");
            }
            string data=ConvertBook(epub,s=>{}).GetAwaiter().GetResult();
            Check(data.Replace("\r","")=="第一章 章节\n第二章 文字","EPUB 顺序");
            log.Add("HTML + Markdown + EPUB OK");

            var big=Path.Combine(dir,"big.txt");string large=new string('行',800000)+"END";
            File.WriteAllText(big,large,Encoding.UTF8);
            using(var body=BookText.Open(big)){
                Check(body.Length==large.Length&&body.Substring(32764,12)==large.Substring(32764,12)&&body.Substring(800000,3)=="END"&&body.Full==large,"长文分块");
                var page=Breaks(body,22,0,true);Check(page.Last()<body.Length&&page.Count>30000,"长文分页");
            }
            log.Add("large text segments OK");

            if(Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages()!=null){
                var pdf=Path.Combine(dir,"check.pdf");WriteSamplePdf(pdf);
                var ocr=Task.Run(()=>ConvertBook(pdf,s=>{}));
                if(!ocr.Wait(TimeSpan.FromSeconds(20)))throw new Exception("PDF 识别超时");
                log.Add("PDF: "+ocr.Result.Replace("\r","").Replace("\n"," / "));
                Check(ocr.Result.Contains("2026"),"PDF OCR 内容");
            }else log.Add("PDF OCR skipped (no Windows OCR language pack)");

            var r=new QuietReader(true);r.Show();r.UpdateLayout();r.saving=true;
            var book=r.books.First(b=>b.name=="测试长卷");
            r.Choose(book,0);
            int prev=r.current.pos;
            r.Jump(book.length/2);r.Back();Check(r.line==r.At(prev),"回退");
            Check(Chapters(book).Count()==4,"章节解析");
            Check(book.text.Full.IndexOf("清风拂过山谷",StringComparison.Ordinal)>=0,"正文搜索");
            r.pass=true;r.PassThrough();Check((StyleOf(r.hwnd,-20)&32)!=0,"穿透打开");
            r.pass=false;r.PassThrough();Check((StyleOf(r.hwnd,-20)&32)==0,"穿透关闭");
            r.Toggle();r.PeekStart();Check(r.IsVisible,"按下预览");r.PeekEnd();Check(!r.IsVisible,"松开预览");r.Toggle();
            r.advance=3;r.Play();Check(r.auto.IsEnabled,"平滑滚动");r.Pause();
            r.Preset(0);Check(r.rows==1&&r.paperAlpha==0,"办公模式");
            r.Preset(3);r.custom=r.Look();r.leading=75;r.spacing=1;r.inkAlpha=72;r.current.star=true;r.current.genre="测试分类";r.Save();

            string backup=Path.Combine(dir,"copy.zip");ExportZip(root,backup);
            var restored=Path.Combine(dir,"restored");Unpack(backup,restored);
            Check(File.ReadAllText(Path.Combine(restored,"reader.xml"))==File.ReadAllText(Local("reader.xml"))&&File.Exists(Path.Combine(restored,"Books","sample.txt")),"备份");

            var isolated=Path.Combine(dir,"installed");InstallPayload(isolated,true);
            var exe=Path.Combine(isolated,"轻阅.exe");
            Check(File.Exists(exe)&&File.Exists(Path.Combine(isolated,"Books","测试长卷.txt"))&&AssemblyName.GetAssemblyName(exe).Version.Major==4,"安装验证");
            var oldXml=File.ReadAllText(Path.Combine(isolated,"reader.xml"));InstallPayload(isolated,false);Check(oldXml==File.ReadAllText(Path.Combine(isolated,"reader.xml")),"安装更新保留原数据");
            r.Close();log.Add("isolated install and update OK");

            var restoredWindow=new QuietReader(true);
            Check(restoredWindow.current.star&&restoredWindow.current.genre=="测试分类"&&restoredWindow.inkAlpha==72&&restoredWindow.custom!=null,"偏好恢复");
            restoredWindow.Close();
            log.Add("search, chapters, input modes, backups and presets OK");

            var live=new QuietReader(false);
            try{
                new WindowInteropHelper(live).EnsureHandle();
                log.Add("Tray and hotkeys: tray="+live.tray.Visible+" toggle="+live.registered+" peek="+live.peekRegistered);
                Check(live.tray.Visible,"托盘");
            }finally{live.Close();}
        }finally{if(Path.GetDirectoryName(dir)==root.TrimEnd('\\')&&Path.GetFileName(dir).StartsWith("sandbox-"))Directory.Delete(dir,true);}
    }

    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static Book ImportTest(QuietReader w,string path){
        string txt=ConvertBook(path,s=>{}).GetAwaiter().GetResult();string p=StoreText(path,txt);
        var book=w.books.Find(b=>b.path==p);if(book==null){book=NewLocal(p);w.books.Add(book);}Read(book);return book;
    }
    static int Test(){
        var w=new QuietReader(true);w.Show();w.UpdateLayout();w.saving=true;
        var result=new List<string>();
        Check(File.Exists(Local("轻阅入门.txt"))&&w.books.Count==1,"首次启动生成入门指南");
        Check(w.RowLimit(600,32)==11&&w.RowLimit(640,32)==12,"小屏行数");
        using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))Check(ico!=null,"托盘图标");
        bool hot=RegisterHotKey(w.hwnd,731,0x4003,0x51);
        result.Add("Ctrl+Alt+Q registration="+hot);if(hot)UnregisterHotKey(w.hwnd,731);
        Check(w.Topmost&&!w.ShowInTaskbar,"默认状态");

        var sb=new StringBuilder();
        sb.AppendLine("第一章 山谷暮色");
        for(int i=0;i<60;i++)sb.AppendLine("清风拂过山谷，远处灯火逐一亮起，窗台上的书页在微光里安静翻动，第"+(i+1)+"段记录下此刻的宁静。");
        sb.AppendLine("第二章 雾起松林");
        for(int i=0;i<60;i++)sb.AppendLine("清晨的松林浮着薄雾，露水顺着针叶滑落，石阶尽头传来水声与鸟鸣，第"+(i+1)+"段延续前文。");
        sb.AppendLine("尾声");
        sb.AppendLine("合上书本，桌面恢复安静。");
        var novelPath=Local("测试长卷.txt");File.WriteAllText(novelPath,sb.ToString(),new UTF8Encoding(true));
        var novel=ImportTest(w,novelPath);File.Delete(novelPath);
        w.Choose(novel,0);
        result.Add("测试长卷 "+novel.text.Full.Replace("\n","").Length+" 字, "+w.offsets.Count+" 行");

        foreach(int n in new[]{1,3,12}){
            w.SetRows(n);w.Go(0);w.UpdateLayout();var read=new StringBuilder();
            for(int j=0;j<w.offsets.Count;j+=n){if(j>0)w.Next(n);Check(w.line==j,"翻页位置");for(int k=0;k<n;k++)read.Append(new TextRange(w.texts[k].ContentStart,w.texts[k].ContentEnd).Text);}
            string ex=novel.text.Full.Replace("\n",""),got=read.ToString();
            Check(got==ex,"分页内容异常 rows="+n+" got="+got.Length+" expected="+ex.Length);
        }
        w.SetRows(3);w.Go(40);w.Next(-3);w.Next(3);w.Bookmark();
        Check(w.flag.Visibility==Visibility.Visible,"书签标志");
        int p=w.current.pos;w.ChangeSize(2);w.Width=540;w.Reflow();Check(w.current.pos==p,"重排位置");

        w.Open(0);w.Open(2);
        var fontControl=w.main.Children.OfType<DockPanel>().SelectMany(x=>x.Children.OfType<Slider>()).First();double previous=fontControl.Value;
        fontControl.Value=32;Check(w.size==32,"调整字号");fontControl.Value=previous;
        w.section=2;w.Refresh();w.section=3;w.Refresh();w.Open(3);w.Open(4);
        w.navMode=2;w.find="山谷";w.Open(1);w.navMode=0;w.find="";
        w.Dismiss();w.BuildMenu();Check(w.ContextMenu.Items.Count>=10,"快捷菜单");

        w.Toggle();Check(!w.IsVisible&&w.manager==null,"隐藏");
        w.Toggle();w.Play();Check(w.auto.IsEnabled,"开始自动翻页");w.Toggle();Check(!w.auto.IsEnabled,"自动暂停");w.Toggle();

        var gbkPath=Local("sample.txt");File.WriteAllText(gbkPath,"测试文本一\r\n第二行",Encoding.GetEncoding(936));
        w.Choose(ImportTest(w,gbkPath));File.Delete(gbkPath);
        Check(w.current.text.Full=="测试文本一\n第二行","本地 GBK TXT");
        int countBefore=w.books.Count;
        var dupPath=Local("sample.txt");File.WriteAllText(dupPath,"测试文本一\r\n第二行",Encoding.GetEncoding(936));
        w.Choose(ImportTest(w,dupPath));File.Delete(dupPath);
        Check(w.books.Count==countBefore,"重复导入去重");

        w.Reload();w.Choose(w.books.First(b=>b.name=="测试长卷"));w.Save();w.Close();
        var v=new QuietReader(true);
        Check(v.current.name=="测试长卷"&&v.current.pos==p&&v.Width==540&&v.current.marks.Contains(p),"进度与书签持久化");
        v.Close();

        File.WriteAllText(Local("reader.xml"),"<unclosed>");
        var backup=new QuietReader(true);Check(backup.current.pos==p&&backup.notice.Contains("备份"),"损坏回退备份");backup.Close();
        result.Add("OK first-run, paging, reflow, panels, bookmark, hide, timer, import, reload, backup");

        FullTest(result);
        File.WriteAllLines(Local("test-result.log"),result,Encoding.UTF8);return 0;
    }
    [STAThread]static int Main(string[] args){
        bool test=args.Contains("--test")&&File.Exists(Local(".test-folder"))&&new DirectoryInfo(root).Name=="stage4";
        try{
            if(args.Contains("--uninstall")){BeginRemoval();return 0;}
            if(args.Contains("--remove-keep")||args.Contains("--remove-data")){FinishRemoval(args.Contains("--remove-data"));return 0;}
            string exeName=Path.GetFileName(Exe);
            if(exeName=="安装轻阅.exe"||exeName.IndexOf("Setup",StringComparison.OrdinalIgnoreCase)>=0||args.Contains("--install")){Install(false);return 0;}
            if(test){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};return Test();}
            bool owner;
            using(var guard=new System.Threading.Mutex(true,"Local\\QuietReader",out owner)){
                if(!owner){
                    System.Threading.EventWaitHandle h;
                    if(System.Threading.EventWaitHandle.TryOpenExisting("Local\\QuietReaderEvent",out h)){h.Set();h.Dispose();}
                    return 0;
                }
                var app=new Application();var w=new QuietReader(false);app.SessionEnding+=(s,e)=>w.Save();
                return app.Run(w);
            }
        }catch(Exception e){
            if(test)File.WriteAllText(Local("test-result.log"),e.ToString());
            else MessageBox.Show("轻阅启动失败，请检查书籍文件夹。\n"+e.Message,"轻阅");
            return 1;
        }
    }

}
