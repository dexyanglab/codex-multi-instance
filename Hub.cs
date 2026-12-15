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
class Hub : Form
{
    static string root = AppDomain.CurrentDomain.BaseDirectory,
                  user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string folder(int i)
    {
        return i == 1 ? user : Path.Combine(root, "Instance" + i);
    }
    static void prepare(int i)
    {
        if (i == 1)
            return;
        Directory.CreateDirectory(home(i));
        Directory.CreateDirectory(data(i));
        Directory.CreateDirectory(Path.Combine(folder(i), "Projects"));
    }
    static string home(int i)
    {
        return folder(i) + (i == 1 ? @"\.codex" : @"\codex-home");
    }
    static string data(int i)
    {
        return folder(i) + @"\user-data";
    }
    static string title(int i)
    {
        return i == 1 ? "原版" : "实例 " + i;
    }
    static string cli()
    {
        foreach (var p in Process.GetProcessesByName("ChatGPT"))
            try
            {
                string path = p.MainModule.FileName;
                if (path.IndexOf(@"\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                var f = Path.Combine(Path.GetDirectoryName(path), @"resources\codex.exe");
                if (File.Exists(f))
                    return f;
            }
            catch
            {
            }
        // The Store package version changes with automatic updates.
        throw new Exception("请先打开原版，再刷新账号。");
    }
    static int[] scan()
    {
        var ids = new int[5];
        using (var s = new ManagementObjectSearcher("SELECT ProcessId,CommandLine,ExecutablePath FROM Win32_Process " +
                                                    "WHERE Name='ChatGPT.exe'")) foreach (ManagementObject o in s.Get())
        {
            string c = o["CommandLine"] as string ?? "", path = o["ExecutablePath"] as string ?? "";
            if (c == "" || c.Contains("--type=") ||
                path.IndexOf(@"\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            var m = Regex.Match(c, @"--user-data-dir=(?:""([^""]+)""|(\S+))", RegexOptions.IgnoreCase);
            string d = m.Groups[1].Value + m.Groups[2].Value;
            for (int i = 1; i <= 4; i++)
                if (i == 1 ? (!c.Contains("--user-data-dir") &&
                              c.IndexOf(@"\chatgpt-desktop.exe", StringComparison.OrdinalIgnoreCase) < 0)
                           : string.Equals(data(i), d, StringComparison.OrdinalIgnoreCase))
                    ids[i] = ids[i] == 0 ? Convert.ToInt32(o["ProcessId"]) : -1;
        }
        return ids;
    }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumProc cb, IntPtr p);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr h, int n);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")]
    static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    static IntPtr window(int pid)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l) {
            int p;
            GetWindowThreadProcessId(h, out p);
            if (p != pid)
                return true;
            var b = new StringBuilder(100);
            GetClassName(h, b, 100);
            if (b.ToString() == "Chrome_WidgetWin_1" && GetWindowTextLength(h) > 0 && IsWindowVisible(h))
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    static void groupInstance(int i, int pid)
    {
        if (i < 2 || i > 4 || pid <= 0)
            return;
        try
        {
            EnumWindows(delegate(IntPtr h, IntPtr l) {
                int owner;
                GetWindowThreadProcessId(h, out owner);
                if (owner != pid || !IsWindowVisible(h) || GetWindowTextLength(h) == 0)
                    return true;
                var name = new StringBuilder(96);
                GetClassName(h, name, 96);
                if (name.ToString() == "Chrome_WidgetWin_1")
                {
                    try
                    {
                        TaskGrouping.Set(h, i, root);
                    }
                    catch (COMException)
                    {
                    }
                }
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception)
        {
        }
    }
    static ProcessStartInfo launchInfo(int i)
    {
        if (i < 2 || i > 4)
            throw new ArgumentOutOfRangeException("i");
        var si = new ProcessStartInfo(Setup.Alias);
        si.UseShellExecute = false;
        si.WorkingDirectory = Path.Combine(folder(i), "Projects");
        si.EnvironmentVariables["CODEX_HOME"] = home(i);
        si.Arguments = "--user-data-dir=\"" + data(i) + "\"";
        si.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"] = data(i);
        return si;
    }
    static void open(int i)
    {
        using (var gate = new Mutex(false, "Local\\DexYangHubLaunch" + i))
        {
            try
            {
                if (!gate.WaitOne(0))
                    return;
            }
            catch (AbandonedMutexException)
            {
            }
            try
            {
                int pid = scan()[i];
                if (pid < 0)
                    throw new Exception("检测到多个匹配进程，已暂停切换。");

                IntPtr current = pid > 0 ? window(pid) : IntPtr.Zero;
                if (pid == 0 || current == IntPtr.Zero || !IsWindowVisible(current))
                {
                    if (i == 1)
                    {
                        Process.Start(new ProcessStartInfo(
                            @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App") { UseShellExecute = true });
                    }
                    else
                    {
                        prepare(i);
                        var si = launchInfo(i);
                        Process.Start(si);
                    }
                    for (int k = 0; k < 40 && pid == 0; k++)
                    {
                        Thread.Sleep(300);
                        pid = scan()[i];
                    }
                }

                if (pid <= 0)
                    throw new Exception("未能确认实例进程，请稍后刷新。");
                IntPtr w = IntPtr.Zero;
                for (int k = 0; k < 50 && w == IntPtr.Zero; k++)
                {
                    w = window(pid);
                    if (w == IntPtr.Zero)
                        Thread.Sleep(200);
                }
                if (w == IntPtr.Zero)
                    throw new Exception("进程已运行，暂未找到该实例的窗口。");
                int actual;
                GetWindowThreadProcessId(w, out actual);
                if (actual != pid || scan()[i] != pid)
                    throw new Exception("窗口已变化，请重试。");
                if (!IsWindowVisible(w))
                    throw new Exception("窗口仍在托盘，请再试一次。");
                groupInstance(i, pid);
                if (IsIconic(w))
                    ShowWindowAsync(w, 9);
                SetForegroundWindow(w);
            }
            finally
            {
                gate.ReleaseMutex();
            }
        }
    }
    static string account(int i)
    {
        prepare(i);
        var s = new ProcessStartInfo(cli(), "app-server --stdio") {
            UseShellExecute = false,       CreateNoWindow = true,        RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = folder(i)
        };
        s.EnvironmentVariables["CODEX_HOME"] = home(i);
        if (i > 1)
            s.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"] = data(i);
        else
            s.EnvironmentVariables.Remove("CODEX_ELECTRON_USER_DATA_PATH");
        using (var p = Process.Start(s))
        {
            p.ErrorDataReceived += (a, b) =>
            {};
            p.BeginErrorReadLine();
            using (var timeout = new System.Threading.Timer(
                       x =>
                       {
                           try
                           {
                               if (!p.HasExited)
                                   p.Kill();
                           }
                           catch
                           {
                           }
                       },
                       null, 45000, Timeout.Infinite))
            {
                try
                {
                    var js = new JavaScriptSerializer();
                    Action<object> send = x =>
                    {
                        p.StandardInput.WriteLine(js.Serialize(x));
                        p.StandardInput.Flush();
                    };
 send(new{id=1,method="initialize",@params=new{clientInfo=new{name="local_manager",version="1"}}});
                        string line;
                        while ((line = p.StandardOutput.ReadLine()) != null)
                        {
                            var obj = js.Deserialize<Dictionary<string, object>>(line);
                            if (!obj.ContainsKey("id"))
                                continue;
                            if (obj.ContainsKey("error"))
                                return "查询失败，请刷新";
                            if (obj["id"].ToString() == "1")
                            {
 send(new{method="initialized",@params=new{}});
 send(new{id=2,method="account/read",@params=new{refreshToken=false}});
 }else if(obj["id"].ToString()=="2"){
                                        var result = (Dictionary<string, object>)obj["result"];
                                        var a = result["account"] as Dictionary<string, object>;
                                        if (a == null)
                                            return "未登录";
                                        Func<string, string> val = k => a.ContainsKey(k) ? Convert.ToString(a[k]) : "";
                                        return val("email") == ""
                                                   ? val("type")
                                                   : string.Join("   ·   ", new[] { val("email"), val("planType"),
                                                                                    val("workspaceName") }
                                                                                .Where(v => v != ""));
 }}
 return "未获取到账号";
                            }
                            finally
                            {
                                try
                                {
                                    p.StandardInput.Close();
                                    if (!p.WaitForExit(3500))
                                        p.Kill();
                                }
                                catch
                                {
                                }
                            }
                        }}
                }
                static Icon ico(int i)
                {
                    return new Icon(Path.Combine(root, i + ".ico"));
                }
                static void safe(int i)
                {
                    try
                    {
                        open(i);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Codex · " + title(i));
                    }
                }
                static void quitInstance(int i)
                {
                    if (i < 2 || i > 4)
                        return;
                    string label = "彻底退出" + title(i);
                    try
                    {
                        int id = scan()[i];
                        if (id == 0)
                        {
                            Application.ExitThread();
                            return;
                        }
                        if (id < 0)
                            throw new Exception("找到多个匹配进程，已取消退出。");
                        using (var target = Process.GetProcessById(id))
                        {
                            var handle = target.Handle;
                            if (target.HasExited || scan()[i] != id)
                                throw new Exception("实例已变化，请重新操作。");
                            if (MessageBox.Show("确定要退出 Codex " + title(i) +
                                                    (" 吗？\n\n将结束该实例的主进程，运行中的任务可能中断，未保存的内" +
                                                     "容可能丢失。请先保存工作。"),
                                                label, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                                                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                                return;
                            if (target.HasExited || scan()[i] != id)
                                throw new Exception("实例已变化，未结束新进程。");
                            if (target.MainWindowHandle != IntPtr.Zero)
                            {
                                target.CloseMainWindow();
                                if (!target.WaitForExit(1100))
                                {
                                    target.Refresh();
                                    if (target.MainWindowHandle != IntPtr.Zero)
                                        throw new Exception("窗口仍在显示，请先处理该实例中的提示并保存工作。");
                                }
                            }
                            if (!target.HasExited)
                            {
                                if (scan()[i] != id || target.HasExited)
                                    throw new Exception("实例已变化，已停止操作。");
                                target.Kill();
                                if (!target.WaitForExit(5000))
                                    throw new Exception("该实例尚未退出，请稍后检查。");
                            }
                            if (scan()[i] == 0)
                                Application.ExitThread();
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, label, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                static ContextMenuStrip trayMenu(int i)
                {
                    var menu = new ContextMenuStrip();
                    menu.Items.Add("显示 " + title(i), null, (s, e) => safe(i));
                    menu.Items.Add("多开管理器", null, (s, e) => Process.Start(Application.ExecutablePath));
                    menu.Items.Add("隐藏编号图标", null, (s, e) => Application.ExitThread());
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add("彻底退出" + title(i), null, (s, e) => quitInstance(i));
                    return menu;
                }
                static void tray(int i)
                {
                    using (var m = new Mutex(true, "Local\\DexYangHubTray" + i, out created))
                    {
                        if (!created)
                            return;
                        var n = new NotifyIcon { Icon = ico(i), Text = "Codex " + title(i), Visible = true };
                        n.MouseClick += (s, e) =>
                        {
                            if (e.Button == MouseButtons.Left)
                                safe(i);
                        };
                        var menu = trayMenu(i);
                        n.ContextMenuStrip = menu;
                        var timer = new System.Windows.Forms.Timer { Interval = 4500 };
                        timer.Tick += (s, e) =>
                        {
                            try
                            {
                                int target = scan()[i];
                                if (target == 0)
                                    Application.ExitThread();
                                else
                                    groupInstance(i, target);
                            }
                            catch
                            {
                            }
                        };
                        timer.Start();
                        Application.Run();
                        n.Visible = false;
                        n.Dispose();
                    }
                }
                static bool created;
                [DllImport("user32.dll", CharSet = CharSet.Unicode)]
                static extern IntPtr FindWindow(string cls, string title);
                [DllImport("user32.dll")]
                static extern bool AllowSetForegroundWindow(int pid);
                [DllImport("user32.dll")]
                static extern bool ShowWindow(IntPtr h, int cmd);
                const string caption = "Codex 多开管理器 · DexYangLab";
                static EventWaitHandle wake;
                void present()
                {
                    if (IsDisposed || Disposing)
                        return;
                    if (!Visible)
                        Show();
                    if (WindowState == FormWindowState.Minimized)
                        WindowState = FormWindowState.Normal;
                    if (!IsWindowVisible(Handle) || IsIconic(Handle))
                        ShowWindow(Handle, 9);
                    if (!Screen.AllScreens.Any(sc =>
                                                   sc.WorkingArea.IntersectsWith(new Rectangle(Left, Top, Width, 32))))
                        CenterToScreen();
                    BringToFront();
                    Activate();
                    SetForegroundWindow(Handle);
                }
                static void signal()
                {
                    for (int k = 0; k < 30; k++)
                    {
                        IntPtr h = FindWindow(null, caption);
                        if (h != IntPtr.Zero)
                        {
                            int pid;
                            GetWindowThreadProcessId(h, out pid);
                            try
                            {
                                using (var p = Process.GetProcessById(pid))
                                {
                                    if (string.Equals(p.MainModule.FileName, Application.ExecutablePath,
                                                      StringComparison.OrdinalIgnoreCase))
                                    {
                                        AllowSetForegroundWindow(pid);
                                        if (!IsWindowVisible(h) || IsIconic(h))
                                            ShowWindowAsync(h, 9);
                                        SetForegroundWindow(h);
                                        wake.Set();
                                        return;
                                    }
                                }
                            }
                            catch
                            {
                            }
                        }
                        Thread.Sleep(60);
                    }
                    wake.Set();
                }
                static void ensureTray(int i)
                {
                    if (i >= 2)
                        Process.Start(Application.ExecutablePath, "tray " + i);
                }
                static Color ink = Color.FromArgb(27, 43, 63), muted = Color.FromArgb(87, 105, 127);
                Label[] statuses = new Label[5], accounts = new Label[5];
                Button refresh;
                int pending;
                Label label(Control parent, string txt, int x, int y, int width, int height, float size, Color col,
                            bool bold)
                {
                    var l =
                        new Label { Text = txt,
                                    Location = new Point(x, y),
                                    Size = new Size(width, height),
                                    TextAlign = ContentAlignment.MiddleLeft,
                                    AutoEllipsis = true,
                                    ForeColor = col,
                                    Font = new Font("Microsoft YaHei UI", size,
                                                    bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel) };
                    parent.Controls.Add(l);
                    return l;
                }
                Button button(Control p, string txt, int x, int y, int w)
                {
                    var b = new Button { Text = txt,
                                         Location = new Point(x, y),
                                         Size = new Size(w, 36),
                                         FlatStyle = FlatStyle.Flat,
                                         BackColor = Color.FromArgb(232, 241, 250),
                                         ForeColor = Color.FromArgb(26, 80, 142),
                                         Cursor = Cursors.Hand };
                    b.FlatAppearance.BorderSize = 0;
                    p.Controls.Add(b);
                    return b;
                }
                void update()
                {
                    try
                    {
                        var ids = scan();
                        for (int i = 1; i <= 4; i++)
                        {
                            groupInstance(i, ids[i]);
                            statuses[i].Text = ids[i] > 0 ? "●  运行中" : ids[i] == 0 ? "○  未启动" : "需检查";
                            statuses[i].ForeColor = ids[i] > 0 ? Color.SeaGreen : muted;
                        }
                    }
                    catch
                    {
                        for (int i = 1; i <= 4; i++)
                            statuses[i].Text = "状态未知";
                    }
                }
                void query()
                {
                    if (pending != 0)
                        return;
                    refresh.Enabled = false;
                    pending = 4;
                    for (int j = 1; j <= 4; j++)
                    {
                        int i = j;
                        accounts[i].Text = "正在查询账号…";
                        ThreadPool.QueueUserWorkItem(x =>
                                                     {
                                                         string result;
                                                         try
                                                         {
                                                             result = account(i);
                                                         }
                                                         catch
                                                         {
                                                             result = "请先打开原版，再刷新账号";
                                                         }
                                                         try
                                                         {
                                                             BeginInvoke((Action)(() =>
                                                                                  {
                                                                                      accounts[i].Text = result;
                                                                                      if (--pending == 0)
                                                                                          refresh.Enabled = true;
                                                                                  }));
                                                         }
                                                         catch
                                                         {
                                                         }
                                                     });
                    }
                }
                Hub()
                {
                    Text = "Codex 多开管理器 · DexYangLab";
                    Icon = ico(0);
                    Font = new Font("Microsoft YaHei UI", 14, GraphicsUnit.Pixel);
                    BackColor = Color.FromArgb(243, 246, 250);
                    ClientSize = new Size(716, 498);
                    StartPosition = FormStartPosition.CenterScreen;
                    FormBorderStyle = FormBorderStyle.FixedSingle;
                    MaximizeBox = false;
                    label(this, "Codex  多开管理器", 26, 15, 440, 42, 24, ink, true);
                    label(this, "双击对应行打开窗口，登录或切换账号后请刷新。", 28, 56, 500, 26, 14, muted, false);
                    refresh = button(this, "刷新账号", 575, 29, 112);
                    refresh.Click += (s, e) => query();
                    for (int j = 1; j <= 4; j++)
                    {
                        int i = j;
                        var row = new Panel { BackColor = Color.White, Location = new Point(25, 99 + (i - 1) * 89),
                                              Size = new Size(666, 80), Cursor = Cursors.Hand };
                        Controls.Add(row);
                        row.Controls.Add(new PictureBox { Image = ico(i).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
                                                          Location = new Point(16, 19), Size = new Size(42, 42) });
                        label(row, title(i), 73, 10, 123, 27, 17, ink, true);
                        statuses[i] = label(row, "", 197, 10, 115, 27, 13, muted, false);
                        accounts[i] = label(row, "", 74, 37, 483, 33, 14, muted, false);
                        EventHandler show = (s, e) =>
                        { Process.Start(Application.ExecutablePath, "open " + i); };
                        row.DoubleClick += show;
                        foreach (Control c in row.Controls)
                            c.DoubleClick += show;
                        button(row, "打开", 564, 22, 84).Click += show;
                    }
                    label(this, "账号信息仅在本机显示。关闭管理器后，已打开的实例继续运行。", 27, 457, 660, 28, 13,
                          muted, false);
                    var timer = new System.Windows.Forms.Timer { Interval = 3500 };
                    timer.Tick += (s, e) => update();
                    var poll = new System.Windows.Forms.Timer { Interval = 200 };
                    poll.Tick += (s, e) =>
                    {
                        if (wake.WaitOne(0))
                            present();
                    };
                    Shown += (s, e) =>
                    {
                        BeginInvoke((Action)present);
                        poll.Start();
                        timer.Start();
                        query();
                        update();
                    };
                    FormClosed += (s, e) =>
                    {
                        poll.Dispose();
                        timer.Dispose();
                    };
                }
                [STAThread]
                static int Main(string[] args)
                {
                    if (args.Length == 1 && args[0] == "--check")
                    {
                        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 2; i <= 4; i++)
                        {
                            var si = launchInfo(i);
                            if (!paths.Add(si.EnvironmentVariables["CODEX_HOME"]) ||
                                !paths.Add(si.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]) ||
                                !si.Arguments.Contains(data(i)) || si.EnvironmentVariables["CODEX_HOME"] == home(1))
                                return 2;
                        }
                        return Setup.Check();
                    }
                    if (args.Length == 1 && (args[0] == "--install" || args[0] == "--uninstall"))
                        return Setup.Run(args[0] == "--install");
                    Application.EnableVisualStyles();
                    if (args.Length == 2)
                    {
                        int i;
                        if (!int.TryParse(args[1], out i) || i < 1 || i > 4)
                            return 1;
                        if (args[0] == "tray")
                        {
                            tray(i);
                            return 0;
                        }
                        if (args[0] == "open")
                        {
                            safe(i);
                            ensureTray(i);
                            return 0;
                        }
                        return 1;
                    }
                    if (args.Length > 0)
                        return 1;
                    using (wake = new EventWaitHandle(
                               false, EventResetMode.AutoReset,
                               @"Local\DexYangHub_ShowUI")) using (var one = new Mutex(false, @"Local\DexYangHub_UI"))
                    {
                        bool owned = false;
                        try
                        {
                            owned = one.WaitOne(0);
                        }
                        catch (AbandonedMutexException)
                        {
                            owned = true;
                        }
                        if (!owned)
                        {
                            signal();
                            return 0;
                        }
                        try
                        {
                            Application.Run(new Hub());
                        }
                        finally
                        {
                            one.ReleaseMutex();
                        }
                    }
                    return 0;
                }
            }

            public static class TaskGrouping
            {
                [StructLayout(LayoutKind.Sequential)]
                struct Key
                {
                    public Guid fmt;
                    public uint id;
                }
                [StructLayout(LayoutKind.Explicit, Size = 24)]
                struct Value
                {
                    [FieldOffset(0)]
                    public ushort type;
                    [FieldOffset(8)]
                    public IntPtr text;
                }
                [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
                 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
                interface Store
                {
                    void GetCount(out uint n);
                    void GetAt(uint i, out Key k);
                    void GetValue(ref Key k, out Value v);
                    void SetValue(ref Key k, ref Value v);
                    void Commit();
                }
                [DllImport("shell32.dll")]
                static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid,
                                                              [MarshalAs(UnmanagedType.Interface)] out Store s);
                [DllImport("ole32.dll")]
                static extern int PropVariantClear(ref Value v);
                static Key key(uint i)
                {
                    return new Key { fmt = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = i };
                }
                static void put(Store s, uint i, string str)
                {
                    var k = key(i);
                    var v = new Value();
                    if (str != null)
                    {
                        v.type = 31;
                        v.text = Marshal.StringToCoTaskMemUni(str);
                    }
                    try
                    {
                        s.SetValue(ref k, ref v);
                    }
                    finally
                    {
                        PropVariantClear(ref v);
                    }
                }
                static string get(Store s, uint i)
                {
                    var k = key(i);
                    Value v;
                    s.GetValue(ref k, out v);
                    try
                    {
                        return v.type == 31 ? Marshal.PtrToStringUni(v.text) : "";
                    }
                    finally
                    {
                        PropVariantClear(ref v);
                    }
                }
                public static string Set(IntPtr h, int i, string root)
                {
                    var id = typeof(Store).GUID;
                    Store s;
                    Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(h, ref id, out s));
                    try
                    {
                        string old = get(s, 5);
                        string tag = "DexYangLab.Codex.Instance" + i;
                        if (i > 1 && i <= 4 && old != tag)
                        {
                            put(s, 2, "\"" + root + "CodexHub.exe\" open " + i);
                            put(s, 3, root + i + ".ico,0");
                            put(s, 4, "Codex 实例 " + i);
                            put(s, 5, tag);
                            s.Commit();
                        }
                        return old + " -> " + get(s, 5) + " / " + get(s, 3);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(s);
                    }
                }
            }
