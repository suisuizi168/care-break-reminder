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

        private static string AssociationValue(string scheme, uint type)
        {
            uint size = 0;
            const uint protocol = 0x1000;
            AssocQueryString(protocol, type, scheme, "open", null, ref size);
            if (size == 0 || size > 32768) return null;
            var path = new StringBuilder((int)size);
            return AssocQueryString(protocol, type, scheme, "open", path, ref size) == 0 ? path.ToString() : null;
        }

        internal static string BrowserExecutable(string scheme)
        {
            const uint executable = 2;
            string path = AssociationValue(scheme, executable);
            if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
                return null;
            switch (Path.GetFileName(path).ToLowerInvariant())
            {
                case "rundll32.exe": case "launchwinapp.exe": case "applicationframehost.exe":
                case "explorer.exe": return null;
                default: return path;
            }
        }

        internal static string BrowserAppId(string scheme)
        {
            const uint appId = 21;
            return AssociationValue(scheme, appId);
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
