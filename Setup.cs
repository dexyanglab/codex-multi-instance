using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Setup
{
    const string Product = "叠窗 PaneDeck";
    const string Signature = "dexyanglab/codex-multi-instance v1"; // Compatible with the four-slot installer.
    const string Old = "Codex 多开管理器 (DexYangLab).lnk";
    const string App = "CodexHub.exe";
    static string Source;
    static readonly string Build = AppDomain.CurrentDomain.BaseDirectory;

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    static void WriteIcon(string dest, int slot)
    {
        string source = Path.Combine(Source, slot + ".ico");
        if (File.Exists(source))
        {
            using (var icon = new Icon(source))
                if (icon.Width < 1) throw new InvalidDataException("无效图标 " + source);
            File.Copy(source, dest);
            return;
        }
        string[] colors = { "#242B45", "#147565", "#245EB4", "#864599", "#B34C21", "#A63865" };
        using (var bitmap = new Bitmap(64, 64))
        using (var g = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(ColorTranslator.FromHtml(colors[slot])))
        using (var font = new Font("Segoe UI", 39, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(brush, 1, 1, 62, 62);
            g.DrawString(slot == 0 ? "P" : slot.ToString(), font, Brushes.White, new RectangleF(0,-1,64,64), fmt);
            var handle = bitmap.GetHicon();
            try
            {
                using (var icon = Icon.FromHandle(handle))
                using (var stream = File.Create(dest)) icon.Save(stream);
            }
            finally { DestroyIcon(handle); }
        }
    }

    static string Link(string desktop, int i)
    {
        string label = i == 0 ? Product : i == 1 ? "Codex 原版" : "Codex 实例 " + i;
        return Path.Combine(desktop, label + " (DexYangLab).lnk");
    }

    static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    static bool Ours(dynamic shell, string path, string exe)
    {
        if (!File.Exists(path)) return false;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
        return Same((string)shell.CreateShortcut(path).TargetPath, exe);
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
                !File.Exists(marker) || File.ReadAllText(marker) != Signature)
                throw new IOException("此目录不属于安装程序，未做更改。\n" + root);
        }
        else if (!install) return;
        if (!Directory.Exists(desktop)) throw new IOException("无法访问桌面目录。");
        if (!check) RequireIdle(exe);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        try
        {
            // Only replace shortcuts targeting the current user's copy of PaneDeck.
            for (int i = 0; i <= 5; i++)
            {
                string path = Link(desktop, i);
                bool ours = Ours(shell, path, exe);
                if (install && (Directory.Exists(path) || File.Exists(path) && !ours))
                    throw new IOException("保留了同名快捷方式，请先改名后重试。\n" + path);
                if (!install && ours) File.Delete(path);
            }
            if (install)
            {
                string binary = Path.Combine(Build, App);
                AssemblyName.GetAssemblyName(binary);
                Directory.CreateDirectory(root);
                if (!File.Exists(marker)) File.WriteAllText(marker, Signature);
                string stage = Directory.CreateDirectory(Path.Combine(root, "s-" + Guid.NewGuid().ToString("N").Substring(0, 16))).FullName;
                string[] files = { "0.ico", "1.ico", "2.ico", "3.ico", "4.ico", "5.ico", App };
                try
                {
                    // Validate all resources before touching the installed copy.
                    for (int i = 0; i <= 5; i++) WriteIcon(Path.Combine(stage, files[i]), i);
                    File.Copy(binary, Path.Combine(stage, App));
                    int committed = 0;
                    try
                    {
                        foreach (var name in files)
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
                            string previous = Path.Combine(stage, files[j] + ".bak");
                            string target = Path.Combine(root, files[j]);
                            if (File.Exists(previous)) File.Replace(previous, target, null);
                            else File.Delete(target);
                        }
                        throw;
                    }
                    foreach (var name in files) File.Delete(Path.Combine(stage, name + ".bak"));
                }
                finally
                {
                    foreach (var name in files) File.Delete(Path.Combine(stage, name));
                    if (Directory.GetFileSystemEntries(stage).Length == 0) Directory.Delete(stage);
                }
                for (int i = 0; i <= 5; i++)
                {
                    dynamic link = shell.CreateShortcut(Link(desktop, i));
                    link.TargetPath = exe;
                    link.WorkingDirectory = root;
                    link.Arguments = i == 0 ? "" : "open " + i;
                    link.IconLocation = Path.Combine(root, i + ".ico") + ",0";
                    link.Description = Product;
                    link.Save();
                }
            }
            else
            {
                File.Delete(exe);
                for (int i = 0; i <= 5; i++) File.Delete(Path.Combine(root, i + ".ico"));
            }
            if (Ours(shell, old, exe)) File.Delete(old);
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    static int Check()
    {
        // No real desktop, settings, credentials, Codex processes or app launch.
        string sandbox = Directory.CreateDirectory(Path.Combine(Build, "测试 安装")).FullName;
        string root = Path.Combine(sandbox, "app");
        string desktop = Directory.CreateDirectory(Path.Combine(sandbox, "desktop")).FullName;
        string exe = Path.Combine(root, App);
        string marker = Path.Combine(root, "hub.install");
        Apply(root, desktop, true, true);
        string old = Path.Combine(desktop, Old);
        File.Move(Link(desktop, 0), old);
        File.Delete(Link(desktop, 5));
        File.Delete(Path.Combine(root, "5.ico"));
        string folder = Directory.CreateDirectory(Path.Combine(root, @"Instance2\Projects")).FullName;
        string keep = Path.Combine(folder, "keep.txt");
        File.WriteAllText(keep, "sample");
        Apply(root, desktop, true, true);
        Apply(root, desktop, true, true);
        if (File.Exists(old) || Directory.GetFiles(desktop, "*.lnk").Length != 6 ||
            Directory.GetFiles(root, "*.ico").Length != 6 || !File.Exists(exe)) return 3;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        for (int i = 0; i <= 5; i++)
        {
            string icon = Path.Combine(root, i + ".ico");
            using (var image = new Icon(icon)) if (image.Width < 1) return 4;
            dynamic link = shell.CreateShortcut(Link(desktop, i));
            if (!Same((string)link.TargetPath, exe) || link.Arguments != (i == 0 ? "" : "open " + i) ||
                !Same((string)link.WorkingDirectory, root) || !((string)link.IconLocation).StartsWith(icon + ",", StringComparison.OrdinalIgnoreCase))
                return 5;
        }
        dynamic other = shell.CreateShortcut(Link(desktop, 5));
        other.TargetPath = Path.Combine(sandbox, "unrelated.exe");
        other.Save();
        try { Apply(root, desktop, true, true); return 6; }
        catch (IOException) { }
        Apply(root, desktop, false, true);
        if (File.ReadAllText(keep) != "sample" || File.Exists(exe) || !File.Exists(Link(desktop, 5)) ||
            Directory.GetFiles(desktop).Length != 1 || Directory.GetFiles(root, "*.ico").Length != 0) return 7;
        Marshal.FinalReleaseComObject(shell);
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

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        try
        {
            Source = Path.GetFullPath(args[1]);
            if (args[0] == "--check") return Check();
            bool install = args[0] == "--install";
            if (!install && args[0] != "--uninstall") return 2;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string root = Path.Combine(local, @"DexYangLab\CodexHub");
            string text = install ? "为当前用户安装或更新叠窗，并创建六个桌面快捷方式？\n旧版实例数据会保留。"
                                  : "卸载叠窗及相关快捷方式？\n将保留实例数据、偏好设置、项目和登录状态。";
            if (MessageBox.Show(text + "\n\n" + root, Product, MessageBoxButtons.OKCancel) != DialogResult.OK)
                return 0;
            Apply(root, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), install, false);
            MessageBox.Show(install ? "安装完成。请先安装并启动 Microsoft Store 版 Codex，再打开桌面上的叠窗。"
                                    : "卸载完成。实例数据仍保留在\n" + root, Product);
            return 0;
        }
        catch (Exception ex)
        {
            if (args[0] == "--check") Console.Error.WriteLine(ex);
            else MessageBox.Show(ex.Message, Product, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
