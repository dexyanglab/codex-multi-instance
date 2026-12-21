using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("叠窗 PaneDeck 安装程序")]
[assembly: AssemblyProduct("PaneDeck")]
[assembly: AssemblyCompany("DexYangLab")]
[assembly: AssemblyVersion("2.5.1.0")]
[assembly: AssemblyFileVersion("2.5.1.0")]

internal static class Setup
{
    const string Product = "叠窗 PaneDeck";
    const string Caption = Product + " 2.5.1";
    const string Signature = "dexyanglab/codex-multi-instance v1"; // Compatible with the four-slot installer.
    const string Old = "Codex 多开管理器 (DexYangLab).lnk";
    const string App = "CodexHub.exe";
    const int ChatShortcut = 6;
    static readonly string[] Files = { "0.ico", "1.ico", "2.ico", "3.ico", "4.ico", "5.ico", App };

    // The only source of installable files is the installer assembly's resources.
    // Never look for an application or icons alongside a downloaded installer.
    static void Unpack(string stage)
    {
        var package = Assembly.GetExecutingAssembly();
        foreach (string name in Files)
        {
            string path = Path.Combine(stage, name);
            using (var input = package.GetManifestResourceStream("PaneDeck." + name))
            {
                if (input == null || input.Length == 0) throw new InvalidDataException("安装包不完整，请重新下载。");
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                    input.CopyTo(output);
            }
            if (name == App)
            {
                var binary = AssemblyName.GetAssemblyName(path);
                if (binary.Name != "CodexHub" || binary.Version != package.GetName().Version)
                    throw new InvalidDataException("程序与安装包的版本不一致。");
            }
            else using (var icon = new Icon(path))
                if (icon.Width < 1) throw new InvalidDataException("无效图标 " + name);
        }
    }

    static string Link(string desktop, int i)
    {
        string label = i == 0 ? Product : i == ChatShortcut ? "共享聊天中心" :
            i == 1 ? "Codex 原版" : "Codex 实例 " + i;
        return Path.Combine(desktop, label + " (DexYangLab).lnk");
    }

    static string Arguments(int i) { return i == 0 ? "" : i == ChatShortcut ? "chats" : "open " + i; }
    static string IconFile(string root, int i) { return Path.Combine(root, (i == ChatShortcut ? 0 : i) + ".ico"); }

