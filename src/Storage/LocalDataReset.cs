using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace LanBell
{
    internal sealed class LocalDataReset : IDisposable
    {
        private static readonly string[] Files = { "settings.xml", "settings.xml.tmp", "online.json" };
        private readonly List<Mutex> reservations = new List<Mutex>();
        private readonly List<string> slots = new List<string>();
        private readonly List<string> directories = new List<string>();

        internal static LocalDataReset Prepare(Profile profile, bool localTest, string appName)
        {
            var reset = new LocalDataReset();
            try
            {
                if (localTest)
                {
                    CheckPath(profile.Root);
                    if (string.Equals(Path.GetFileName(profile.Root), "LocalTest", StringComparison.OrdinalIgnoreCase))
                        CheckPath(Path.GetDirectoryName(profile.Root));
                    reset.AddSlot(profile.Folder);
                }
                else
                {
                    string root = Path.GetFullPath(profile.Root);
                    if (!string.Equals(Path.GetFileName(root), appName, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("无法确认本机数据目录。");
                    reset.AddEdition(root, appName, true);
                    if (!appName.EndsWith(".Dev", StringComparison.OrdinalIgnoreCase))
                        reset.AddEdition(root + ".Dev", appName + ".Dev", false);
                }
                reset.CheckDirectories();
                return reset;
            }
            catch { reset.Dispose(); throw; }
        }

        private void AddEdition(string root, string name, bool current)
        {
            foreach (var suffix in new[] { ".main", ".second", ".LocalTest.main", ".LocalTest.second" })
            {
                if (current && suffix == ".main") continue;
                bool created;
                var mutex = new Mutex(false, @"Local\" + name + suffix, out created);
                reservations.Add(mutex);
                if (!created) throw new IOException("请先退出其他正在运行的小助手窗口，再清除本地数据。");
            }
            directories.Add(root);
            AddSlot(Path.Combine(root, "main"));
            AddSlot(Path.Combine(root, "second"));
            string test = Path.Combine(root, "LocalTest");
            directories.Add(test);
            AddSlot(Path.Combine(test, "main"));
            AddSlot(Path.Combine(test, "second"));
        }

        private void AddSlot(string path) { directories.Add(path); slots.Add(path); }

        private static void CheckPath(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("数据路径是链接，无法安全清除：" + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        private void CheckDirectories()
        {
            foreach (string path in directories) CheckPath(path);
        }

        internal void Clear()
        {
            CheckDirectories();
            var files = slots.SelectMany(dir => Files.Select(name => Path.Combine(dir, name))).ToArray();
            foreach (var path in files) CheckPath(path);
            foreach (var path in files)
            {
                try { File.Delete(path); }
                catch (DirectoryNotFoundException) { }
            }
            foreach (var path in directories.AsEnumerable().Reverse())
                if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
                    Directory.Delete(path);
        }

        public void Dispose()
        {
            foreach (var mutex in reservations) mutex.Dispose();
            reservations.Clear();
        }
    }
}
