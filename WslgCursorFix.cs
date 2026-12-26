using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WslgCursorFix
{
    internal static class Program
    {
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_MOVE = 0xF010;
        private const byte VK_RETURN = 0x0D;
        private const byte VK_ESCAPE = 0x1B;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint TH32CS_SNAPPROCESS = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public uint cbSize;
            public uint flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr h, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int cls, IntPtr info, int len, out int needed);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);

        private class WindowInfo
        {
            public IntPtr Handle;
            public uint Pid;
            public string Title;
            public bool Maximized;
            public bool Minimized;
            public RECT Rect;
        }

        private class WindowState
        {
            public bool Maximized;
            public bool Fixed;
            public int Attempts;
        }

        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WslgCursorFix.log");

        private static void Main(string[] args)
        {
            string exeName = Path.GetFileNameWithoutExtension(Process.GetCurrentProcess().MainModule.FileName);
            string mode = exeName.IndexOf("Monitor", StringComparison.OrdinalIgnoreCase) >= 0 ? "monitor" : "once";
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--list") mode = "list";
                else if (a == "--once") mode = "once";
                else if (a == "--monitor") mode = "monitor";
            }

            int level = GetIntegrityLevel(Process.GetCurrentProcess().Id);
            if (level < 12288)
            {
                string msg = "ERROR: Run as Administrator (High integrity). Current integrity level: " + level;
                Console.WriteLine(msg);
                Log(msg);
                return;
            }

            if (mode == "list")
            {
                foreach (var w in GetWindows())
                {
                    Console.WriteLine("0x{0:X} pid={1} maximized={2} minimized={3} rect={4},{5},{6},{7} title='{8}'",
                        w.Handle.ToInt64(), w.Pid, w.Maximized, w.Minimized,
                        w.Rect.Left, w.Rect.Top, w.Rect.Right, w.Rect.Bottom, w.Title);
                }
                return;
            }

            if (mode == "once")
            {
                var windows = GetWindows();
                if (windows.Count == 0) { Console.WriteLine("no matching WSLg window"); return; }
                foreach (var w in windows)
                {
                    if (w.Maximized || w.Minimized) { Console.WriteLine("skip '{0}'", w.Title); continue; }
                    bool ok = Fix(w);
                    string line = string.Format("sync '{0}': {1}", w.Title, ok);
                    Console.WriteLine(line);
                    Log(line);
                }
                return;
            }

            using (var mutex = new Mutex(false, "Global\\WslgCursorFixMonitor"))
            {
                if (!mutex.WaitOne(0))
                {
                    Console.WriteLine("WslgCursorFixMonitor is already running");
                    Log("already running");
                    return;
                }
                Monitor();
            }
        }

        private static void Monitor()
        {
            var state = new Dictionary<IntPtr, WindowState>();
            while (true)
            {
                try
                {
                    var windows = GetWindows();
                    var alive = new HashSet<IntPtr>();
                    foreach (var w in windows)
                    {
                        alive.Add(w.Handle);
                        WindowState s;
                        if (!state.TryGetValue(w.Handle, out s))
                        {
                            s = new WindowState { Maximized = w.Maximized, Fixed = false, Attempts = 0 };
                            state[w.Handle] = s;
                        }

                        if (w.Maximized || w.Minimized)
                        {
                            s.Maximized = w.Maximized;
                            s.Fixed = false;
                            s.Attempts = 0;
                            continue;
                        }

                        bool restored = s.Maximized && !w.Maximized;
                        if (restored)
                        {
                            s.Fixed = false;
                            s.Attempts = 0;
                        }

                        if (!s.Fixed || restored)
                        {
                            if (Fix(w))
                            {
                                s.Fixed = true;
                                Log(string.Format("synced '{0}'", w.Title));
                            }
                            else
                            {
                                s.Attempts++;
                                if (s.Attempts >= 5)
                                {
                                    s.Fixed = true;
                                    Log(string.Format("gave up on '{0}'", w.Title));
                                }
                            }
                        }
                        s.Maximized = w.Maximized;
                    }

                    if (state.Count > alive.Count)
                    {
                        var dead = new List<IntPtr>();
                        foreach (var k in state.Keys) if (!alive.Contains(k)) dead.Add(k);
                        foreach (var k in dead) state.Remove(k);
                    }
                }
                catch (Exception ex)
                {
                    Log("ERROR " + ex.Message);
                }
                Thread.Sleep(500);
            }
        }

        private static List<WindowInfo> GetWindows()
        {
            var result = new List<WindowInfo>();
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len == 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();

                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (!IsWslgMsrdc(pid)) return true;

                RECT rect;
                GetWindowRect(hWnd, out rect);
                result.Add(new WindowInfo
                {
                    Handle = hWnd,
                    Pid = pid,
                    Title = title,
                    Maximized = IsZoomed(hWnd),
                    Minimized = IsIconic(hWnd),
                    Rect = rect
                });
                return true;
            }, IntPtr.Zero);
            return result;
        }

        private static bool IsWslgMsrdc(uint pid)
        {
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    if (!string.Equals(p.ProcessName, "msrdc", StringComparison.OrdinalIgnoreCase)) return false;
                }
                uint parentPid = GetParentProcessId(pid);
                if (parentPid == 0) return false;
                using (var parent = Process.GetProcessById((int)parentPid))
                {
                    return string.Equals(parent.ProcessName, "wslhost", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        private static uint GetParentProcessId(uint pid)
        {
            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return 0;
            try
            {
                var entry = new PROCESSENTRY32();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (!Process32First(snapshot, ref entry)) return 0;
                do
                {
                    if (entry.th32ProcessID == pid) return entry.th32ParentProcessID;
                } while (Process32Next(snapshot, ref entry));
                return 0;
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        private static bool Fix(WindowInfo w)
        {
            if (w.Maximized || w.Minimized) return false;

            SetForegroundWindow(w.Handle);
            Thread.Sleep(200);
            PostMessage(w.Handle, WM_SYSCOMMAND, (IntPtr)SC_MOVE, IntPtr.Zero);

            bool started = false;
            var deadline = DateTime.UtcNow.AddMilliseconds(1500);
            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(50);
                if (GetMoveLoopWindow(w.Handle) == w.Handle) { started = true; break; }
            }
            if (!started) return false;

            keybd_event(VK_RETURN, 0x1C, 0, UIntPtr.Zero);
            keybd_event(VK_RETURN, 0x1C, KEYEVENTF_KEYUP, UIntPtr.Zero);
            Thread.Sleep(250);

            if (GetMoveLoopWindow(w.Handle) == w.Handle)
            {
                keybd_event(VK_ESCAPE, 0, 0, UIntPtr.Zero);
                keybd_event(VK_ESCAPE, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                return false;
            }
            return true;
        }

        private static IntPtr GetMoveLoopWindow(IntPtr hWnd)
        {
            uint pid;
            uint tid = GetWindowThreadProcessId(hWnd, out pid);
            var info = new GUITHREADINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(GUITHREADINFO));
            if (!GetGUIThreadInfo(tid, ref info)) return IntPtr.Zero;
            return info.hwndMoveSize;
        }

        private static int GetIntegrityLevel(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return -1;
            IntPtr token;
            if (!OpenProcessToken(h, 0x0008, out token)) { CloseHandle(h); return -1; }

            int needed;
            GetTokenInformation(token, 25, IntPtr.Zero, 0, out needed);
            int result = -1;
            if (needed > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(needed);
                if (GetTokenInformation(token, 25, buf, needed, out needed))
                {
                    IntPtr sid = Marshal.ReadIntPtr(buf);
                    byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                    result = Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
                }
                Marshal.FreeHGlobal(buf);
            }
            CloseHandle(token);
            CloseHandle(h);
            return result;
        }

        private static void Log(string message)
        {
            try
            {
                File.AppendAllText(LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
            }
            catch { }
        }
    }
}
