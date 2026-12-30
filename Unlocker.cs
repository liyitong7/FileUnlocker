using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FileLocker;

public static class Unlocker
{
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    const uint WM_CLOSE = 0x0010;

    /// <summary>
    /// 尝试解除占用。策略（不直接杀进程）：
    /// 1) explorer.exe 占用 → 发送刷新消息（Explorer 常常只是句柄缓存，刷新即释放）
    /// 2) 有窗口的进程 → 发送 WM_CLOSE，请求其自行关闭
    /// 3) 均失败 → 返回 false，由界面提示用户手动处理或选择强制结束
    /// </summary>
    public static (bool success, string message) TryUnlock(uint pid, string processName)
    {
        try
        {
            var proc = Process.GetProcessById((int)pid);
            proc.Refresh();

            // 1. Explorer 占用：发送刷新命令往往即可释放
            if (processName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
            {
                PostMessage(proc.MainWindowHandle, 0x0111 /*WM_COMMAND*/, (IntPtr)0x1A005 /*刷新*/, IntPtr.Zero);
                System.Threading.Thread.Sleep(800);
                if (!IsProcessAlive(pid)) return (true, "已通知 Explorer 刷新并释放占用。");
            }

            // 2. 有主窗口的进程：礼貌地请求关闭
            if (proc.MainWindowHandle != IntPtr.Zero)
            {
                PostMessage(proc.MainWindowHandle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                if (proc.WaitForExit(5000)) return (true, $"已向 {processName} 发送关闭请求，进程已正常退出。");
                return (false, $"已向 {processName} 发送关闭请求，但进程 5 秒内未响应（可能有未保存数据）。");
            }

            return (false, $"{processName} (PID {pid}) 没有窗口，无法优雅关闭。可能需要在该程序内手动关闭文件，或强制结束。");
        }
        catch (Exception ex)
        {
            return (false, $"操作失败：{ex.Message}");
        }
    }

    /// <summary>最后手段：强制结束进程（仅用户明确确认后调用）。</summary>
    public static (bool success, string message) ForceKill(uint pid)
    {
        try
        {
            var proc = Process.GetProcessById((int)pid);
            proc.Kill();
            proc.WaitForExit(3000);
            return (true, $"已结束进程 {pid}。");
        }
        catch (Exception ex) { return (false, $"结束进程失败：{ex.Message}"); }
    }

    static bool IsProcessAlive(uint pid)
    {
        try { Process.GetProcessById((int)pid).Refresh(); return !Process.GetProcessById((int)pid).HasExited; }
        catch { return false; }
    }
}
