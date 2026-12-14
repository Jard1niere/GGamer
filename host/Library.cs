using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GGamer
{
    internal sealed class LibraryState
    {
        public List<Game> Games { get; set; }
        public List<PlayRecord> PlayHistory { get; set; }
        public List<string> ScanFolders { get; set; }
        public List<string> ExcludedFolders { get; set; }
        public List<string> ExcludedScanFolders { get; set; }
        public bool ScanFoldersInitialized { get; set; }
        public bool AutoCover { get; set; }
        public string SteamRoot { get; set; }
        public string SteamAccount { get; set; }
        public LibraryState()
        {
            Games = new List<Game>();
            PlayHistory = new List<PlayRecord>();
            ScanFolders = new List<string>();
            ExcludedFolders = new List<string>();
            ExcludedScanFolders = new List<string>();
            AutoCover = true;
        }

        public void RememberFolder(string folder)
        {
            if (!ScanFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)) ScanFolders.Add(folder);
            ExcludedScanFolders.RemoveAll(path => String.Equals(path, folder, StringComparison.OrdinalIgnoreCase));
        }

        public void ForgetFolder(string folder)
        {
            ScanFolders.RemoveAll(path => String.Equals(path, folder, StringComparison.OrdinalIgnoreCase));
            if (!ExcludedScanFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)) ExcludedScanFolders.Add(folder);
        }

        public void ExcludeFolder(string folder)
        {
            if (!ExcludedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)) ExcludedFolders.Add(folder);
        }

        public void IncludeFolder(string folder)
        {
            ExcludedFolders.RemoveAll(path => String.Equals(path, folder, StringComparison.OrdinalIgnoreCase));
        }

        public Game AddGame(string root, string exe, string title)
        {
            var record = PlayHistory.FirstOrDefault(entry => String.Equals(entry.Root, root, StringComparison.OrdinalIgnoreCase));
            if (record == null && !Games.Any(game => String.Equals(game.Title, title, StringComparison.OrdinalIgnoreCase)))
            {
                var byTitle = PlayHistory.Where(entry => entry.Root == null && String.Equals(entry.Title, title, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
                if (byTitle.Count == 1) record = byTitle[0];
            }
            var gameToAdd = new Game
            {
                Id = record == null ? Guid.NewGuid().ToString("N") : record.Id,
                Root = root, Exe = exe, Title = title, Added = GameLibrary.Now()
            };
            if (record != null)
            {
                record.ApplyTo(gameToAdd);
                gameToAdd.PosterFile = record.PosterFile;
                gameToAdd.PosterSource = record.PosterSource;
                gameToAdd.CustomPoster = record.CustomPoster;
                gameToAdd.KunId = record.KunId;
                gameToAdd.KunQuery = record.KunQuery;
                gameToAdd.CoverRevision = record.CoverRevision;
                gameToAdd.ReferenceMinutes = record.ReferenceMinutes;
                gameToAdd.ReferenceSite = record.ReferenceSite;
                gameToAdd.ReferenceChecked = record.ReferenceChecked;
                gameToAdd.SteamAppId = record.SteamAppId;
                gameToAdd.SteamOriginalTitle = record.SteamOriginalTitle;
                gameToAdd.SteamTags = record.SteamTags;
                gameToAdd.SteamReferenceCheckedAt = record.SteamReferenceCheckedAt;
                gameToAdd.SteamSeconds = record.SteamSeconds;
                gameToAdd.SteamHasTime = record.SteamHasTime;
                PlayHistory.Remove(record);
            }
            Games.Add(gameToAdd);
            return gameToAdd;
        }

        public void MergeHistory(IList<PlayRecord> incoming)
        {
            var live = Games.ToDictionary(game => game.Id, StringComparer.OrdinalIgnoreCase);
            var archived = PlayHistory.ToDictionary(record => record.Id, StringComparer.OrdinalIgnoreCase);
            var uniqueTitles = Games.Select(PlayRecord.FromGame).Concat(PlayHistory)
                .GroupBy(record => record.Title, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);
            var incomingTitles = incoming.GroupBy(record => record.Title, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1).Select(group => group.Key);
            var unambiguous = new HashSet<string>(incomingTitles, StringComparer.OrdinalIgnoreCase);
            foreach (var record in incoming)
            {
                string id = record.Id;
                if (!live.ContainsKey(id) && !archived.ContainsKey(id) && unambiguous.Contains(record.Title))
                {
                    string matched;
                    if (uniqueTitles.TryGetValue(record.Title, out matched)) id = matched;
                }
                Game game;
                PlayRecord saved;
                if (live.TryGetValue(id, out game))
                {
                    saved = PlayRecord.FromGame(game);
                    saved.Merge(record);
                    saved.ApplyTo(game);
                }
                else if (archived.TryGetValue(id, out saved)) saved.Merge(record);
                else
                {
                    PlayHistory.Add(record);
                    archived.Add(record.Id, record);
                }
            }
        }
    }

    internal sealed class PlayRecord
    {
        public int SteamAppId { get; set; }
        public string SteamOriginalTitle { get; set; }
        public string[] SteamTags { get; set; }
        public string SteamReferenceCheckedAt { get; set; }
        public long SteamSeconds { get; set; }
        public bool SteamHasTime { get; set; }
        public string Id { get; set; }
        public string Title { get; set; }
        public string Root { get; set; }
        public string LastPlayed { get; set; }
        public long PlayedSeconds { get; set; }
        public int LaunchCount { get; set; }
        public string PosterFile { get; set; }
        public string PosterSource { get; set; }
        public bool CustomPoster { get; set; }
        public long KunId { get; set; }
        public string KunQuery { get; set; }
        public int CoverRevision { get; set; }
        public int ReferenceMinutes { get; set; }
        public string ReferenceSite { get; set; }
        public bool ReferenceChecked { get; set; }
        public string Poster { get { return Game.PosterUrl(PosterFile, KunId, CoverRevision); } }
        public bool HasHistory { get { return LastPlayed != null || PlayedSeconds > 0 || LaunchCount > 0; } }

        public static PlayRecord FromGame(Game game)
        {
            return new PlayRecord { Id = game.Id, Title = game.Title, Root = game.Root, LastPlayed = game.LastPlayed,
                SteamAppId = game.SteamAppId, SteamSeconds = game.SteamSeconds, SteamHasTime = game.SteamHasTime,
                SteamOriginalTitle = game.SteamOriginalTitle, SteamTags = game.SteamTags, SteamReferenceCheckedAt = game.SteamReferenceCheckedAt,
                PlayedSeconds = game.PlayedSeconds, LaunchCount = game.LaunchCount, PosterFile = game.PosterFile,
                PosterSource = game.PosterSource, CustomPoster = game.CustomPoster || (game.KunId == 0 && game.PosterFile != null),
                KunId = game.KunId, KunQuery = game.KunQuery, CoverRevision = game.CoverRevision,
                ReferenceMinutes = game.ReferenceMinutes, ReferenceSite = game.ReferenceSite, ReferenceChecked = game.ReferenceChecked };
        }

        public void ApplyTo(Game game)
        {
            game.LastPlayed = LastPlayed;
            game.PlayedSeconds = PlayedSeconds;
            game.LaunchCount = LaunchCount;
        }

        public void Merge(PlayRecord other)
        {
            if (String.CompareOrdinal(other.LastPlayed, LastPlayed) > 0) LastPlayed = other.LastPlayed;
            PlayedSeconds = Math.Max(PlayedSeconds, other.PlayedSeconds);
            LaunchCount = Math.Max(LaunchCount, other.LaunchCount);
        }
    }

    internal sealed class Game
    {
        public int SteamAppId { get; set; }
        public string SteamOriginalTitle { get; set; }
        public string[] SteamTags { get; set; }
        public string SteamReferenceCheckedAt { get; set; }
        public long SteamSeconds { get; set; }
        public bool SteamHasTime { get; set; }
        public bool SteamInstalled { get; set; }
        public const int MainCoverRevision = 1;
        public string Id { get; set; }
        public string Title { get; set; }
        public string Root { get; set; }
        public string Exe { get; set; }
        public string Developer { get; set; }
        public bool DeveloperChecked { get; set; }
        public int ReferenceMinutes { get; set; }
        public string ReferenceSite { get; set; }
        public bool ReferenceChecked { get; set; }
        public string Added { get; set; }
        public string LastPlayed { get; set; }
        public long PlayedSeconds { get; set; }
        public int LaunchCount { get; set; }
        public string PosterFile { get; set; }
        public string PosterSource { get; set; }
        public bool CustomPoster { get; set; }
        public long KunId { get; set; }
        public string KunQuery { get; set; }
        public bool CoverChecked { get; set; }
        public int CoverRevision { get; set; }
        public bool NeedsMainCover
        {
            get
            {
                if (SteamAppId > 0 || (CoverChecked && CoverRevision >= MainCoverRevision)) return false;
                return KunId > 0 || String.IsNullOrEmpty(PosterFile);
            }
        }
        public string Poster
        {
            get { return PosterUrl(PosterFile, KunId, CoverRevision); }
        }

        internal static string PosterUrl(string file, long kunId, int revision)
        {
            if (String.IsNullOrEmpty(file) || (kunId > 0 && revision < MainCoverRevision)) return null;
            return "https://posters.ggamer.local/" + Uri.EscapeDataString(file);
        }
    }

    internal sealed class GameLibrary
    {
        private readonly string libraryPath;
        private readonly JavaScriptSerializer json;
        public readonly string DataPath;
        public readonly string PostersPath;
        public LibraryState State { get; private set; }

        public GameLibrary(string dataPath, JavaScriptSerializer serializer)
        {
            DataPath = dataPath;
            PostersPath = Path.Combine(dataPath, "posters");
            libraryPath = Path.Combine(dataPath, "library.json");
            json = serializer;
            Directory.CreateDirectory(PostersPath);
            State = File.Exists(libraryPath)
                ? json.Deserialize<LibraryState>(File.ReadAllText(libraryPath, Encoding.UTF8))
                : new LibraryState();
            if (State == null || State.Games == null) throw new IOException("游戏库文件无法读取。");
            if (State.PlayHistory == null) State.PlayHistory = new List<PlayRecord>();
            if (State.ScanFolders == null) State.ScanFolders = new List<string>();
            if (State.ExcludedFolders == null) State.ExcludedFolders = new List<string>();
            if (State.ExcludedScanFolders == null) State.ExcludedScanFolders = new List<string>();
            // Older libraries only retained individual game paths. Recover shared parent folders when identifiable.
            if (!State.ScanFoldersInitialized && State.ScanFolders.Count == 0)
            {
                foreach (var group in State.Games.GroupBy(game => Path.GetDirectoryName(game.Root), StringComparer.OrdinalIgnoreCase))
                {
                    if (group.Key != null && group.Count() > 1) State.RememberFolder(group.Key);
                    else foreach (var game in group) State.RememberFolder(game.Root);
                }
            }
            State.ScanFoldersInitialized = true;
        }

        public void Update(Action<LibraryState> edit)
        {
            // Keep a recoverable previous state until replacement succeeds.
            var next = json.Deserialize<LibraryState>(json.Serialize(State));
            edit(next);
            string temporary = libraryPath + ".tmp";
            byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(next));
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(libraryPath)) File.Replace(temporary, libraryPath, null);
            else File.Move(temporary, libraryPath);
            State = next;
        }

        public Game Get(string id)
        {
            var game = State.Games.FirstOrDefault(g => g.Id == id);
            if (game == null) throw new InvalidOperationException("该游戏已从游戏库移除。");
            return game;
        }

        public void SetPoster(string id, byte[] bytes, string extension, long kunId, string query, string source = null, WorkDetails details = null)
        {
            string previous = Get(id).PosterFile;
            string name = id + "-" + Guid.NewGuid().ToString("N") + extension;
            string path = Path.Combine(PostersPath, name);
            File.WriteAllBytes(path, bytes);
            try
            {
                Update(next =>
                {
                    var game = next.Games.Single(g => g.Id == id);
                    game.PosterFile = name;
                    game.PosterSource = source;
                    game.CustomPoster = kunId == 0;
                    if (kunId > 0)
                    {
                        game.KunId = kunId;
                        game.KunQuery = query;
                    }
                    if (details != null) SetWorkMetadata(game, details);
                    game.CoverChecked = true;
                    game.CoverRevision = Game.MainCoverRevision;
                });
            }
            catch
            {
                DeletePoster(name);
                throw;
            }
            DeletePoster(previous);
        }

        public bool UpdateWorkMetadata(string id, WorkDetails details, long workId = 0, string query = null)
        {
            var current = Get(id);
            if (current.DeveloperChecked && current.Developer == details.Developer && current.ReferenceChecked &&
                current.ReferenceMinutes == details.ReferenceMinutes && current.ReferenceSite == details.ReferenceSite &&
                (workId == 0 || current.KunId == workId)) return false;
            Update(next =>
            {
                var game = next.Games.Single(g => g.Id == id);
                SetWorkMetadata(game, details);
                if (game.KunId == 0 && game.PosterFile != null) game.CustomPoster = true;
                if (workId > 0)
                {
                    game.KunId = workId;
                    game.KunQuery = query;
                }
            });
            return true;
        }

        private static void SetWorkMetadata(Game game, WorkDetails details)
        {
            game.Developer = details.Developer;
            game.DeveloperChecked = true;
            game.ReferenceMinutes = details.ReferenceMinutes;
            game.ReferenceSite = details.ReferenceSite;
            game.ReferenceChecked = true;
        }

        public void RecordNoMainCover(string id)
        {
            var current = Get(id);
            string previous = current.PosterFile;
            if (previous == null && current.CoverChecked && current.CoverRevision == Game.MainCoverRevision) return;
            Update(next =>
            {
                var game = next.Games.Single(g => g.Id == id);
                game.PosterFile = null;
                game.PosterSource = null;
                game.CustomPoster = false;
                game.CoverChecked = true;
                game.CoverRevision = Game.MainCoverRevision;
            });
            DeletePoster(previous);
        }

        public bool HasUsablePoster(Game game)
        {
            if (game.Poster == null || !IsPosterName(game.PosterFile)) return false;
            try
            {
                using (var stream = File.OpenRead(Path.Combine(PostersPath, game.PosterFile)))
                {
                    if (stream.Length < 16 || stream.Length > KunCatalog.MaxImageBytes) return false;
                    byte[] prefix = new byte[16];
                    stream.Read(prefix, 0, prefix.Length);
                    string extension = KunCatalog.ImageExtension(prefix);
                    if (extension != Path.GetExtension(game.PosterFile)) return false;
                    return extension != ".webp" || BitConverter.ToUInt32(prefix, 4) + 8L <= stream.Length;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool IsPosterName(string file)
        {
            return !String.IsNullOrEmpty(file) && Regex.IsMatch(file, @"^[a-f0-9-]+\.(jpg|png|webp|gif|bmp)$");
        }

        public void DeletePoster(string file)
        {
            if (!IsPosterName(file)) return;
            try { File.Delete(Path.Combine(PostersPath, file)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string Now() { return DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture); }
    }

    internal sealed class Candidate
    {
        public string Path { get; set; }
        public string Label { get; set; }
        public bool Recommended { get; set; }
        public int Score { get; set; }
    }

    internal sealed class Draft
    {
        public string Title { get; set; }
        public string Root { get; set; }
        public string Exe { get; set; }
        public List<Candidate> Candidates { get; set; }
        public bool Checked { get; set; }
    }

    internal sealed class ScanResult
    {
        public List<Draft> Items { get; set; }
        public string Root { get; set; }
        public bool Limited { get; set; }
    }

    internal sealed class DiscoveryResult
    {
        public List<Draft> Items { get; set; }
        public int IncompleteFolders { get; set; }
    }

    internal static class GameScanner
    {
        private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
        private static readonly Regex NonGameExe = new Regex(
            @"^(?:unins.*|uninstall.*|(?:vcredist|vc_redist|directx|dxsetup|unitycrashhandler|crashreport|crashpad|dotnet|ndp[0-9]|redist|localeemulator|leproc|legui|7z|winrar|setup|installer|updater|config|setting|patch|regsvr|readme|helper|repair|verify|support|startmenu)(?:[\W_\d].*|\.?x64|\.?x86|\.?32|\.?64)?|(?:setup|installer|uninstaller|configuration)\b.*)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex SupportFolder = new Regex(
            @"^(?:_.*redist.*|redist.*|.*_data|data\d*|gamedata|save(?:data|s)?|sound|bgm|font|assets?|lib\d*|plugins?|patch(?:es)?|tools?|extras?|support|manual|engine|system|runtimes?|install(?:er)?|directx|docs?|updates?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ExtrasExe = new Regex(
            @"(?:^|[\s_-])(?:installer|uninstaller|config|launcherconfig|crashhandler|updater|patcher|settings|setup|utility)(?:$|[\s_.-])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex BinaryFolder = new Regex(
            @"^(bin(?:32|64)?|x64|x86|win32|win64|windows|binaries|game|program)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ReleaseTag = new Regex(
            @"[\[【（(][^\]】）)]{0,36}(?:汉化|漢化|简体|繁体|免安装|硬盘版|中文版|补丁|補丁|steam|win(?:dows)?\b|pc\b|uncensored|cn\b|chs\b|cht\b|eng\b|repack|unofficial|v\d)[^\]】）)]{0,36}[\]】）)]",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string CleanTitle(string name)
        {
            var title = Regex.Replace(name.Normalize(NormalizationForm.FormKC), @"^(?:\s*\[(?:\d{6,8}|PC|Windows|汉化|简体中文|繁体中文|Galgame)\])+\s*", "", RegexOptions.IgnoreCase);
            title = Regex.Replace(ReleaseTag.Replace(title, " "), @"\s+", " ").Trim(' ', '_', '-', '–', '—');
            title = Regex.Replace(title, @"[\s_-]+(?:ver(?:sion)?[.\s]*|v)\d+(?:\.\d+)*(?:[a-z])?$", "", RegexOptions.IgnoreCase);
            return String.IsNullOrWhiteSpace(title) ? name : title;
        }

        public static ScanResult Scan(string selected)
        {
            string root = FullPath(selected);
            var result = new ScanResult { Root = root, Items = new List<Draft>() };
            var candidates = new List<string>();
            var pending = new Queue<Tuple<string, int>>();
            pending.Enqueue(Tuple.Create(root, 0));
            int visited = 0;
            while (pending.Count != 0)
            {
                if (visited++ >= 3500 || candidates.Count >= 1200) { result.Limited = true; break; }
                var item = pending.Dequeue();
                try
                {
                    foreach (string file in GameExecutables(item.Item1))
                    {
                        candidates.Add(file);
                        if (candidates.Count >= 1200) { result.Limited = true; break; }
                    }
                    if (item.Item2 >= 9) continue;
                    foreach (string dir in GameDirectories(item.Item1))
                        pending.Enqueue(Tuple.Create(dir, item.Item2 + 1));
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException) && !(ex is UnauthorizedAccessException)) throw;
                    result.Limited = true;
                }
            }

            if (candidates.Any(file => IgnoreCase.Equals(Path.GetDirectoryName(file), root)) || candidates.Count == 0)
            {
                result.Items.Add(MakeDraft(root, candidates));
                return result;
            }

            var branches = candidates.GroupBy(file =>
            {
                string relative = Relative(root, file);
                return Path.Combine(root, relative.Split(Path.DirectorySeparatorChar)[0]);
            }, IgnoreCase).OrderBy(g => g.Key, IgnoreCase).ToList();
            // A game folder can also contain a single bin or x64 subdirectory.
            if (branches.Count == 1 && BinaryFolder.IsMatch(Path.GetFileName(branches[0].Key)))
            {
                result.Items.Add(MakeDraft(root, candidates));
                return result;
            }
            foreach (var branch in branches.Take(150)) result.Items.Add(MakeDraft(branch.Key, branch));
            if (branches.Count > 150) result.Limited = true;
            return result;
        }

        public static DiscoveryResult Discover(IEnumerable<string> folders, IEnumerable<string> existing, IEnumerable<string> excluded)
        {
            var result = new DiscoveryResult { Items = new List<Draft>() };
            var known = new HashSet<string>(existing.Concat(excluded), IgnoreCase);
            var visited = new HashSet<string>(IgnoreCase);
            foreach (string folder in folders.Distinct(IgnoreCase))
            {
                if (known.Contains(folder)) continue;
                bool incomplete = false;
                var pending = new Queue<Tuple<string, int>>();
                pending.Enqueue(Tuple.Create(folder, 0));
                int count = 0;
                while (pending.Count > 0)
                {
                    if (count++ >= 3500) { incomplete = true; break; }
                    var current = pending.Dequeue();
                    string path = current.Item1;
                    if (known.Contains(path) || !visited.Add(path)) continue;
                    try
                    {
                        var children = GameDirectories(path).ToList();
                        var files = GameExecutables(path).Take(80).ToList();
                        foreach (string child in children.Where(child => BinaryFolder.IsMatch(Path.GetFileName(child)) && !known.Contains(child)))
                            files.AddRange(GameExecutables(child).Take(80));
                        var game = MakeDraft(path, files);
                        if (!String.IsNullOrEmpty(game.Exe))
                        {
                            result.Items.Add(game);
                            known.Add(path);
                            continue;
                        }
                        if (current.Item2 >= 9) { incomplete |= children.Count > 0; continue; }
                        foreach (string child in children) pending.Enqueue(Tuple.Create(child, current.Item2 + 1));
                    }
                    catch (Exception error)
                    {
                        if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                        incomplete = true;
                    }
                }
                if (incomplete) result.IncompleteFolders++;
            }
            return result;
        }

        private static IEnumerable<string> GameDirectories(string parent)
        {
            foreach (string dir in Directory.EnumerateDirectories(parent))
            {
                var attributes = File.GetAttributes(dir);
                if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) == 0 &&
                    !SupportFolder.IsMatch(Path.GetFileName(dir))) yield return dir;
            }
        }

        private static IEnumerable<string> GameExecutables(string folder)
        {
            return Directory.EnumerateFiles(folder, "*.exe").Where(file =>
                !NonGameExe.IsMatch(Path.GetFileNameWithoutExtension(file)) && IsExecutable(file));
        }

        private static Draft MakeDraft(string root, IEnumerable<string> files)
        {
            string folderName = Path.GetFileName(root);
            string name = CleanTitle(String.IsNullOrEmpty(folderName) ? root : folderName);
            string normalizedName = KunCatalog.Normalize(name);
            var options = files.Select(file =>
            {
                string relative = Relative(root, file);
                string stem = Path.GetFileNameWithoutExtension(file);
                string normalizedStem = KunCatalog.Normalize(stem);
                int depth = relative.Count(character => character == Path.DirectorySeparatorChar);
                int score = 100 - 18 * depth;
                if (normalizedName == normalizedStem) score += 85;
                else if (normalizedStem.Length >= 4 && normalizedName.Contains(normalizedStem)) score += 34;
                if (Directory.Exists(Path.Combine(Path.GetDirectoryName(file), stem + "_Data"))) score += 24;
                if (ExtrasExe.IsMatch(stem)) score -= 100;
                if (Regex.IsMatch(stem, @"(?:launcher|启动|開始|start|game)$", RegexOptions.IgnoreCase)) score += 4;
                return new Candidate { Path = file, Label = relative, Score = score };
            }).OrderByDescending(candidate => candidate.Score).ThenBy(candidate => candidate.Label, IgnoreCase).Take(80).ToList();
            var choice = options.FirstOrDefault();
            if (choice != null && choice.Score >= 25)
            {
                // Surface the top choice even when there are alternate builds.
                choice.Recommended = true;
            }
            return new Draft
            {
                Title = name, Root = root, Exe = choice != null && choice.Recommended ? choice.Path : "",
                Candidates = options, Checked = true
            };
        }

        public static Candidate ManualCandidate(string root, string file)
        {
            string full = Path.GetFullPath(file);
            if (!Within(root, full) || HasReparsePointBelow(root, full) || !IsExecutable(full))
                throw new InvalidOperationException("请选择此游戏文件夹内的 Windows .exe 程序。");
            return new Candidate { Path = full, Label = Relative(root, full) };
        }

        private static bool HasReparsePointBelow(string root, string file)
        {
            for (string item = file; Within(root, item); item = Path.GetDirectoryName(item))
            {
                if (!File.Exists(item) && !Directory.Exists(item)) return true;
                if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0) return true;
            }
            return false;
        }

        private static string FullPath(string path)
        {
            string full = Path.GetFullPath(path);
            return full.Length == Path.GetPathRoot(full).Length ? full : full.TrimEnd(Path.DirectorySeparatorChar);
        }

        private static string Prefix(string root) { return FullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; }
        private static string Relative(string root, string file) { return file.Substring(Prefix(root).Length); }
        private static bool Within(string root, string file)
        {
            string prefix = Prefix(root);
            return file.Length > prefix.Length && file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsExecutable(string file)
        {
            if (!String.Equals(Path.GetExtension(file), ".exe", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) return false;
                using (var input = new BinaryReader(File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                {
                    if (input.BaseStream.Length < 68 || input.ReadUInt16() != 0x5A4D) return false;
                    input.BaseStream.Position = 0x3C;
                    uint pe = input.ReadUInt32();
                    if (pe > input.BaseStream.Length - 4) return false;
                    input.BaseStream.Position = pe;
                    return input.ReadUInt32() == 0x00004550;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
