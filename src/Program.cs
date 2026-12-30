using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Linq;
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]

class Installation {
    public readonly string Root, Target, Backup, Stage;
    const string Marker = "MuMuUpdateLock.txt";
    public Installation(string root) {
        var d = new DirectoryInfo(root);
        if (d.Name.Equals("nx_main",StringComparison.OrdinalIgnoreCase)) d=d.Parent;
        Root=d.FullName;
        Target=Path.Combine(Root,@"nx_main\MuMuNxUpdater.exe");
        Backup=Target+".original";
        Stage=Target+".MuMuLockPending";
    }
    public static string Detect() {
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
            try {
                using(var key=RegistryKey.OpenBaseKey(hive,view))
                using(var k=key.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\MuMuPlayer")) {
                    if(k==null)continue;
                    string cmd=Convert.ToString(k.GetValue("UninstallString")).Trim();
                    int end=cmd.IndexOf("uninstall.exe",StringComparison.OrdinalIgnoreCase);
                    string path=end>0?cmd.Substring(0,end).Trim('"'):"";
                    foreach(string r in new[]{Convert.ToString(k.GetValue("InstallLocation")).Trim('"'),path})
                        if(!String.IsNullOrWhiteSpace(r)&&File.Exists(Path.Combine(r,@"nx_main\MuMuNxMain.exe")))
                            roots.Add(new DirectoryInfo(r).FullName.TrimEnd('\\'));
                }
            } catch(Exception) { /* Manual selection remains available. */ }
        }
        return roots.Count==1?roots.First():null;
    }
    public string Info() {
        string version="版本未知",android="";
        try {
            var match=Regex.Match(File.ReadAllText(Path.Combine(Root,@"configs\install_config.json")),
                @"""product_version""\s*:\s*""([\d.]+)""");
            if(match.Success)version=match.Groups[1].Value;
        } catch(IOException) {}
        try {
            var versions=Directory.GetDirectories(Path.Combine(Root,"vms")).Select(x=>Regex.Match(Path.GetFileName(x),@"^MuMuPlayer-(\d+)(?:\.\d+)?-\d+$")).Where(x=>x.Success).Select(x=>x.Groups[1].Value).Distinct().OrderBy(x=>x).ToArray();
            if(versions.Length>0)android="    /    Android "+String.Join("、",versions)+" 实例";
        } catch(IOException) {}
        return "MuMu "+version+android;
    }
    static string Hash(string f) {
        using(var s=File.OpenRead(f))
        using(var sha=SHA256.Create()){
            if(s.ReadByte()!=77||s.ReadByte()!=90)throw new IOException("更新器文件格式异常。");
            s.Position=0;
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");
        }
    }
    static void CheckPath(string p) {
        try {
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("不支持链接路径，请选择实际目录。");
        } catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
    }
    static string Stamp(string dir) {
        string m=Path.Combine(dir,Marker);
        CheckPath(m);
        if(!Directory.Exists(dir)||Directory.GetFileSystemEntries(dir).Length!=1||!File.Exists(m)||new FileInfo(m).Length!=64)
            throw new IOException("锁目录异常，已保留所有文件。");
        return File.ReadAllText(m);
    }
    public enum Mode { Open, Locked, Pending }
    public Mode Read() {
        foreach(string f in new[]{Root,Path.GetDirectoryName(Target),Target,Backup,Stage})CheckPath(f);
        if(!File.Exists(Path.Combine(Root,@"nx_main\MuMuNxMain.exe")))
            throw new IOException("请选择包含 nx_main 的 MuMu 安装目录。");
        bool live=File.Exists(Target),saved=File.Exists(Backup);
        if(Directory.Exists(Backup)||File.Exists(Stage)||(live&&saved))
            throw new IOException("文件冲突，已保留原文件和备份。");
        if(Directory.Exists(Stage)&&!Directory.Exists(Target)&&live!=saved && Stamp(Stage)==Hash(live?Target:Backup))
            return Mode.Pending;
        if(!Directory.Exists(Stage)){
            if(live&&!saved){Hash(Target);return Mode.Open;}
            if(saved&&Directory.Exists(Target)&&Stamp(Target)==Hash(Backup))return Mode.Locked;
        }
        throw new IOException("更新器缺失、备份校验失败或版本不兼容。");
    }
    void ClearStage(string hash) {
        CheckPath(Stage);
        if(Stamp(Stage)!=hash)throw new IOException("临时标记已变化。");
        File.Delete(Path.Combine(Stage,Marker));
        Directory.Delete(Stage);
    }
    // Keep a verifiable marker alongside the executable during both transitions.
    public void Change(Mode expected) {
        if(Read()!=expected)throw new IOException("状态已变化，请刷新后重试。");
        if(Process.GetProcessesByName("MuMuNxUpdater").Length>0)throw new IOException("请先退出正在运行的 MuMu 更新器。");
        if(expected==Mode.Open) {
            string hash=Hash(Target);
            Directory.CreateDirectory(Stage);
            using(var stream=new FileStream(Path.Combine(Stage,Marker),FileMode.CreateNew,FileAccess.Write))
            using(var writer=new StreamWriter(stream))writer.Write(hash);
            try {
                File.Move(Target,Backup);
                if(Hash(Backup)!=hash)throw new IOException("更新器已变化。");
                Directory.Move(Stage,Target);
            } catch {
                if(File.Exists(Backup)&&!File.Exists(Target)&&!Directory.Exists(Target))File.Move(Backup,Target);
                if(File.Exists(Target)&&Hash(Target)==hash)ClearStage(hash);
                throw;
            }
        } else {
            string hash=Hash(File.Exists(Backup)?Backup:Target);
            if(expected==Mode.Locked)Directory.Move(Target,Stage);
            try { if(File.Exists(Backup))File.Move(Backup,Target); }
            catch {
                if(expected==Mode.Locked&&!File.Exists(Target))Directory.Move(Stage,Target);
                throw;
            }
            ClearStage(hash);
        }
        if(Read()!=(expected==Mode.Open?Mode.Locked:Mode.Open))throw new IOException("切换后校验失败。");
    }
}
class Toggle:Button{
 public bool? On {get;set;}
 protected override void OnPaint(PaintEventArgs e){
 Graphics g=e.Graphics;g.Clear(Color.White);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 float d=Height-8;
 if(!On.HasValue)return;
 using(Brush b=new SolidBrush(On.Value?Color.FromArgb(0,139,107):Color.SlateGray)){
 g.FillEllipse(b,4,4,d,d);g.FillEllipse(b,Width-d-4,4,d,d);g.FillRectangle(b,4+d/2,4,Width-d-8,d);}
 g.FillEllipse(Brushes.White,On.Value?Width-d-1:7,7,d-6,d-6);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
 }}

