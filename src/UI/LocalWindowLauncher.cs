using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class LocalWindowLauncher : IDisposable
    {
        private sealed class Instance
        {
            internal IntPtr Window;
            internal readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        }

        private readonly Dictionary<string, Instance> instances = new Dictionary<string, Instance>(StringComparer.OrdinalIgnoreCase);
        private bool disposed;

        internal static string LocalExecutable(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length < 3 || !char.IsLetter(value[0]) ||
                value[1] != ':' || (value[2] != '\\' && value[2] != '/') ||
                !string.Equals(Path.GetExtension(value), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择本机磁盘上的 .exe 文件。");
            string path = Path.GetFullPath(value);
            if (new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                throw new IOException("请选择本机磁盘上的程序。");
            if (!File.Exists(path)) throw new FileNotFoundException("找不到所选程序：" + path);
            return path;
        }

        internal static string WebAddress(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string text = value.Trim();
            Uri uri;
            if (!(text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) ||
                text.Any(char.IsControl) || text.IndexOfAny(new[] { '"', '\\' }) >= 0 ||
                !Uri.TryCreate(text, UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host))
                throw new FormatException("请输入以 https:// 或 http:// 开头的完整网址，或留空。");
            return uri.AbsoluteUri;
        }

#if HOST
        internal async Task<string> Open(ReceiveRule rule)
#else
        internal async Task Open(ReceiveRule rule)
#endif
        {
            string url = rule.LaunchBrowser ? WebAddress(rule.BrowserUrl) : "";
            string scheme = url.Length == 0 ? Uri.UriSchemeHttps : new Uri(url).Scheme;
            string path = rule.LaunchBrowser ? DesktopWindows.BrowserExecutable(scheme) : LocalExecutable(rule.ProgramPath);
            Instance slot;
            string key = (rule.LaunchBrowser ? "browser:" : "program:") + path;
            if (!instances.TryGetValue(key, out slot)) instances.Add(key, slot = new Instance());
            await slot.Gate.WaitAsync();
            try
            {
                if (disposed) throw new ObjectDisposedException(Program.DisplayName);
                bool reuse = path != null && url.Length == 0 && DesktopWindows.BelongsTo(slot.Window, path);
                var window = reuse ? slot.Window : await LaunchWindow(path, rule.LaunchBrowser, url);
                if (window == IntPtr.Zero)
                {
#if HOST
                    return "已交由默认浏览器打开";
#else
                    return;
#endif
                }
                if (url.Length == 0) slot.Window = window;
                var display = NotificationDisplay.Connected().FirstOrDefault(d =>
                    string.Equals(d.Id, rule.DisplayId, StringComparison.OrdinalIgnoreCase));
                var screen = display == null ? Screen.PrimaryScreen : display.Screen;
                if (screen == null) throw new IOException("当前没有可用的显示器。");
                await Place(window, screen, !reuse);
#if HOST
                string fallback = display == null && !string.IsNullOrEmpty(rule.DisplayId) ? "（指定屏幕未连接，使用主屏）" : "";
                return (reuse ? "已恢复 " : "已打开 ") + Path.GetFileName(path) + fallback;
#endif
            }
            finally { slot.Gate.Release(); }
        }

        private async Task<IntPtr> LaunchWindow(string path, bool browser, string url)
        {
            var before = path == null ? new HashSet<IntPtr>() : new HashSet<IntPtr>(DesktopWindows.ForExecutable(path));
            var previousForeground = DesktopWindows.GetForegroundWindow();
            string arguments = "";
            bool expectNewWindow = false;
            if (browser || before.Count > 0)
            {
                string target = url.Length == 0 ? "about:blank" : "\"" + url + "\"";
                switch ((Path.GetFileNameWithoutExtension(path) ?? "").ToLowerInvariant())
                {
                    case "firefox": arguments = "-new-window " + target; expectNewWindow = true; break;
                    case "chrome": case "msedge": case "brave": case "vivaldi": case "opera":
                        arguments = "--new-window " + target; expectNewWindow = true; break;
                    default:
                        if (url.Length > 0) arguments = target;
                        break;
                }
            }
            string appId = browser && !expectNewWindow && url.Length == 0 ? DesktopWindows.BrowserAppId(Uri.UriSchemeHttps) : null;
            bool viaShell = browser && (path == null || (!expectNewWindow && (url.Length > 0 || !string.IsNullOrEmpty(appId))));
            Process started = null;
            if (!viaShell)
            {
                try
                {
                    started = Process.Start(new ProcessStartInfo(path, arguments) {
                        UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)
                    });
                }
                catch (Win32Exception ex)
                {
                    if (!browser || ex.NativeErrorCode == 1223) throw;
                    viaShell = true;
                }
            }
            if (viaShell) started = OpenAssociatedBrowser(url, appId);
            using (var process = started)
            {
                if (path == null) return IntPtr.Zero;
                var wait = Stopwatch.StartNew();
                while (wait.ElapsedMilliseconds < 8000)
                {
                    if (disposed) throw new ObjectDisposedException(Program.DisplayName);
                    var windows = DesktopWindows.ForExecutable(path);
                    var window = windows.FirstOrDefault(h => !before.Contains(h));
                    if (window != IntPtr.Zero) return window;
                    if (!expectNewWindow && process != null && !process.HasExited)
                    {
                        process.Refresh();
                        window = process.MainWindowHandle;
                        if (DesktopWindows.BelongsTo(window, path)) return window;
                    }
                    var foreground = DesktopWindows.GetForegroundWindow();
                    if ((!expectNewWindow || browser) && wait.ElapsedMilliseconds >= 700 && foreground != previousForeground && windows.Contains(foreground)) return foreground;
                    if (!expectNewWindow && !viaShell && wait.ElapsedMilliseconds >= 1500 && windows.Count == 1 && before.Contains(windows[0])) return windows[0];
                    await Task.Delay(120);
                }
                var active = DesktopWindows.GetForegroundWindow();
                if (browser && DesktopWindows.BelongsTo(active, path)) return active;
                if (viaShell) return IntPtr.Zero;
                throw new IOException("已调用程序，但未能确定要显示的主窗口。");
            }
        }

        private static Process OpenAssociatedBrowser(string url, string appId)
        {
            string target = url;
            if (url.Length == 0)
            {
                appId = appId ?? DesktopWindows.BrowserAppId(Uri.UriSchemeHttps);
                if (string.IsNullOrWhiteSpace(appId))
                    throw new IOException("请在 Windows 设置中选择默认浏览器，或填写要打开的网址。");
                target = @"shell:AppsFolder\" + appId;
            }
            return Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Verb = "open" });
        }

        [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int state);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);

        private async Task Place(IntPtr window, Screen target, bool freshlyLaunched)
        {
            var deadline = Stopwatch.StartNew();
            var stable = new Stopwatch();
            bool positioned = false;
            long nextAttempt = 0;
            while (deadline.ElapsedMilliseconds < 5000)
            {
                if (disposed) throw new ObjectDisposedException(Program.DisplayName);
                if (!DesktopWindows.IsWindowVisible(window)) throw new IOException("目标窗口已关闭或隐藏。");
                bool onScreen = Screen.FromHandle(window).DeviceName == target.DeviceName;
                if (positioned && onScreen && !IsIconic(window) && IsZoomed(window))
                {
                    if (!stable.IsRunning) stable.Start();
                    if (stable.ElapsedMilliseconds >= (freshlyLaunched ? 1000 : 150))
                    {
                        SetForegroundWindow(window);
                        return;
                    }
                }
                else
                {
                    stable.Reset();
                    if (deadline.ElapsedMilliseconds >= nextAttempt)
                    {
                        if (IsIconic(window) || (IsZoomed(window) && !onScreen))
                        {
                            ShowWindowAsync(window, 9);
                            nextAttempt = deadline.ElapsedMilliseconds + 120;
                        }
                        else
                        {
                            if (!onScreen || !IsZoomed(window)) MoveToScreen(window, target.WorkingArea);
                            ShowWindowAsync(window, 3);
                            positioned = true;
                            nextAttempt = deadline.ElapsedMilliseconds + 350;
                        }
                    }
                }
                await Task.Delay(75);
            }
            throw new IOException("已打开程序，但未确认窗口在所选屏幕最大化。");
        }

        private static void MoveToScreen(IntPtr window, Rectangle area)
        {
            Rect bounds;
            if (!GetWindowRect(window, out bounds)) throw new Win32Exception(Marshal.GetLastWin32Error());
            int width = Math.Min(area.Width, Math.Max(1, bounds.Right - bounds.Left));
            int height = Math.Min(area.Height, Math.Max(1, bounds.Bottom - bounds.Top));
            bool alreadyOnScreen = area.Contains(Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
            int x = alreadyOnScreen ? bounds.Left : area.Left + (area.Width - width) / 2;
            int y = alreadyOnScreen ? bounds.Top : area.Top + (area.Height - height) / 2;
            const uint asyncNoZOrderNoActivate = 0x4000 | 0x0004 | 0x0010;
            if (!SetWindowPos(window, IntPtr.Zero, x, y, width, height, asyncNoZOrderNoActivate))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public void Dispose()
        {
            disposed = true;
            instances.Clear();
        }
    }
}
