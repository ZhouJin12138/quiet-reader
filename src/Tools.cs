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

    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run",UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\QuietReader";
    static string Exe{get{return Assembly.GetExecutingAssembly().Location;}}
    static string HomeDir{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","QuietReader");}}
    static string TargetExe{get{return Path.Combine(HomeDir,"轻阅.exe");}}
    static string LinkPath{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"轻阅.lnk");}}
    static bool Installed{get{return String.Equals(Exe,TargetExe,StringComparison.OrdinalIgnoreCase);}}
    static string Quoted(string path){return "\""+path+"\"";}
    static bool StartupEnabled(){
        try{using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key!=null&&key.GetValue("QuietReader") as string==Quoted(Exe);}catch{return false;}
    }
    void Startup(bool enable){
        if(testing)return;
        try{using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
            if(enable)key.SetValue("QuietReader",Quoted(Exe));else if(StartupEnabled())key.DeleteValue("QuietReader",false);
        }}catch(Exception ex){Tell(ex.Message);}
    }
    static void Shortcut(string path){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic lnk=shell.CreateShortcut(LinkPath);
        if(File.Exists(LinkPath)&&!String.Equals((string)lnk.TargetPath,path,StringComparison.OrdinalIgnoreCase))return;
        lnk.TargetPath=path;lnk.WorkingDirectory=Path.GetDirectoryName(path);lnk.IconLocation=path+",0";lnk.Save();
    }
    static bool ValidFile(string name){
        if(name=="reader.xml"||name=="阅读.txt"||name=="轻阅入门.txt")return true;
        return Regex.IsMatch(name,@"^Books/[^\\/:*?""<>|\x00-\x1F]{1,240}\.txt$",RegexOptions.IgnoreCase)||Regex.IsMatch(name,@"^Covers/[a-f0-9]{32}\.png$");
    }
    static IEnumerable<string> DataFiles(string folder){
        foreach(string f in new[]{"reader.xml","阅读.txt","轻阅入门.txt"})if(File.Exists(Path.Combine(folder,f)))yield return f;
        foreach(var group in new[]{"Books","Covers"}){
            string dir=Path.Combine(folder,group);if(!Directory.Exists(dir))continue;
            foreach(var file in Directory.GetFiles(dir)){string rel=group+"/"+Path.GetFileName(file);if(ValidFile(rel))yield return rel;}
        }
    }
    static void ExportZip(string folder,string file){
        using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
        using(var archive=new ZipArchive(stream,ZipArchiveMode.Create)){
            long budget=2048L*1024*1024;int count=0;
            foreach(string rel in DataFiles(folder)){
                long bytes=new FileInfo(Path.Combine(folder,rel)).Length;
                if(++count>10000||bytes>MaxText||(budget-=bytes)<0)throw new Exception("资料超过备份容量，请直接复制整个软件目录");
                archive.CreateEntryFromFile(Path.Combine(folder,rel),rel,CompressionLevel.Fastest);
            }
        }
    }
    static void Unpack(string zip,string folder){
        using(var input=ZipFile.OpenRead(zip)){
            long budget=2048L*1024*1024;
            if(input.Entries.Count>10000||input.GetEntry("reader.xml")==null)throw new Exception("请选择轻阅导出的备份");
            foreach(var e in input.Entries){
                if(!ValidFile(e.FullName)||e.Length>MaxText||(budget-=e.Length)<0)throw new Exception("备份含有不支持的文件或超出容量");
                string to=Path.GetFullPath(Path.Combine(folder,e.FullName));
                if(!to.StartsWith(Path.GetFullPath(folder).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("备份路径错误");
                Directory.CreateDirectory(Path.GetDirectoryName(to));e.ExtractToFile(to);
            }
            if(XmlText(File.ReadAllText(Path.Combine(folder,"reader.xml"))).Name!="reader")throw new Exception("进度文件格式错误");
        }
    }
    void Export(){
        var d=new Microsoft.Win32.SaveFileDialog{Filter="轻阅备份|*.zip",FileName="轻阅备份-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",OverwritePrompt=true};
        if(d.ShowDialog(manager)!=true)return;
        try{
            Save();if(failed)return;
            string temp=d.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";ExportZip(root,temp);
            File.Copy(temp,d.FileName,true);File.Delete(temp);Tell("备份已经导出");
        }catch(Exception ex){Tell(ex.Message);}
    }
    static void CopyData(string source,string dest,bool overwrite){
        foreach(string rel in DataFiles(source)){
            var path=Path.Combine(dest,rel);Directory.CreateDirectory(Path.GetDirectoryName(path));
            if(!overwrite&&File.Exists(path))continue;
            File.Copy(Path.Combine(source,rel),path,overwrite);
        }
    }
    void Recover(){
        if(importing){Tell("请等待导入完成");return;}
        var d=new Microsoft.Win32.OpenFileDialog{Filter="轻阅备份|*.zip"};
        if(d.ShowDialog(manager)!=true)return;
        if(MessageBox.Show(manager,"将恢复书签、进度和外观，并替换同名书籍。现有资料会先备份。仅选择自己导出的备份。","恢复轻阅",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        string temp=Local("restore-"+Guid.NewGuid().ToString("N"));
        try{
            Save();if(failed)return;Directory.CreateDirectory(temp);
            Unpack(d.FileName,temp);Directory.CreateDirectory(Local("Backups"));
            string previous=Local(@"Backups\恢复前-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip");ExportZip(root,previous);
            saving=false;delay.Stop();
            try{CopyData(temp,root,true);}catch{Tell("部分文件未恢复。原资料位于 "+previous);throw;}
            history.Clear();books.Clear();trace.Clear();placements.Clear();Collect();Restore();
            if(!testing){Bind(false,mods,keyCode);Bind(true,peekMods,peekCode);PassThrough();}
            Reflow();Refresh();Tell("已恢复，之前的资料保存在 Backups");
        }catch(Exception ex){Tell(ex.Message);}
        finally{
            saving=true;
            try{
                if(Directory.Exists(temp)&&Path.GetFileName(temp).StartsWith("restore-")&&Path.GetDirectoryName(temp)==root.TrimEnd('\\'))Directory.Delete(temp,true);
            }catch{}
        }
    }
    void CheckPackage(){
        var d=new Microsoft.Win32.OpenFileDialog{Title="检查本地轻阅安装包的版本",Filter="轻阅程序|*.exe"};
        if(d.ShowDialog(manager)!=true)return;
        try{
            var v=AssemblyName.GetAssemblyName(d.FileName);var now=Assembly.GetExecutingAssembly().GetName();
            if(v.Name!="轻阅"){Tell("请选择轻阅安装包");return;}
            Tell("所选版本 "+v.Version+(v.Version>now.Version?" 较新。确认来源可信后退出轻阅，再运行安装包。":v.Version==now.Version?" 与当前版本相同":" 早于当前版本"));
        }catch{Tell("无法读取所选程序的版本");}
    }
    void OpenUrl(string address){try{System.Diagnostics.Process.Start(address);}catch(Exception e){Tell(e.Message);}}
    void Maintenance(){
        Header("数据与备份");
        Note("阅读位置和书签保存在本机，保存时自动保留上一份。导出包含书籍、封面、设置和进度，请妥善保管。");
        Group(Btn("导出备份",Export,green,"#FFFFFF"),Btn("恢复备份",Recover),Btn("打开数据目录",()=>OpenUrl(root)));
        Header("轻阅 4.0  ·  "+(Installed?"独立安装版":"便携版"));
        Note("通过本地安装包检查版本。升级独立安装版前先退出轻阅，安装时会保留已有书籍和设置。");
        Group(Btn("检查本地安装包",CheckPackage),Btn("创建桌面快捷方式",()=>{try{Shortcut(Exe);Tell("已检查桌面快捷方式，保留原有同名快捷方式");}catch(Exception ex){Tell(ex.Message);}}));
        if(!Installed)Group(Btn("安装到个人目录",()=>{try{Save();if(!failed)Install(true);}catch(Exception ex){Tell(ex.Message);}}));
        else Group(Btn("卸载轻阅",()=>BeginRemoval()));
        Note("位置  "+root);
    }
    static void InstallPayload(string destination,bool migrate){
        Directory.CreateDirectory(destination);
        if(migrate)CopyData(root,destination,false);
        string exe=Path.Combine(destination,"轻阅.exe");
        string next=exe+"."+Guid.NewGuid().ToString("N")+".new";File.Copy(Exe,next);
        if(!MoveFileEx(next,exe,9)){File.Copy(next,exe,true);File.Delete(next);}
    }
    static void Install(bool migrate){
        if(Installed)return;
        bool exists=File.Exists(TargetExe);
        if(exists&&AssemblyName.GetAssemblyName(TargetExe).Version>Assembly.GetExecutingAssembly().GetName().Version){MessageBox.Show("个人目录已有更新版本。","轻阅");return;}
        if(MessageBox.Show("安装到 "+HomeDir+" 并创建桌面快捷方式？\n"+(migrate?"将复制当前书籍与进度，保留目标目录已有的同名文件。":"安装包只含阅读器。可在设置中恢复个人备份。"),"轻阅 4.0",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        InstallPayload(HomeDir,migrate);
        using(var key=Registry.CurrentUser.CreateSubKey(UninstallKey)){
            key.SetValue("DisplayName","轻阅");key.SetValue("DisplayVersion","4.0.0");key.SetValue("DisplayIcon",TargetExe);
            key.SetValue("InstallLocation",HomeDir);key.SetValue("UninstallString",Quoted(TargetExe)+" --uninstall");
        }
        Shortcut(TargetExe);
        MessageBox.Show("已安装。请先退出之前的轻阅，再双击桌面快捷方式。","轻阅");
    }
    static void BeginRemoval(){
        if(!Installed)return;
        if(MessageBox.Show("卸载个人目录中的轻阅？书籍、封面和进度默认保留。","卸载轻阅",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        bool keep=MessageBox.Show("保留阅读数据供以后恢复吗？选择“否”会删除安装目录中的个人书籍和进度。","保留资料",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.Yes)==MessageBoxResult.Yes;
        string tmp=Path.Combine(Path.GetTempPath(),"QuietReader-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(Exe,tmp);System.Diagnostics.Process.Start(tmp,keep?"--remove-keep":"--remove-data");
        if(Application.Current!=null)Application.Current.Shutdown();
    }
    static void FinishRemoval(bool clean){
        if(!String.Equals(Path.GetDirectoryName(Exe),Path.GetTempPath().TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)||!Regex.IsMatch(Path.GetFileName(Exe),@"^QuietReader-[a-f0-9]{32}\.exe$"))return;
        if(!File.Exists(TargetExe)||AssemblyName.GetAssemblyName(TargetExe).Name!="轻阅")return;
        if(clean&&MessageBox.Show("确认清除独立安装版中的书籍与进度？此操作无法撤销。","清除阅读数据",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)clean=false;
        for(int i=0;i<35;i++)try{File.Delete(TargetExe);break;}catch(IOException){System.Threading.Thread.Sleep(120);}catch(UnauthorizedAccessException){System.Threading.Thread.Sleep(120);}
        if(File.Exists(TargetExe)){MessageBox.Show("请先从托盘退出轻阅，再尝试卸载。");return;}
        using(var key=Registry.CurrentUser.OpenSubKey(RunKey,true))if(key!=null&&key.GetValue("QuietReader") as string==Quoted(TargetExe))key.DeleteValue("QuietReader",false);
        Registry.CurrentUser.DeleteSubKey(UninstallKey,false);
        if(File.Exists(LinkPath)){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            if(String.Equals((string)shell.CreateShortcut(LinkPath).TargetPath,TargetExe,StringComparison.OrdinalIgnoreCase))File.Delete(LinkPath);
        }
        if(clean){
            foreach(var name in DataFiles(HomeDir).Concat(new[]{"reader.bak","轻阅入门.txt","reader.xml.tmp"}).ToArray()){
                string p=Path.Combine(HomeDir,name);if(File.Exists(p))File.Delete(p);
            }
            foreach(var dir in new[]{"Books","Covers",""}){var path=Path.Combine(HomeDir,dir);if(Directory.Exists(path)&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path);}
        }
        MessageBox.Show(clean?"已卸载。另存的备份会保留。":"已卸载，阅读数据保存在 "+HomeDir,"轻阅");
    }

}
