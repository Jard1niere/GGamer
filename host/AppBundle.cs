using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GGamer
{
    internal static class AppBundle
    {
        private const string Payload = "GGamer.Payload.zip";
        public static string Root { get; private set; }

        public static void Load()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (var payload = assembly.GetManifestResourceStream(Payload))
            {
                if (payload == null) throw new IOException("GGamer 应用资源不完整，请重新下载。");
                string digest;
                using (var sha = SHA256.Create())
                    digest = BitConverter.ToString(sha.ComputeHash(payload), 0, 12).Replace("-", "").ToLowerInvariant();
                payload.Position = 0;
                string parent = Path.Combine(GetRuntimePath(), "bundle");
                Root = Path.Combine(parent, digest);
                using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (String.IsNullOrEmpty(entry.Name)) continue;
                        string target = Path.Combine(Root, entry.FullName);
                        if (File.Exists(target) && new FileInfo(target).Length == entry.Length) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try
                        {
                            entry.ExtractToFile(temporary);
                            if (File.Exists(target)) File.Replace(temporary, target, null);
                            else File.Move(temporary, target);
                        }
                        finally
                        {
                            if (File.Exists(temporary)) File.Delete(temporary);
                        }
                    }
                }
            }
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            const uint librarySearch = 0x100 | 0x800;
            string loader = Path.Combine(Root, "WebView2Loader.dll");
            if (LoadLibraryEx(loader, IntPtr.Zero, librarySearch) == IntPtr.Zero)
                throw new IOException("无法加载 GGamer 内置的 WebView2 组件。");
        }

        public static string GetDataPath()
        {
            string path = Environment.GetEnvironmentVariable("GGAMER_DATA_DIR");
            if (String.IsNullOrWhiteSpace(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GGamer");
            return Path.GetFullPath(path);
        }

        public static string GetRuntimePath()
        {
            string dataOverride = Environment.GetEnvironmentVariable("GGAMER_DATA_DIR");
            if (!String.IsNullOrWhiteSpace(dataOverride)) return Path.GetFullPath(dataOverride) + ".runtime";
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GGamer.Runtime");
        }

        public static string InstanceName()
        {
            if (String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GGAMER_DATA_DIR")))
                return @"Local\GGamer.GameLibrary";
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(GetDataPath().ToUpperInvariant());
                return @"Local\GGamer.GameLibrary." + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            }
        }

        private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            string name = new AssemblyName(args.Name).Name;
            if (name != "Microsoft.Web.WebView2.Core" && name != "Microsoft.Web.WebView2.WinForms") return null;
            return Assembly.LoadFrom(Path.Combine(Root, name + ".dll"));
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);
    }
}
