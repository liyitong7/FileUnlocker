using Microsoft.Win32;

namespace FileLocker;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // FileLocker.exe --install  安装右键菜单
        // FileLocker.exe --uninstall 卸载右键菜单
        // FileLocker.exe "路径"      检测该路径
        if (args.Length > 0)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "--install": InstallContextMenu(); return 0;
                case "--uninstall": UninstallContextMenu(); return 0;
            }
        }

        string target = args.FirstOrDefault() ?? "";
        if (string.IsNullOrEmpty(target))
        {
            using var ofd = new System.Windows.Forms.OpenFileDialog
            {
                Title = "选择要检测占用的文件或文件夹",
                CheckFileExists = false,
                FileName = "选择此文件夹",
                ValidateNames = false
            };
            if (ofd.ShowDialog() != System.Windows.Forms.DialogResult.OK) return 1;
            target = Path.GetDirectoryName(ofd.FileName)!;
        }

        Application.EnableVisualStyles();
        Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        Application.Run(new MainForm(Path.GetFullPath(target)));
        return 0;
    }

    static string ExePath => Environment.ProcessPath ?? AssemblyPath();

    static string AssemblyPath()
    {
        using var p = System.Diagnostics.Process.GetCurrentProcess();
        return p.MainModule!.FileName!;
    }

    static void InstallContextMenu()
    {
        // 文件右键菜单
        using (var key = Registry.ClassesRoot.CreateSubKey(@"*\shell\FileLocker"))
        {
            key.SetValue("MUIVerb", "检测进程占用");
            key.SetValue("Icon", ExePath);
            using var cmd = key.CreateSubKey("command");
            cmd.SetValue("", $"\"{ExePath}\" \"%1\"");
        }
        // 文件夹右键菜单（对文件夹本身）
        using (var key = Registry.ClassesRoot.CreateSubKey(@"Directory\shell\FileLocker"))
        {
            key.SetValue("MUIVerb", "检测进程占用");
            key.SetValue("Icon", ExePath);
            using var cmd = key.CreateSubKey("command");
            cmd.SetValue("", $"\"{ExePath}\" \"%V\"");
        }
        MessageBox.Show("右键菜单安装成功！右键任意文件/文件夹即可看到「检测进程占用」。", "安装完成");
    }

    static void UninstallContextMenu()
    {
        try { Registry.ClassesRoot.DeleteSubKeyTree(@"*\shell\FileLocker", false); } catch { }
        try { Registry.ClassesRoot.DeleteSubKeyTree(@"Directory\shell\FileLocker", false); } catch { }
        MessageBox.Show("右键菜单已卸载。");
    }
}
