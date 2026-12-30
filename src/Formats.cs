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

    // 正文导入后统一由本地文本引擎排版。网页只提取文字。
    const int MaxText=64000000;
    static readonly string[] formats={".txt",".epub",".html",".htm",".pdf",".md"};
    static string SafeHtml(string s){
        string cleaned=Regex.Replace(s,@"(?is)<(head|script|style|noscript|svg)\b[^>]*>.*?</\1\s*>","",RegexOptions.None,TimeSpan.FromSeconds(4));
        cleaned=Regex.Replace(cleaned,@"(?is)<(?:br\b[^>]*|/(?:p|h[1-6]|div|li|tr|section|article|blockquote)\s*)>","\n");
        cleaned=WebUtility.HtmlDecode(Regex.Replace(cleaned,@"<[^>]{0,8000}>",""));
        return String.Join("\n",cleaned.Split('\n').Select(t=>t.Trim()).Where(t=>t.Length>0));
    }
    static XElement XmlText(string data){
        using(var r=XmlReader.Create(new StringReader(data),new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=8388608}))return XElement.Load(r);
    }
    static string Epub(string file){
        using(var zip=ZipFile.OpenRead(file)){
            long budget=96000000;
            Func<string,string> read=path=>{
                var e=zip.GetEntry(path);
                if(e==null||e.Length>16000000||(budget-=e.Length)<0)throw new Exception("EPUB 缺少章节或文件过大");
                using(var s=new StreamReader(e.Open(),Encoding.UTF8,true))return s.ReadToEnd();
            };
            string opf=(string)XmlText(read("META-INF/container.xml")).Descendants().First(x=>x.Name.LocalName=="rootfile").Attribute("full-path");
            var pkg=XmlText(read(opf));
            var map=pkg.Descendants().Where(x=>x.Name.LocalName=="item").ToDictionary(x=>(string)x.Attribute("id"),x=>(string)x.Attribute("href"));
            var result=new StringBuilder();
            foreach(var item in pkg.Descendants().Where(x=>x.Name.LocalName=="itemref")){
                string href;if(!map.TryGetValue((string)item.Attribute("idref"),out href))continue;
                var uri=new Uri(new Uri("https://epub.invalid/"+opf),href);
                if(uri.Host!="epub.invalid")continue;
                var str=SafeHtml(read(Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))));if(str.Length>0)result.AppendLine(str);
            }
            return result.ToString().Trim();
        }
    }
    static async Task<T> Win<T>(Windows.Foundation.IAsyncOperation<T> task){
        try{while(task.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(15).ConfigureAwait(false);return task.GetResults();}finally{task.Close();}
    }
    static async Task Win(Windows.Foundation.IAsyncAction task){
        try{while(task.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(15).ConfigureAwait(false);task.GetResults();}finally{task.Close();}
    }
    static async Task<string> PdfText(string name,Action<string> report){
        var engine=Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null)throw new Exception("请先在 Windows 语言设置中安装文字识别");
        var file=await Win(Windows.Storage.StorageFile.GetFileFromPathAsync(name));
        var doc=await Win(Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file));
        var text=new StringBuilder();int count=0;
        for(uint n=0;n<doc.PageCount;n++){
            report("正在识别 PDF 第 "+(n+1)+" / "+doc.PageCount+" 页");
            using(var page=doc.GetPage(n))
            using(var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream()){
                double scale=Math.Min(3,2400/Math.Max(page.Size.Width,page.Size.Height));
                await Win(page.RenderToStreamAsync(stream,new Windows.Data.Pdf.PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,page.Size.Width*scale),DestinationHeight=(uint)Math.Max(1,page.Size.Height*scale)}));
                stream.Seek(0);
                var decoder=await Win(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));
                using(var bmp=await Win(decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))){
                    var ocr=await Win(engine.RecognizeAsync(bmp));
                    if(ocr.Lines.Count==0)continue;
                    text.AppendLine("第 "+(n+1)+" 页");count++;
                    foreach(var l in ocr.Lines)text.AppendLine(Regex.Replace(l.Text,@"(?<=[\u3000-\u9fff]) +(?=[\u3000-\u9fff])",""));
                    if(text.Length>MaxText/3)throw new Exception("PDF 文字过多，请分卷导入");
                }
            }
        }
        if(count==0)throw new Exception("PDF 未识别出文字");
        return text.ToString().Trim();
    }
    static async Task<string> ConvertBook(string path,Action<string> report){
        var ext=Path.GetExtension(path).ToLowerInvariant();
        if(!formats.Contains(ext))throw new Exception("格式暂不支持");
        if(new FileInfo(path).Length>(ext==".pdf"?512000000:MaxText))throw new Exception("文件过大，请分卷导入");
        string data;
        switch(ext){
            case ".epub":data=Epub(path);break;
            case ".pdf":data=await PdfText(path,report);break;
            case ".htm":case ".html":data=SafeHtml(ReadTxt(path));break;
            default:data=ReadTxt(path);break;
        }
        if(String.IsNullOrWhiteSpace(data)||data.Contains("\0"))throw new Exception("找不到可阅读的文字");
        if(Encoding.UTF8.GetByteCount(data)>MaxText-3)throw new Exception("文本超过 64 MB");
        return data;
    }
    static string StoreText(string file,string content){
        string folder=Local("Books");Directory.CreateDirectory(folder);
        string title=Path.GetFileNameWithoutExtension(file);
        string path=Path.Combine(folder,title+".txt");
        for(int n=2;File.Exists(path);n++){
            if(String.Equals(file,path,StringComparison.OrdinalIgnoreCase))return path;
            try{if(ReadTxt(path)==content)return path;}catch{}
            path=Path.Combine(folder,title+" ("+n+").txt");
        }
        using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(true)))writer.Write(content);
        return path;
    }
    bool importing,cancelImport;
    async Task ImportMany(string[] paths){
        if(importing){Tell("已有导入任务");return;}
        if(paths.Length==0){Tell("未找到可导入的文件");return;}
        importing=true;cancelImport=false;Pause();if(manager==null)Open(0);else if(tab==0&&editing==null)Refresh();var origin=main;bool restored=false;
        var issues=new List<string>();int added=0;Book last=null;
        try{
            foreach(var item in paths){
                if(cancelImport)break;
                string path=item;
                try{
                    string content=await Task.Run(()=>ConvertBook(path,msg=>{
                        if(cancelImport)throw new OperationCanceledException();
                        Dispatcher.BeginInvoke(new Action(()=>{if(importing)Tell(msg);}));
                    }));
                    if(cancelImport)break;
                    string dest=await Task.Run(()=>StoreText(path,content));
                    last=books.Find(b=>String.Equals(b.path,dest,StringComparison.OrdinalIgnoreCase));
                    if(last==null){last=NewLocal(dest);Recall(last);books.Add(last);added++;}
                    if(last.removed||last.archived){last.removed=last.archived=false;restored=true;}
                    if(last!=current)last.text=content.Length>2000000?null:(BookText)content;
                    last.length=content.Length;last.error=null;
                    if(paths.Length>1&&last!=current)last.text=null;
                }catch(OperationCanceledException){break;}catch(Exception ex){issues.Add(Path.GetFileName(path)+" · "+ex.Message);}
            }
        }finally{importing=false;if(importButton!=null)importButton.Content="＋ 导入书籍";}
        if(!Save())return;
        if(main!=origin||editing!=null||tab!=0){if(manager!=null)Tell("导入已结束，新增 "+added+" 本"+(issues.Count>0?"，失败 "+issues.Count+" 本":""));return;}
        if(last!=null&&!restored&&paths.Length==1&&!cancelImport&&manager!=null&&IsVisible){Choose(last);return;}
        if(last==current&&current!=null)Reflow();
        if(restored){filter=0;query="";category="全部分类";}
        Refresh();Tell((restored?"已恢复到书架，":"")+(cancelImport?"导入已停止，":"")+"新增 "+added+" 本"+(issues.Count==0?"":"，失败 "+issues.Count+" 本 · "+issues[0]));
    }
    async void ImportDialog(){
        if(editing!=null){Tell("请先完成书籍编辑");return;}
        if(importing){cancelImport=true;Tell("正在停止导入");return;}
        Pause();
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="导入到轻阅",Filter="书籍文件|*.txt;*.epub;*.html;*.htm;*.pdf;*.md",Multiselect=true};
        if(dialog.ShowDialog(manager??this)==true)await ImportMany(dialog.FileNames);
    }
    async void LoadPaths(string[] src){
        try{
            var files=await Task.Run(()=>src.SelectMany(p=>Directory.Exists(p)?Directory.GetFiles(p).Where(f=>formats.Contains(Path.GetExtension(f).ToLowerInvariant())):new[]{p}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
            if(editing==null)await ImportMany(files);else Tell("请先完成书籍编辑");
        }catch(Exception e){Tell(e.Message);}
    }
    void ImportFolder(){
        using(var d=new Forms.FolderBrowserDialog{Description="导入这个文件夹内的书籍",ShowNewFolderButton=false}){
            if(d.ShowDialog()==Forms.DialogResult.OK)LoadPaths(new[]{d.SelectedPath});
        }
    }
    void DropText(object sender,DragEventArgs e){
        var files=e.Data.GetData(DataFormats.FileDrop) as string[];
        if(files!=null)LoadPaths(files);e.Handled=true;
    }
    static Book NewLocal(string path){return new Book{name=Path.GetFileNameWithoutExtension(path),path=path,author="本地文档",genre="未分类"};}

    // 长文按块装入匿名映射。翻页只保留当前一段，全文查询按需读取。
    sealed class BookText : IDisposable {
        const int Block=32768;
        string value;
        System.IO.MemoryMappedFiles.MemoryMappedViewAccessor view;
        char[] buffer;int active=-1;
        public int Length{get;private set;}
        BookText(string t){value=t;Length=t.Length;}
        BookText(){}
        public static implicit operator BookText(string s){return s==null?null:new BookText(s);}
        public static BookText Open(string path){
            var file=new FileInfo(path);
            if(file.Length<=2000000)return ReadTxt(path);
            if(file.Length>MaxText)throw new Exception("文本超过 64 MB");
            BookText result=new BookText();
            try{
                using(var data=System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(null,file.Length*2+1024)){
                    result.view=data.CreateViewAccessor();
                }
                result.buffer=new char[Block];int count=0;
                using(var stream=new StreamReader(path,new UTF8Encoding(false,true),true,Block)){
                    int n;
                    while((n=stream.ReadBlock(result.buffer,0,Block))>0){
                        int used=0;
                        for(int i=0;i<n;i++){
                            char c=result.buffer[i];
                            if(c=='\0')throw new Exception("文件含非文本内容");
                            if(c!='\r')result.buffer[used++]=c=='\t'?' ':c;
                        }
                        result.view.WriteArray<char>((long)count*2,result.buffer,0,used);count+=used;
                    }
                }
                if(count==0)throw new Exception("空文件");
                result.Length=count;return result;
            }catch(DecoderFallbackException){result.Dispose();return ReadTxt(path);}
            catch{result.Dispose();throw;}
        }
        public string Full{get{return value??Substring(0,Length);}}
        public char this[int n]{
            get{
                if(value!=null)return value[n];int start=n/Block*Block;
                if(start!=active){view.ReadArray<char>((long)start*2,buffer,0,Math.Min(Block,Length-start));active=start;}
                return buffer[n-start];
            }
        }
        public string Substring(int p,int n){
            if(value!=null)return value.Substring(p,n);
            if(active>=0&&p>=active&&p+n<=active+Block)return new string(buffer,p-active,n);
            if(n<Block){var a=this[p];if(p+n<=active+Block)return new string(buffer,p-active,n);}
            char[] part=new char[n];view.ReadArray<char>((long)p*2,part,0,n);return new string(part);
        }
        public void Dispose(){if(view!=null){view.Dispose();view=null;}}
    }

}
