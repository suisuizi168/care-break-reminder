using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class NotificationDisplay
    {
        internal string Id, Label;
        internal Screen Screen;
        public override string ToString() { return Screen == null && Id != null ? Label + "（未连接）" : Label; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            internal int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string adapter, int index, ref DisplayDevice device, int flags);

        internal static NotificationDisplay[] Connected()
        {
            return Screen.AllScreens.Select(screen => {
                var device = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                EnumDisplayDevices(screen.DeviceName, 0, ref device, 1);
                string name = screen.DeviceName.Substring(screen.DeviceName.LastIndexOf('\\') + 1);
                return new NotificationDisplay {
                    Screen = screen, Id = string.IsNullOrEmpty(device.DeviceId) ? screen.DeviceName : device.DeviceId,
                    Label = name + (string.IsNullOrWhiteSpace(device.Description) ? "" : " · " + device.Description)
                        + " · " + screen.Bounds.Width + "×" + screen.Bounds.Height + (screen.Primary ? "（主屏）" : "")
                };
            }).ToArray();
        }
    }
}
