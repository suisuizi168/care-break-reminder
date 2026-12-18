using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle(LanBell.Program.DisplayName)]
[assembly: System.Reflection.AssemblyProduct(LanBell.Program.DisplayName)]
#if HOST
[assembly: System.Reflection.AssemblyVersion("3.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.1.0.0")]
#else
[assembly: System.Reflection.AssemblyVersion("3.1.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.1.1.0")]
#endif

namespace LanBell
{
    internal static class Program
    {
        internal const string DisplayName = "提示喝水小助手(精简)";
#if !HOST
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
#endif
#if HOST
        private const string ProfileBase = "LanBell";
#else
        private const string ProfileBase = "LanBell.Guest";
#endif
#if DEBUG
        internal const string ProfileName = ProfileBase + ".Dev";
        internal static bool LocalTest { get; private set; }
#else
        internal const string ProfileName = ProfileBase;
#endif

        [STAThread]
#if DEBUG
        private static void Main(string[] args)
#else
        private static void Main()
#endif
        {
#if !HOST
            SetCurrentProcessExplicitAppUserModelID(ProfileName);
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string slot = "main";
            string instance = ProfileName + ".main";
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProfileName);
#if DEBUG
            if (Array.IndexOf(args, "--second") >= 0) slot = "second";
            LocalTest = slot == "second" || Array.IndexOf(args, "--local-test") >= 0;
            if (LocalTest)
            {
                instance = ProfileName + ".LocalTest." + slot;
                root = Path.Combine(root, "LocalTest");
            }
#endif
            bool first;
            using(var mutex=new Mutex(true,@"Local\" + instance,out first))
            {
                if (!first)
                {
#if DEBUG
                    if (LocalTest) return;
#endif
                    MessageBox.Show("这个实例已在运行。双击任务栏通知区域的小助手图标即可打开。",DisplayName);
                    return;
                }
                try
                {
                    LocalDataReset reset;
                    using(var form=new MainForm(new Profile(root,slot)))
                    {
                        Application.Run(form);
                        reset = form.PendingReset;
                    }
                    if (reset != null)
                    {
                        using (reset)
                        {
                            try { reset.Clear(); }
                            catch (Exception ex)
                            {
                                MessageBox.Show("部分数据可能仍然保留，请重新打开程序后重试。\n\n" + ex.Message,
                                    "清除未完成", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    }
                }
                catch(Exception ex) { MessageBox.Show(ex.Message,DisplayName + " · 启动失败",MessageBoxButtons.OK,MessageBoxIcon.Error); }
            }
        }
    }
}
