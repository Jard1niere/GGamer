using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GGamer
{
    internal sealed class SaveSource
    {
        public string Path { get; set; }
        public bool IsDirectory { get; set; }
        public bool Exists { get { return IsDirectory ? Directory.Exists(Path) : File.Exists(Path); } }
    }

    internal sealed class SaveConfig
    {
        public List<SaveSource> Sources { get; set; }
        public bool AutoBackup { get; set; }
        public SaveConfig() { Sources = new List<SaveSource>(); AutoBackup = true; }
    }

    internal sealed class SaveFile
    {
        public int Source { get; set; }
        public string Name { get; set; }
        public long Size { get; set; }
        public string Hash { get; set; }
    }

    internal sealed class SaveManifest
    {
        public int Version { get; set; }
        public string Created { get; set; }
        public string Reason { get; set; }
        public string Title { get; set; }
        public List<SaveSource> Sources { get; set; }
        public List<SaveFile> Files { get; set; }
        public List<string> Directories { get; set; }
    }

    internal sealed class SaveSnapshot
    {
        public string Id { get; set; }
        public string Created { get; set; }
        public string Reason { get; set; }
        public long Size { get; set; }
        public int Files { get; set; }
    }

    internal sealed class SaveStatus
    {
        public SaveConfig Config { get; set; }
        public List<SaveSource> Suggestions { get; set; }
        public List<SaveSnapshot> Snapshots { get; set; }
        public int Unreadable { get; set; }
    }

    internal sealed class LocalSaves
    {
        private const long MaxBytes = 2L * 1024 * 1024 * 1024;
        private const int MaxFiles = 20000;
        private readonly string root;
        private readonly string appData;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

        public LocalSaves(string dataPath)
        {
            appData = Full(dataPath);
            root = System.IO.Path.Combine(appData, "local-saves");
            Directory.CreateDirectory(root);
        }

        public string GameFolder(string id)
        {
            Guid parsed;
            if (!Guid.TryParseExact(id, "N", out parsed)) throw new InvalidOperationException("游戏编号无效。");
            string path = System.IO.Path.Combine(root, id);
            Directory.CreateDirectory(path);
            return path;
        }

        public SaveConfig Config(string id)
        {
            string path = System.IO.Path.Combine(GameFolder(id), "config.json");
            var config = File.Exists(path) ? json.Deserialize<SaveConfig>(File.ReadAllText(path, Encoding.UTF8)) : new SaveConfig();
            if (config == null || config.Sources == null) throw new IOException("存档路径配置无法读取。");
            return config;
        }

        public void SaveConfig(string id, SaveConfig config)
        {
            if (config.Sources.Count > 16) throw new InvalidOperationException("每部游戏最多配置 16 个存档位置。");
            for (int index = 0; index < config.Sources.Count; index++)
            {
                var source = config.Sources[index];
                source.Path = Full(source.Path);
                ValidateSource(source);
                if (config.Sources.Take(index).Any(previous => Overlaps(source.Path, previous.Path)))
                    throw new InvalidOperationException("存档位置重复或相互包含，请保留最具体的位置。");
            }
            string path = System.IO.Path.Combine(GameFolder(id), "config.json");
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, json.Serialize(config), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }

        public SaveSource Source(string path)
        {
            var source = new SaveSource { Path = Full(path), IsDirectory = Directory.Exists(path) };
            if (!source.Exists) throw new IOException("存档位置不存在。");
            ValidateSource(source);
            return source;
        }

        public SaveStatus Status(Game game)
        {
            var config = Config(game.Id);
            var snapshots = new List<SaveSnapshot>();
            int unreadable = 0;
            foreach (string path in Directory.EnumerateFiles(GameFolder(game.Id), "*.zip"))
            {
                try
                {
                    using (var archive = ZipFile.OpenRead(path))
                    {
                        var manifest = ReadManifest(archive);
                        snapshots.Add(new SaveSnapshot { Id = System.IO.Path.GetFileName(path), Created = manifest.Created,
                            Reason = manifest.Reason, Files = manifest.Files.Count, Size = new FileInfo(path).Length });
                    }
                }
                catch (Exception error)
                {
                    if (!(error is IOException) && !(error is InvalidOperationException) && !(error is ArgumentException)) throw;
                    unreadable++;
                }
            }
            return new SaveStatus { Config = config, Snapshots = snapshots.OrderByDescending(item => item.Created).ToList(),
                Suggestions = Suggestions(game).Where(item => !config.Sources.Any(source => Overlaps(source.Path, item.Path))).ToList(),
                Unreadable = unreadable };
        }

        private List<SaveSource> Suggestions(Game game)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var locations = new [] { game.Root, String.IsNullOrEmpty(game.Exe) ? null : System.IO.Path.GetDirectoryName(game.Exe) };
            foreach (string location in locations.Where(item => !String.IsNullOrEmpty(item)))
                foreach (string name in new [] { "save", "savedata", "saveData", "SaveData", "saves", "userdata", "UserData" })
                    paths.Add(System.IO.Path.Combine(location, name));
            string normalized = KunCatalog.Normalize(game.Title);
            foreach (string location in new [] {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
            {
                if (normalized.Length < 3) continue;
                try
                {
                    if (!Directory.Exists(location)) continue;
                    foreach (string directory in Directory.EnumerateDirectories(location).Take(250))
                    {
                        string name = KunCatalog.Normalize(System.IO.Path.GetFileName(directory));
                        if (name.Length >= 3 && (name.Contains(normalized) || normalized.Contains(name))) paths.Add(directory);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            var result = new List<SaveSource>();
            foreach (string path in paths)
            {
                if (!Directory.Exists(path)) continue;
                try { result.Add(Source(path)); }
                catch (InvalidOperationException) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return result.Take(12).ToList();
        }

        public string Backup(Game game, string reason, bool skipUnchanged)
        {
            var config = Config(game.Id);
            if (config.Sources.Count == 0) throw new InvalidOperationException("请先选择游戏的存档目录或文件。");
            var manifest = new SaveManifest { Version = 1, Created = GameLibrary.Now(), Reason = reason, Title = game.Title,
                Sources = config.Sources, Files = new List<SaveFile>(), Directories = new List<string>() };
            string folder = GameFolder(game.Id);
            string name = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".zip";
            string temporary = System.IO.Path.Combine(folder, name + ".partial");
            long bytes = 0;
            try
            {
                using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    for (int index = 0; index < config.Sources.Count; index++)
                    {
                        var source = config.Sources[index];
                        ValidateSource(source);
                        if (!source.Exists) throw new IOException("找不到存档位置：" + source.Path);
                        if (source.IsDirectory)
                        {
                            var pending = new Queue<string>();
                            pending.Enqueue(source.Path);
                            while (pending.Count > 0)
                            {
                                string current = pending.Dequeue();
                                CheckLinks(current);
                                string relative = current == source.Path ? "" : current.Substring(source.Path.Length + 1).Replace('\\', '/');
                                manifest.Directories.Add(index + "/" + relative);
                                if (manifest.Directories.Count + manifest.Files.Count > MaxFiles) throw new IOException("存档文件数量过多。");
                                foreach (string directory in Directory.EnumerateDirectories(current)) pending.Enqueue(directory);
                                foreach (string file in Directory.EnumerateFiles(current))
                                    WriteFile(archive, manifest, index, file, file.Substring(source.Path.Length + 1).Replace('\\', '/'), ref bytes);
                            }
                        }
                        else WriteFile(archive, manifest, index, source.Path, "file", ref bytes);
                    }
                    var metadata = archive.CreateEntry("manifest.json");
                    using (var writer = new StreamWriter(metadata.Open(), new UTF8Encoding(false))) writer.Write(json.Serialize(manifest));
                }
                if (skipUnchanged)
                {
                    string latest = Directory.EnumerateFiles(folder, "*.zip").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                    if (latest != null)
                    {
                        try
                        {
                            using (var archive = ZipFile.OpenRead(latest))
                            {
                                var previous = ReadManifest(archive);
                                if (Signature(previous) == Signature(manifest))
                                {
                                    foreach (var file in previous.Files)
                                    {
                                        var entry = archive.GetEntry("data/" + file.Source + "/" + file.Name);
                                        if (entry == null || entry.Length != file.Size) throw new IOException("上次备份不完整。");
                                        using (var input = entry.Open())
                                        using (var sha = SHA256.Create())
                                        {
                                            CopyHash(input, Stream.Null, sha, file.Size);
                                            if (Hex(sha.Hash) != file.Hash) throw new IOException("上次备份校验失败。");
                                        }
                                    }
                                    return null;
                                }
                            }
                        }
                        catch (IOException) { }
                    }
                }
                File.Move(temporary, System.IO.Path.Combine(folder, name));
                return name;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private string Signature(SaveManifest manifest)
        {
            return json.Serialize(new {
                Sources = manifest.Sources.Select(item => new { item.Path, item.IsDirectory }),
                Files = manifest.Files.OrderBy(item => item.Source).ThenBy(item => item.Name, StringComparer.Ordinal),
                Directories = manifest.Directories.OrderBy(item => item, StringComparer.Ordinal)
            });
        }

        private void WriteFile(ZipArchive archive, SaveManifest manifest, int source, string path, string name, ref long total)
        {
            CheckLinks(path);
            if (manifest.Files.Count >= MaxFiles) throw new IOException("存档文件数量过多。");
            long size = new FileInfo(path).Length;
            total += size;
            if (total > MaxBytes) throw new IOException("单次存档备份最多 2 GB。");
            var entry = archive.CreateEntry("data/" + source + "/" + name, CompressionLevel.Optimal);
            string hash;
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = entry.Open())
            using (var sha = SHA256.Create())
            {
                CopyHash(input, output, sha, size);
                hash = Hex(sha.Hash);
            }
            manifest.Files.Add(new SaveFile { Source = source, Name = name, Size = size, Hash = hash });
        }

        public string SnapshotPath(string gameId, string snapshot)
        {
            if (String.IsNullOrEmpty(snapshot) || !System.Text.RegularExpressions.Regex.IsMatch(snapshot, @"^\d{8}-\d{6}-[a-f0-9]{32}\.zip$"))
                throw new InvalidOperationException("备份编号无效。");
            string path = System.IO.Path.Combine(GameFolder(gameId), snapshot);
            CheckLinks(path);
            if (!File.Exists(path)) throw new IOException("找不到这份备份。");
            return path;
        }

        public void Import(Game game, string path)
        {
            var config = Config(game.Id);
            string name = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".zip";
            string target = System.IO.Path.Combine(GameFolder(game.Id), name);
            string temporary = target + ".partial";
            try
            {
                using (var input = ZipFile.OpenRead(path))
                using (var output = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    var manifest = ReadManifest(input);
                    if (config.Sources.Count != manifest.Sources.Count ||
                        !config.Sources.Zip(manifest.Sources, (current, saved) => current.IsDirectory == saved.IsDirectory).All(same => same))
                        throw new InvalidOperationException("请先配置与备份相同数量和类型的存档位置，按列表顺序对应。");
                    long total = 0;
                    foreach (var file in manifest.Files)
                    {
                        Under(GameFolder(game.Id), file.Name);
                        total += file.Size;
                        if (total > MaxBytes) throw new IOException("备份展开后超过大小限制。");
                        string entryName = "data/" + file.Source + "/" + file.Name;
                        var entry = input.GetEntry(entryName);
                        if (entry == null || entry.Length != file.Size) throw new IOException("备份缺失或损坏。");
                        using (var source = entry.Open())
                        using (var destination = output.CreateEntry(entryName, CompressionLevel.Optimal).Open())
                        using (var sha = SHA256.Create())
                        {
                            CopyHash(source, destination, sha, file.Size);
                            if (Hex(sha.Hash) != file.Hash) throw new IOException("导入备份的完整性校验失败。");
                        }
                    }
                    manifest.Sources = config.Sources;
                    manifest.Reason = "导入";
                    using (var writer = new StreamWriter(output.CreateEntry("manifest.json").Open(), new UTF8Encoding(false)))
                        writer.Write(json.Serialize(manifest));
                }
                File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public void Restore(Game game, string snapshot)
        {
            string archivePath = SnapshotPath(game.Id, snapshot);
            var config = Config(game.Id);
            var stages = new List<RestoreStage>();
            bool committed = false;
            try
            {
                using (var archive = ZipFile.OpenRead(archivePath))
                {
                    var manifest = ReadManifest(archive);
                    if (config.Sources.Count != manifest.Sources.Count ||
                        !config.Sources.Zip(manifest.Sources, (current, saved) =>
                            String.Equals(current.Path, saved.Path, StringComparison.OrdinalIgnoreCase) && current.IsDirectory == saved.IsDirectory).All(same => same))
                        throw new InvalidOperationException("当前存档路径与此备份不同，请重新配置为备份时使用的路径。");
                    long total = 0;
                    for (int index = 0; index < config.Sources.Count; index++)
                    {
                        var source = config.Sources[index];
                        ValidateSource(source);
                        string parent = System.IO.Path.GetDirectoryName(source.Path);
                        if (!Directory.Exists(parent)) throw new IOException("存档上级目录不存在：" + parent);
                        CheckLinks(parent);
                        string token = Guid.NewGuid().ToString("N");
                        var stage = new RestoreStage { Target = source.Path, IsDirectory = source.IsDirectory,
                            Temporary = System.IO.Path.Combine(parent, ".ggamer-stage-" + token),
                            Previous = System.IO.Path.Combine(parent, ".ggamer-previous-" + token) };
                        stages.Add(stage);
                        if (source.IsDirectory)
                        {
                            Directory.CreateDirectory(stage.Temporary);
                            foreach (string directory in manifest.Directories.Where(item => item.StartsWith(index + "/", StringComparison.Ordinal)))
                                Directory.CreateDirectory(Under(stage.Temporary, directory.Substring((index + "/").Length)));
                        }
                        foreach (var file in manifest.Files.Where(item => item.Source == index))
                        {
                            total += file.Size;
                            if (file.Size < 0 || total > MaxBytes) throw new IOException("备份展开后超过大小限制。");
                            string target = source.IsDirectory ? Under(stage.Temporary, file.Name) : stage.Temporary;
                            if (!source.IsDirectory && file.Name != "file") throw new IOException("存档文件映射无效。");
                            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
                            var entry = archive.GetEntry("data/" + index + "/" + file.Name);
                            if (entry == null || entry.Length != file.Size) throw new IOException("备份缺失或损坏。");
                            using (var input = entry.Open())
                            using (var output = File.Create(target))
                            using (var sha = SHA256.Create())
                            {
                                CopyHash(input, output, sha, file.Size);
                                if (Hex(sha.Hash) != file.Hash) throw new IOException("备份校验失败，当前存档已保留。");
                            }
                        }
                        if (!source.IsDirectory && !File.Exists(stage.Temporary)) throw new IOException("备份中缺少存档文件。");
                    }
                }
                // Preserve the current state before swapping in the selected version.
                if (config.Sources.All(item => item.Exists)) Backup(game, "恢复前", false);
                else if (config.Sources.Any(item => item.Exists))
                    throw new IOException("部分存档位置缺失，请先补齐目录再恢复。");
                foreach (var stage in stages)
                {
                    CheckLinks(stage.Target);
                    if (File.Exists(stage.Target) || Directory.Exists(stage.Target))
                    {
                        Move(stage.Target, stage.Previous, stage.IsDirectory);
                        stage.HadPrevious = true;
                    }
                    Move(stage.Temporary, stage.Target, stage.IsDirectory);
                    stage.Installed = true;
                }
                committed = true;
            }
            catch (Exception original)
            {
                Exception rollback = null;
                foreach (var stage in stages.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (stage.Installed) RemoveStage(stage.Target, stage.IsDirectory);
                        if (stage.HadPrevious) Move(stage.Previous, stage.Target, stage.IsDirectory);
                    }
                    catch (Exception error)
                    {
                        if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                        rollback = error;
                    }
                }
                if (rollback != null) throw new IOException("恢复中断。恢复前备份和存档旁的 .ggamer-previous 目录已保留，请关闭游戏后检查。", new AggregateException(original, rollback));
                throw;
            }
            finally
            {
                foreach (var stage in stages)
                {
                    Cleanup(stage.Temporary, stage.IsDirectory);
                    if (committed) Cleanup(stage.Previous, stage.IsDirectory);
                }
            }
        }

        private sealed class RestoreStage
        {
            public string Target, Temporary, Previous;
            public bool IsDirectory, HadPrevious, Installed;
        }

        private static void Move(string from, string to, bool directory)
        {
            if (directory) Directory.Move(from, to);
            else File.Move(from, to);
        }

        private static void Cleanup(string path, bool directory)
        {
            try { RemoveStage(path, directory); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void RemoveStage(string path, bool directory)
        {
            if (directory && Directory.Exists(path)) { CheckLinks(path); Directory.Delete(path, true); }
            else if (File.Exists(path)) { CheckLinks(path); File.Delete(path); }
        }

        private SaveManifest ReadManifest(ZipArchive archive)
        {
            var entry = archive.GetEntry("manifest.json");
            if (entry == null || entry.Length > 8 * 1024 * 1024) throw new IOException("备份缺少有效清单。");
            SaveManifest manifest;
            try
            {
                using (var reader = new StreamReader(entry.Open(), Encoding.UTF8)) manifest = json.Deserialize<SaveManifest>(reader.ReadToEnd());
            }
            catch (ArgumentException error) { throw new IOException("备份清单无法读取。", error); }
            catch (InvalidOperationException error) { throw new IOException("备份清单无法读取。", error); }
            if (manifest == null || manifest.Version != 1 || manifest.Sources == null || manifest.Sources.Count == 0 ||
                manifest.Sources.Count > 16 || manifest.Files == null || manifest.Files.Count > MaxFiles || manifest.Directories == null ||
                manifest.Directories.Count > MaxFiles) throw new IOException("存档备份清单无效。");
            DateTimeOffset created;
            if (!DateTimeOffset.TryParse(manifest.Created, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out created))
                throw new IOException("备份日期无效。");
            if (archive.Entries.Select(item => item.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != archive.Entries.Count)
                throw new IOException("备份存在重复条目。");
            foreach (var file in manifest.Files)
                if (file == null || file.Name == null || file.Source < 0 || file.Source >= manifest.Sources.Count || file.Size < 0 || file.Size > MaxBytes ||
                    file.Hash == null || file.Hash.Length != 64) throw new IOException("存档文件信息无效。");
            if (manifest.Sources.Any(source => source == null || String.IsNullOrWhiteSpace(source.Path)) || manifest.Directories.Any(directory => directory == null))
                throw new IOException("备份的路径映射无效。");
            if (manifest.Files.Select(file => file.Source + "/" + file.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != manifest.Files.Count)
                throw new IOException("清单包含重复存档文件。");
            return manifest;
        }

        private void ValidateSource(SaveSource source)
        {
            source.Path = Full(source.Path);
            string[] reserved = { appData, AppBundle.GetRuntimePath(), Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (source.Path.Length <= System.IO.Path.GetPathRoot(source.Path).Length ||
                reserved.Any(path => !String.IsNullOrEmpty(path) && (Same(source.Path, path) || Below(path, source.Path))) ||
                Below(source.Path, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ||
                Overlaps(source.Path, appData) || Overlaps(source.Path, AppBundle.GetRuntimePath()))
                throw new InvalidOperationException("请选择游戏专用的存档子目录或存档文件。");
            if (!source.IsDirectory && (Directory.Exists(source.Path) ||
                new [] { ".exe", ".dll", ".zip" }.Contains(System.IO.Path.GetExtension(source.Path), StringComparer.OrdinalIgnoreCase)))
                throw new InvalidOperationException("请选择游戏存档文件。");
            if (source.IsDirectory && File.Exists(source.Path)) throw new IOException("存档目录已被文件占用。");
            CheckLinks(source.Path);
        }

        private static string Under(string parent, string relative)
        {
            if (relative == "") return parent;
            if (relative.Contains('\\') || relative.Contains(':') || relative.Split('/').Any(part => part == ".." || part == "." || part.Length == 0 ||
                part.TrimEnd(' ', '.') != part || part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0))
                throw new IOException("备份包含无效的相对路径。");
            string full = Full(System.IO.Path.Combine(parent, relative.Replace('/', '\\')));
            if (!Below(full, parent)) throw new IOException("备份包含越界路径。");
            return full;
        }

        private static void CopyHash(Stream input, Stream output, HashAlgorithm sha, long expected)
        {
            long total = 0;
            var buffer = new byte[65536];
            int length;
            while ((length = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += length;
                if (total > expected) throw new IOException("存档在读取时发生变化。");
                sha.TransformBlock(buffer, 0, length, null, 0);
                output.Write(buffer, 0, length);
            }
            if (total != expected) throw new IOException("存档在读取时发生变化。");
            sha.TransformFinalBlock(new byte[0], 0, 0);
        }

        private static string Hex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant(); }
        private static string Full(string path) { return System.IO.Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)).TrimEnd('\\'); }
        private static bool Same(string first, string second) { return String.Equals(Full(first), Full(second), StringComparison.OrdinalIgnoreCase); }
        private static bool Below(string child, string parent) { return Full(child).StartsWith(Full(parent) + "\\", StringComparison.OrdinalIgnoreCase); }
        private static bool Overlaps(string first, string second) { return Same(first, second) || Below(first, second) || Below(second, first); }
        private static void CheckLinks(string path)
        {
            for (string current = path; !String.IsNullOrEmpty(current); current = System.IO.Path.GetDirectoryName(current))
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("存档路径包含目录链接，请选择真实目录。");
        }
    }
}
