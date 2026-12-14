using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml;

namespace GGamer
{
    internal sealed class ToolSettings
    {
        public bool LocaleEnabled { get; set; }
        public bool MagpieAuto { get; set; }
        public bool LunaAuto { get; set; }
        public int Connections { get; set; }
        public int MagpieMode { get; set; }
        public string DownloadDirectory { get; set; }
        public string ExtractDirectory { get; set; }
        public ToolSettings() { Connections = 4; MagpieMode = -1; }
    }

    internal sealed class UtilityTools
    {
        private readonly string settingsFile;
        private readonly string runtime;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        private readonly SemaphoreSlim preparing = new SemaphoreSlim(1, 1);
        public ToolSettings Settings { get; private set; }

        public UtilityTools(string dataPath)
        {
            Directory.CreateDirectory(dataPath);
            settingsFile = Path.Combine(dataPath, "tool-settings.json");
            runtime = Path.Combine(AppBundle.GetRuntimePath(), "tools");
            Settings = File.Exists(settingsFile) ? json.Deserialize<ToolSettings>(File.ReadAllText(settingsFile, Encoding.UTF8)) : new ToolSettings();
            if (Settings == null) throw new IOException("工具设置无法读取。");
        }

        public void Save(ToolSettings settings)
        {
            if (settings.Connections < 1 || settings.Connections > 16 || settings.MagpieMode < -1 || settings.MagpieMode > 1000)
                throw new InvalidOperationException("工具参数超出支持范围。");
            string temporary = settingsFile + ".tmp";
            File.WriteAllText(temporary, json.Serialize(settings), new UTF8Encoding(false));
            if (File.Exists(settingsFile)) File.Replace(temporary, settingsFile, null);
            else File.Move(temporary, settingsFile);
            Settings = settings;
        }

        public async Task<string> Prepare(string tool)
        {
            if (!new [] { "locale", "magpie", "luna", "7zip" }.Contains(tool))
                throw new InvalidOperationException("无法识别此工具。");
            await preparing.WaitAsync();
            try
            {
                return await Task.Run(() =>
                {
                    string target = Path.Combine(runtime, tool);
                    string name = tool == "locale" ? "LEProc.exe" : tool == "magpie" ? "Magpie.exe" : tool == "luna" ? "LunaTranslator.exe" : "7z.exe";
                    string entry = tool == "luna" ? Path.Combine(target, "LunaTranslator_x64", name) : Path.Combine(target, name);
                    string ready = Path.Combine(target, ".ggamer-ready");
                    if (File.Exists(ready) && File.Exists(entry)) return entry;
                    string bundled = Path.Combine(AppBundle.Root, "tools", tool);
                    if (!Directory.Exists(bundled)) throw new IOException("内置工具组件不完整。");
                    string stage = Path.Combine(runtime, ".stage-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);
                    try
                    {
                        if (tool == "luna") ZipFile.ExtractToDirectory(Path.Combine(bundled, "LunaTranslator_x64.zip"), stage);
                        CopyMissing(bundled, stage);
                        string stagedExe = tool == "luna" ? Path.Combine(stage, "LunaTranslator_x64", name) : Path.Combine(stage, name);
                        if (!File.Exists(stagedExe)) throw new IOException("工具组件中缺少启动程序。");
                        if (Directory.Exists(target)) CopyMissing(stage, target);
                        else Directory.Move(stage, target);
                        File.WriteAllText(ready, "1");
                    }
                    finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
                    return entry;
                });
            }
            finally { preparing.Release(); }
        }

        private static void CopyMissing(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(to, file.Substring(from.Length + 1));
                if (File.Exists(destination) && new FileInfo(destination).Length > 0) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, true);
            }
        }

