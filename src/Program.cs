using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle(LanBell.Program.DisplayName)]
[assembly: System.Reflection.AssemblyProduct(LanBell.Program.DisplayName)]

namespace LanBell
{
    internal static class Program
    {
        internal const string DisplayName = "友爱互助保养提醒小助手（关怀版）";
#if DEBUG
        internal const string ProfileName = "LanBell.Dev";
#else
        internal const string ProfileName = "LanBell";
#endif

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string slot=Array.IndexOf(args,"--second")>=0 ? "second" : "main";
            bool localTest = slot == "second" || Array.IndexOf(args, "--local-test") >= 0;
            string instance = ProfileName + (localTest ? ".LocalTest." : ".") + slot;
            bool first;
            using(var mutex=new Mutex(true,@"Local\" + instance,out first))
            {
                if(!first) { if (localTest) return; MessageBox.Show("这个实例已在运行。双击任务栏通知区域的小助手图标即可打开。",DisplayName); return; }
                try
                {
                    string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProfileName);
                    if (localTest) root = Path.Combine(root, "LocalTest");
                    LocalDataReset reset;
                    using(var form=new MainForm(new Profile(root,slot),localTest))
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
