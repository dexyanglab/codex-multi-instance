using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Setup
{
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string Alias = Path.Combine(Local, @"Microsoft\WindowsApps\chatgpt-desktop.exe");
    const string Product = "DexYangLab Codex Hub";
    const string Signature = "dexyanglab/codex-multi-instance v1";
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    static void DrawIcon(string path, int index)
    {
        string[] palette = { "#242B45", "#147565", "#245EB4", "#864599", "#B34C21" };
        using (var bitmap = new Bitmap(64, 64)) using (var g = Graphics.FromImage(bitmap)) using (
            var fill = new SolidBrush(ColorTranslator.FromHtml(
                palette[index]))) using (var font = new Font("Segoe UI", 39, FontStyle.Bold,
                                                             GraphicsUnit.Pixel)) using (var fmt = new StringFormat {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
        })
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(fill, 1, 1, 62, 62);
            g.DrawString(index == 0 ? "H" : index.ToString(), font, Brushes.White, new RectangleF(0, -1, 64, 64), fmt);
            var handle = bitmap.GetHicon();
            try
            {
                using (var icon = Icon.FromHandle(handle)) using (var stream = File.Create(path)) icon.Save(stream);
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
    }

    static void Apply(string root, string desktop, bool install)
    {
        string exe = Path.Combine(root, "CodexHub.exe");
        string marker = Path.Combine(root, "hub.install");
        if (Directory.Exists(root) && (!File.Exists(marker) || File.ReadAllText(marker) != Signature))
            throw new IOException("目标目录不是本程序创建的，未做更改。\n" + root);
        if (!Directory.Exists(root) && !install)
            return;
        if (!Directory.Exists(desktop))
            throw new IOException("无法访问桌面目录。");
        foreach (var p in Process.GetProcessesByName("CodexHub"))
        {
            using (p)
            {
                string path;
                try
                {
                    path = p.MainModule.FileName;
                }
                catch
                {
                    continue;
                }
                if (String.Equals(path, exe, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("请关闭管理器和编号托盘图标后重试。");
            }
        }
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        if (install)
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(marker, Signature);
            File.Copy(Application.ExecutablePath, exe, true);
        }
        for (int i = 0; i <= 4; i++)
        {
            string icon = Path.Combine(root, i + ".ico");
            string name = i == 0 ? "Codex 多开管理器" : i == 1 ? "Codex 原版" : "Codex 实例 " + i;
            string path = Path.Combine(desktop, name + " (DexYangLab).lnk");
            dynamic link = shell.CreateShortcut(path);
            bool ours =
                !File.Exists(path) || String.Equals((string)link.TargetPath, exe, StringComparison.OrdinalIgnoreCase);
            if (install)
            {
                DrawIcon(icon, i);
                if (!ours)
                    throw new IOException("保留了同名快捷方式，请先改名后重试。\n" + path);
                link.TargetPath = exe;
                link.WorkingDirectory = root;
                link.Arguments = i == 0 ? "" : "open " + i;
                link.IconLocation = icon + ",0";
                link.Description = Product;
                link.Save();
            }
            else
            {
                if (ours && File.Exists(path))
                    File.Delete(path);
                if (File.Exists(icon))
                    File.Delete(icon);
            }
        }
        if (!install && File.Exists(exe))
            File.Delete(exe);
        // Preserve the ownership marker, projects, preferences and sign-ins for later installs.
    }

    internal static int Run(bool install)
    {
        try
        {
            string root = Path.Combine(Local, @"DexYangLab\CodexHub");
            if (install && !File.Exists(Alias))
                throw new FileNotFoundException(
                    "请安装 Microsoft Store 版 Codex 并启用 chatgpt-desktop.exe 执行别名。");
            string text = install ? "为当前用户安装并创建五个桌面快捷方式？"
                                  : "移除管理器和快捷方式？将保留实例数据、登录状态和项目。";
            if (MessageBox.Show(text + "\n\n" + root, Product, MessageBoxButtons.OKCancel) != DialogResult.OK)
                return 0;
            Apply(root, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), install);
            MessageBox.Show(install ? "安装完成。请先打开原版，再打开桌面的多开管理器。"
                                    : "卸载完成。实例数据仍保留在\n" + root,
                            Product);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, Product, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    internal static int Check()
    {
        try
        {
            string sandbox = Path.Combine(Path.GetTempPath(), "CodexHub check " + Guid.NewGuid().ToString("N"));
            string root = Path.Combine(sandbox, "app");
            string desktop = Directory.CreateDirectory(Path.Combine(sandbox, "desktop")).FullName;
            Apply(root, desktop, true);
            string keep =
                Path.Combine(Directory.CreateDirectory(Path.Combine(root, @"Instance2\Projects")).FullName, "keep.txt");
            File.WriteAllText(keep, "sample");
            Apply(root, desktop, true);
            if (Directory.GetFiles(desktop, "*.lnk").Length != 5 || Directory.GetFiles(root, "*.ico").Length != 5)
                return 3;
            for (int i = 0; i <= 4; i++)
                using (var icon = new Icon(Path.Combine(root, i + ".ico"))) if (icon.Width < 1) return 4;
            Apply(root, desktop, false);
            if (File.ReadAllText(keep) != "sample" || File.Exists(Path.Combine(root, "CodexHub.exe")) ||
                Directory.GetFiles(desktop).Length != 0)
                return 5;
            File.Delete(keep);
            File.Delete(Path.Combine(root, "hub.install"));
            Directory.Delete(Path.GetDirectoryName(keep));
            Directory.Delete(Path.Combine(root, "Instance2"));
            Directory.Delete(root);
            Directory.Delete(desktop);
            Directory.Delete(sandbox);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 6;
        }
    }
}