        public static string Quote(string argument)
        {
            var result = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in argument)
            {
                if (character == '\\') { slashes++; continue; }
                if (character == '"') result.Append('\\', slashes * 2 + 1);
                else result.Append('\\', slashes);
                result.Append(character);
                slashes = 0;
            }
            result.Append('\\', slashes * 2);
            return result.Append('"').ToString();
        }

        public async Task<ProcessStartInfo> GameStart(Game game, bool forceLocale = false)
        {
            var settings = Settings;
            var info = new ProcessStartInfo(game.Exe) { WorkingDirectory = Path.GetDirectoryName(game.Exe), UseShellExecute = true };
            if (forceLocale || settings.LocaleEnabled)
            {
                using (var reader = new BinaryReader(File.OpenRead(game.Exe)))
                {
                    reader.BaseStream.Position = 0x3c;
                    int offset = reader.ReadInt32();
                    reader.BaseStream.Position = offset + 4;
                    if (reader.ReadUInt16() != 0x14c) throw new InvalidOperationException("Locale Emulator 支持 32 位游戏，请关闭转区后启动此游戏。");
                }
                string exe = await Prepare("locale");
                var doc = new XmlDocument { XmlResolver = null };
                doc.Load(Path.Combine(Path.GetDirectoryName(exe), "LEConfig.xml"));
                var profile = doc.SelectSingleNode("//Profile");
                if (profile == null || profile.Attributes["Guid"] == null) throw new IOException("日语转区配置无法读取。");
                info.FileName = exe;
                info.Arguments = "-runas " + Quote(profile.Attributes["Guid"].Value) + " " + Quote(game.Exe);
            }
            if (settings.MagpieAuto) await Start("magpie");
            if (settings.LunaAuto) await Start("luna");
            return info;
        }

        public async Task Start(string tool)
        {
            if (tool != "magpie" && tool != "luna") throw new InvalidOperationException("此工具应随游戏启动。");
            string exe = await Prepare(tool);
            if (Running(exe)) return;
            if (tool == "magpie") ApplyMagpie(exe);
            using (var process = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true })) { }
        }

        public static bool Running(string exe)
        {
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                using (process)
                {
                    try { if (String.Equals(process.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            }
            return false;
        }

        private string MagpieConfig()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Magpie", "config", "v4", "config.json");
        }

        public object MagpieModes()
        {
            string path = File.Exists(MagpieConfig()) ? MagpieConfig() : Path.Combine(AppBundle.Root, "tools", "magpie-defaults", "config.json");
            if (!File.Exists(path)) return new object[0];
            var config = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            object value;
            if (!config.TryGetValue("scalingModes", out value)) return new object[0];
            return ((System.Collections.IEnumerable)value).Cast<Dictionary<string, object>>().Select((mode, index) =>
                new { Id = index, Name = Convert.ToString(mode.ContainsKey("name") ? mode["name"] : index.ToString()) }).ToArray();
        }

        private void ApplyMagpie(string exe)
        {
            string path = MagpieConfig();
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var defaults = json.Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(Path.Combine(AppBundle.Root, "tools", "magpie-defaults", "config.json"), Encoding.UTF8));
                defaults["alwaysRunAsAdmin"] = false;
                File.WriteAllText(path, json.Serialize(defaults), new UTF8Encoding(false));
            }
            if (Settings.MagpieMode < 0) return;
            var config = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            var modes = (System.Collections.IEnumerable)config["scalingModes"];
            if (Settings.MagpieMode >= modes.Cast<object>().Count()) throw new InvalidOperationException("缩放模式已变化，请在设置中重新选择。");
            var profile = ((System.Collections.IEnumerable)config["profiles"]).Cast<Dictionary<string, object>>().First();
            profile["scalingMode"] = Settings.MagpieMode;
            File.Copy(path, path + ".ggamer-backup", true);
            string temporary = path + ".ggamer-tmp";
            File.WriteAllText(temporary, json.Serialize(config), new UTF8Encoding(false));
            File.Replace(temporary, path, null);
        }

        public async Task<string> Extract(string archive, string parent, string password)
        {
            archive = FirstVolume(archive);
            string exe = await Prepare("7zip");
            string passwordArgument = " -p" + Quote(String.IsNullOrEmpty(password) ? "__GGamer_no_password_supplied__" : password);
            string listing = await Run7Zip(exe, "l -slt -ba " + Quote(archive) + passwordArgument + " -sccUTF-8");
            foreach (string line in listing.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("Symbolic Link = ", StringComparison.Ordinal) || line.StartsWith("Hard Link = ", StringComparison.Ordinal))
                    throw new IOException("压缩包包含链接，请先检查后再导入。");
                if (!line.StartsWith("Path = ", StringComparison.Ordinal)) continue;
                string entry = line.Substring(7).Replace('\\', '/');
                if (entry.StartsWith("/", StringComparison.Ordinal) || entry.Contains(':') || entry.Split('/').Contains(".."))
                    throw new IOException("压缩包包含越界路径。");
            }
            Directory.CreateDirectory(parent);
            string name = Path.GetFileName(archive);
            name = System.Text.RegularExpressions.Regex.Replace(name, @"(?i)(?:\.part\d+\.rar|\.7z\.\d{3}|\.zip|\.rar|\.7z|\.z\d{2})$", "");
            if (String.IsNullOrWhiteSpace(name)) name = "解压游戏";
            string stage = Path.Combine(parent, ".ggamer-extract-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                await Run7Zip(exe, "x " + Quote(archive) + " -o" + Quote(stage) + passwordArgument + " -y -bb0 -sccUTF-8");
                var pending = new Stack<string>();
                pending.Push(stage);
                while (pending.Count > 0)
                {
                    foreach (string entry in Directory.EnumerateFileSystemEntries(pending.Pop()))
                    {
                        var attributes = File.GetAttributes(entry);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("压缩包包含链接，请先检查后再导入。");
                        if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                    }
                }
                string target = Path.Combine(parent, name);
                int number = 2;
                while (Directory.Exists(target) || File.Exists(target)) target = Path.Combine(parent, name + " (" + number++ + ")");
                Directory.Move(stage, target);
                return target;
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }

        private static async Task<string> Run7Zip(string exe, string arguments)
        {
            var info = new ProcessStartInfo(exe) {
                Arguments = arguments, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(info))
            {
                process.StandardInput.Close();
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                await Task.Run(() => process.WaitForExit());
                await Task.WhenAll(output, error);
                if (process.ExitCode != 0) throw new IOException("压缩包未能读取或解压，请检查分卷是否齐全以及密码是否正确。");
                return output.Result;
            }
        }

        internal static string FirstVolume(string archive)
        {
            string name = Path.GetFileName(archive);
            string parent = Path.GetDirectoryName(archive);
            string first = System.Text.RegularExpressions.Regex.Replace(name, @"(?i)\.part(\d+)\.rar$", match =>
                ".part" + "1".PadLeft(match.Groups[1].Value.Length, '0') + ".rar");
            first = System.Text.RegularExpressions.Regex.Replace(first, @"(?i)\.(7z|zip)\.\d{3}$", ".$1.001");
            first = System.Text.RegularExpressions.Regex.Replace(first, @"(?i)\.r\d{2}$", ".rar");
            first = System.Text.RegularExpressions.Regex.Replace(first, @"(?i)\.z\d{2}$", ".zip");
            string path = Path.Combine(parent, first);
            if (!File.Exists(path)) throw new IOException("找不到压缩包的第一卷。");
            return path;
        }
    }
}