    static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    // Use Unicode shell links even on Windows images where WScript.Shell
    // converts shortcut paths to the active ANSI code page.
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr data, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder value, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string value);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out ushort key);
        void SetHotkey(ushort key);
        void GetShowCmd(out int value);
        void SetShowCmd(int value);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr owner, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    static void SaveShortcut(string path, string exe, string root, int i)
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(exe);
            link.SetWorkingDirectory(root);
            link.SetArguments(Arguments(i));
            link.SetIconLocation(IconFile(root, i), 0);
            link.SetDescription(i == ChatShortcut ? Product + " · 共享聊天中心" : Product);
            ((IPersistFile)link).Save(path, true);
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    static bool Matches(string path, string exe, string root, int slot)
    {
        if (!File.Exists(path)) return false;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
        var link = (IShellLinkW)new ShellLink();
        try
        {
            ((IPersistFile)link).Load(path, 0);
            var target = new StringBuilder(32768);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 4);
            if (!Same(target.ToString(), exe)) return false;
            if (slot < 0) return true;
            var work = new StringBuilder(32768);
            var args = new StringBuilder(1024);
            var icon = new StringBuilder(32768);
            int index;
            link.GetWorkingDirectory(work, work.Capacity);
            link.GetArguments(args, args.Capacity);
            link.GetIconLocation(icon, icon.Capacity, out index);
            return Same(work.ToString(), root) && Same(icon.ToString(), IconFile(root, slot)) && index == 0 &&
                args.ToString() == (slot == 0 ? "" : slot == ChatShortcut ? "chats" : "open " + slot);
        }
        catch (COMException) { return false; }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    static void RequireIdle(string exe)
    {
        foreach (var p in Process.GetProcessesByName("CodexHub"))
        using (p)
        {
            string path;
            try { path = p.MainModule.FileName; }
            catch { continue; }
            if (Same(path, exe)) throw new IOException("请先保存工作，彻底退出当前管理器及旧版托盘图标后重试。");
        }
    }

    static void Apply(string root, string desktop, bool install, bool check)
    {
        string exe = Path.Combine(root, App);
        string marker = Path.Combine(root, "hub.install");
        string old = Path.Combine(desktop, Old);
        if (Directory.Exists(root))
        {
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                !File.Exists(marker) || (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0 ||
                File.ReadAllText(marker) != Signature)
                throw new IOException("此目录不属于安装程序，未做更改。\n" + root);
            foreach (string name in Files)
            {
                string path = Path.Combine(root, name);
                if (Directory.Exists(path) || File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("程序文件位置已被目录或链接占用，未做更改。\n" + path);
            }
        }
        else if (!install) return;
        if (!Directory.Exists(desktop)) throw new IOException("无法访问桌面目录。");
        if (!check) RequireIdle(exe);
        {
            // Only replace shortcuts targeting the current user's copy of PaneDeck.
            for (int i = 0; i <= ChatShortcut; i++)
            {
                string path = Link(desktop, i);
                bool ours = Matches(path, exe, root, -1);
                if (install && (Directory.Exists(path) || File.Exists(path) && !ours))
                    throw new IOException("保留了同名快捷方式，请先改名后重试。\n" + path);
                if (!install && ours) File.Delete(path);
            }
            if (install)
            {
                Directory.CreateDirectory(root);
                if (!File.Exists(marker)) File.WriteAllText(marker, Signature);
                string stage = Directory.CreateDirectory(Path.Combine(root, "s-" + Guid.NewGuid().ToString("N").Substring(0, 16))).FullName;
                try
                {
                    Unpack(stage);
                    int committed = 0;
                    try
                    {
                        foreach (var name in Files)
                        {
                            string temp = Path.Combine(stage, name);
                            string target = Path.Combine(root, name);
                            if (File.Exists(target)) File.Replace(temp, target, temp + ".bak");
                            else File.Move(temp, target);
                            committed++;
                        }
                    }
                    catch
                    {
                        for (int j = committed - 1; j >= 0; j--)
                        {
                            string previous = Path.Combine(stage, Files[j] + ".bak");
                            string target = Path.Combine(root, Files[j]);
                            if (File.Exists(previous)) File.Replace(previous, target, null);
                            else File.Delete(target);
                        }
                        throw;
                    }
                    foreach (var name in Files) File.Delete(Path.Combine(stage, name + ".bak"));
                }
                finally
                {
                    foreach (var name in Files) File.Delete(Path.Combine(stage, name));
                    if (Directory.GetFileSystemEntries(stage).Length == 0) Directory.Delete(stage);
                }
                for (int i = 0; i <= ChatShortcut; i++)
                {
                    SaveShortcut(Link(desktop, i), exe, root, i);
                }
            }
            else
            {
                foreach (var name in Files) File.Delete(Path.Combine(root, name));
            }
            if (Matches(old, exe, root, -1)) File.Delete(old);
        }
    }

    static int Check()
    {
        // No real desktop, settings, credentials, Codex processes or app launch.
        string sandbox = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "PaneDeck-测试 " + Guid.NewGuid().ToString("N"))).FullName;
        string root = Path.Combine(sandbox, "app");
        string desktop = Directory.CreateDirectory(Path.Combine(sandbox, "desktop")).FullName;
        string exe = Path.Combine(root, App);
        string marker = Path.Combine(root, "hub.install");
        Apply(root, desktop, true, true);
        string old = Path.Combine(desktop, Old);
        File.Move(Link(desktop, 0), old);
        File.Delete(Link(desktop, 5));
        File.Delete(Link(desktop, ChatShortcut));
        File.Delete(Path.Combine(root, "5.ico"));
        string folder = Directory.CreateDirectory(Path.Combine(root, @"Instance2\Projects")).FullName;
        string keep = Path.Combine(folder, "keep.txt");
        File.WriteAllText(keep, "sample");
        Apply(root, desktop, true, true);
        // Upgrade from the previous six-shortcut release and reinstall.
        File.Delete(Link(desktop, ChatShortcut));
        Apply(root, desktop, true, true);
        Apply(root, desktop, true, true);
        if (File.Exists(old) || Directory.GetFiles(desktop, "*.lnk").Length != 7 ||
            Directory.GetFiles(root, "*.ico").Length != 6 || !File.Exists(exe)) return 3;
        for (int i = 0; i <= ChatShortcut; i++)
        {
            string icon = IconFile(root, i);
            using (var image = new Icon(icon)) if (image.Width < 1) return 4;
            if (!Matches(Link(desktop, i), exe, root, i)) return 5;
        }
        SaveShortcut(Link(desktop, 5), Path.Combine(sandbox, "unrelated.exe"), root, 5);
        try { Apply(root, desktop, true, true); return 6; }
        catch (IOException) { }
        Apply(root, desktop, false, true);
        Apply(root, desktop, false, true);
        if (File.ReadAllText(keep) != "sample" || File.Exists(exe) || !File.Exists(Link(desktop, 5)) ||
            Directory.GetFiles(desktop).Length != 1 || Directory.GetFiles(root, "*.ico").Length != 0 ||
            File.ReadAllText(marker) != Signature) return 7;
        File.Delete(Link(desktop, 5));
        File.Delete(keep);
        File.Delete(marker);
        Directory.Delete(folder);
        Directory.Delete(Path.Combine(root, "Instance2"));
        Directory.Delete(root);
        Directory.Delete(desktop);
        Directory.Delete(sandbox);
        return 0;
    }

    static DialogResult Choose(string root, string action)
    {
        bool exists = File.Exists(Path.Combine(root, "hub.install"));
        using (var form = new Form { Text = Caption, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Microsoft YaHei UI", 10F), AutoScaleMode = AutoScaleMode.Font,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            ClientSize = new Size(526, 268), Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) })
        {
            string title = action == "--uninstall" ? "卸载叠窗" : "叠窗 PaneDeck  2.5.1";
            form.Controls.Add(new Label { Text = title, AutoSize = true, Left = 22, Top = 19,
                Font = new Font(form.Font.FontFamily, 15, FontStyle.Bold) });
            string overview = action == "--uninstall" ?
                "移除程序、图标和对应的桌面快捷方式。" :
                "仅为当前用户安装，创建管理器、共享聊天中心和五个实例的桌面快捷方式。使用前请安装 Microsoft Store 版 Codex。";
            form.Controls.Add(new Label { Text = overview, Bounds = new Rectangle(24, 62, 480, 50) });
            form.Controls.Add(new Label { Text = "更新和卸载均会保留账号、设置、项目和聊天记录。",
                Bounds = new Rectangle(24, 116, 480, 25) });
            form.Controls.Add(new TextBox { Text = root, ReadOnly = true, TabStop = false,
                Bounds = new Rectangle(24, 148, 478, 28) });
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel,
                Bounds = new Rectangle(410, 206, 92, 37) };
            form.Controls.Add(cancel);
            form.CancelButton = cancel;
            if (action != "--uninstall") form.Controls.Add(new Button {
                Text = exists ? "更新或重新安装" : "安装", DialogResult = DialogResult.Yes,
                Bounds = new Rectangle(252, 206, 146, 37) });
            if (action == "--uninstall" || action == "" && exists)
                form.Controls.Add(new Button { Text = "卸载…", DialogResult = DialogResult.No,
                    Bounds = new Rectangle(24, 206, 96, 37) });
            return form.ShowDialog();
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 1) return 2;
        string action = args.Length == 0 ? "" : args[0];
        if (action != "" && action != "--check" && action != "--install" && action != "--uninstall") return 2;
        try
        {
            if (action == "--check") return Check();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (String.IsNullOrEmpty(local)) throw new IOException("无法获取当前用户的本地应用目录。");
            string root = Path.Combine(local, @"DexYangLab\CodexHub");
            DialogResult choice = Choose(root, action);
            if (choice != DialogResult.Yes && choice != DialogResult.No) return 0;
            bool install = choice == DialogResult.Yes;
            if (!install && MessageBox.Show("确定移除叠窗以及对应快捷方式？账号、设置、聊天和项目都会保留。",
                Caption, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                return 0;
            Apply(root, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), install, false);
            MessageBox.Show(install ? "安装完成。请从桌面打开「叠窗 PaneDeck」或「共享聊天中心」。"
                                    : "卸载完成。实例数据仍保留在\n" + root, Product);
            return 0;
        }
        catch (Exception ex)
        {
            if (action == "--check") Console.Error.WriteLine(ex);
            else MessageBox.Show(ex.Message, Product, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
