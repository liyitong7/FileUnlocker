using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace FileLocker;

public record LockedFileInfo(uint ProcessId, string ProcessName, string ProcessPath);

public static class FileUsageChecker
{
    #region Restart Manager API
    const int RmRebootReasonNone = 0;
    const int CCH_RM_MAX_APP_NAME = 255;
    const int CCH_RM_MAX_SVC_NAME = 63;
    const int ERROR_MORE_DATA = 234;

    enum RM_APP_TYPE { RmUnknownApp = 0, RmMainWindow = 1, RmOtherWindow = 2, RmService = 3, RmExplorer = 4, RmConsole = 5, RmCritical = 1000 }

    [StructLayout(LayoutKind.Sequential)]
    struct RM_UNIQUE_PROCESS { public int dwProcessId; public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)] public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)] public string strServiceShortName;
        public RM_APP_TYPE ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)] public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames,
        uint nApplications, RM_UNIQUE_PROCESS[]? rgApplications, uint nServices, string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

    [DllImport("rstrtmgr.dll")]
    static extern int RmEndSession(uint pSessionHandle);

    [DllImport("rstrtmgr.dll")]
    static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded,
        ref uint pnProcInfo, [In, Out] RM_PROCESS_INFO[]? rgAffectedApps, ref uint lpdwRebootReasons);
    #endregion

    /// <summary>检测哪些进程占用了指定文件或文件夹（含其内部文件）。</summary>
    public static List<LockedFileInfo> FindLockers(string path)
    {
        var result = new List<LockedFileInfo>();
        var files = new List<string>();

        if (File.Exists(path))
            files.Add(path);
        else if (Directory.Exists(path))
        {
            // 文件夹：抽样检测其中文件（检测所有文件太慢，取前 200 个）
            try
            {
                files = Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly)
                                 .Take(200).ToList();
                if (files.Count == 0)
                    files.Add(Path.Combine(path, "$$__probe__$$")); // 空文件夹探测
            }
            catch { }
        }
        else
        {
            // 不存在的路径：直接探测该路径本身（可能被打开的句柄持有）
            files.Add(path);
        }

        if (files.Count == 0) return result;

        string key = Guid.NewGuid().ToString();
        int res = RmStartSession(out uint handle, 0, key);
        if (res != 0) throw new Exception($"RmStartSession 失败，错误码 {res}");

        try
        {
            uint pnProcInfoNeeded = 0, pnProcInfo = 0, lpdwRebootReasons = RmRebootReasonNone;
            res = RmRegisterResources(handle, (uint)files.Count, files.ToArray(), 0, null, 0, null);
            if (res != 0) throw new Exception($"RmRegisterResources 失败，错误码 {res}");

            var processInfo = new RM_PROCESS_INFO[10];
            res = RmGetList(handle, out pnProcInfoNeeded, ref pnProcInfo, processInfo, ref lpdwRebootReasons);
            if (res == ERROR_MORE_DATA)
            {
                processInfo = new RM_PROCESS_INFO[pnProcInfoNeeded];
                pnProcInfo = pnProcInfoNeeded;
                res = RmGetList(handle, out pnProcInfoNeeded, ref pnProcInfo, processInfo, ref lpdwRebootReasons);
            }
            if (res != 0) throw new Exception($"RmGetList 失败，错误码 {res}");

            var seen = new HashSet<uint>();
            for (int i = 0; i < pnProcInfo; i++)
            {
                uint pid = (uint)processInfo[i].Process.dwProcessId;
                if (!seen.Add(pid)) continue;
                string name = processInfo[i].strAppName;
                string exePath = "";
                try
                {
                    var p = Process.GetProcessById((int)pid);
                    exePath = p.MainModule?.FileName ?? "";
                    if (string.IsNullOrEmpty(name)) name = p.ProcessName;
                }
                catch { }
                result.Add(new LockedFileInfo(pid, name, exePath));
            }
        }
        finally
        {
            RmEndSession(handle);
        }
        return result;
    }
}