class UI:Form {
    Toggle sw=new Toggle();
    Label status,detail,version,path;
    Button recover;
    Installation app;
    Installation.Mode? current;
    Label Line(Control parent,string text,int x,int y,int width,int size) {
        var l=new Label{Text=text,Bounds=new Rectangle(x,y,width,size+16),Font=new Font("Microsoft YaHei UI",size,size>16?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel),ForeColor=size>16?Color.FromArgb(26,43,68):Color.FromArgb(79,95,116),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        parent.Controls.Add(l);return l;
    }
    Button Link(string text,int x,int y,EventHandler click) {
        var b=new Button{Text=text,Bounds=new Rectangle(x,y,104,34),FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(39,79,132),Cursor=Cursors.Hand,Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel)};
        b.FlatAppearance.BorderSize=0;b.Click+=click;Controls.Add(b);return b;
    }
    public UI(string root) {
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text="MuMu 更新锁";ClientSize=new Size(510,308);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=Color.FromArgb(241,245,249);
        Line(this,"MuMu 更新锁",24,14,310,24);
        version=Line(this,"",25,54,455,14);
        path=Line(this,"",25,86,350,14);path.UseMnemonic=false;
        Link("选择目录",380,84,delegate{
            using(var f=new FolderBrowserDialog{Description="选择 MuMu 安装目录或其中的 nx_main 文件夹",ShowNewFolderButton=false}){
                if(f.ShowDialog(this)==DialogResult.OK){app=new Installation(f.SelectedPath);RefreshState();}
            }
        });
        Panel card=new Panel{Bounds=new Rectangle(24,132,462,100),BackColor=Color.White};Controls.Add(card);
        status=Line(card,"",20,16,310,19);detail=Line(card,"",20,52,348,14);
        sw.Bounds=new Rectangle(370,29,72,42);sw.Cursor=Cursors.Hand;sw.AccessibleName="更新锁";card.Controls.Add(sw);
        Line(this,"关闭窗口后，锁定状态会保留。",24,250,285,14);
        Link("刷新状态",380,248,delegate{RefreshState();});
        recover=Link("恢复原件",278,248,delegate{Switch();});
        sw.Click+=delegate{Switch();};
        Activated+=delegate{RefreshState();};
        if(!String.IsNullOrEmpty(root))app=new Installation(root);
        RefreshState();
    }
    void Switch() {
        if(!current.HasValue)return;
        var mode=current.Value;
        string ask=mode==Installation.Mode.Locked?"关闭更新锁后，MuMu 可以再次更新。确定关闭吗？":
            mode==Installation.Mode.Open?"开启更新锁后，内置更新器将无法启动。确定开启吗？":"恢复中断的操作将使内置更新器可用。确定恢复吗？";
        if(MessageBox.Show(this,ask+"\n\n"+app.Root,"MuMu 更新锁",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try {app.Change(mode);}
        catch(UnauthorizedAccessException) {
            if(new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                MessageBox.Show(this,"当前目录仍不可写，请检查目录权限。");
            else if(MessageBox.Show(this,"没有写入权限。是否以管理员身份重新打开？打开后请再次确认操作。","权限不足",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                try{Process.Start(new ProcessStartInfo(Application.ExecutablePath,"\""+app.Root+"\""){UseShellExecute=true,Verb="runas"});Close();return;}
                catch(System.ComponentModel.Win32Exception ex){MessageBox.Show(ex.Message);}
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message,"切换失败");}
        RefreshState();
    }
    void RefreshState() {
        current=null;sw.On=null;recover.Visible=false;
        try {
            if(app==null){
                string root=Installation.Detect();
                if(root==null)throw new IOException("请选择 MuMu 的安装目录。");
                app=new Installation(root);
            }
            path.Text=app.Root;version.Text=app.Info();
            current=app.Read();
            if(current==Installation.Mode.Pending){
                status.Text="上次操作未完成";detail.Text="备份校验通过，可恢复到允许更新的状态。";
                status.ForeColor=Color.Maroon;recover.Visible=true;
            }else{
                bool on=current==Installation.Mode.Locked;sw.On=on;
                status.Text=on?"更新锁已开启":"更新锁已关闭";
                status.ForeColor=on?Color.FromArgb(0,116,92):Color.FromArgb(61,75,96);
                detail.Text=on?"已阻止 MuMu 内置更新器启动。":"允许 MuMu 内置更新器启动。";
            }
        } catch(Exception ex){status.Text="无法确认锁定状态";status.ForeColor=Color.Maroon;detail.Text=ex.Message;}
        sw.Enabled=sw.On.HasValue;sw.AccessibleDescription=status.Text;sw.Invalidate();
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        Application.Run(new UI(args.Length==1&&Directory.Exists(args[0])?args[0]:null));
    }
}
