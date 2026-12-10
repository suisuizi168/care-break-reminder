#if !HOST
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.UI.Notifications;

namespace LanBell
{
    [ComVisible(true), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("53E31837-6600-4A81-9395-75CFFE746F94")]
    public interface INotificationActivationCallback
    {
        void Activate([MarshalAs(UnmanagedType.LPWStr)] string appId,
            [MarshalAs(UnmanagedType.LPWStr)] string arguments, IntPtr input, uint count);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
#if DEBUG
    [Guid("B3615BFB-B9E8-4755-A772-9FD3685A58E9")]
#else
    [Guid("DFBFEB98-59A2-40E9-A409-8334716C5DA2")]
#endif
    public sealed class GuestNotificationActivation : INotificationActivationCallback
    {
        internal static Action Open;
        public void Activate(string appId, string arguments, IntPtr input, uint count)
        {
            var open = Open;
            if (appId == Program.ProfileName && open != null) open();
        }
    }

    internal sealed partial class MainForm
    {
        private static readonly bool supportsGuestToasts = SupportsGuestToasts();
        private int? activationCookie;

        private static bool SupportsGuestToasts()
        {
            string build = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                "CurrentBuildNumber", null) as string;
            int buildNumber;
            return int.TryParse(build, out buildNumber) && buildNumber >= 17763;
        }

        private void PrepareGuestNotifications()
        {
            if (!supportsGuestToasts || activationCookie.HasValue) return;
            string clsid = typeof(GuestNotificationActivation).GUID.ToString("B");
            using (var server = Registry.CurrentUser.CreateSubKey(
                @"Software\Classes\CLSID\" + clsid + @"\LocalServer32"))
                server.SetValue("", "\"" + typeof(Program).Assembly.Location + "\" --notification");
            using (var key = Registry.CurrentUser.CreateSubKey(
                @"Software\Classes\AppUserModelId\" + Program.ProfileName))
            {
                key.SetValue("DisplayName", Program.DisplayName);
                key.SetValue("CustomActivator", clsid);
            }
            GuestNotificationActivation.Open = delegate {
                if (IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke((Action)Reveal); }
                    catch (InvalidOperationException) { }
                }
            };
            activationCookie = new RegistrationServices().RegisterTypeForComClients(
                typeof(GuestNotificationActivation), RegistrationClassContext.LocalServer,
                RegistrationConnectionType.MultipleUse);
        }

        private void ReleaseGuestActivation()
        {
            GuestNotificationActivation.Open = null;
            if (activationCookie.HasValue)
            {
                new RegistrationServices().UnregisterTypeForComClients(activationCookie.Value);
                activationCookie = null;
            }
        }
    }

    internal static class GuestNotificationSender
    {
        private static ToastNotifier notifier;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Show()
        {
            var document = ToastNotificationManager.GetTemplateContent(ToastTemplateType.ToastText01);
            document.GetElementsByTagName("text")[0].AppendChild(document.CreateTextNode(Program.DisplayName));
            if (notifier == null)
                notifier = ToastNotificationManager.CreateToastNotifier(Program.ProfileName);
            notifier.Show(new ToastNotification(document));
        }
    }
}
#endif
