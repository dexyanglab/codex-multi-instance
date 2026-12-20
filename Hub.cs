using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Management;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Linq;
using System.Drawing.Drawing2D;
[assembly:System.Reflection.AssemblyTitle("叠窗 PaneDeck")]
[assembly:System.Reflection.AssemblyProduct("PaneDeck")]
[assembly:System.Reflection.AssemblyCompany("PaneDeck Local")]
[assembly:System.Reflection.AssemblyVersion("2.4.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.4.0.0")]
class Hub:Form {
 class Preferences {
 public bool NativeInput=true,Compact=true,Follow=true,Sound=true,Private=false;
 public int Refresh=10,Seconds=10;
 public Dictionary<string,string> Aliases=new Dictionary<string,string>();
 public Preferences(){}
 public static string FileName{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PaneDeck","preferences.json");}}
 public static Preferences Load(){
 try{
 var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(FileName,Encoding.UTF8));
 if(p!=null&&p.Refresh>=2&&p.Refresh<=60&&p.Seconds>=3&&p.Seconds<=60)return p;
 }catch{}
 return new Preferences();}
 public void Save(){
 Directory.CreateDirectory(Path.GetDirectoryName(FileName));
 string tmp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this),Encoding.UTF8);
 if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }}
 static Preferences prefs=Preferences.Load();
 Button options;ToolStripMenuItem followItem; PictureBox mark;
 static string displayEmail(string email){return prefs.Private&&email!=null&&email.Contains("@")?"••••••@••••••":email;}
 void savePrefs(){try{prefs.Save();}catch{prompt("设置写入失败，本次更改仅在当前窗口生效。","叠窗设置");}}
 class PreferenceForm:Form{
 public Preferences result;
 CheckBox small,track,sound,privacy;
 NumericUpDown interval,seconds;
 static Label line(Control parent,string text,int x,int y,int w,int size,bool bold,Color color){
 var label=new Label{Text=text,AutoSize=false,Font=face(size,bold),ForeColor=color,Bounds=new Rectangle(x,y,w,28),TextAlign=ContentAlignment.MiddleLeft};
 parent.Controls.Add(label);return label;}
 CheckBox toggle(string label,int y){
 var box=new CheckBox{Text=label,AutoSize=false,Bounds=new Rectangle(30,y,455,32),Font=face(15),ForeColor=ink,Cursor=Cursors.Hand};
 Controls.Add(box);return box;}
 NumericUpDown numeric(string label,int y,int min,int max,string unit){
 line(this,label,30,y,280,15,false,ink);
 var value=new NumericUpDown{Bounds=new Rectangle(331,y,80,30),BackColor=surface,ForeColor=ink,BorderStyle=BorderStyle.FixedSingle,TextAlign=HorizontalAlignment.Center,Font=face(16),Minimum=min,Maximum=max};
 Controls.Add(value);line(this,unit,423,y,52,14,false,muted);return value;}
 void set(Preferences p){
 small.Checked=p.Compact;track.Checked=p.Follow;sound.Checked=p.Sound;privacy.Checked=p.Private;
 interval.Value=p.Refresh;seconds.Value=p.Seconds;}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);darkFrame(Handle);}
 public PreferenceForm(){
 Text="叠窗设置";Icon=ico(0);ClientSize=new Size(500,522);BackColor=canvas;
 StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;
 FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
 var band=new Panel{Bounds=new Rectangle(0,0,500,76),BackColor=surface};Controls.Add(band);
 band.Controls.Add(new PictureBox{Image=ico(0).ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(24,15,46,46)});
 line(band,"叠窗  PaneDeck",83,23,267,21,true,Color.White);
 line(band,"v2.4.0",409,24,75,13,true,Color.FromArgb(124,235,211));
 line(this,"工作区",28,91,300,14,true,blue);
 small=toggle("默认使用紧凑标签栏",124);
 track=toggle("发送消息后自动向下滚动",161);
 privacy=toggle("在账号卡片和提示中隐藏邮箱",198);
 line(this,"提醒与额度",28,250,290,14,true,blue);
 sound=toggle("回答完成时播放提示音",282);
 seconds=numeric("完成通知停留时间",328,3,60,"秒");
 interval=numeric("额度自动刷新间隔",373,2,60,"分钟");
 var footer=new Panel{Bounds=new Rectangle(0,442,500,80),BackColor=surface};Controls.Add(footer);
 var reset=button(footer,"恢复默认");reset.SetBounds(24,20,102,39);reset.Click+=(s,e)=>set(new Preferences());
 var cancel=button(footer,"取消");cancel.SetBounds(265,20,91,39);cancel.DialogResult=DialogResult.Cancel;
 var save=button(footer,"保存设置",true);save.SetBounds(366,20,110,39);
 save.Click+=(s,e)=>{result=new Preferences{Aliases=prefs.Aliases,NativeInput=prefs.NativeInput,Compact=small.Checked,Follow=track.Checked,Private=privacy.Checked,Sound=sound.Checked,Refresh=(int)interval.Value,Seconds=(int)seconds.Value};DialogResult=DialogResult.OK;};
 CancelButton=cancel;AcceptButton=save;set(prefs);
 }}
 void configure(){
 using(var dialog=new PreferenceForm()){
 if(dialog.ShowDialog(this)!=DialogResult.OK)return;
 prefs=dialog.result;updateIdentity();savePrefs();compact=prefs.Compact;follow=prefs.Follow;followItem.Checked=follow;
 next=DateTime.Now.AddMinutes(prefs.Refresh);startFollow();
 for(int i=1;i<=5;i++){var c=cards[i];c.Invalidate();tips.SetToolTip(c,tipText(c.info));}
 meta.Text="设置已保存    ·    每 "+prefs.Refresh+" 分钟刷新额度";
 position();arrange(true);}}
 static void prepare(int i){
 if(i<2||i>5)return;
 Directory.CreateDirectory(home(i));Directory.CreateDirectory(data(i));Directory.CreateDirectory(Path.Combine(folder(i),"Projects"));}
 static string root=AppDomain.CurrentDomain.BaseDirectory, user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 static string folder(int i){
 if(i==1)return user;
 string existing=Path.Combine(user,"Codex-Instance"+i);
 string standard=Path.Combine(root,"Instance"+i);
 if(File.Exists(Path.Combine(root,"hub.install")))return standard;
 if(Directory.Exists(Path.Combine(existing,"codex-home"))&&Directory.Exists(Path.Combine(existing,"user-data")))return existing;
 return standard;
 }
 static string home(int i){return folder(i)+(i==1?@"\.codex":@"\codex-home");}
 static string data(int i){return folder(i)+@"\user-data";}
 static string title(int i){return i==1?"原版":"实例 "+i;}
 const string family="OpenAI.Codex_2p2nqsd0c76g0";
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetPackagesByPackageFamily(string f,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetPackagePathByFullName(string full,ref uint len,StringBuilder path);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetPackageFamilyName(IntPtr process,ref uint len,StringBuilder name);
 class Package {
 public string desktop,id,alias,tool;
 public Version version;
 }
 static Version ver(string full){
 Version v;var parts=full.Split('_');return parts.Length>1&&Version.TryParse(parts[1],out v)?v:new Version(0,0);}
 static List<string> registrations(){
 var result=new List<string>();uint n=0,len=0;
 int err=GetPackagesByPackageFamily(family,ref n,IntPtr.Zero,ref len,IntPtr.Zero);
 if(err!=122||n==0||len==0)return result;
 var names=Marshal.AllocHGlobal(checked((int)n*IntPtr.Size));
 var buf=Marshal.AllocHGlobal(checked((int)len*2));
 try{
 if(GetPackagesByPackageFamily(family,ref n,names,ref len,buf)==0)
 for(int k=0;k<n;k++)result.Add(Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,k*IntPtr.Size)));
 }finally{Marshal.FreeHGlobal(buf);Marshal.FreeHGlobal(names);}
 return result;}
 static string packageDir(string full){
 uint n=0;if(GetPackagePathByFullName(full,ref n,null)!=122||n==0)return null;
 var b=new StringBuilder((int)n);return GetPackagePathByFullName(full,ref n,b)==0?b.ToString():null;}
 static Package manifest(string dir,Version version){
 if(string.IsNullOrEmpty(dir))return null;
 var xml=new System.Xml.XmlDocument{XmlResolver=null};xml.Load(Path.Combine(dir,"AppxManifest.xml"));
 var apps=xml.SelectNodes("/*[local-name()='Package']/*[local-name()='Applications']/*[local-name()='Application']").Cast<System.Xml.XmlElement>();
 var app=apps.FirstOrDefault(x=>x.GetAttribute("Id")=="App")??apps.FirstOrDefault(x=>x.GetAttribute("Executable").EndsWith("ChatGPT.exe",StringComparison.OrdinalIgnoreCase));
 if(app==null)return null;
 var path=Path.GetFullPath(Path.Combine(dir,app.GetAttribute("Executable").Replace('/','\\')));
 if(!path.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return null;
 var aliases=app.SelectNodes(".//*[local-name()='ExecutionAlias']").Cast<System.Xml.XmlElement>().Select(x=>x.GetAttribute("Alias")).Where(x=>x.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(x)==x).ToArray();
 var alias=aliases.FirstOrDefault(x=>string.Equals(x,"chatgpt-desktop.exe",StringComparison.OrdinalIgnoreCase))??(aliases.Length==1?aliases[0]:null);
 var bin=Path.GetDirectoryName(path);
 var tools=new[]{Path.Combine(bin,@"resources\codex.exe"),Path.Combine(bin,@"resources\bin\codex.exe"),Path.Combine(dir,@"resources\codex.exe"),Path.Combine(bin,"codex.exe")};
 return new Package{desktop=path,version=version,id=family+"!"+app.GetAttribute("Id"),alias=alias,tool=tools.FirstOrDefault(f=>!string.Equals(f,path,StringComparison.OrdinalIgnoreCase)&&File.Exists(f))};}
 static Package resolve(bool running){
 try{foreach(string full in registrations().OrderByDescending(ver)){
 try{var p=manifest(packageDir(full),ver(full));if(p!=null)return p;}catch{}}
 }catch{}
 if(running)foreach(var proc in Process.GetProcessesByName("ChatGPT"))using(proc)try{
 uint n=256;var name=new StringBuilder(256);
 if(GetPackageFamilyName(proc.Handle,ref n,name)!=0||name.ToString()!=family)continue;
 var parent=Directory.GetParent(Path.GetDirectoryName(proc.MainModule.FileName));
 var p=manifest(parent.FullName,ver(parent.Name));if(p!=null)return p;
 }catch{}
 throw new FileNotFoundException("未找到已注册的 Codex，请在更新完成后重试。");}
 static string cli(){
 var p=resolve(true);
 if(p.tool==null)throw new FileNotFoundException("当前版本未找到账号查询组件，请检查客户端安装。");
 return p.tool;}
 static string launchPath(Package p){
 if(p.alias!=null){
 string a=Path.Combine(user,@"AppData\Local\Microsoft\WindowsApps",p.alias);
 if(File.Exists(a))return a;}
 return p.desktop;}
 static bool mainClass(string name){return Regex.IsMatch(name,@"^Chrome_WidgetWin_[1-9]\d*$");}

 static int[] scan(){
 var ids=new int[6];
 Package pkg=null;
 try{pkg=resolve(false);}catch{}
 string filter="Name='ChatGPT.exe'";
 if(pkg!=null){string exe=Path.GetFileName(pkg.desktop);if(Regex.IsMatch(exe,@"^[\w .-]+\.exe$")&&!exe.Equals("ChatGPT.exe",StringComparison.OrdinalIgnoreCase))filter+=" OR Name='"+exe+"'";}
 using(var s=new ManagementObjectSearcher("SELECT ProcessId,CommandLine,ExecutablePath FROM Win32_Process WHERE "+filter))
 foreach(ManagementObject o in s.Get()){
 string c=o["CommandLine"] as string??"",path=o["ExecutablePath"] as string??"";
 if(c==""||c.Contains("--type=")||(pkg==null||!string.Equals(path,pkg.desktop,StringComparison.OrdinalIgnoreCase))&&!Regex.IsMatch(path,@"(?i)\\OpenAI\.Codex_[^\\]+__2p2nqsd0c76g0\\"))continue;
 var m=Regex.Match(c,@"--user-data-dir=(?:""([^""]+)""|(\S+))",RegexOptions.IgnoreCase);
 string d=m.Groups[1].Value+m.Groups[2].Value;
 for(int i=1;i<=5;i++)if(i==1?(!c.Contains("--user-data-dir") && c.IndexOf(@"\chatgpt-desktop.exe",StringComparison.OrdinalIgnoreCase)<0 && (pkg==null||pkg.alias==null||pkg.alias.Equals(Path.GetFileName(pkg.desktop),StringComparison.OrdinalIgnoreCase)||c.IndexOf("\\"+pkg.alias,StringComparison.OrdinalIgnoreCase)<0)):string.Equals(data(i),d,StringComparison.OrdinalIgnoreCase))
 ids[i]=ids[i]==0?Convert.ToInt32(o["ProcessId"]):-1;
 }return ids;}
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr p);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int n);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc cb,IntPtr param);
 static IntPtr hosted(int pid){
 if(pid<=0)return IntPtr.Zero;
 IntPtr host=FindWindow(null,caption);if(host==IntPtr.Zero)return IntPtr.Zero;
 IntPtr found=IntPtr.Zero;
 EnumChildWindows(host,delegate(IntPtr h,IntPtr l){
 int who;GetWindowThreadProcessId(h,out who);
 if(who!=pid)return true;
 var name=new StringBuilder(96);GetClassName(h,name,96);
 if(!mainClass(name.ToString()))return true;
 found=h;return false;
 },IntPtr.Zero);return found;}
 static IntPtr window(int pid){
 IntPtr inside=hosted(pid);if(inside!=IntPtr.Zero)return inside;
 IntPtr found=IntPtr.Zero;
 EnumWindows(delegate(IntPtr h,IntPtr l){int p;GetWindowThreadProcessId(h,out p);if(p!=pid)return true;
 var b=new StringBuilder(100);GetClassName(h,b,100);
 if(mainClass(b.ToString())&&GetWindowTextLength(h)>0&&IsWindowVisible(h)){found=h;return false;}return true;},IntPtr.Zero);return found;}
 static void open(int i){
 prepare(i);
 using(var gate=new Mutex(false,"Local\\CodexHubLaunch"+i)){
 try{if(!gate.WaitOne(0))return;}catch(AbandonedMutexException){}
 try{
 int pid=scan()[i]; if(pid<0)throw new Exception("检测到多个匹配进程，已暂停切换。");

 IntPtr current=pid>0?window(pid):IntPtr.Zero;
 if(current!=IntPtr.Zero&&GetAncestor(current,2)!=current){
 var outer=GetAncestor(current,2);
 if(IsIconic(outer))ShowWindowAsync(outer,9);
 SetForegroundWindow(outer);return;}
 if(pid==0||current==IntPtr.Zero||!IsWindowVisible(current)){
 var currentPackage=resolve(true);
 if(i==1){Process.Start(new ProcessStartInfo(@"shell:AppsFolder\"+currentPackage.id){UseShellExecute=true});}else{
 var si=new ProcessStartInfo(launchPath(currentPackage));
 si.UseShellExecute=false;var projects=Path.Combine(folder(i),"Projects");si.WorkingDirectory=Directory.Exists(projects)?projects:folder(i);
 si.EnvironmentVariables["CODEX_HOME"]=home(i);
 si.Arguments="--user-data-dir=\""+data(i)+"\"";si.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=data(i);
 Process.Start(si);}
 for(int k=0;k<40&&pid==0;k++){Thread.Sleep(300);pid=scan()[i];}
 }

 if(pid<=0)throw new Exception("未能确认实例进程，请稍后刷新。");
 IntPtr w=IntPtr.Zero;
 for(int k=0;k<50&&w==IntPtr.Zero;k++){w=window(pid);if(w==IntPtr.Zero)Thread.Sleep(200);}
 if(w==IntPtr.Zero)throw new Exception("进程已运行，暂未找到该实例的窗口。");
 int actual;GetWindowThreadProcessId(w,out actual);if(actual!=pid||scan()[i]!=pid)throw new Exception("窗口已变化，请重试。");
 if(!IsWindowVisible(w))throw new Exception("窗口仍在托盘，请再试一次。");

 if(IsIconic(w))ShowWindowAsync(w,9);
 SetForegroundWindow(w);
 }finally{gate.ReleaseMutex();}
 }}
 class Meter {public string name;public DateTime? reset;public int left;public bool checkedReset;}
 class Profile {
 public string email="正在读取账号…", plan="",note="正在读取额度…";
 public List<Meter> bars=new List<Meter>();
 public DateTime time;public DateTime? until;
 }
 static Dictionary<string,object> sub(Dictionary<string,object> d,string k){
 object v;return d!=null&&d.TryGetValue(k,out v)?v as Dictionary<string,object>:null;}
 static string val(Dictionary<string,object> d,string k){
 object v;return d!=null&&d.TryGetValue(k,out v)?Convert.ToString(v):"";}
 static void limits(Profile a,Dictionary<string,object> result){
 var snapshot=sub(sub(result,"rateLimitsByLimitId"),"codex")??sub(result,"rateLimits");
 a.note="暂无可用额度数据";
 if(snapshot==null)return;
 foreach(string part in new[]{"primary","secondary"}){
 var w=sub(snapshot,part);int mins,used;long ts;
 if(!int.TryParse(val(w,"usedPercent"),out used))continue;
 int.TryParse(val(w,"windowDurationMins"),out mins);
 string name=mins==10080?"每周":mins<=0?(part=="primary"?"额度":"长期"):mins%1440==0?(mins/1440)+" 天":mins%60==0?(mins/60)+" 小时":mins+" 分钟";
 DateTime? reset=null;
 if(long.TryParse(val(w,"resetsAt"),out ts)&&ts>0&&ts<253402300799L)
 reset=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(ts);
 a.bars.Add(new Meter{name=name,left=Math.Max(0,Math.Min(100,100-used)),reset=reset,checkedReset=reset.HasValue&&reset.Value<=DateTime.UtcNow});
 }
 if(val(result,"ordinaryUsageAllowed").ToLowerInvariant()=="false")a.note="常规使用受限";
 else if(a.bars.Count>0)a.note="";
 a.time=DateTime.Now;
 }
 static Profile readProfile(int i){
 var a=new Profile();
 try{
 if(!Directory.Exists(home(i))||!Directory.Exists(folder(i))){a.email="未登录";a.note="打开实例后登录";return a;}
 var s=new ProcessStartInfo(cli(),"app-server --stdio"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=folder(i)};
 s.EnvironmentVariables["CODEX_HOME"]=home(i);
 if(i>1)s.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=data(i);else s.EnvironmentVariables.Remove("CODEX_ELECTRON_USER_DATA_PATH");
 using(var p=Process.Start(s)){
 p.ErrorDataReceived+=(sender,e)=>{};p.BeginErrorReadLine();
 using(var timeout=new System.Threading.Timer(x=>{try{if(!p.HasExited)p.Kill();}catch{}},null,45000,Timeout.Infinite)){
 try{
 var js=new JavaScriptSerializer{MaxJsonLength=8388608};
 Action<object> send=x=>{p.StandardInput.WriteLine(js.Serialize(x));p.StandardInput.Flush();};
 send(new{id=1,method="initialize",@params=new{clientInfo=new{name="local_manager",version="2"}}});
 string line;while((line=p.StandardOutput.ReadLine())!=null){
 var obj=js.Deserialize<Dictionary<string,object>>(line);
 if(!obj.ContainsKey("id")||obj.ContainsKey("method"))continue;
 string id=val(obj,"id");var r=sub(obj,"result");
 if(r==null)break;
 if(id=="1"){
 send(new{method="initialized",@params=new{}});
 send(new{id=2,method="account/read",@params=new{refreshToken=false}});
 }else if(id=="2"){
 var who=sub(r,"account");
 if(who==null){a.email="未登录";a.note="登录后可查看额度";return a;}
 a.email=val(who,"email");if(a.email=="")a.email=val(who,"type");
 a.plan=val(who,"planType").ToUpperInvariant();a.note="额度暂不可用";
 if(!val(who,"type").StartsWith("chatgpt",StringComparison.OrdinalIgnoreCase))return a;
 a.until=subscriptionEnd(i,a);
 send(new{id=3,method="account/rateLimits/read"});
 }else if(id=="3"){limits(a,r);return a;}
 }
 }finally{try{p.StandardInput.Close();if(!p.WaitForExit(1800))p.Kill();}catch{}}
 }} }catch{}
 if(a.note=="正在读取额度…"){a.email="账号读取失败";a.note="请稍后刷新";}
 return a;
 }

 static Icon ico(int i){return new Icon(Path.Combine(root,i+".ico"));}
 static void safe(int i){try{open(i);}catch(Exception ex){MessageBox.Show(ex.Message,"Codex · "+title(i));}}
 static void quitInstance(int i,bool restart=false){
 if(i<1||i>5)return;
 string label=(restart?"重启":"彻底退出")+title(i);
 try{
 int id=scan()[i];
 if(id==0){if(restart)safe(i);else Application.ExitThread();return;}
 if(id<0)throw new Exception("找到多个匹配进程，已取消退出。");
 using(var target=Process.GetProcessById(id)){
 var handle=target.Handle;
 if(target.HasExited||scan()[i]!=id)throw new Exception("实例已变化，请重新操作。");
 if(MessageBox.Show("确定要"+label+" 吗？\n\n将结束该实例的主进程，运行中的任务可能中断，未保存的内容可能丢失。请先保存工作。",label,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 if(target.HasExited||scan()[i]!=id)throw new Exception("实例已变化，未结束新进程。");
 if(target.MainWindowHandle!=IntPtr.Zero){
 target.CloseMainWindow();
 if(!target.WaitForExit(1100)){
 target.Refresh();
 if(target.MainWindowHandle!=IntPtr.Zero)throw new Exception("窗口仍在显示，请先处理该实例中的提示并保存工作。");
 }}
 if(!target.HasExited){
 if(scan()[i]!=id||target.HasExited)throw new Exception("实例已变化，已停止操作。");
 target.Kill();
 if(!target.WaitForExit(5000))throw new Exception("该实例尚未退出，请稍后检查。");
 }
 if(restart){Thread.Sleep(650);open(i);}else if(scan()[i]==0)Application.ExitThread();
 }
 }catch(Exception ex){MessageBox.Show(ex.Message,label,MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct TrayData{
 public int size;public IntPtr h;public uint id,flags,callback;public IntPtr icon;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
 public uint state,mask;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
 public uint timeout;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string name;
 public uint infoFlags;public Guid guid;public IntPtr balloon;}
 [StructLayout(LayoutKind.Sequential)]struct TrayId{public int size;public IntPtr h;public uint id;public Guid guid;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint msg,ref TrayData n);
 [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref TrayId i,out Rect r);
 static readonly Guid codexIcon=new Guid("e5768d8b-6936-4f45-b1ad-4c5fb414cb35");
 public static bool toggleCodexIcon(bool hidden){
 var n=new TrayData{size=Marshal.SizeOf(typeof(TrayData)),flags=0x28,mask=1,state=hidden?1u:0u,guid=codexIcon};
 return Shell_NotifyIcon(1,ref n);}
 public static int iconState(){
 var i=new TrayId{size=Marshal.SizeOf(typeof(TrayId)),guid=codexIcon};Rect r;return Shell_NotifyIconGetRect(ref i,out r);}
 [ComImport,Guid("56FDF342-FD6D-11D0-958A-006097C9A090"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ITaskList{void HrInit();void AddTab(IntPtr h);void DeleteTab(IntPtr h);}
 ITaskList taskList;
 const int taskMask=0x40080;
 class SlotWindow{public int pid,flags;public bool hidden;public int show;}
 readonly Dictionary<IntPtr,SlotWindow> slots=new Dictionary<IntPtr,SlotWindow>();
 NotifyIcon deckTray;ContextMenuStrip deckMenu;
 bool background,quitting,exitApproved,iconHidden;
 static bool matches(IntPtr h,int pid){int p;return h!=IntPtr.Zero&&pid>0&&GetWindowThreadProcessId(h,out p)!=0&&p==pid;}
 void taskTab(IntPtr h,bool show){
 try{
 if(taskList==null){
 var t=(ITaskList)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
 t.HrInit();taskList=t;}
 if(show)taskList.AddTab(h);else taskList.DeleteTab(h);
 }catch(COMException){taskList=null;}catch(NotImplementedException){taskList=null;}}
 void track(IntPtr h,int pid){
 if(!matches(h,pid)||GetAncestor(h,2)!=h)return;
 SlotWindow x;int ex=GetLong(h,-20);
 if(!slots.TryGetValue(h,out x)||x.pid!=pid){
 x=slots[h]=new SlotWindow{pid=pid,flags=ex&taskMask};}
 if((ex&taskMask)!=0x80)SetLong(h,-20,(ex&~taskMask)|0x80);
 if(IsWindowVisible(h))taskTab(h,false);
 if(background&&IsWindowVisible(h)){
 if(!x.hidden){x.hidden=true;x.show=IsIconic(h)?7:IsZoomed(h)?3:8;}
 ShowWindow(h,0);}
 }
 void collect(int[] ids){
 if(closing||exitApproved)return;
 foreach(var pair in slots.ToArray())if(!matches(pair.Key,pair.Value.pid))slots.Remove(pair.Key);
 EnumWindows(delegate(IntPtr h,IntPtr l){
 int p;GetWindowThreadProcessId(h,out p);
 if(p<=0||Array.IndexOf(ids,p)<1||!IsWindowVisible(h))return true;
 var b=new StringBuilder(100);GetClassName(h,b,100);
 if(h==docked||(mainClass(b.ToString())&&GetWindowTextLength(h)>0&&(GetWindow(h,4)==IntPtr.Zero||GetWindow(h,4)==Handle)))track(h,p);
 return true;},IntPtr.Zero);
 if(ids.Any(id=>id>0)&&iconState()>=0)iconHidden=toggleCodexIcon(true)||iconHidden;
 }
 void restoreTracked(bool finish){
 foreach(var pair in slots.ToArray()){
 var x=pair.Value;var h=pair.Key;
 if(!matches(h,x.pid))continue;
 if(finish)SetLong(h,-20,(GetLong(h,-20)&~taskMask)|x.flags);
 if(x.hidden){
 x.hidden=false;
 if(!IsWindowVisible(h))ShowWindow(h,x.show);}
 if(IsWindowVisible(h))taskTab(h,finish);}
 if(finish){
 if(iconHidden)toggleCodexIcon(false);
 slots.Clear();if(taskList!=null){Marshal.ReleaseComObject(taskList);taskList=null;}}
 }
 void hideDeck(){
 if(background||quitting||closing)return;
 int[] ids;
 try{ids=scan();}catch{prompt("暂时无法识别实例，请稍后重试。");return;}
 background=true;clickIds=null;
 collect(ids);Hide();
 }
 void installTray(){
 deckMenu=darkMenu();
 deckMenu.Items.Add("打开叠窗",null,(s,e)=>present());
 deckMenu.Items.Add("全部转入后台",null,(s,e)=>hideDeck());
 deckMenu.Items.Add(new ToolStripSeparator());
 deckMenu.Items.Add("退出叠窗及所有实例",null,(s,e)=>post(exitAll));
 deckTray=new NotifyIcon{Icon=Icon,Text="叠窗 PaneDeck",ContextMenuStrip=deckMenu,Visible=true};
 deckTray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)present();};
 }
 static int[] running(int[] ids){return Enumerable.Range(1,5).Where(i=>ids[i]>0).ToArray();}
 static string exitText(int[] active){
 return "以下实例仍在运行\n"+string.Join("、",active.Select(i=>title(i)))+"\n\n退出会同时关闭这些实例，正在执行的任务可能中断，未保存的内容可能丢失。\n\n确定退出叠窗及所有实例吗？";}
 void exitAll(){
 if(closing||quitting)return;
 if(signing!=0||busy){prompt("正在登录或切换实例，请完成或取消后再退出。");return;}
 quitting=true;
 var held=new Dictionary<int,Process>();
 try{
 var ids=scan();
 if(ids.Any(id=>id<0))throw new Exception("部分实例无法唯一识别，已取消退出。");
 var active=running(ids);
 foreach(int i in active){var p=held[i]=Process.GetProcessById(ids[i]);var handle=p.Handle;}
 if(active.Length>0&&prompt(exitText(active),"退出叠窗",true)!=DialogResult.Yes)return;
 if(!scan().SequenceEqual(ids)||held.Values.Any(p=>p.HasExited))throw new Exception("运行中的实例已变化，请重新确认。");
 if(background){background=false;Show();restoreTracked(false);}
 if(!release(false))throw new Exception("暂时无法解除窗口关联，请稍后重试。");
 foreach(int i in active){
 var p=held[i];if(p.HasExited)continue;
 var w=window(ids[i]);
 if(matches(w,ids[i])&&IsWindowEnabled(w))PostMessage(w,0x10,IntPtr.Zero,IntPtr.Zero);}
 foreach(var p in held.Values)if(!p.HasExited)p.WaitForExit(1000);
 var left=active.Where(i=>!held[i].HasExited).ToArray();
 if(left.Length>0){
 var names=string.Join("、",left.Select(i=>title(i)));
 if(prompt(names+" 仍在运行。请确认没有待保存的工作。\n\n强制结束这些实例可能丢失未保存的内容。要继续吗？","确认结束剩余实例",true)!=DialogResult.Yes){
 present();update();return;}
 foreach(int i in left){
 var p=held[i];if(p.HasExited)continue;
 if(scan()[i]!=ids[i]||p.HasExited)continue;
 p.Kill();p.WaitForExit(4000);}}
 if(scan().Any(id=>id!=0))throw new Exception("仍有实例在运行，叠窗将保持打开。");
 exitApproved=true;Close();
 }catch(Exception ex){present();prompt(ex.Message,"退出未完成");}
 finally{foreach(var p in held.Values)p.Dispose();quitting=false;}
 }

 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 const string caption="叠窗 PaneDeck  ·  Codex 多开管理器";
 static EventWaitHandle wake;
 void present(){
 if(IsDisposed||Disposing)return;
 bool returning=background;background=false;tickTimes();
 if(!Visible)Show();
 if(returning)restoreTracked(false);
 if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
 if(!IsWindowVisible(Handle)||IsIconic(Handle))ShowWindow(Handle,9);
 if(!Screen.AllScreens.Any(sc=>sc.WorkingArea.IntersectsWith(new Rectangle(Left,Top,Width,32))))CenterToScreen();
 BringToFront();Activate();SetForegroundWindow(Handle);
 if(returning&&valid()){arrange(true);focusContent();}
 }
 static void signal(){
 for(int k=0;k<30;k++){
 IntPtr h=FindWindow(null,caption);
 if(h!=IntPtr.Zero){
 int pid;GetWindowThreadProcessId(h,out pid);
 try{using(var p=Process.GetProcessById(pid)){
 if(string.Equals(p.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)){
 AllowSetForegroundWindow(pid);

 SetForegroundWindow(h);wake.Set();return;
 }}}catch{}
 }
 Thread.Sleep(60);
 }
 wake.Set();
 }
 static EventWaitHandle[] requests=new EventWaitHandle[6];
 static void requestSlot(int i){
 using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PaneDeckSlot"+i))ev.Set();}

 static Color hex(int color){return Color.FromArgb(255,Color.FromArgb(color));}
 static readonly Color canvas=hex(0x11171e),surface=hex(0x1b232e),edge=hex(0x303c49),ink=hex(0xf4f7fb),muted=hex(0xafbecc),blue=hex(0x79e6cc),good=hex(0x72e3bb),low=hex(0xffaa88);
 static readonly Color[] colors={ink,hex(0x82b3ff),hex(0x58d7ba),hex(0xbaa0ff),hex(0xffb274),hex(0xfa8bb4)};
 static Color mix(Color a,Color b,int pct){
 return Color.FromArgb(a.R+(b.R-a.R)*pct/100,a.G+(b.G-a.G)*pct/100,a.B+(b.B-a.B)*pct/100);}
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int len);
 static void darkFrame(IntPtr h){
 try{int flag=1,c=0x1e1711;DwmSetWindowAttribute(h,20,ref flag,4);DwmSetWindowAttribute(h,35,ref c,4);}catch(DllNotFoundException){}}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);darkFrame(Handle);}
 static void round(Graphics g,Color fill,Color border,int x,int y,int width,int height,int radius){
 if(width<1||height<1)return;
 int d=Math.Min(Math.Min(width-1,height-1),2*radius);
 using(var brush=new SolidBrush(fill)){
 if(d<2){g.FillRectangle(brush,x,y,width,height);return;}
 using(var path=new GraphicsPath()){
 int right=x+width-1-d,bot=y+height-1-d;
 path.AddArc(x,y,d,d,180,90);path.AddArc(right,y,d,d,270,90);
 path.AddArc(right,bot,d,d,0,90);path.AddArc(x,bot,d,d,90,90);
 path.CloseFigure();g.FillPath(brush,path);
 if(!border.IsEmpty)using(var pen=new Pen(border))g.DrawPath(pen,path);
 }}}
 class DeckButton:Button{
 public bool Primary;bool over,down;
 static readonly Font icons=new Font("Segoe MDL2 Assets",14,FontStyle.Regular,GraphicsUnit.Pixel);
 public DeckButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;var card=Parent as Card;g.Clear(card==null?Parent.BackColor:card.Fill);
 g.SmoothingMode=SmoothingMode.AntiAlias;
 bool isSmall=Height<28;
 Color bg=Primary?blue:isSmall?mix(card==null?surface:card.Fill,ink,9):Enabled?hex(0x23303d):surface;
 if(over&&Enabled)bg=mix(bg,Primary?Color.Black:Color.White,down?16:9);
 var fg=Enabled?(Primary?canvas:ForeColor):hex(0x8a9baa);
 round(g,bg,Focused&&ShowFocusCues?blue:Primary||isSmall?Color.Empty:edge,0,0,Width,Height,isSmall?6:9);
 string symbol=Text=="显示邮箱"?"\uE890":Text=="隐藏邮箱"?"\uE890":Text=="重新嵌入"?"\uE8A9":Text=="修复窗口"?"\uE90F":Text.StartsWith("刷新")?"\uE72C":Text=="设置"?"\uE713":Text=="收起额度"?"\uE70E":Text=="展开额度"?"\uE70D":Text.StartsWith("独立")?"\uE8A7":Text.StartsWith("到最新")?"\uE74B":Text.StartsWith("退出")?"\uE7E8":"";
 string label=Text.Replace(" ↓","");
 var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
 int tw=TextRenderer.MeasureText(g,label,Font,new Size(Width,Height),flags).Width;
 int pad=symbol==""||tw+24>Width?0:21;
 int x=(Width-tw-pad)/2;
 if(pad!=0)TextRenderer.DrawText(g,symbol,icons,new Rectangle(x,0,18,Height),fg,flags);
 TextRenderer.DrawText(g,label,Font,new Rectangle(x+pad,0,Width-x-pad,Height),fg,flags);
 }}
 class MenuColors:ProfessionalColorTable{
 public override Color ToolStripDropDownBackground{get{return surface;}}
 public override Color ImageMarginGradientBegin{get{return surface;}}
 public override Color ImageMarginGradientMiddle{get{return surface;}}
 public override Color ImageMarginGradientEnd{get{return surface;}}
 public override Color MenuItemSelected{get{return hex(0x424247);}}
 public override Color MenuItemBorder{get{return hex(0x424247);}}
 public override Color MenuBorder{get{return edge;}}
 public override Color SeparatorDark{get{return edge;}}
 public override Color SeparatorLight{get{return edge;}}
 }
 static ContextMenuStrip darkMenu(){
 var menu=new ContextMenuStrip{BackColor=surface,ForeColor=ink,Renderer=new ToolStripProfessionalRenderer(new MenuColors()),Font=face(14)};
 menu.ItemAdded+=(s,e)=>{e.Item.ForeColor=ink;};return menu;}
 static Font face(float size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 // Treat slot identity as distinct from account information: labels are local only.
 static string alias(int i){
 string name;
 if(prefs.Aliases!=null&&prefs.Aliases.TryGetValue(i.ToString(),out name)&&!String.IsNullOrWhiteSpace(name))return name;
 return title(i);}
 void editAlias(int i){
 using(var form=new Form{Icon=Icon,Text="实例备注",ShowInTaskbar=false,ClientSize=new Size(390,192),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=canvas,ForeColor=ink,StartPosition=FormStartPosition.CenterParent}){
 var top=label(form,title(i)+" 的备注",face(17,true),ink);top.SetBounds(22,12,340,32);
 var note=label(form,"跟随实例位置，切换账号后保留。留空可恢复默认名称。",face(12),muted);note.SetBounds(22,43,350,25);
 var box=new TextBox{Text=alias(i)==title(i)?"":alias(i),MaxLength=8,BackColor=surface,ForeColor=ink,Font=face(16),BorderStyle=BorderStyle.FixedSingle,AccessibleName="实例备注"};
 form.Controls.Add(box);box.SetBounds(22,79,346,33);
 var cancel=button(form,"取消");cancel.SetBounds(178,134,86,36);cancel.DialogResult=DialogResult.Cancel;
 var save=button(form,"保存",true);save.SetBounds(274,134,94,36);save.DialogResult=DialogResult.OK;
 form.AcceptButton=save;form.CancelButton=cancel;form.Shown+=(s,e)=>{darkFrame(form.Handle);box.Focus();box.SelectAll();};
 if(form.ShowDialog(this)!=DialogResult.OK)return;
 if(prefs.Aliases==null)prefs.Aliases=new Dictionary<string,string>();
 if(box.Text.Trim().Length==0)prefs.Aliases.Remove(i.ToString());else prefs.Aliases[i.ToString()]=box.Text.Trim();
 savePrefs();updateIdentity();details();}}
 Button privacySwitch;
 void updateIdentity(){
 privacySwitch.Text=prefs.Private?"显示邮箱":"隐藏邮箱";
 for(int i=1;i<=5;i++){var c=cards[i];c.AccessibleName=title(i)+(alias(i)==title(i)?"":" · "+alias(i));c.Invalidate();tips.SetToolTip(c,tipText(c.info));}}
 class Card:Control{
 public Button change;public int number;public Profile info=new Profile();public bool selected;public int state=-2;
 bool hover;
 static readonly Font heading=face(16,true),small=face(12),medium=face(13),strong=face(13,true);
 static readonly Font digit=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
 static readonly Font metric=new Font("Consolas",14,FontStyle.Bold,GraphicsUnit.Pixel);
 public Card(int i){number=i;DoubleBuffered=true;Cursor=Cursors.Hand;TabStop=true;AccessibleName=title(i);AccessibleRole=AccessibleRole.PushButton;SetStyle(ControlStyles.StandardDoubleClick,false);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){e.SuppressKeyPress=true;OnClick(EventArgs.Empty);}else base.OnKeyDown(e);}
 public Color Fill{get{return selected?mix(surface,colors[number],13):hover?hex(0x26303c):surface;}}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;int w=Width;Color accent=colors[number];g.Clear(canvas);
 g.SmoothingMode=SmoothingMode.AntiAlias;
 bool mini=Height<80;int pad=mini?9:14;int d=mini?24:29;
 Color outline=Focused&&ShowFocusCues?ink:selected?accent:hover?hex(0x586779):edge;
 round(g,Fill,outline,0,0,w,Height,mini?10:13);
 int ny=mini?(Height-d)/2:12;
 round(g,selected?accent:mix(Fill,accent,18),Color.Empty,pad,ny,d,d,8);
 var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
 TextRenderer.DrawText(g,number.ToString(),digit,new Rectangle(pad,ny,d,d),selected?canvas:accent,flags|TextFormatFlags.HorizontalCenter);
 Action<string,Font,Color,int,int,int,bool> text=(s,f,c,x,y,width,right)=>TextRenderer.DrawText(g,s,f,new Rectangle(x,y,Math.Max(1,width),20),c,flags|(right?TextFormatFlags.Right:TextFormatFlags.Left));
 int tx=pad+d+9;
 if(mini){
 bool roomy=w>=142;
 text(alias(number),strong,ink,tx,roomy?4:14,w-tx-(roomy?14:20),false);
 if(roomy){
 text(state>0?"运行中":state==0?"未启动":"检测中",small,state>0?good:muted,tx,23,w-tx-49,false);
 if(info.bars.Count>0){int n=info.bars[0].left;text(n+"%",metric,n<=15?low:accent,w-47,23,37,true);}
 }else if(state>0)using(var b=new SolidBrush(good))g.FillEllipse(b,w-15,21,6,6);
 if(info.bars.Count>0){
 int length=w-2*pad;int left=info.bars[0].left;
 round(g,mix(Fill,ink,15),Color.Empty,pad,Height-5,length,2,0);
 if(left>0)round(g,left<=15?low:accent,Color.Empty,pad,Height-5,Math.Max(2,length*left/100),2,0);}
 return;}
 text(alias(number),heading,ink,tx,16,w-tx-77,false);
 using(var b=new SolidBrush(state>0?good:hex(0x728196)))g.FillEllipse(b,w-68,23,7,7);
 text(state>0?"运行中":state==0?"未启动":"待确认",small,state>0?good:muted,w-55,16,45,false);
 text(displayEmail(info.email),medium,hex(0xd5dfe9),pad,45,w-2*pad,false);
 var now=DateTime.UtcNow;bool brief=w<265;
 string plan=info.plan==""?"CODEX":info.plan;
 int planWidth=Math.Min(78,Math.Max(44,TextRenderer.MeasureText(g,plan,small,new Size(150,20),flags).Width+14));
 round(g,mix(Fill,accent,12),Color.Empty,pad,71,planWidth,22,6);
 text(plan,small,accent,pad+7,72,planWidth-11,false);
 int begin=pad+planWidth+7;
 int end=number==1?w-pad:w-pad-50;
 var ending=info.until.HasValue&&info.until.Value<now.AddDays(3);
 string sub=subscription(info,now,true);
 if(sub=="订阅未提供")sub="期限未知";
 if(end-begin>42)text(sub,small,ending?low:muted,begin,72,end-begin,false);
 round(g,mix(Fill,ink,10),Color.Empty,pad,103,w-pad*2,1,0);
 if(info.bars.Count==0){text(info.note,medium,muted,pad,121,w-pad*2,false);return;}
 int row=111;
 foreach(var meter in info.bars.Take(2)){
 bool future=meter.reset.HasValue&&meter.reset.Value>now;
 string reset=future?leftTime(meter.reset,now,true)+(brief?"后":"后重置"):meter.reset.HasValue?"待更新":"—";
 Color tone=meter.left<=15?low:accent;
 int labelWidth=brief?41:46,tail=brief?65:92;int length=Math.Max(14,w-2*pad-labelWidth-tail-41);
 int x=pad+labelWidth;
 text(meter.name,small,muted,pad,row,labelWidth-1,false);
 round(g,mix(Fill,ink,13),Color.Empty,x,row+7,length,6,3);
 if(meter.left>0)round(g,tone,Color.Empty,x,row+7,Math.Max(3,length*meter.left/100),6,3);
 text(meter.left+"%",metric,meter.left<=15?low:ink,x+length,row,39,true);
 text(reset,small,muted,w-pad-tail,row,tail,true);row+=24;}
 }}
 class Workspace:Panel{
 public Workspace(){DoubleBuffered=true;ResizeRedraw=true;BackColor=hex(0x10151c);}
 protected override void OnPaintBackground(PaintEventArgs e){
 var g=e.Graphics;g.Clear(BackColor);int cx=Width/2,cy=Height/2-81;
 if(!Controls.OfType<Label>().Any(x=>x.Visible)||Height<300)return;
 g.SmoothingMode=SmoothingMode.AntiAlias;
 using(var soft=new GraphicsPath()){
 soft.AddEllipse(cx-310,cy-170,620,340);
 using(var glow=new PathGradientBrush(soft)){glow.CenterColor=hex(0x192f35);glow.SurroundColors=new[]{BackColor};g.FillPath(glow,soft);}}
 for(int x=-14;x<=14;x++)for(int y=-5;y<=4;y++){
 int alpha=75-5*Math.Abs(x)-12*Math.Abs(y);if(alpha>0)using(var b=new SolidBrush(Color.FromArgb(alpha,blue)))g.FillEllipse(b,cx+x*17,cy+y*15,1.6f,1.6f);}
 for(int i=2;i>=0;i--){
 int x=cx-43+i*9,y=cy-19-i*8;
 round(g,i>0?hex(0x1b303a):hex(0x172b31),i==0?blue:mix(edge,blue,36-i*8),x,y,76,52,9);
 if(i==0){
 round(g,blue,Color.Empty,x+9,y+9,8,6,2);
 round(g,hex(0x416769),Color.Empty,x+22,y+10,43,4,2);
 for(int j=0;j<3;j++)round(g,colors[j+1],Color.Empty,x+10+j*20,y+24,16,16,4);
 }}}
 }


 Card[] cards=new Card[6];ToolTip tips=new ToolTip{AutoPopDelay=15000,InitialDelay=950,ReshowDelay=450,OwnerDraw=true};
 Button refresh,detach,join;Label header,meta,detail,empty;Panel stage;
 Button expand,bottom,repair;bool compact=true,follow=true;
 int selected=1,pending;bool busy,closing,wasMin;DateTime next;bool checking;
 Label label(Control p,string t,Font f,Color c){var l=new Label{Text=t,Font=f,ForeColor=c,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};p.Controls.Add(l);return l;}
 static Button button(Control p,string t,bool primary=false){
 var b=new DeckButton{Text=t,Font=face(13,primary),Primary=primary,BackColor=surface,ForeColor=ink};
 p.Controls.Add(b);return b;}
 // Local display metadata only. Never use these claims for authentication.
 static DateTime? subscriptionEnd(int slot,Profile a){
 if(a.plan==""||a.plan=="FREE"||a.email=="")return null;
 try{
 var file=Path.Combine(home(slot),"auth.json");
 if(!File.Exists(file)||new FileInfo(file).Length>1048576)return null;
 var js=new JavaScriptSerializer();
 var tokens=sub(js.Deserialize<Dictionary<string,object>>(File.ReadAllText(file,Encoding.UTF8)),"tokens");
 var parts=val(tokens,"id_token").Split('.');
 if(parts.Length!=3)return null;
 var raw=parts[1].Replace('-','+').Replace('_','/');
 var claims=js.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(Convert.FromBase64String(raw.PadRight((raw.Length+3)/4*4,'='))));
 var auth=sub(claims,"https://api.openai.com/auth");
 if(!string.Equals(a.email,val(claims,"email"),StringComparison.OrdinalIgnoreCase)||
 !string.Equals(a.plan,val(auth,"chatgpt_plan_type"),StringComparison.OrdinalIgnoreCase)||
 val(tokens,"account_id")==""||val(tokens,"account_id")!=val(auth,"chatgpt_account_id"))return null;
 DateTimeOffset stamp;
 if(DateTimeOffset.TryParse(val(auth,"chatgpt_subscription_active_until"),System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal,out stamp))return stamp.UtcDateTime;
 }catch(Exception){}
 return null;}
 static string leftTime(DateTime? end,DateTime now,bool brief=false){
 if(!end.HasValue)return "未提供";
 var diff=end.Value-now;
 if(diff<=TimeSpan.Zero)return "待更新";
 if(diff.TotalMinutes<1)return "不足1分";
 diff=TimeSpan.FromMinutes(Math.Ceiling(diff.TotalMinutes));
 if(diff.Days>0)return diff.Days+"天"+(diff.Hours>0&&(!brief||diff.Days<10)?diff.Hours+"时":"");
 return (diff.Hours>0?diff.Hours+"时":"")+(diff.Minutes>0?diff.Minutes+"分":"");}
 static string subscription(Profile a,DateTime now,bool brief=false){
 if(a.plan=="")return "";
 if(a.plan=="FREE")return "免费版";
 if(!a.until.HasValue)return brief?"订阅未提供":"订阅截止时间未提供";
 if(a.until.Value<=now)return "订阅待更新";
 return (brief?"剩":"订阅剩余 ")+leftTime(a.until,now,brief);}
 static string resets(Profile a){
 var now=DateTime.UtcNow;
 return string.Join("    ",a.bars.Select(m=>m.name+" "+(m.reset.HasValue&&m.reset>now?
 leftTime(m.reset,now)+"后重置":"重置时间"+leftTime(m.reset,now))));}
 static string tipText(Profile a){
 var now=DateTime.UtcNow;
 string t=displayEmail(a.email)+"  "+a.plan;
 if(a.plan!="")t+="\n"+subscription(a,now)+(a.until.HasValue?"  ·  本期至 "+a.until.Value.ToLocalTime().ToString("yyyy/MM/dd HH:mm")+"（本地记录）":"");
 foreach(var m in a.bars)t+="\n"+m.name+"  ·  剩余 "+m.left+"%  ·  "+(m.reset.HasValue&&m.reset>now?
 leftTime(m.reset,now)+"后重置  "+m.reset.Value.ToLocalTime().ToString("MM/dd HH:mm"):"重置时间"+leftTime(m.reset,now));
 return t+(a.note==""?"":"\n"+a.note);}
 void tickTimes(){
 var now=DateTime.UtcNow;
 bool due=false;
 for(int i=1;i<=5;i++){
 var c=cards[i];var a=c.info;
 if(pending==0&&signing==0)foreach(var m in a.bars)
 if(!m.checkedReset&&m.reset.HasValue&&m.reset.Value.AddSeconds(3)<=now){m.checkedReset=true;due=true;}
 var tip=tipText(a);if(tips.GetToolTip(c)!=tip){tips.SetToolTip(c,tip);c.Invalidate();}}
 details();if(due)query();}
 int signing; volatile bool cancelSign;
 Button quitButton;
 static string browserFile(){
 foreach(string dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})
 foreach(string name in new[]{@"Google\Chrome\Application\chrome.exe",@"Microsoft\Edge\Application\msedge.exe"}){
 string path=Path.Combine(dir,name);if(File.Exists(path))return path;}
 return null;}
 static bool validLoginUrl(string address){
 Uri link,back;
 if(!Uri.TryCreate(address,UriKind.Absolute,out link)||link.Scheme!="https"||!link.IsDefaultPort||link.UserInfo!=""||
 (link.Host!="auth.openai.com"&&link.Host!="chatgpt.com")||address.IndexOfAny(new[]{'"','\r','\n','\\'})>=0)return false;
 string redirect=System.Web.HttpUtility.ParseQueryString(link.Query)["redirect_uri"];
 return Uri.TryCreate(redirect,UriKind.Absolute,out back)&&back.IsLoopback&&back.Scheme=="http"&&back.AbsolutePath=="/auth/callback";
 }
 static void startPrivate(string path,string address,int i){
 if(!validLoginUrl(address))throw new InvalidOperationException();
 string dir=Path.Combine(folder(i),"sign-in");
 string flag=path.EndsWith("msedge.exe",StringComparison.OrdinalIgnoreCase)?"--inprivate":"--incognito";
 using(var search=new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name='chrome.exe' OR Name='msedge.exe'"))
 foreach(ManagementObject item in search.Get()){
 string c=item["CommandLine"] as string;
 if(c!=null&&c.IndexOf(dir,StringComparison.OrdinalIgnoreCase)>=0)throw new IOException();}
 var si=new ProcessStartInfo(path,"--user-data-dir=\""+dir+"\" "+flag+" --no-first-run --no-default-browser-check --disable-background-mode --new-window \""+address+"\""){UseShellExecute=false};
 using(var browser=Process.Start(si)){}
 }
 string loginSession(int i,Action<string> launch){
 if(i<2||i>5||!Directory.Exists(home(i)))return "实例目录不可用";
 using(var gate=new Mutex(false,"Local\\CodexHubLaunch"+i)){
 try{if(!gate.WaitOne(0))return "该实例正在启动，请稍后再试。";}catch(AbandonedMutexException){}
 try{
 if(scan()[i]!=0)return "请先彻底退出"+title(i)+"，再点击换号。";
 var s=new ProcessStartInfo(cli(),"app-server --stdio"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=folder(i)};
 s.EnvironmentVariables["CODEX_HOME"]=home(i);
 s.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=data(i);
 using(var p=Process.Start(s)){
 p.ErrorDataReceived+=(a,b)=>{};p.BeginErrorReadLine();
 var js=new JavaScriptSerializer{MaxJsonLength=8388608};
 Action<object> send=x=>{p.StandardInput.WriteLine(js.Serialize(x));p.StandardInput.Flush();};
 string loginId=null;bool finished=false;
 try{
 send(new{id=1,method="initialize",@params=new{clientInfo=new{name="local_manager",version="3"}}});
 var until=DateTime.UtcNow.AddMinutes(8);
 while(!cancelSign&&DateTime.UtcNow<until){
 var task=p.StandardOutput.ReadLineAsync();
 while(!task.Wait(250)&&!cancelSign&&DateTime.UtcNow<until){}
 if(!task.IsCompleted||cancelSign)break;
 if(task.Result==null)return "登录服务已结束，请重试。";
 var msg=js.Deserialize<Dictionary<string,object>>(task.Result);
 string id=val(msg,"id");var res=sub(msg,"result");
 if(id=="1"&&res!=null){
 send(new{method="initialized",@params=new{}});
 send(new{id=2,method="account/login/start",@params=new{type="chatgpt",useHostedLoginSuccessPage=false}});
 }else if(id=="2"&&res!=null){
 loginId=val(res,"loginId");string url=val(res,"authUrl");
 if(loginId==""||!validLoginUrl(url))return "登录链接不符合官方本机回调格式，已停止。";
 try{launch(url);}catch(IOException){return "请先关闭上一次换号打开的专用浏览器窗口，再重试。";}
 }else if(val(msg,"method")=="account/login/completed"){
 var reply=sub(msg,"params");
 if(loginId==null||val(reply,"loginId")!=loginId)continue;
 finished=true;return val(reply,"success").ToLowerInvariant()=="true"?"":"登录未完成，请重新选择账号。";
 }else if(msg.ContainsKey("error"))return "官方登录请求未成功，请检查网络或其他正在进行的登录。";
 }
 return cancelSign?"已取消":"登录超时，请重试。";
 }finally{
 try{if(!finished&&!string.IsNullOrEmpty(loginId))send(new{id=3,method="account/login/cancel",@params=new{loginId=loginId}});}catch{}
 try{p.StandardInput.Close();if(!p.WaitForExit(2000))p.Kill();}catch{}
 }
 }
 }finally{gate.ReleaseMutex();}
 }}
 DialogResult prompt(string message,string heading="叠窗 PaneDeck",bool confirm=false){
 using(var ownerWindow=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,TopMost=true,FormBorderStyle=FormBorderStyle.None,Opacity=0,Size=new Size(1,1),Location=new Point(Left+Width/2,Top+Height/2)}){
 ownerWindow.Show(this);
 try{return MessageBox.Show(ownerWindow,message,heading,confirm?MessageBoxButtons.YesNo:MessageBoxButtons.OK,MessageBoxIcon.Information,confirm?MessageBoxDefaultButton.Button2:MessageBoxDefaultButton.Button1);}
 finally{ownerWindow.Close();}
 }}
 void switchAccount(int i){
 if(signing!=0){if(signing==i)cancelSign=true;return;}
 if(busy||i<2||i>5)return;
 var browser=browserFile();
 if(browser==null){MessageBox.Show("未找到 Chrome 或 Edge。");return;}
 if(scan()[i]!=0){prompt("请先保存工作，在对应卡片上点右键，选择“彻底退出”，然后点击“换号”。","切换账号");return;}
 if(prompt("将在独立隐私窗口打开官方登录页。请选择“使用 Google 继续”，输入你要使用的邮箱。登录成功后将替换"+title(i)+"的登录状态，并打开该实例。其他实例不会跟着切换。\n\n是否继续？","切换"+title(i)+"账号",true)!=DialogResult.Yes)return;
 signing=i;cancelSign=false;refresh.Enabled=false;
 cards[i].change.Text="取消";meta.Text=title(i)+" 正在登录，请在隐私窗口完成，或点击取消";
 ThreadPool.QueueUserWorkItem(o=>{
 string error;
 try{prepare(i);error=loginSession(i,url=>startPrivate(browser,url,i));}catch{error="无法启动独立登录，请检查客户端及浏览器。";}
 // The default handler may already be in front before the new instance starts.
 if(error=="")try{
 var front=GetForegroundWindow();int pid;GetWindowThreadProcessId(front,out pid);
 uint input=inputStamp();
 if(pid>0&&scan()[1]==pid&&window(pid)==front&&GetForegroundWindow()==front&&inputStamp()==input)
 ShowWindowAsync(front,7);
 }catch{}
 post(()=>{signing=0;cards[i].change.Text="换号";refresh.Enabled=pending==0;
 meta.Text=title(i)+(error==""?" 登录完成，请关闭隐私窗口":" "+error);
 if(error==""){if(pending==0)query();else next=DateTime.MinValue;choose(i,true,true);}
 else if(error!="已取消")prompt(error,title(i));});
 });}
 void exitCard(int i){
 if(busy||signing==i)return;
 if(scan()[i]<=0){prompt("该实例未在运行，或无法唯一识别。");return;}
 Process.Start(Application.ExecutablePath,"stop "+i);}
 void installCardMenu(Card c,int i){
 var m=darkMenu();
 var native=m.Items.Add("原生输入模式",null,(s,e)=>{
 if(busy)return;nativeInput=!nativeInput;prefs.NativeInput=nativeInput;savePrefs();
 if(i==selected&&valid()){link();arrange(true);focusContent();}else choose(i,true);
 }) as ToolStripMenuItem;
 m.Opening+=(s,e)=>native.Checked=nativeInput;
 m.Items.Add("修改实例备注…",null,(s,e)=>editAlias(i));
 m.Items.Add("在管理器中显示",null,(s,e)=>choose(i,true));
 m.Items.Add("恢复输入焦点",null,(s,e)=>{if(i==selected&&pane.Embedded)post(()=>returnInput(true));else choose(i,true);});
 m.Items.Add("独立打开",null,(s,e)=>choose(i,false));
 if(i>1)m.Items.Add("换号（独立隐私窗口）",null,(s,e)=>switchAccount(i));
 if(i>1)m.Items.Add("测试提问通知",null,(s,e)=>{if(cards[i].state>0)Question.ShowFor(i,cards[i].state,()=>openNotice(i));});
 if(i>1)m.Items.Add("测试完成通知",null,(s,e)=>previewNotice(i));

 m.Items.Add(new ToolStripSeparator());m.Items.Add("彻底退出"+title(i),null,(s,e)=>exitCard(i));
 c.ContextMenuStrip=m;
 if(i>1){
 var btn=c.change=button(c,"换号");btn.Font=face(12,true);btn.ForeColor=ink;
 btn.Anchor=AnchorStyles.Right|AnchorStyles.Top;btn.SetBounds(c.Width-60,70,46,24);btn.Click+=(s,e)=>switchAccount(i);
 tips.SetToolTip(btn,"独立隐私窗口登录其他账号。若实例运行中，请先右键退出。");}
 }


 readonly IntPtr[] separate=new IntPtr[6];
 readonly int[] separatePid=new int[6];
 bool canJoin(){
 return docked==IntPtr.Zero&&matches(separate[selected],separatePid[selected]);}
 void showSeparate(IntPtr h,int pid){
 separate[selected]=h;separatePid[selected]=pid;
 empty.Text=title(selected)+" 已独立显示";
 meta.Text=empty.Text;details();}
 void refreshJoin(){
 bool back=canJoin();
 detach.Text=docked!=IntPtr.Zero?"独立显示":back?"重新嵌入":"独立打开";
 join.Text=back?"重新嵌入"+title(selected):"打开选中实例";
 if(docked==IntPtr.Zero&&!back&&separate[selected]!=IntPtr.Zero){
 separate[selected]=IntPtr.Zero;
 empty.Text="原窗口已关闭，请重新打开实例";meta.Text=empty.Text;}}
 void joinSelected(bool toolbar){
 if(busy||closing||quitting||background||signing==selected)return;
 if(docked==IntPtr.Zero&&separate[selected]!=IntPtr.Zero){
 var h=separate[selected];int pid=separatePid[selected];
 if(!matches(h,pid)){refreshJoin();return;}
 if(!readyWindow(selected,pid,h))empty.Text="窗口暂不可用，请关闭该实例的弹窗或显示窗口后重试";
 return;}
 choose(selected,!toolbar);}
 void details(){
 repair.Enabled=bottom.Enabled=valid();
 var a=cards[selected].info;
 string note=resets(a);if(a.note!=""&&a.bars.Count>0)note=a.note+"    "+note;
 detail.Text=alias(selected)+"    "+subscription(a,DateTime.UtcNow)+"    "+(note==""?a.note:note)+(a.time==default(DateTime)?"":"    ·    更新于 "+a.time.ToString("HH:mm"));
 tips.SetToolTip(detail,detail.Text);quitButton.Text=selected==1?"退出原版":"退出实例 "+selected;refreshJoin();
 join.Visible=docked==IntPtr.Zero&&!busy;empty.Visible=docked==IntPtr.Zero;
 }
 void post(Action act){if(!closing)try{BeginInvoke(act);}catch(InvalidOperationException){}}
 void update(){
 if(checking||closing)return;checking=true;
 ThreadPool.QueueUserWorkItem(o=>{int[] ids;try{ids=scan();}catch{ids=Enumerable.Repeat(-1,6).ToArray();}
 post(()=>{checking=false;for(int i=1;i<=5;i++){var card=cards[i];if(card.state!=ids[i]){card.state=ids[i];card.Invalidate();}}collect(ids);refreshJoin();});});}
 void query(){
 if(pending!=0||closing||signing!=0)return;
 pending=5;refresh.Enabled=false;refresh.Text="刷新中…";next=DateTime.Now.AddMinutes(prefs.Refresh);
 try{meta.Text="Codex "+resolve(true).version+"    ·    每 "+prefs.Refresh+" 分钟刷新额度";}catch{meta.Text="未找到客户端，请在更新后刷新";}
 for(int j=1;j<=5;j++){int i=j;
 ThreadPool.QueueUserWorkItem(o=>{var a=readProfile(i);post(()=>{
 cards[i].info=a;cards[i].Invalidate();
 tips.SetToolTip(cards[i],tipText(a));
 if(--pending==0){refresh.Enabled=signing==0;refresh.Text="刷新额度";}details();});});}}
 [StructLayout(LayoutKind.Sequential)]struct Rect{public int l,t,r,b;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 IntPtr docked;int owner;Rect saved;bool maximized;Rectangle last;DateTime settle;
 // Login can activate the system's default Codex handler after the target opens.
 // Observe only file metadata. Never read or relay login URLs or credentials.
 [StructLayout(LayoutKind.Sequential)]struct LastInput{public uint size,time;}
 [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput info);
 static uint inputStamp(){
 var v=new LastInput{size=8};return GetLastInputInfo(ref v)?v.time:0;}
 static long loginStamp(int i){
 try{var f=new FileInfo(Path.Combine(home(i),"auth.json"));return f.Exists?f.LastWriteTimeUtc.Ticks:0;}
 catch{return -1;}}
 long stamp;DateTime guardUntil,nextCheck;uint inputAtLogin;bool verifying;
 void armLogin(){
 guardUntil=DateTime.UtcNow.AddSeconds(10);inputAtLogin=inputStamp();}
 static bool shouldRestore(int slot,int target,int original,int front,bool active,bool unchanged){
 return active&&unchanged&&slot>=2&&slot<=5&&target>0&&original>0&&target!=original&&front==original;}
 void checkLogin(){
 if(selected<2||signing!=0)return;
 var now=DateTime.UtcNow;
 if(now>=nextCheck){
 nextCheck=now.AddMilliseconds(400);
 long current=loginStamp(selected);
 if(current>=0){
 if(current>0&&stamp>=0&&current!=stamp)armLogin();
 stamp=current;}}
 if(now>=guardUntil||verifying)return;
 var front=GetForegroundWindow();
 if(front==IntPtr.Zero||front==docked||front==Handle)return;
 int pid;GetWindowThreadProcessId(front,out pid);
 if(pid<=0||pid==owner)return;
 var name=new StringBuilder(96);GetClassName(front,name,96);
 if(!mainClass(name.ToString()))return;
 uint beforeScan=inputStamp();
 if(beforeScan!=inputAtLogin){guardUntil=DateTime.MinValue;return;}
 int slot=selected,target=owner;var deadline=guardUntil;
 verifying=true;
 ThreadPool.QueueUserWorkItem(o=>{
 int[] ids=null;try{ids=scan();}catch{}
 post(()=>{
 verifying=false;
 if(ids==null||selected!=slot||target!=owner||ids[slot]!=owner||deadline!=guardUntil||
 busy||closing||signing!=0||WindowState==FormWindowState.Minimized||!valid()||
 !IsWindowVisible(docked)||IsIconic(docked)||IsZoomed(docked)||GetForegroundWindow()!=front)return;
 int actual;GetWindowThreadProcessId(front,out actual);
 if(!shouldRestore(slot,target,ids[1],actual,DateTime.UtcNow<deadline,inputStamp()==beforeScan))return;
 guardUntil=DateTime.MinValue;
 ShowWindowAsync(front,7);
 BringToFront();arrange(true);focusContent();
 });});
 }
 bool valid(){
 if(docked==IntPtr.Zero||!IsWindow(docked))return false;
 int p;GetWindowThreadProcessId(docked,out p);return p==owner;}
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]
 static extern IntPtr SetOwner64(IntPtr h,int key,IntPtr value);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)]
 static extern IntPtr SetOwner32(IntPtr h,int key,IntPtr value);
 static void setOwner(IntPtr h,IntPtr value){
 if(IntPtr.Size==8)SetOwner64(h,-8,value);else SetOwner32(h,-8,value);}
 // Shared native hosting primitive. Never reparent an owned window or change
 // its DPI mode. A failed attach must be reverted before the host may close.
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr h,IntPtr parent);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetLong(IntPtr h,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] static extern int SetLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
 [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr h);
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetFocus();
 [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 class NativePane {
 Panel cover;
 void placeCover(Control panel){
 if(cover==null)return;
 int dpi=(int)GetDpiForWindow(h);
 // Electron keeps its own draggable caption after reparenting.
 // Receive pointer input here, leaving only navigation and menus exposed.
 int w=panel.ClientSize.Width,height=(36*dpi+48)/96;
 cover.SetBounds(0,0,w,height);
 var mask=new Region(new Rectangle(0,0,w,height));
 foreach(var hole in new[]{new Rectangle(7,5,28,26),new Rectangle(41,5,27,26),new Rectangle(76,5,27,26),new Rectangle(110,5,193,26)}){
 mask.Exclude(Rectangle.FromLTRB((hole.Left*dpi+48)/96,(hole.Top*dpi+48)/96,(hole.Right*dpi+48)/96,(hole.Bottom*dpi+48)/96));}
 cover.Region=mask;
 PinCaption();
 }
 public void PinCaption(){
 if(cover!=null&&GetWindow(cover.Handle,0)!=cover.Handle)
 SetWindowPos(cover.Handle,IntPtr.Zero,0,0,0,0,0x13);
 }
 const int child=0x40000000,trim=unchecked((int)0x80cf0000);
 const int decorations=0x00040381;
 public IntPtr h;int pid,style,ex;Rect old;IntPtr parent;
 public bool Active{get{return h!=IntPtr.Zero;}}
 public bool Same{get{int p;return Active&&IsWindow(h)&&GetWindowThreadProcessId(h,out p)!=0&&p==pid;}}
 public bool Embedded{get{return Same&&GetAncestor(h,1)==parent&&IsChild(parent,h)&&(GetLong(h,-16)&(child|trim))==child;}}
 // Preserve the original desktop style and bounds across client frame changes.
 public bool Repair(Control panel){
 if(!Same||panel.Handle!=parent||IsHungAppWindow(h))return false;
 if(Embedded)return true;
 bool local=GetAncestor(h,1)==parent||IsChild(parent,h);
 if(!local&&(GetAncestor(h,2)!=h||GetWindow(h,4)!=IntPtr.Zero||
 !AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(h),GetWindowDpiAwarenessContext(parent))))return false;
 int current=GetLong(h,-16);
 if(current==0||!Same)return false;
 SetLong(h,-16,(current&~trim)|child|0x06000000);
 if(!IsChild(parent,h))SetParent(h,parent);
 if(!Embedded)return false;
 SetLong(h,-20,GetLong(h,-20)&~decorations);
 bool ok=SetWindowPos(h,IntPtr.Zero,0,0,panel.ClientSize.Width,panel.ClientSize.Height,0x434);
 placeCover(panel);return ok&&Embedded;
 }
 public bool Fits(Control panel){
 Rect r;var b=panel.RectangleToScreen(panel.ClientRectangle);
 return Embedded&&GetWindowRect(h,out r)&&Math.Abs(r.l-b.Left)<=2&&Math.Abs(r.t-b.Top)<=2&&Math.Abs(r.r-b.Right)<=2&&Math.Abs(r.b-b.Bottom)<=2;}
 public bool Fit(Control panel){
 if(!Embedded||panel.Width<100||panel.Height<100)return false;
 bool ok=SetWindowPos(h,IntPtr.Zero,0,0,panel.ClientSize.Width,panel.ClientSize.Height,0x414);
 placeCover(panel);return ok;}
 public bool Attach(IntPtr w,int expected,Control panel){
 int p;
 if(Active||w==IntPtr.Zero||GetWindowThreadProcessId(w,out p)==0||p!=expected||expected<=0||
 GetWindow(w,4)!=IntPtr.Zero||GetAncestor(w,2)!=w||IsIconic(w)||IsZoomed(w)||IsHungAppWindow(w)||!IsWindowEnabled(w)||!IsWindowVisible(w)||
 !AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(w),GetWindowDpiAwarenessContext(panel.Handle))||!GetWindowRect(w,out old))return false;
 style=GetLong(w,-16);ex=GetLong(w,-20);
 if((style&child)!=0)return false;
 h=w;pid=p;parent=panel.Handle;
 bool ok=false;
 try{
 SetLong(w,-16,(style&~trim)|child|0x06000000);
 if((GetLong(w,-16)&child)==0)return false;
 SetParent(w,parent);
 if(GetAncestor(w,1)!=parent)return false;
 SetLong(w,-20,ex&~decorations);
 ok=Embedded&&SetWindowPos(w,IntPtr.Zero,0,0,panel.ClientSize.Width,panel.ClientSize.Height,0x430);
 if(ok){
 cover=new Panel{BackColor=hex(0x0d0d0d),TabStop=false};
 panel.Controls.Add(cover);placeCover(panel);}
 return ok;
 }finally{if(!ok)Detach();}
 }
 public bool Detach(){
 if(cover!=null){cover.Dispose();cover=null;}
 if(!Same){h=IntPtr.Zero;return true;}
 if(GetAncestor(h,1)==parent)SetParent(h,IntPtr.Zero);
 if(GetAncestor(h,1)==parent)return false;
 SetLong(h,-16,(style&~0x10000000)|(GetLong(h,-16)&0x10000000));SetLong(h,-20,ex);
 SetWindowPos(h,IntPtr.Zero,old.l,old.t,old.r-old.l,old.b-old.t,0x434);
 if(GetAncestor(h,2)!=h||(GetLong(h,-16)&(child|trim))!=(style&(child|trim)))return false;
 h=IntPtr.Zero;return true;}
 }

 readonly NativePane pane=new NativePane();
 DateTime lostAt;string lostReason;
 void dockEvent(string reason){
 try{
 string path=Path.Combine(root,"PaneDeck-window.log");
 string line=DateTime.Now.ToString("s")+" slot="+selected+" "+reason+Environment.NewLine;
 if(File.Exists(path)&&new FileInfo(path).Length>65536)File.WriteAllText(path,line);
 else File.AppendAllText(path,line);
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 // Only accept a unique, unowned replacement main window from this same process.
 IntPtr replacement(){
 IntPtr result=IntPtr.Zero;int count=0;
 EnumWindows(delegate(IntPtr w,IntPtr l){
 int id;GetWindowThreadProcessId(w,out id);
 if(id!=owner||w==docked||GetWindow(w,4)!=IntPtr.Zero||!IsWindowVisible(w)||IsIconic(w)||IsZoomed(w)||!IsWindowEnabled(w)||GetWindowTextLength(w)==0)return true;
 Rect r;var cls=new StringBuilder(96);GetClassName(w,cls,96);
 if(mainClass(cls.ToString())&&GetWindowRect(w,out r)&&r.r-r.l>=640&&r.b-r.t>=420){count++;result=w;}
 return true;},IntPtr.Zero);
 return count==1?result:IntPtr.Zero;
 }
 // Restore only on a transition. Never poll keys or redirect composition messages.
 bool inClient(IntPtr focus){return focus!=IntPtr.Zero&&(focus==docked||IsChild(docked,focus));}
 void returnInput(bool reset=false){
 if(closing||busy||background||quitting||!valid()||signing!=0||!pane.Embedded||!IsWindowVisible(docked)||!IsWindowEnabled(docked)||IsHungAppWindow(docked))return;
 var host=GetAncestor(stage.Handle,2);
 if(host==IntPtr.Zero||GetForegroundWindow()!=host||!IsWindowEnabled(host)||IsIconic(host))return;
 var f=GetFocus();
 if(inClient(f)&&!reset)return;
 if(f!=IntPtr.Zero&&GetAncestor(f,2)!=host)return;
 if(reset&&inClient(f))SetFocus(stage.Handle);
 if(GetForegroundWindow()==host&&pane.Embedded)SetFocus(docked);
 }
 void afterInputTransition(){
 var expected=docked;int pid=owner;
 if(expected==IntPtr.Zero||closing)return;
 post(()=>{if(docked!=expected||owner!=pid||closing||busy||background||quitting||signing!=0||
 !Visible||!valid()||!IsWindowVisible(expected)||IsHungAppWindow(expected)||!Enabled||
 Control.MouseButtons!=MouseButtons.None||ContextMenuStripActive())return;
 if(framed&&linked==expected&&GetWindow(expected,4)==Handle&&GetForegroundWindow()==Handle&&valid()&&IsWindowEnabled(Handle)&&IsWindowEnabled(docked)&&!IsIconic(docked)&&WindowState!=FormWindowState.Minimized)SetForegroundWindow(docked);
 else returnInput();});
 }
 bool maintainPane(){
 if(pane.Embedded&&(GetLong(docked,-16)&0x10000000)!=0){
 if(lostReason!=null){dockEvent("recovered");lostReason=null;returnInput();}
 return true;}
 var now=DateTime.UtcNow;
 string reason=!pane.Same?"destroyed":!pane.Embedded?"frame":"hidden";
 if(lostReason==null)lostAt=now;
 if(lostReason!=reason){
 lostReason=reason;dockEvent(reason+(pane.Same?" style="+GetLong(docked,-16).ToString("X8")+" child="+IsChild(stage.Handle,docked):""));}
 if(reason=="frame"&&pane.Repair(stage)&&(GetLong(docked,-16)&0x10000000)!=0){
 returnInput();dockEvent("frame repaired focus="+inClient(GetFocus()));lostReason=null;return true;}
 double elapsed=(now-lostAt).TotalMilliseconds;
 if(elapsed>=480&&reason=="destroyed"){
 var next=replacement();Rect bounds;
 if(next!=IntPtr.Zero&&GetWindowRect(next,out bounds)&&pane.Detach()){
 docked=next;saved=bounds;maximized=false;last=Rectangle.Empty;
 dockEvent("replacement");link();details();returnInput();return false;}}
 if(elapsed>=5000){dockEvent("timeout "+reason);release(false);}
 return false;
 }
 static bool foreground(IntPtr h){return h!=IntPtr.Zero&&GetForegroundWindow()==GetAncestor(h,2);}
 void focusContent(){
 if(!valid())return;
 if(background)return;
 if(!pane.Embedded){if(WindowState==FormWindowState.Minimized)ShowWindow(Handle,9);SetForegroundWindow(docked);return;}
 if(WindowState==FormWindowState.Minimized)ShowWindow(Handle,9);
 SetForegroundWindow(Handle);
 returnInput();afterInputTransition();}
 IntPtr linked;
 // Keep Chromium as its own native focus root. The owner moves it with the deck.
 [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr hwnd,IntPtr region,bool repaint);
 [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr hwnd,IntPtr region);
 [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr region);
 [DllImport("dwmapi.dll")]static extern int DwmFlush();
 static bool maskWindow(IntPtr w,IntPtr region){
 if(region==IntPtr.Zero)return false;
 if(SetWindowRgn(w,region,true)!=0)return true;
 DeleteObject(region);return false;}
 static void reveal(IntPtr w){SetWindowRgn(w,IntPtr.Zero,true);}
 bool nativeInput=prefs.NativeInput,framed;int savedStyle;IntPtr priorRegion;
 const int edges=0x00CF0000;
 bool cutFrame(Rectangle r){
 int d=(int)GetDpiForWindow(docked);
 using(var shape=new Region(new Rectangle(0,0,r.Width,r.Height)))
 using(var g=stage.CreateGraphics()){
 shape.Exclude(new Rectangle(0,0,r.Width,(36*d+48)/96));
 foreach(var a in new[]{new Rectangle(7,5,28,26),new Rectangle(41,5,27,26),new Rectangle(76,5,27,26),new Rectangle(110,5,193,26)})
 shape.Union(Rectangle.FromLTRB((a.Left*d+48)/96,(a.Top*d+48)/96,(a.Right*d+48)/96,(a.Bottom*d+48)/96));
 return maskWindow(docked,shape.GetHrgn(g));}}
 bool alignNative(){
 var r=stage.RectangleToScreen(stage.ClientRectangle);
 if(!framed||!valid()||WindowState==FormWindowState.Minimized||r.Width<300||r.Height<100||IsIconic(docked))return false;
 int style=GetLong(docked,-16);
 bool frame=(style&edges)!=0;
 if(frame)SetLong(docked,-16,style&~edges);
 Rect b;bool moved=!GetWindowRect(docked,out b)||b.l!=r.Left||b.t!=r.Top||b.r!=r.Right||b.b!=r.Bottom;
 if(frame||moved||last!=r){
 if(!SetWindowPos(docked,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,(uint)(frame?0x434:0x414)))return false;
 if(frame||last.Size!=r.Size){
 if(last==Rectangle.Empty)DwmFlush();
 if(!cutFrame(r))return false;}
 last=r;}
 return true;}
 void clearNative(){
 if(!framed)return;
 framed=false;
 if(valid()){
 SetLong(docked,-16,(GetLong(docked,-16)&~edges)|(savedStyle&edges));
 SetWindowPos(docked,IntPtr.Zero,0,0,0,0,0x237);
 if(priorRegion==IntPtr.Zero)reveal(docked);else{if(!maskWindow(docked,priorRegion))reveal(docked);priorRegion=IntPtr.Zero;}}
 if(priorRegion!=IntPtr.Zero){DeleteObject(priorRegion);priorRegion=IntPtr.Zero;}
 last=Rectangle.Empty;}
 bool mountNative(){
 if(GetAncestor(docked,2)!=docked||GetWindow(docked,4)!=IntPtr.Zero||IsHungAppWindow(docked)||!IsWindowEnabled(docked))return false;
 savedStyle=GetLong(docked,-16);
 if((savedStyle&0x40000000)!=0)return false;
 priorRegion=CreateRectRgn(0,0,0,0);
 if(GetWindowRgn(docked,priorRegion)==0){DeleteObject(priorRegion);priorRegion=IntPtr.Zero;}
 setOwner(docked,Handle);framed=true;last=Rectangle.Empty;
 if(GetWindow(docked,4)==Handle&&alignNative()){linked=docked;return true;}
 clearNative();if(GetWindow(docked,4)==Handle)setOwner(docked,IntPtr.Zero);return false;}
 void park(){
 if(!valid()||IsHungAppWindow(docked))return;
 var h=docked;
 if(framed){
 ShowWindow(h,0);
 if(!release(false)){ShowWindow(h,8);return;}
 SetWindowPos(h,IntPtr.Zero,saved.l,saved.t,saved.r-saved.l,saved.b-saved.t,0x414);
 ShowWindow(h,7);
 }else{if(release(false))ShowWindow(h,7);}}
 bool readyWindow(int i,int pid,IntPtr h){
 int actual;
 if(pid<=0||h==IntPtr.Zero||GetWindowThreadProcessId(h,out actual)==0||actual!=pid||
 GetAncestor(h,2)!=h||GetWindow(h,4)!=IntPtr.Zero||!IsWindowVisible(h)||IsHungAppWindow(h)||!IsWindowEnabled(h))return false;
 bool zoom=IsZoomed(h);
 IntPtr original=CreateRectRgn(0,0,0,0);
 if(GetWindowRgn(h,original)==0){DeleteObject(original);original=IntPtr.Zero;}
 bool blank=maskWindow(h,CreateRectRgn(0,0,0,0));
 try{
 if(IsIconic(h)||zoom)ShowWindow(h,9);
 if(IsZoomed(h)){zoom=true;ShowWindow(h,9);}
 if(IsIconic(h)||!GetWindowRect(h,out saved))return false;
 separate[i]=IntPtr.Zero;docked=h;owner=pid;maximized=zoom;wasMin=false;settle=DateTime.UtcNow.AddSeconds(12);
 link();
 if(framed){
 if(priorRegion!=IntPtr.Zero)DeleteObject(priorRegion);
 priorRegion=original;original=IntPtr.Zero;blank=false;}
 arrange(true);focusContent();details();return true;
 }finally{
 if(blank&&IsWindow(h)){if(original==IntPtr.Zero)reveal(h);else{if(!maskWindow(h,original))reveal(h);original=IntPtr.Zero;}}
 if(original!=IntPtr.Zero)DeleteObject(original);}}

 bool unlink(){
 resetSurface();lostReason=null;clearNative();
 if(!pane.Detach()){meta.Text="暂时无法解除嵌入，请关闭客户端弹窗后重试";return false;}
 stopFollow();
 if(linked!=IntPtr.Zero&&matches(linked,owner)&&GetWindow(linked,4)==Handle)setOwner(linked,IntPtr.Zero);
 linked=IntPtr.Zero;return true;}
 void link(){
 if(!valid()||!unlink())return;track(docked,owner);
 if(nativeInput&&mountNative()){
 meta.Text=title(selected)+"   ·   原生输入模式";
 startFollow();position();return;}
 if(pane.Attach(docked,owner,stage)){
 meta.Text=title(selected)+"   ·   单窗口模式";
 startFollow();position();return;}
 if(pane.Active){meta.Text="请点击独立显示恢复窗口";return;}
 meta.Text=title(selected)+"   ·   嵌入不可用，已切换到窗口联动";
 if(GetWindow(docked,4)==IntPtr.Zero)setOwner(docked,Handle);
 if(GetWindow(docked,4)==Handle)linked=docked;
 startFollow();position();}
 // Watch only the attached profile. Match the header for a composer turn,
 // never the text of a message. Ignore background runs and replayed events.
 System.Threading.Timer watcher;DateTime sentAt=DateTime.UtcNow,scrollDue;
 IntPtr scrollTarget;
 static readonly Regex submitted=new Regex(@"^\{""timestamp"":""([^""]{24})"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""task_started"",""turn_attribution"":\{[^}]{0,220}""turn_trigger"":""composer""");
 static DateTime recentSend(string path,DateTime after,DateTime now){
 using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
 f.Position=Math.Max(0,f.Length-65536);
 using(var r=new StreamReader(f,Encoding.UTF8)){
 string line;while((line=r.ReadLine())!=null){
 var m=submitted.Match(line);DateTime t;
 if(m.Success&&DateTime.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t)
 &&t>after&&t>=now.AddSeconds(-2)&&t<=now.AddMilliseconds(300))return t;
 }}}
 return DateTime.MinValue;}
 void stopFollow(){
 scrollTarget=IntPtr.Zero;
 if(watcher!=null){watcher.Dispose();watcher=null;}}
 void startFollow(){
 stopFollow();sentAt=DateTime.UtcNow;
 if(!follow||!valid())return;
 try{
 var dir=Path.Combine(home(selected),"sessions");
 if(!Directory.Exists(dir))return;
 var target=docked;var lengths=new Dictionary<string,long>();
 string[] files=new string[0];DateTime nextList=DateTime.MinValue;
 int reading=0;
 System.Threading.Timer w=null;
 w=watcher=new System.Threading.Timer(s=>{
 if(!foreground(target)||watcher!=w||Interlocked.Exchange(ref reading,1)!=0)return;
 try{
 var now=DateTime.UtcNow;
 if(now>=nextList){
 files=new DirectoryInfo(dir).EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(32).Select(x=>x.FullName).ToArray();
 nextList=now.AddMilliseconds(1250);}
 foreach(var path in files){
 if(watcher!=w)break;
 try{
 long length,old;
 using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))length=file.Length;
 if(lengths.TryGetValue(path,out old)&&old==length)continue;
 lengths[path]=length;
 var t=recentSend(path,now.AddSeconds(-2),now);
 if(t==DateTime.MinValue)continue;
 post(()=>{if(watcher!=w||!valid()||t<=sentAt||!foreground(target))return;
 sentAt=t;scrollTarget=target;scrollDue=DateTime.UtcNow.AddMilliseconds(180);});
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }}catch(IOException){}catch(UnauthorizedAccessException){}finally{Interlocked.Exchange(ref reading,0);}
 },null,150,360);
 }catch{stopFollow();}}
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);
 [DllImport("user32.dll")]static extern short GetKeyState(int key);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 void scrollChat(bool manual){
 if(!valid()||IsIconic(docked)||!IsWindowVisible(docked)||WindowState==FormWindowState.Minimized)return;
 if(manual){arrange(true);focusContent();}
 if(!foreground(docked)||GetKeyState(17)<0||GetKeyState(16)<0||GetKeyState(1)<0)return;
 Rect r;if(!GetWindowRect(docked,out r))return;
 var pt=new Point(r.l+(r.r-r.l)*56/100,r.t+(r.b-r.t)*45/100);
 var h=WindowFromPoint(pt);int pid;GetWindowThreadProcessId(h,out pid);
 if(pid!=owner||(h!=docked&&!IsChild(docked,h)))return;
 var name=new StringBuilder(96);GetClassName(h,name,96);
 if(h!=docked&&!name.ToString().StartsWith("Chrome_"))return;
 PostMessage(h,0x20A,new IntPtr((manual?-3600:-720)<<16),new IntPtr((pt.Y<<16)|(pt.X&65535)));}
 bool release(bool focus){
 if(!unlink())return false;
 guardUntil=DateTime.MinValue;
 if(valid()){
 if(!IsIconic(docked)&&!IsZoomed(docked)&&IsWindowVisible(docked)){
 SetWindowPos(docked,IntPtr.Zero,saved.l,saved.t,saved.r-saved.l,saved.b-saved.t,0x414);
 if(maximized)ShowWindowAsync(docked,3);}
 if(focus)SetForegroundWindow(docked);}
 docked=IntPtr.Zero;last=Rectangle.Empty;empty.Text="选择一个账号，打开 Codex 工作区";details();return true;}
 void arrange(bool raise){
 if(framed){alignNative();return;}
 if(pane.Active){
 if(WindowState!=FormWindowState.Minimized&&pane.Embedded&&!pane.Fits(stage))pane.Fit(stage);
 return;}
 if(!valid()||WindowState==FormWindowState.Minimized||IsIconic(docked)||!IsWindowVisible(docked)||IsZoomed(docked))return;
 var r=stage.RectangleToScreen(stage.ClientRectangle);
 if(r.Width<500||r.Height<300)return;
 Rect box;bool mismatch=GetWindowRect(docked,out box)&&(Math.Abs(box.l-r.X)>2||Math.Abs(box.t-r.Y)>2||Math.Abs(box.r-box.l-r.Width)>2||Math.Abs(box.b-box.t-r.Height)>2);
 if(raise||r!=last||(mismatch&&(linked!=IntPtr.Zero||DateTime.UtcNow<settle))){last=r;SetWindowPos(docked,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,(uint)(0x410|(raise?0:4)));}
 }
 // Windows groups packaged toasts by application. The Electron process that
 // received the click logs an open event even if Windows focused the base app.
 const string clickMarker=" info [notifications-service] [desktop-notifications] emit action actionId=none actionType=open notificationId=";
 static bool questionClick(string line){
 const string prefix="async-question-";
 int pos=24+clickMarker.Length;
 return line.Length>pos+prefix.Length&&String.CompareOrdinal(line,pos,prefix,0,prefix.Length)==0;
 }
 static DateTime clickTime(string line){
 if(line.Length<24+clickMarker.Length||String.CompareOrdinal(line,24,clickMarker,0,clickMarker.Length)!=0)return DateTime.MinValue;
 int pos=24+clickMarker.Length;
 if((line.Length<=pos+5||String.CompareOrdinal(line,pos,"turn-",0,5)!=0)&&!questionClick(line))return DateTime.MinValue;
 DateTime t;
 return DateTime.TryParseExact(line.Substring(0,24),"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t)?t:DateTime.MinValue;
 }
 static string logRoot(){return Path.Combine(user,@"AppData\Local\Packages",family,@"LocalCache\Local\Codex\Logs");}
 static bool frontOf(int pid){int current;GetWindowThreadProcessId(GetForegroundWindow(),out current);return current==pid;}
 class Completion:Form {
 static Completion[] visible=new Completion[6];
 readonly System.Windows.Forms.Timer life=new System.Windows.Forms.Timer{Interval=9500};
 protected override bool ShowWithoutActivation{get{return true;}}
 public static bool ShowFor(int slot,Action openTarget){
 if(visible[slot]!=null)visible[slot].Close();
 var toast=new Completion(slot,openTarget);visible[slot]=toast;toast.Show();
 if(prefs.Sound)System.Media.SystemSounds.Asterisk.Play();
 return toast.Visible&&IsWindowVisible(toast.Handle)&&Screen.AllScreens.Any(s=>s.WorkingArea.Contains(toast.Bounds));}
 Completion(int slot,Action openTarget){
 life.Interval=prefs.Seconds*1000;
 Text="叠窗 · "+title(slot)+" 回答已完成";AccessibleName=Text;
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
 StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
 BackColor=colors[slot];ClientSize=new Size(338,92);
 var bounds=Screen.PrimaryScreen.WorkingArea;
 int bottom=bounds.Bottom-16;
 while(visible.Any(x=>x!=null&&x.Bottom==bottom))bottom-=Height+7;
 Location=new Point(bounds.Right-Width-16,bottom-Height);
 var body=new Panel{Bounds=new Rectangle(5,1,332,90),BackColor=canvas,Cursor=Cursors.Hand};
 Controls.Add(body);
 var heading=new Label{Text="叠窗 PaneDeck   /   "+title(slot),ForeColor=colors[slot],Font=face(14,true),Bounds=new Rectangle(16,13,240,24)};
 var message=new Label{Text="回答已完成，点击查看",ForeColor=ink,Font=face(17,true),Bounds=new Rectangle(16,45,290,32)};
 var dismiss=new Button{BackColor=canvas,Text="×",AccessibleName="关闭通知",Font=face(19),FlatStyle=FlatStyle.Flat,ForeColor=muted,Bounds=new Rectangle(291,5,34,34)};
 dismiss.FlatAppearance.BorderSize=0;dismiss.Click+=(s,e)=>Close();
 body.Controls.AddRange(new Control[]{heading,message,dismiss});
 EventHandler go=(s,e)=>{life.Stop();Hide();try{openTarget();}finally{Close();}};
 body.Click+=go;heading.Click+=go;message.Click+=go;
 life.Tick+=(s,e)=>Close();Shown+=(s,e)=>life.Start();
 FormClosed+=(s,e)=>{life.Dispose();visible[slot]=null;};
 }}
 // The packaged client may activate its default window after the card switch.
 // Only correct that specific window while the clicked instance is attached.
 static void followQuestion(int[] ids,int slot,IntPtr host){
 int target=ids[slot],original=ids[1];
 if(original<=0||target<=0||original==target||host==IntPtr.Zero)return;
 for(int k=0;k<18;k++){
 Thread.Sleep(85);
 IntPtr front=GetForegroundWindow();
 if(!matches(front,original)||!IsWindowVisible(front)||IsIconic(front)||!IsWindowEnabled(front))continue;
 if(!IsWindowVisible(host)||IsIconic(host)||GetWindow(front,4)!=IntPtr.Zero||window(original)!=front)continue;
 var h=window(target);
 if(h==IntPtr.Zero||!matches(h,target)||!IsWindowVisible(h)||IsIconic(h)||!IsWindowEnabled(h))continue;
 var rootWindow=GetAncestor(h,2);
 if(rootWindow!=host&&GetWindow(h,4)!=host)continue;
 if(GetForegroundWindow()!=front||IsHungAppWindow(h))continue;
 SetForegroundWindow(rootWindow);
 if(GetForegroundWindow()==front&&matches(front,original)&&IsWindowVisible(h)&&!IsIconic(h)){
 ShowWindowAsync(front,7);
 SetWindowPos(rootWindow,IntPtr.Zero,0,0,0,0,0x4013);
 SetForegroundWindow(rootWindow);}
 return;
 }}
 // A question belongs to the process that emitted it. Do not invoke the
 // packaged app activation handler when the user clicks this window.
 class Question:Form{
 static readonly Question[] openForms=new Question[6];
 readonly System.Windows.Forms.Timer lifetime=new System.Windows.Forms.Timer();
 protected override bool ShowWithoutActivation{get{return true;}}
 public static void ShowFor(int i,int pid,Action go){
 if(openForms[i]!=null)openForms[i].Close();
 var q=new Question(i,pid,go);openForms[i]=q;q.Show();
 }
 public static void Dismiss(int i){if(openForms[i]!=null)openForms[i].Close();}
 Question(int i,int pid,Action go){
 var accent=colors[i];
 Text="叠窗 · "+title(i)+" 有问题待回答";AccessibleName=Text;
 StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;
 BackColor=accent;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(382,140);
 var area=Screen.PrimaryScreen.WorkingArea;
 int y=area.Bottom-Height-10;
 while(openForms.Any(q=>q!=null&&q.Top==y))y-=Height+8;
 Location=new Point(area.Right-Width-10,Math.Max(area.Top,y));
 var content=new Panel{Bounds=new Rectangle(5,1,376,138),BackColor=canvas,Cursor=Cursors.Hand};
 Controls.Add(content);
 var badge=new Label{Text="叠窗   /   "+title(i),ForeColor=accent,Font=face(15,true),Bounds=new Rectangle(18,13,290,25)};
 var headline=new Label{Text="有问题需要你回答",ForeColor=ink,Font=face(20,true),Bounds=new Rectangle(17,47,325,34)};
 var action=new Button{Text="直接打开"+title(i)+"   →",AccessibleName="直接打开"+title(i),FlatStyle=FlatStyle.Flat,BackColor=accent,ForeColor=canvas,Cursor=Cursors.Hand,Font=face(14,true),Bounds=new Rectangle(18,89,178,35)};
 action.FlatAppearance.BorderSize=0;
 var dismiss=new Button{Text="×",AccessibleName="关闭提问提醒",FlatStyle=FlatStyle.Flat,ForeColor=muted,Font=face(19),Bounds=new Rectangle(333,6,35,34)};
 dismiss.FlatAppearance.BorderSize=0;
 dismiss.Click+=(a,b)=>Close();
 content.Controls.AddRange(new Control[]{badge,headline,action,dismiss});
 bool clicked=false;
 EventHandler click=(a,b)=>{
 if(clicked)return;clicked=true;lifetime.Stop();
 try{if(scan()[i]==pid)go();}catch(ManagementException){}catch(WaitHandleCannotBeOpenedException){}finally{Close();}};
 action.Click+=click;content.Click+=click;headline.Click+=click;badge.Click+=click;
 AcceptButton=action;CancelButton=dismiss;
 lifetime.Interval=Math.Max(10000,prefs.Seconds*1000);
 lifetime.Tick+=(a,b)=>Close();
 Shown+=(a,b)=>lifetime.Start();
 FormClosed+=(a,b)=>{lifetime.Dispose();openForms[i]=null;};
 }
 }

 class ClickReader {
 readonly DateTime[] displayed=new DateTime[6];
 readonly bool[] ask=new bool[6];
 public bool TakeQuestion(int i){bool v=ask[i];ask[i]=false;return v;}
 const string questionMarker=" info [desktop-notifications] show notification actionCount=0 kind=question notificationId=async-question-";
 void CheckQuestion(int i,string line,DateTime now){
 if(i<2||line.Length<=24+questionMarker.Length||String.CompareOrdinal(line,24,questionMarker,0,questionMarker.Length)!=0)return;
 DateTime t;
 if(DateTime.TryParseExact(line.Substring(0,24),"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t)
 &&t>started&&t>displayed[i]&&t>=now.AddSeconds(-5)&&t<=now.AddSeconds(1)){
 displayed[i]=t;ask[i]=true;}
 }

 readonly DateTime started=DateTime.UtcNow;
 // The native notification pipeline is silent when notifications-turn-mode
 // is off. Use activity end only as a hint. Require a matching task_complete
 // record in this instance, so opening a thread cannot trigger a popup.
 readonly string[] hints=new string[6];
 readonly DateTime[] hintTimes=new DateTime[6];
 static readonly Regex ended=new Regex(@" IAB_LIFECYCLE ended browser use session activity conversationId=([0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12})(?: |$)");
 static readonly Regex completed=new Regex(@"^\{""timestamp"":""([^""]{24})"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""task_complete""");
 static bool completedNear(int slot,string id,DateTime at){
 try{
 var sessions=Path.Combine(home(slot),"sessions");
 if(!Directory.Exists(sessions))return false;
 string path=Directory.EnumerateFiles(sessions,"rollout-*-"+id+".jsonl",SearchOption.AllDirectories).FirstOrDefault();
 if(path==null)return false;
 using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
 file.Position=Math.Max(0,file.Length-262144);
 using(var r=new StreamReader(file,Encoding.UTF8)){
 string line;while((line=r.ReadLine())!=null){
 var m=completed.Match(line);DateTime t;
 if(m.Success&&DateTime.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t)&&Math.Abs((at-t).TotalSeconds)<3)return true;
 }}}
 }catch(IOException){}catch(UnauthorizedAccessException){}
 return false;}
 readonly DateTime[] pending=new DateTime[6],native=new DateTime[6],seen=new DateTime[6];
 readonly bool[] ready=new bool[6];
 public bool take(int slot){bool result=ready[slot];ready[slot]=false;return result;}
 void track(int slot,string line,DateTime now){
 if(slot<2||line.Length<60)return;
 var hint=ended.Match(line);
 if(!hint.Success&&line.IndexOf("[desktop-notifications]",StringComparison.Ordinal)<0)return;
 bool shown=line.Contains("[desktop-notifications] show notification actionCount=")&&line.Contains(" kind=turn-complete ");
 bool done=line.Contains("[desktop-notifications] received turn-complete ")&&line.Contains("rendererWindowFocused=false");
 bool forwarded=line.Contains("[desktop-notifications] forward show kind=turn-complete ");
 if(!hint.Success&&!shown&&!done&&!forwarded)return;
 DateTime time;
 if(!DateTime.TryParseExact(line.Substring(0,24),"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",System.Globalization.CultureInfo.InvariantCulture,
 System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out time)||
 time<=started||time<now.AddSeconds(-10)||time>now.AddSeconds(1))return;
 if(shown){if(time>native[slot])native[slot]=time;return;}
 if(hint.Success){
 if(time>hintTimes[slot]&&time>seen[slot]){hints[slot]=hint.Groups[1].Value;hintTimes[slot]=time;}
 return;}
 if(time>seen[slot]&&time>pending[slot])pending[slot]=time;
 }
 readonly Dictionary<string,long> sizes=new Dictionary<string,long>();
 DateTime last=DateTime.UtcNow;
 public bool question;
 public int read(int[] ids,DateTime now,string logs,bool questionsOnly=false){
 question=false;
 int slot=0;DateTime newest=last;
 if(sizes.Count>128)sizes.Clear();
 for(int day=0;day<=1;day++){
 string dir=Path.Combine(logs,now.AddDays(-day).ToString("yyyy/MM/dd",System.Globalization.CultureInfo.InvariantCulture));
 if(!Directory.Exists(dir))continue;
 foreach(var file in new DirectoryInfo(dir).EnumerateFiles("codex-desktop-*-t0-*.log")){
 var match=Regex.Match(file.Name,@"-(\d+)-t0-");
 int pid;if(!int.TryParse(match.Groups[1].Value,out pid)||pid<=0)continue;
 int i=Array.IndexOf(ids,pid);if(i<1)continue;
 try{
 using(var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
 // NTFS directory entries may retain their old size while Electron keeps
 // the writer open. Compare only the length reported by the open handle.
 long old,end=f.Length;
 if(sizes.TryGetValue(file.FullName,out old)&&old==end)continue;
 f.Position=Math.Max(0,Math.Max(end-65536,(old>end?0:old)-512));
 using(var reader=new StreamReader(f,Encoding.UTF8)){
 string line;while((line=reader.ReadLine())!=null){
 CheckQuestion(i,line,now);if(!questionsOnly)track(i,line,now);
 DateTime t=clickTime(line);
 if(t>newest&&t<=now.AddMilliseconds(500)&&t>now.AddSeconds(-4)){newest=t;slot=i;question=questionClick(line);}
 }}
 sizes[file.FullName]=end;}
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }}
 for(int i=2;i<=5;i++){
 if(hints[i]!=null&&now>=hintTimes[i].AddMilliseconds(350)){
 var at=hintTimes[i];
 if(ids[i]<=0||at<=native[i]||at<=seen[i]||at<=pending[i]||at<now.AddSeconds(-6))hints[i]=null;
 else if(completedNear(i,hints[i],at)){pending[i]=at;hints[i]=null;}}
 var time=pending[i];
 if(time==DateTime.MinValue||now<time.AddMilliseconds(650))continue;
 if(ids[i]>0&&time>native[i]&&time>now.AddSeconds(-10))ready[i]=true;
 seen[i]=time;pending[i]=DateTime.MinValue;}
 last=newest;return slot;
 }}
 readonly ClickReader clicks=new ClickReader();
 bool readingClicks;DateTime nextClickPoll;
 void pollClicks(){
 if(closing||readingClicks||DateTime.UtcNow<nextClickPoll)return;
 nextClickPoll=DateTime.UtcNow.AddMilliseconds(240);
 var ids=new int[6];for(int i=1;i<=5;i++)ids[i]=cards[i].state;
 if(!ids.Skip(2).Any(p=>p>0))return;
 readingClicks=true;
 ThreadPool.QueueUserWorkItem(o=>{
 int slot=0;
 try{
 string logs=logRoot();
 int candidate=clicks.read(ids,DateTime.UtcNow,logs);
 if(candidate>1){
 Thread.Sleep(180);
 var current=scan();
 if(current[candidate]==ids[candidate]&&(clicks.question||current[1]>0)){ids=current;slot=candidate;}
 }
 }catch{}
 post(()=>{readingClicks=false;
 for(int j=2;j<=5;j++){
 int index=j;
 if(clicks.TakeQuestion(index)&&!closing&&ids[index]>0&&cards[index].state==ids[index]&&slot!=index){
 Question.ShowFor(index,ids[index],()=>{clickIds=null;openNotice(index);});}
 if(clicks.take(index)&&!closing&&ids[index]>0&&cards[index].state==ids[index]){
 bool active=frontOf(ids[index])||(pane.Embedded&&owner==ids[index]&&foreground(docked));
 meta.Text=title(index)+(active?" · 回答已完成，当前窗口在前台":" · 回答已完成");
 if(!active)Completion.ShowFor(index,()=>openNotice(index));}}
 if(slot>1&&!closing&&!busy&&signing==0){
 // Route questions through the normal card selection even when the host
 // itself has focus. Embedded Electron windows may not be top-level windows.
 if(clicks.question){
 Question.Dismiss(slot);clickIds=null;
 if(cards[slot].state==ids[slot]){var host=Handle;openNotice(slot);ThreadPool.QueueUserWorkItem(unused=>followQuestion(ids,slot,host));}
 return;
 }
 if(background){openNotice(slot);return;}
 meta.Text=title(slot)+" · 已收到通知点击";
 clickIds=ids;clickSlot=slot;clickInput=inputStamp();
 clickUntil=DateTime.UtcNow.AddMilliseconds(1250);
 checkClick();
 }});
 });}
 void previewNotice(int i){
 bool shown=Completion.ShowFor(i,()=>openNotice(i));
 meta.Text=title(i)+(shown?" · 测试通知已显示在屏幕内":" · 未能显示测试通知");}
 void openNotice(int i){
 if(closing)return;
 if(busy||signing!=0){safe(i);return;}
 present();choose(i,true);}
 int[] clickIds;int clickSlot;uint clickInput;DateTime clickUntil;
 void checkClick(){
 if(clickIds==null)return;
 if(DateTime.UtcNow>=clickUntil||busy||closing||signing!=0||inputStamp()!=clickInput||
 cards[clickSlot].state!=clickIds[clickSlot]){
 clickIds=null;return;}
 restoreClick(clickSlot,clickIds);
 }
 void restoreClick(int i,int[] ids){
 if(busy||closing||signing!=0)return;
 var original=GetForegroundWindow();int pid;GetWindowThreadProcessId(original,out pid);
 if(pid!=ids[1]||!IsWindowVisible(original))return;
 var cls=new StringBuilder(96);GetClassName(original,cls,96);
 if(!mainClass(cls.ToString()))return;
 var target=window(ids[i]);
 if(target==IntPtr.Zero||GetForegroundWindow()!=original)return;
 if(WindowState!=FormWindowState.Minimized&&owner!=ids[i]){
 bool attached=valid();
 if(!release(false))return;
 selected=i;stamp=loginStamp(i);
 for(int k=1;k<=5;k++){cards[k].selected=k==i;cards[k].Invalidate();}
 if(attached&&!IsZoomed(target)&&!IsIconic(target)&&GetWindowRect(target,out saved)){
 docked=target;owner=ids[i];maximized=false;wasMin=false;settle=DateTime.UtcNow.AddSeconds(3);
 link();
 }
 details();}
 if(IsIconic(target))ShowWindow(target,9);
 if(valid()&&docked==target)arrange(true);
 if(pane.Embedded&&target==docked)focusContent();else{SetWindowPos(target,IntPtr.Zero,0,0,0,0,0x13);SetForegroundWindow(target);}
 if(GetForegroundWindow()==original&&IsWindowVisible(target)&&!IsIconic(target))ShowWindowAsync(original,7);
 meta.Text=title(i)+" · 已请求切换窗口";
 clickIds=null;
 }
 // Restore a stranded full-size content surface only when the selected
 // window is the actual foreground hit target, never for background tabs.
 bool ContextMenuStripActive(){
 return Controls.Cast<Control>().Any(c=>c.ContextMenuStrip!=null&&c.ContextMenuStrip.Visible);}
 [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr w,IntPtr rect,IntPtr region,uint flags);
 IntPtr missingSurface;int missingTicks,attempts;DateTime checkSurfaceAt;
 void resetSurface(){
 missingSurface=IntPtr.Zero;missingTicks=attempts=0;checkSurfaceAt=DateTime.MinValue;}
 bool canRecover(){
 return !closing&&!busy&&!background&&!quitting&&signing==0&&Visible&&Enabled&&
 WindowState!=FormWindowState.Minimized&&valid()&&IsWindowVisible(docked)&&
 !IsIconic(docked)&&IsWindowEnabled(docked)&&!IsHungAppWindow(docked)&&
 (framed?linked==docked&&GetWindow(docked,4)==Handle:pane.Embedded);}
 IntPtr hiddenSurface(out Point center){
 center=Point.Empty;
 Rect area;if(!GetWindowRect(docked,out area)||area.r-area.l<500||area.b-area.t<300)return IntPtr.Zero;
 center=new Point((area.l+area.r)/2,(area.t+area.b)/2);
 if(WindowFromPoint(center)!=docked)return IntPtr.Zero;
 IntPtr candidate=IntPtr.Zero;int count=0;
 EnumChildWindows(docked,delegate(IntPtr w,IntPtr l){
 if(!matches(w,owner)||GetAncestor(w,1)!=docked)return true;
 var name=new StringBuilder(80);GetClassName(w,name,80);
 if(name.ToString()!="Chrome_RenderWidgetHostHWND")return true;
 count++;Rect r;
 if(!IsWindowVisible(w)&&IsWindowEnabled(w)&&GetWindowRect(w,out r)&&
 Math.Abs(area.l-r.l)<=3&&Math.Abs(area.r-r.r)<=3&&
 Math.Abs(area.t-r.t)<=3&&Math.Abs(area.b-r.b)<=3)candidate=w;
 return true;},IntPtr.Zero);
 return count==1?candidate:IntPtr.Zero;}
 void checkContent(){
 var now=DateTime.UtcNow;
 if(now<checkSurfaceAt)return;
 checkSurfaceAt=now.AddMilliseconds(450);
 if(!canRecover()||!foreground(docked)||Control.MouseButtons!=MouseButtons.None){
 missingTicks=0;return;}
 Point center;var candidate=hiddenSurface(out center);
 if(candidate==IntPtr.Zero){
 if(attempts>0&&matches(missingSurface,owner)&&IsChild(docked,missingSurface)&&IsWindowVisible(missingSurface)){
 dockEvent("surface visible");resetSurface();}
 missingTicks=0;return;}
 if(candidate!=missingSurface){missingSurface=candidate;missingTicks=attempts=0;}
 if(attempts>=3||++missingTicks<2||!canRecover()||!foreground(docked)||!matches(candidate,owner)||
 GetAncestor(candidate,1)!=docked||IsWindowVisible(candidate)||WindowFromPoint(center)!=docked)return;
 attempts++;missingTicks=0;
 bool queued=ShowWindowAsync(candidate,8);
 RedrawWindow(docked,IntPtr.Zero,IntPtr.Zero,0x481);
 checkSurfaceAt=now.AddMilliseconds(600*attempts);
 dockEvent("surface attempt="+attempts+" queued="+queued);
 }
 void repairWindow(){
 if(!valid()||closing||quitting||background||busy||signing!=0)return;
 if(!IsWindowEnabled(docked)||IsHungAppWindow(docked)||!Enabled){
 MessageBox.Show(this,"请先关闭该实例的弹窗，或等窗口恢复响应后再试。未重启实例。","修复窗口");return;}
 var target=docked;int pid=owner;
 Point center;
 var surface=canRecover()?hiddenSurface(out center):IntPtr.Zero;
 if(!release(false)||!matches(target,pid))return;
 if(IsIconic(target)||!IsWindowVisible(target))ShowWindowAsync(target,9);
 if(matches(surface,pid)&&GetAncestor(surface,1)==target&&!IsWindowVisible(surface)&&IsWindowEnabled(surface))
 ShowWindowAsync(surface,8);
 RedrawWindow(target,IntPtr.Zero,IntPtr.Zero,0x481);
 SetForegroundWindow(target);
 showSeparate(target,pid);dockEvent("manual undock and redraw");
 }
 void sync(){
 if(quitting)return;
 checkClick();
 pollClicks();
 if(closing||background||quitting||busy||docked==IntPtr.Zero)return;
 checkContent();
 if(scrollTarget!=IntPtr.Zero&&DateTime.UtcNow>=scrollDue){
 if(scrollTarget==docked&&DateTime.UtcNow<scrollDue.AddSeconds(1))scrollChat(false);
 scrollTarget=IntPtr.Zero;}
 if(pane.Active){
 if(WindowState==FormWindowState.Minimized||!Visible){lostReason=null;return;}
 if(!maintainPane())return;
 if(IsIconic(docked)||IsZoomed(docked))ShowWindowAsync(docked,9);
 pane.PinCaption();
 checkLogin();arrange(false);return;}
 if(linked!=IntPtr.Zero&&valid()&&WindowState==FormWindowState.Minimized){wasMin=true;return;}
 if(wasMin&&linked!=IntPtr.Zero&&valid()){wasMin=false;ShowWindowAsync(docked,9);last=Rectangle.Empty;return;}
 if(!valid()||!IsWindowVisible(docked)){
 if(DateTime.UtcNow<settle&&owner>0){
 var candidate=window(owner);if(candidate!=IntPtr.Zero){if(framed&&!unlink())return;docked=candidate;last=Rectangle.Empty;link();arrange(true);}return;}
 release(false);return;}
 if(WindowState==FormWindowState.Minimized){if(!wasMin){wasMin=true;ShowWindowAsync(docked,7);}return;}
 if(wasMin){wasMin=false;ShowWindowAsync(docked,9);last=Rectangle.Empty;return;}
 if(IsIconic(docked)){if(linked!=IntPtr.Zero){wasMin=true;WindowState=FormWindowState.Minimized;}else release(false);return;}
 if(IsZoomed(docked)){if(linked!=IntPtr.Zero){ShowWindowAsync(docked,9);WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;last=Rectangle.Empty;}else release(false);return;}
 checkLogin();arrange(GetForegroundWindow()==Handle);
 }
 void choose(int i,bool attach,bool afterLogin=false){
 if(busy||closing||quitting||signing==i)return;
 if(i==selected&&valid()&&IsWindowVisible(docked)&&!IsIconic(docked)){if(!attach){var win=docked;int p=owner;if(release(true))showSeparate(win,p);}else {settle=DateTime.UtcNow.AddSeconds(3);arrange(true);focusContent();}return;}
 busy=true;detach.Enabled=false;meta.Text="正在打开"+title(i)+"…";
 ThreadPool.QueueUserWorkItem(o=>{try{
 int pid=scan()[i];IntPtr h=pid>0?window(pid):IntPtr.Zero;
 if(!attach||h==IntPtr.Zero){
 open(i);pid=scan()[i];h=pid>0?window(pid):IntPtr.Zero;}
 if(h==IntPtr.Zero||pid<=0)throw new Exception("暂时找不到窗口，请稍后重试。");
 post(()=>{
 busy=false;detach.Enabled=true;
 int actual;
 if(closing||GetWindowThreadProcessId(h,out actual)==0||actual!=pid||!IsWindowVisible(h)||IsHungAppWindow(h)||!IsWindowEnabled(h)){
 meta.Text="窗口暂不可用，请重新选择";return;}
 if(valid()&&selected!=i&&IsWindowVisible(docked)){park();if(valid())return;}else if(!release(false))return;
 selected=i;stamp=i>1?loginStamp(i):-1;
 if(afterLogin)armLogin();
 for(int k=1;k<=5;k++){cards[k].selected=k==i;cards[k].Invalidate();}
 track(h,pid);
 if(background){update();return;}
 if(attach){
 if(!readyWindow(i,pid,h)){empty.Text="窗口暂不可用，请重新选择";meta.Text=empty.Text;}
 }else showSeparate(h,pid);
 details();update();});
 }catch(Exception ex){post(()=>{busy=false;detach.Enabled=true;empty.Text=meta.Text=ex.Message;details();});}});
 }
 void position(){
 int w=ClientSize.Width,h=ClientSize.Height;
 if(w<400||h<300)return;
 header.Visible=meta.Visible=refresh.Visible=detail.Visible=quitButton.Visible=privacySwitch.Visible=!compact;
 mark.SetBounds(14,13,34,34);header.SetBounds(58,8,160,43);meta.SetBounds(225,9,Math.Max(20,w-675),41);
 privacySwitch.SetBounds(w-431,12,104,36);refresh.SetBounds(w-319,12,104,36);
 options.SetBounds(w-88,12,74,36);
 expand.Text=compact?"展开额度":"收起额度";expand.SetBounds(w-207,12,111,36);
 int start=compact?58:14,end=compact?w-507:w-4;
 if(compact&&w<1030){start=8;mark.Visible=false;}else mark.Visible=true;
 int span=end-start;
 for(int i=1;i<=5;i++){
 var c=cards[i];int x=start+span*(i-1)/5;
 c.SetBounds(x,compact?6:60,Math.Max(64,start+span*i/5-x-(compact?6:10)),compact?48:166);
 if(c.change!=null){c.change.SetBounds(c.Width-60,70,46,24);c.change.Visible=!compact;}
 c.Invalidate();}
 detail.SetBounds(18,230,Math.Max(10,w-492),44);
 quitButton.SetBounds(w-369,234,123,35);
 detach.SetBounds(compact?w-318:w-125,compact?12:234,compact?103:111,compact?36:35);
 bottom.SetBounds(compact?w-410:w-238,compact?12:234,compact?84:105,compact?36:35);
 repair.SetBounds(compact?w-501:w-466,compact?12:234,compact?83:89,compact?36:35);
 int top=compact?60:278;
 stage.SetBounds(6,top,w-12,Math.Max(1,h-top-6));
 int mid=stage.Height/2;
 empty.SetBounds(24,stage.Height<300?mid-62:mid-28,stage.Width-48,43);
 join.SetBounds((stage.Width-184)/2,mid+25,184,42);stage.Invalidate();arrange(false);}
 Hub(bool services=true){
 Text=caption;Icon=ico(0);DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 compact=prefs.Compact;follow=prefs.Follow;
 tips.BackColor=surface;tips.ForeColor=ink;
 tips.Draw+=(s,e)=>{e.Graphics.Clear(surface);e.DrawText(TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);};
 BackColor=canvas;Font=face(14);StartPosition=FormStartPosition.CenterScreen;
 var desktop=Screen.PrimaryScreen.WorkingArea;MinimumSize=new Size(Math.Min(1110,desktop.Width),Math.Min(815,desktop.Height));
 Size=new Size(Math.Min(1510,desktop.Width),Math.Min(984,desktop.Height));
 mark=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand};Controls.Add(mark);
 mark.Click+=(s,e)=>configure();tips.SetToolTip(mark,"叠窗 PaneDeck 2.4.0  ·  设置");
 header=label(this,"叠窗  PaneDeck",face(19,true),ink);
 privacySwitch=button(this,"隐藏邮箱");
 privacySwitch.Click+=(s,e)=>{prefs.Private=!prefs.Private;updateIdentity();savePrefs();afterInputTransition();};
 tips.SetToolTip(privacySwitch,"在账号面板和悬停提示中显示或隐藏邮箱");
 options=button(this,"设置");options.Click+=(s,e)=>configure();
 meta=label(this,"正在识别客户端",face(13),muted);
 refresh=button(this,"刷新额度");refresh.Click+=(s,e)=>{query();afterInputTransition();};
 expand=button(this,"展开额度",true);
 tips.SetToolTip(expand,"在紧凑标签和完整额度面板间切换");expand.Click+=(s,e)=>{compact=!compact;position();arrange(true);afterInputTransition();};
 repair=button(this,"修复窗口");repair.Click+=(s,e)=>repairWindow();
 tips.SetToolTip(repair,"仅将当前窗口恢复为独立显示并重绘，不重启。点击账号可重新嵌入。");
 bottom=button(this,"到最新 ↓");bottom.Click+=(s,e)=>scrollChat(true);
 bottom.Enabled=false;
 var settings=darkMenu();
 followItem=new ToolStripMenuItem("发送后自动下滚"){CheckOnClick=true,Checked=follow};
 followItem.CheckedChanged+=(s,e)=>{follow=followItem.Checked;if(prefs.Follow!=follow){prefs.Follow=follow;savePrefs();}startFollow();};
 settings.Items.Add(followItem);bottom.ContextMenuStrip=settings;
 tips.SetToolTip(bottom,"点击向下滚动，右键设置发送后自动下滚");
 for(int j=1;j<=5;j++){int i=j;var c=cards[i]=new Card(i){selected=i==1};Controls.Add(c);installCardMenu(c,i);c.Click+=(s,e)=>choose(i,true);}
 quitButton=button(this,"退出原版");quitButton.ForeColor=hex(0xffa19a);quitButton.Click+=(s,e)=>exitCard(selected);detail=label(this,"",face(13),muted);detach=button(this,"独立打开");detach.Click+=(s,e)=>joinSelected(true);
 stage=new Workspace();Controls.Add(stage);
 empty=label(stage,"选择一个账号，打开 Codex 工作区",face(17,true),ink);empty.BackColor=Color.Transparent;empty.TextAlign=ContentAlignment.MiddleCenter;
 join=button(stage,"打开选中实例",true);join.Click+=(s,e)=>joinSelected(false);
 Activated+=(s,e)=>afterInputTransition();
 stage.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)afterInputTransition();};
 updateIdentity();details();position();Resize+=(s,e)=>position();Move+=(s,e)=>arrange(false);
 if(!services)return;
 var timer=new System.Windows.Forms.Timer{Interval=3500};timer.Tick+=(s,e)=>{update();tickTimes();if(DateTime.Now>=next&&WindowState!=FormWindowState.Minimized)query();};
 var poll=new System.Windows.Forms.Timer{Interval=160};poll.Tick+=(s,e)=>{if(quitting)return;if(wake.WaitOne(0))present();
 for(int i=1;i<=5;i++)if(requests[i].WaitOne(0)){present();choose(i,true);}
 sync();};
 Shown+=(s,e)=>{
 for(int i=1;i<=5;i++)requests[i]=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PaneDeckSlot"+i);
 installTray();BeginInvoke((Action)present);poll.Start();timer.Start();query();update();};
 FormClosing+=(s,e)=>{
 if(!exitApproved&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;hideDeck();return;}
 if(!release(false)){e.Cancel=true;return;}closing=true;restoreTracked(true);};
 FormClosed+=(s,e)=>{
 if(deckTray!=null){deckTray.Visible=false;deckTray.Dispose();deckMenu.Dispose();}
 for(int i=1;i<=5;i++)if(requests[i]!=null)requests[i].Dispose();
 timer.Dispose();poll.Dispose();tips.Dispose();};
 }

 [STAThread]static int Main(string[] args){
 // Create the host with a matching DPI context before constructing any forms.
 if(args.Length==0||args[0]=="overview"||args[0]=="layout"||args[0]=="open"){
 try{
 var ids=scan();IntPtr candidate=IntPtr.Zero;
 for(int k=1;k<=5&&candidate==IntPtr.Zero;k++)if(ids[k]>0)candidate=window(ids[k]);
 SetThreadDpiAwarenessContext(candidate!=IntPtr.Zero?GetWindowDpiAwarenessContext(candidate):new IntPtr(-4));
 }catch(EntryPointNotFoundException){}catch(ManagementException){}}
 Application.EnableVisualStyles();
 if(args.Length==2){
 int i=int.Parse(args[1]);if(i<1||i>5)return 1;

 if(args[0]=="stop" && i>=1){quitInstance(i);return 0;}

 }
 using(wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexHub_ShowUI"))
 using(var one=new Mutex(false,@"Local\CodexHub_UI")){
 bool owned=false;
 try{owned=one.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
 if(!owned){if(args.Length==2&&args[0]=="open")requestSlot(int.Parse(args[1]));signal();return 0;}
 try{
 var hub=new Hub();
 if(args.Length==2&&args[0]=="open"){int i=int.Parse(args[1]);hub.Shown+=(s,e)=>hub.post(()=>hub.choose(i,true));}
 if(args.Length==2&&(args[0]=="layout"||args[0]=="overview")){
 if(args[0]=="overview"){hub.compact=false;hub.position();}
 int slot=int.Parse(args[1]);
 hub.Shown+=(s,e)=>hub.BeginInvoke((Action)(()=>{
 if(scan()[slot]<=0)return;
 hub.choose(slot,true);
 var check=new System.Windows.Forms.Timer{Interval=3200};
 check.Tick+=(a,b)=>{
 check.Stop();check.Dispose();
 Rect actual;
 if(hub.valid()&&GetWindowRect(hub.docked,out actual)){
 var area=hub.stage.RectangleToScreen(hub.stage.ClientRectangle);var prev=hub.saved;
 Console.WriteLine("slot={0} embeddedAndFits={1} follow={2} stage={3} actual={4} previous={5} workingArea={6}",
 hub.selected,(hub.framed&&hub.linked==hub.docked&&hub.last==area)||(hub.pane.Embedded&&hub.pane.Fits(hub.stage)),hub.watcher!=null,area,
 Rectangle.FromLTRB(actual.l,actual.t,actual.r,actual.b),
 Rectangle.FromLTRB(prev.l,prev.t,prev.r,prev.b),Screen.FromControl(hub).WorkingArea);
 }else Console.WriteLine("No docked window");};
 check.Start();}));
 }
 if(args.Length==2&&args[0]=="preview"){
 int slot=int.Parse(args[1]);
 if(slot>=2&&slot<=5)hub.Shown+=(s,e)=>hub.BeginInvoke((Action)(()=>hub.previewNotice(slot)));
 }
 Application.Run(hub);
 }finally{one.ReleaseMutex();}
 }return 0;}
}
