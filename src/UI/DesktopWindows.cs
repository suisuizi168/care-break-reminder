using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace LanBell
{
    internal static class DesktopWindows
    {
        private delegate bool EnumCallback(IntPtr handle, IntPtr arg);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, IntPtr arg);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr handle, uint command);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr handle, int index);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out int pid);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] private static extern int AssocQueryString(uint flags, uint type, string association, string verb, StringBuilder result, ref uint length);

        internal static string DefaultBrowser()
        {
            uint size = 0;
            const uint protocol = 0x1000, executable = 2;
            AssocQueryString(protocol, executable, "https", "open", null, ref size);
            if (size == 0 || size > 32768) throw new IOException("Windows 未返回默认浏览器，请检查 HTTPS 默认应用。");
            var path = new StringBuilder((int)size);
            if (AssocQueryString(protocol, executable, "https", "open", path, ref size) != 0)
                throw new IOException("无法读取当前默认浏览器。");
            return path.ToString();
        }

        private static bool Matches(int pid, string path)
        {
            const uint queryLimitedInformation = 0x1000;
            var process = OpenProcess(queryLimitedInformation, false, pid);
            if (process == IntPtr.Zero) return false;
            try
            {
                var buffer = new StringBuilder(1024);
                int length = buffer.Capacity;
                return QueryFullProcessImageName(process, 0, buffer, ref length) &&
                    string.Equals(buffer.ToString(), path, StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseHandle(process); }
        }

        internal static bool BelongsTo(IntPtr window, string path)
        {
            int pid;
            return window != IntPtr.Zero && IsWindowVisible(window) &&
                GetWindowThreadProcessId(window, out pid) != 0 && Matches(pid, path);
        }

        internal static List<IntPtr> ForExecutable(string path)
        {
            var windows = new List<IntPtr>();
            var matches = new Dictionary<int, bool>();
            EnumWindows(delegate(IntPtr window, IntPtr arg) {
                if (!IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero ||
                    (GetWindowLong(window, -20) & 0x80) != 0) return true;
                int pid; GetWindowThreadProcessId(window, out pid);
                bool match;
                if (!matches.TryGetValue(pid, out match)) matches.Add(pid, match = Matches(pid, path));
                if (match) windows.Add(window);
                return true;
            }, IntPtr.Zero);
            return windows;
        }
    }
}
