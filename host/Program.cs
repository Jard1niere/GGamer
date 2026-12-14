using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: System.Reflection.AssemblyTitle("GGamer")]
[assembly: System.Reflection.AssemblyDescription("本地 Galgame 启动器")]
[assembly: System.Reflection.AssemblyProduct("GGamer")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0")]

namespace GGamer
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var instance = new Mutex(true, AppBundle.InstanceName(), out first))
            {
                if (!first)
                {
                    IntPtr existing = FindWindow(null, "GGamer");
                    if (existing != IntPtr.Zero)
                    {
                        if (IsIconic(existing)) ShowWindow(existing, 9);
                        SetForegroundWindow(existing);
                    }
                    return;
                }
                try
                {
                    AppBundle.Load();
                    RunLauncher();
                }
                catch (Exception error) { MessageBox.Show(error.Message, "GGamer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RunLauncher() { Application.Run(new LauncherWindow()); }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    }

    internal sealed partial class LauncherWindow : Form
    {
        private const string AppUrl = "https://ui.ggamer.local/index.html";
        private const int WmNcCalcSize = 0x83;
        private const int WmNcHitTest = 0x84;
        private const int WmSysCommand = 0x112;
        private const int ScMinimize = 0xF020;
        private const int ScMaximize = 0xF030;
        private const int ScRestore = 0xF120;
        private const int ScClose = 0xF060;
        private readonly WebView2 view;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        private readonly GameLibrary library;
        private readonly LocalSaves localSaves;
        private readonly UtilityTools utilityTools;
        private readonly Downloads downloads = new Downloads();
        private readonly HashSet<string> launching = new HashSet<string>();
        private readonly SemaphoreSlim saveGate = new SemaphoreSlim(1, 1);
        private readonly HashSet<string> saveOperations = new HashSet<string>();
        private readonly KunCatalog catalog = new KunCatalog();
        private readonly Dictionary<long, CoverMatch> available = new Dictionary<long, CoverMatch>();
        private readonly Dictionary<string, int> coverTickets = new Dictionary<string, int>();
        private readonly HashSet<string> manualCovers = new HashSet<string>();
        private readonly Dictionary<string, PlaySession> sessions = new Dictionary<string, PlaySession>();
        private readonly System.Windows.Forms.Timer playTimer;
        private ScanResult draft;
        private bool choosing;
        private bool refreshing;
        private int scanScopeRevision;
        private int coverSequence;

        public LauncherWindow()
        {
            library = new GameLibrary(AppBundle.GetDataPath(), json);
            localSaves = new LocalSaves(library.DataPath);
            utilityTools = new UtilityTools(library.DataPath);
            Text = "GGamer";
            BackColor = Color.FromArgb(231, 236, 246);
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = true;
            MaximizeBox = true;
            Padding = new Padding(4);
            StartPosition = FormStartPosition.Manual;
            var working = Screen.FromPoint(Cursor.Position).WorkingArea;
            uint dpi = GetDpiForSystem();
            MinimumSize = FitWindow(working, dpi, 640, 440);
            var initial = FitWindow(working, dpi, 1320, 820);
            Bounds = new Rectangle(working.Left + (working.Width - initial.Width) / 2,
                working.Top + (working.Height - initial.Height) / 2, initial.Width, initial.Height);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
            Controls.Add(view);
            playTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            steamTimer.Tick += CheckSteamSessions;
            playTimer.Tick += (sender, args) => SavePlaytime(true);
            FormClosed += (sender, args) =>
            {
                SavePlaytime(false);
                downloads.Dispose();
                playTimer.Dispose();
                steamTimer.Dispose();
                foreach (var session in sessions.Values) session.Process.Dispose();
                sessions.Clear();
            };
            Resize += (sender, args) =>
            {
                Padding = WindowState == FormWindowState.Maximized ? Padding.Empty : new Padding(4);
                Post(new { @event = "windowState", value = WindowState == FormWindowState.Maximized });
            };
            Shown += async (sender, args) => await Initialize();
            Activated += OnSteamActivated;
        }

        internal static Size FitWindow(Rectangle working, uint dpi, int width, int height)
        {
            double scale = Math.Max(96u, dpi) / 96.0;
            return new Size(Math.Min((int)Math.Round(width * scale), (int)(working.Width * .97)),
                Math.Min((int)Math.Round(height * scale), (int)(working.Height * .96)));
        }

        protected override void OnHandleCreated(EventArgs args)
        {
            base.OnHandleCreated(args);
            const int cornerPreference = 33;
            const int windowBorderColor = 34;
            int round = 2;
            int border = 0x00F6ECE7;
            DwmSetWindowAttribute(Handle, cornerPreference, ref round, sizeof(int));
            DwmSetWindowAttribute(Handle, windowBorderColor, ref border, sizeof(int));
        }

        private async Task Initialize()
        {
            try
            {
                string uiPath = Path.Combine(AppBundle.Root, "ui");
                if (!File.Exists(Path.Combine(uiPath, "index.html")))
                    throw new IOException("应用资源不完整，请重新下载 GGamer.exe。");
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppBundle.GetRuntimePath(), "WebView2"));
                await view.EnsureCoreWebView2Async(env);
                var web = view.CoreWebView2;
                web.Settings.AreDevToolsEnabled = false;
                web.Settings.AreDefaultContextMenusEnabled = false;
                web.Settings.AreBrowserAcceleratorKeysEnabled = false;
                web.Settings.IsStatusBarEnabled = false;
                web.Settings.IsZoomControlEnabled = false;
                web.Settings.IsNonClientRegionSupportEnabled = true;
                web.SetVirtualHostNameToFolderMapping("ui.ggamer.local", uiPath, CoreWebView2HostResourceAccessKind.Deny);
                web.SetVirtualHostNameToFolderMapping("posters.ggamer.local", library.PostersPath, CoreWebView2HostResourceAccessKind.DenyCors);
                web.NavigationStarting += (sender, args) => { if (args.Uri != AppUrl) args.Cancel = true; };
                web.NewWindowRequested += (sender, args) => { args.Handled = true; };
                web.DownloadStarting += (sender, args) => { args.Cancel = true; };
                web.PermissionRequested += (sender, args) => { args.State = CoreWebView2PermissionState.Deny; };
                web.WebMessageReceived += OnMessage;
                web.Navigate(AppUrl);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(this, "请安装 Microsoft Edge WebView2 Runtime 后重新打开 GGamer。", "GGamer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "GGamer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private async void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs message)
        {
            if (message.Source != AppUrl) return;
            var request = json.Deserialize<Dictionary<string, object>>(message.WebMessageAsJson);
            if (request == null) return;
            string method = Read(request, "method");
            var args = Value(request, "args") as Dictionary<string, object> ?? new Dictionary<string, object>();
            if (method == "window") { WindowControl(Read(args, "action")); return; }
            object id = Value(request, "id");
            if (!(id is int)) return;
            try
            {
                object result = await Dispatch(method, args);
                Post(new { id, ok = true, value = result });
            }
            catch (Exception error)
            {
                string text = error is UnauthorizedAccessException ? "没有权限访问这个文件或文件夹。" : error.Message;
                Post(new { id, ok = false, error = text });
            }
        }

        private async Task<object> Dispatch(string method, Dictionary<string, object> args)
        {
            string id = Read(args, "id");
            if (method.StartsWith("steam.", StringComparison.Ordinal)) return await SteamAction(method, args);
            if (method.StartsWith("tools.", StringComparison.Ordinal)) return await ToolsAction(method, args);
            if (method.StartsWith("saves.", StringComparison.Ordinal)) return await SaveAction(method, id, args);
            switch (method)
            {
                case "state":
                    return library.State;
                case "scan":
                    if (choosing) return null;
                    choosing = true;
                    try
                    {
                        draft = null;
                        string directory = FolderPicker.Choose(Handle);
                        if (directory == null) return null;
                        draft = await Task.Run(() => GameScanner.Scan(directory));
                        var existing = new HashSet<string>(library.State.Games.Select(game => game.Root), StringComparer.OrdinalIgnoreCase);
                        draft.Items.RemoveAll(entry => existing.Contains(entry.Root));
                        if (draft.Items.Count == 0)
                        {
                            library.Update(next => next.RememberFolder(draft.Root));
                            draft = null;
                            Post(new { @event = "state", value = library.State });
                            throw new InvalidOperationException("所选游戏已在库中，目录已加入刷新范围。");
                        }
                        return draft;
                    }
                    finally { choosing = false; }
                case "browseDraftExe":
                    var item = DraftItem(Convert.ToInt32(Value(args, "index")));
                    return BrowseExecutable(item.Root);
                case "add":
                    return Add(Value(args, "items") as IList, false);
                case "track":
                    return Add(null, true);
                case "refresh":
                    return await RefreshLibrary();
                case "historyReference":
                    await UpdateHistoryReference(id);
                    return null;
                case "removeScanFolder":
                    string folder = Read(args, "path");
                    if (library.State.ScanFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
                    {
                        library.Update(next => next.ForgetFolder(folder));
                        scanScopeRevision++;
                    }
                    return library.State;
                case "changeExe":
                    var exe = BrowseExecutable(library.Get(id).Root);
                    if (exe == null) return null;
                    library.Update(next => next.Games.Single(game => game.Id == id).Exe = exe.Path);
                    return library.State;
                case "rename":
                    string title = ValidTitle(Read(args, "title"));
                    library.Get(id);
                    library.Update(next =>
                    {
                        var entry = next.Games.Single(game => game.Id == id);
                        entry.Title = title;
                        if (entry.SteamAppId > 0) entry.SteamReferenceCheckedAt = null;
                        if (entry.Poster == null) entry.CoverChecked = false;
                        if (entry.KunId == 0 && entry.SteamAppId == 0)
                        {
                            entry.Developer = null;
                            entry.DeveloperChecked = false;
                            entry.ReferenceMinutes = 0;
                            entry.ReferenceSite = null;
                            entry.ReferenceChecked = false;
                        }
                    });
                    return library.State;
                case "launch":
                    await Launch(id);
                    return library.State;
                case "remove":
                    if (pendingSteam.ContainsKey(library.Get(id).SteamAppId) || SteamRunning(library.Get(id).SteamAppId))
                        throw new InvalidOperationException("请先退出正在运行的 Steam 游戏。");
                    if (saveOperations.Contains(id) || launching.Contains(id)) throw new InvalidOperationException("正在处理这部游戏，请稍候。");
                    SavePlaytime(false);
                    var removed = library.Get(id);
                    var history = PlayRecord.FromGame(removed);
                    bool retain = history.HasHistory || localSaves.Config(id).Sources.Count > 0 ||
                        Directory.EnumerateFiles(localSaves.GameFolder(id), "*.zip").Any();
                    library.Update(next =>
                    {
                        next.ExcludeFolder(removed.Root);
                        if (retain) next.PlayHistory.Add(history);
                        next.Games.RemoveAll(game => game.Id == id);
                    });
                    coverTickets.Remove(id);
                    if (!retain) library.DeletePoster(removed.PosterFile);
                    return library.State;
                case "exportHistory":
                    SavePlaytime(false);
                    using (var picker = new SaveFileDialog
                    {
                        Title = "导出游玩统计", Filter = "CSV 文件 (*.csv)|*.csv",
                        FileName = "GGamer-游玩统计.csv", DefaultExt = "csv", RestoreDirectory = true
                    })
                    {
                        if (picker.ShowDialog(this) != DialogResult.OK) return null;
                        if (!String.Equals(Path.GetExtension(picker.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("请使用 .csv 文件扩展名。");
                        var records = library.State.Games.Select(PlayRecord.FromGame).Concat(library.State.PlayHistory)
                            .Where(record => record.HasHistory).OrderByDescending(record => record.LastPlayed).ToList();
                        await Task.Run(() => HistoryCsv.Write(picker.FileName, records));
                        return records.Count;
                    }
                case "importHistory":
                    string csv = PickFile(library.DataPath, "导入游玩统计", "CSV 文件 (*.csv)|*.csv");
                    if (csv == null) return null;
                    var imported = await Task.Run(() => HistoryCsv.Read(csv));
                    SavePlaytime(false);
                    if (imported.Count > 0) library.Update(next => next.MergeHistory(imported));
                    return new { State = library.State, Imported = imported.Count };
                case "openGameFolder":
                    OpenFolder(library.Get(id).Root);
                    return null;
                case "dataFolder":
                    OpenFolder(library.DataPath);
                    return null;
                case "openSource":
                    long kunId = String.IsNullOrEmpty(id) ? 0 : library.Get(id).KunId;
                    Shell(kunId == 0 ? KunCatalog.Site : KunCatalog.Site + "/galgame/" + kunId);
                    return null;
                case "findCovers":
                    var matches = await catalog.Search(Read(args, "query"));
                    if (available.Count > 250) available.Clear();
                    foreach (var match in matches) available[match.Id] = match;
                    return matches.Select(match => new { match.Id, match.Title, match.Alias }).ToArray();
                case "autoCover":
                    return !refreshing && await CheckCover(id, false) == "updated";
                case "applyCover":
                    var current = library.Get(id);
                    CoverMatch selected;
                    if (!available.TryGetValue(Convert.ToInt64(Value(args, "kunId")), out selected))
                        throw new InvalidOperationException("请重新搜索后选择海报。");
                    if (!manualCovers.Add(id)) throw new InvalidOperationException("正在更新该游戏的海报。");
                    try
                    {
                        int selectedTicket = BeginCover(id);
                        var details = await catalog.GetWorkDetails(selected.Id);
                        var downloaded = await catalog.DownloadCover(details.PosterUrl);
                        if (downloaded == null) throw new InvalidOperationException("该条目暂无可用海报。");
                        if (IsCurrentCover(current, selectedTicket))
                            library.SetPoster(id, downloaded.Bytes, downloaded.Extension, selected.Id,
                                ValidTitle(Read(args, "query")), downloaded.Source, details);
                        return library.State;
                    }
                    finally { manualCovers.Remove(id); }
                case "localCover":
                    var gameToCover = library.Get(id);
                    string chosen = PickFile(gameToCover.Root, "选择海报", "图片文件|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp");
                    if (chosen == null) return null;
                    BeginCover(id);
                    var source = new FileInfo(chosen);
                    if (source.Length > KunCatalog.MaxImageBytes) throw new InvalidOperationException("图片超过 18 MB。");
                    var bytes = File.ReadAllBytes(chosen);
                    var extension = KunCatalog.ImageExtension(bytes);
                    if (extension == null) throw new InvalidOperationException("请选择 JPG、PNG、WebP、GIF 或 BMP 图片。");
                    library.SetPoster(id, bytes, extension, 0, null);
                    return library.State;
                default:
                    throw new InvalidOperationException("GGamer 无法识别该操作。");
            }
        }

        private object Add(IList selections, bool trackOnly)
        {
            if (draft == null) throw new InvalidOperationException("导入会话已结束，请重新选择文件夹。");
            if (!trackOnly && (selections == null || selections.Count == 0)) throw new InvalidOperationException("请至少选择一个游戏。");
            var added = new List<string>();
            library.Update(next =>
            {
                next.RememberFolder(draft.Root);
                if (trackOnly) { next.IncludeFolder(draft.Root); return; }
                var included = new HashSet<int>();
                foreach (Dictionary<string, object> row in selections)
                {
                    int index = Convert.ToInt32(Value(row, "index"));
                    var item = DraftItem(index);
                    included.Add(index);
                    next.IncludeFolder(item.Root);
                    if (next.Games.Any(game => String.Equals(game.Root, item.Root, StringComparison.OrdinalIgnoreCase))) continue;
                    string exe = Read(row, "exe");
                    if (exe.Length > 0) exe = GameScanner.ManualCandidate(item.Root, exe).Path;
                    var gameToAdd = next.AddGame(item.Root, exe, ValidTitle(Read(row, "title")));
                    added.Add(gameToAdd.Id);
                }
                for (int index = 0; index < draft.Items.Count; index++)
                {
                    if (!included.Contains(index)) next.ExcludeFolder(draft.Items[index].Root);
                }
            });
            draft = null;
            return new { State = library.State, Added = added };
        }

        private async Task<object> RefreshLibrary()
        {
            if (refreshing) throw new InvalidOperationException("正在刷新游戏库。");
            refreshing = true;
            try
            {
                DiscoveryResult discovered;
                int revision;
                do
                {
                    revision = scanScopeRevision;
                    var folders = library.State.ScanFolders.ToArray();
                    var existing = library.State.Games.Select(game => game.Root).ToArray();
                    var excluded = library.State.ExcludedFolders.Concat(library.State.ExcludedScanFolders).ToArray();
                    discovered = await Task.Run(() => GameScanner.Discover(folders, existing, excluded));
                } while (revision != scanScopeRevision);
                int added = 0;
                if (discovered.Items.Count > 0)
                {
                    library.Update(next =>
                    {
                        var known = new HashSet<string>(next.Games.Select(game => game.Root).Concat(next.ExcludedFolders), StringComparer.OrdinalIgnoreCase);
                        foreach (var item in discovered.Items)
                        {
                            if (!known.Add(item.Root)) continue;
                            string title = item.Title.Length > 140 ? item.Title.Substring(0, 140) : item.Title;
                            next.AddGame(item.Root, item.Exe, title);
                            added++;
                        }
                    });
                    Post(new { @event = "state", value = library.State });
                }

                if (library.State.Games.Any(g => g.SteamAppId > 0))
                {
                    try { await SyncSteam(true); }
                    catch (IOException) { discovered.IncompleteFolders++; }
                    catch (UnauthorizedAccessException) { discovered.IncompleteFolders++; }
                }
                string[] games = library.State.Games.Select(game => game.Id).ToArray();
                var counts = new Dictionary<string, int> { { "updated", 0 }, { "fallback", 0 }, { "unchanged", 0 }, { "failed", 0 } };
                int done = 0;
                Post(new { @event = "refreshProgress", value = new { done, total = games.Length } });
                // A few concurrent lookups keep larger libraries responsive without flooding the catalog.
                for (int offset = 0; offset < games.Length; offset += 3)
                {
                    var results = await Task.WhenAll(games.Skip(offset).Take(3).Select(RefreshCover));
                    foreach (string result in results) counts[result]++;
                    done += results.Length;
                    Post(new { @event = "refreshProgress", value = new { done, total = games.Length } });
                }
                return new { State = library.State, Added = added, Checked = done, Updated = counts["updated"],
                    Fallback = counts["fallback"], Failed = counts["failed"], IncompleteFolders = discovered.IncompleteFolders };
            }
            finally { refreshing = false; }
        }

        private async Task<string> RefreshCover(string id)
        {
            try { return await CheckCover(id, true); }
            catch (InvalidOperationException) { return "failed"; }
            catch (IOException) { return "failed"; }
            catch (UnauthorizedAccessException) { return "failed"; }
            catch (ArgumentException) { return "failed"; }
        }

        private async Task<string> CheckCover(string id, bool force)
        {
            var game = library.State.Games.FirstOrDefault(entry => entry.Id == id);
            if (game != null && game.SteamAppId > 0)
            {
                await UpdateSteamReference(id, force);
                return library.HasUsablePoster(game) ? "unchanged" : "fallback";
            }
            if (game == null || manualCovers.Contains(id) ||
                (!force && (!library.State.AutoCover || (!game.NeedsMainCover && game.DeveloperChecked && game.ReferenceChecked)))) return "unchanged";
            bool usable = library.HasUsablePoster(game);
            bool custom = usable && (game.CustomPoster || game.KunId == 0);
            if (custom && game.DeveloperChecked && game.ReferenceChecked && !force) return "unchanged";
            int ticket = BeginCover(id);
            long kunId = game.KunId;
            if (kunId == 0)
            {
                var matches = await catalog.Search(game.Title);
                if (!IsCurrentCover(game, ticket) || (!force && !library.State.AutoCover)) return "unchanged";
                var first = matches.FirstOrDefault();
                if (first != null) kunId = first.Id;
            }
            var details = kunId > 0 ? await catalog.GetWorkDetails(kunId, game.PosterSource) : new WorkDetails();
            if (!IsCurrentCover(game, ticket) || (!force && !library.State.AutoCover)) return "unchanged";
            string query = game.KunQuery ?? game.Title;
            bool metadataChanged = library.UpdateWorkMetadata(id, details, kunId, query);
            if (metadataChanged && !force) Post(new { @event = "state", value = library.State });
            if (custom || (usable && (details.PosterUrl == null || details.PosterUrl == game.PosterSource))) return "unchanged";
            if (!force && usable && !game.NeedsMainCover) return "unchanged";
            var poster = await catalog.DownloadCover(details.PosterUrl);
            if (!IsCurrentCover(game, ticket) || (!force && !library.State.AutoCover)) return "unchanged";
            if (poster == null) library.RecordNoMainCover(id);
            else library.SetPoster(id, poster.Bytes, poster.Extension, kunId, query, poster.Source, details);
            if (!force) Post(new { @event = "state", value = library.State });
            return poster == null ? "fallback" : "updated";
        }

        private async Task UpdateHistoryReference(string id)
        {
            var record = library.State.PlayHistory.FirstOrDefault(entry => entry.Id == id);
            if (record == null || record.ReferenceChecked || record.SteamAppId > 0) return;
            long kunId = record.KunId;
            if (kunId == 0)
            {
                var matches = await catalog.Search(record.Title);
                var first = matches.FirstOrDefault();
                if (first != null) kunId = first.Id;
            }
            var details = kunId > 0 ? await catalog.GetWorkDetails(kunId, record.PosterSource) : new WorkDetails();
            if (!library.State.PlayHistory.Any(entry => entry.Id == id)) return;
            library.Update(next =>
            {
                var entry = next.PlayHistory.Single(item => item.Id == id);
                entry.KunId = kunId;
                entry.ReferenceMinutes = details.ReferenceMinutes;
                entry.ReferenceSite = details.ReferenceSite;
                entry.ReferenceChecked = true;
            });
            Post(new { @event = "state", value = library.State });
        }

        private int BeginCover(string id)
        {
            int ticket = ++coverSequence;
            coverTickets[id] = ticket;
            return ticket;
        }

        private bool IsCurrentCover(Game original, int ticket)
        {
            int current;
            return coverTickets.TryGetValue(original.Id, out current) && current == ticket &&
                library.State.Games.Any(game => game.Id == original.Id && game.Title == original.Title);
        }

        private async Task Launch(string id, bool forceLocale = false)
        {
            SavePlaytime(false);
            if (saveOperations.Contains(id)) throw new InvalidOperationException("正在处理这部游戏的存档，请稍候。");
            if (sessions.ContainsKey(id)) throw new InvalidOperationException("这部游戏已在运行。");
            if (!launching.Add(id)) throw new InvalidOperationException("正在启动这部游戏。");
            try
            {
                var game = library.Get(id);
                if (game.SteamAppId > 0 && !forceLocale)
                {
                    await LaunchSteam(game);
                    return;
                }
                if (String.IsNullOrEmpty(game.Exe) || !File.Exists(game.Exe))
                    throw new InvalidOperationException("找不到启动程序。请在游戏详情中重新选择。");
                GameScanner.ManualCandidate(game.Root, game.Exe);
                var start = await utilityTools.GameStart(game, forceLocale);
                if (IsDisposed || Disposing) return;
                var process = Process.Start(start);
                if (process == null) throw new InvalidOperationException("无法取得游戏进程。");
                var session = new PlaySession { Process = process, Started = DateTime.UtcNow };
                sessions[id] = session;
                playTimer.Start();
                process.Exited += (sender, args) =>
                {
                    if (!IsHandleCreated || IsDisposed) return;
                    try { BeginInvoke((Action)(() => SavePlaytime(true))); }
                    catch (InvalidOperationException) { }
                };
                process.EnableRaisingEvents = true;
                library.Update(next =>
                {
                    var entry = next.Games.Single(item => item.Id == id);
                    entry.LastPlayed = GameLibrary.Now();
                    entry.LaunchCount++;
                });
            }
            finally { launching.Remove(id); }
        }

        private void SavePlaytime(bool publish)
        {
            if (sessions.Count == 0) return;
            var played = new Dictionary<string, long>();
            var finished = new List<string>();
            DateTime now = DateTime.UtcNow;
            foreach (var pair in sessions)
            {
                var session = pair.Value;
                DateTime end = now;
                if (session.Process.HasExited)
                {
                    end = session.Process.ExitTime.ToUniversalTime();
                    finished.Add(pair.Key);
                }
                long total = Math.Max(0, (long)(end - session.Started).TotalSeconds);
                if (total > session.SavedSeconds) played[pair.Key] = total;
            }
            if (played.Count > 0)
            {
                try
                {
                    library.Update(next =>
                    {
                        foreach (var game in next.Games)
                        {
                            long total;
                            if (played.TryGetValue(game.Id, out total))
                                game.PlayedSeconds += total - sessions[game.Id].SavedSeconds;
                        }
                        foreach (var entry in next.PlayHistory)
                        {
                            long total;
                            if (played.TryGetValue(entry.Id, out total))
                                entry.PlayedSeconds += total - sessions[entry.Id].SavedSeconds;
                        }
                    });
                }
                catch (IOException) { return; }
                catch (UnauthorizedAccessException) { return; }
                foreach (var item in played) sessions[item.Key].SavedSeconds = item.Value;
                if (publish)
                {
                    var durations = library.State.Games.Select(game => new { game.Id, game.PlayedSeconds })
                        .Concat(library.State.PlayHistory.Select(entry => new { entry.Id, entry.PlayedSeconds }));
                    Post(new { @event = "playtime", value = durations });
                }
            }
            foreach (string id in finished)
            {
                sessions[id].Process.Dispose();
                sessions.Remove(id);
                var game = library.State.Games.FirstOrDefault(item => item.Id == id);
                if (publish && game != null) AutoBackup(game);
            }
            if (sessions.Count == 0) playTimer.Stop();
        }

        private sealed class PlaySession
        {
            public Process Process;
            public DateTime Started;
            public long SavedSeconds;
        }

        private async Task<object> SaveAction(string method, string id, Dictionary<string, object> args)
        {
            var game = library.Get(id);
            string selected = null;
            if (method == "saves.addFolder") selected = FolderPicker.Choose(Handle);
            else if (method == "saves.addFile") selected = PickFile(game.Root, "选择存档文件", "存档文件|*.*");
            else if (method == "saves.import") selected = PickFile(localSaves.GameFolder(id), "导入 GGamer 存档备份", "ZIP 存档备份 (*.zip)|*.zip");
            else if (method == "saves.export")
            {
                string original = localSaves.SnapshotPath(id, Read(args, "snapshot"));
                using (var picker = new SaveFileDialog { Title = "导出本地存档备份", Filter = "ZIP 存档备份 (*.zip)|*.zip",
                    FileName = game.Title + "-存档.zip", DefaultExt = "zip", RestoreDirectory = true })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return null;
                    if (!String.Equals(Path.GetExtension(picker.FileName), ".zip", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("请使用 .zip 扩展名。");
                    if (!String.Equals(original, picker.FileName, StringComparison.OrdinalIgnoreCase)) File.Copy(original, picker.FileName, true);
                }
                return true;
            }
            else if (method == "saves.open")
            {
                OpenFolder(localSaves.GameFolder(id));
                return null;
            }
            if ((method == "saves.addFolder" || method == "saves.addFile" || method == "saves.import") && selected == null) return null;
            if (!saveOperations.Add(id)) throw new InvalidOperationException("正在处理这部游戏的存档。");
            try
            {
                if ((method == "saves.backup" || method == "saves.restore") &&
                    (launching.Contains(id) || SteamRunning(game.SteamAppId) || (sessions.ContainsKey(id) && !sessions[id].Process.HasExited)))
                    throw new InvalidOperationException("请先退出游戏，再备份或恢复存档。");
                await saveGate.WaitAsync();
                try
                {
                    return await Task.Run(() =>
                    {
                        var config = localSaves.Config(id);
                        switch (method)
                        {
                            case "saves.status": break;
                            case "saves.addFolder":
                            case "saves.addFile":
                            case "saves.addSuggested":
                                string path = selected ?? Read(args, "path");
                                if (method == "saves.addSuggested" && !localSaves.Status(game).Suggestions.Any(item => item.Path == path))
                                    throw new InvalidOperationException("此推荐路径已变化，请重新查找。");
                                config.Sources.Add(localSaves.Source(path));
                                localSaves.SaveConfig(id, config);
                                break;
                            case "saves.removeSource":
                                config.Sources.RemoveAll(source => source.Path == Read(args, "path"));
                                localSaves.SaveConfig(id, config);
                                break;
                            case "saves.auto":
                                config.AutoBackup = Value(args, "enabled") is bool && (bool)Value(args, "enabled");
                                localSaves.SaveConfig(id, config);
                                break;
                            case "saves.backup": localSaves.Backup(game, "手动", false); break;
                            case "saves.restore": localSaves.Restore(game, Read(args, "snapshot")); break;
                            case "saves.import": localSaves.Import(game, selected); break;
                            default: throw new InvalidOperationException("存档操作无效。");
                        }
                        return (object)localSaves.Status(game);
                    });
                }
                finally { saveGate.Release(); }
            }
            finally { saveOperations.Remove(id); }
        }

        private async void AutoBackup(Game game)
        {
            if (!saveOperations.Add(game.Id)) return;
            try
            {
                await saveGate.WaitAsync();
                try
                {
                    string snapshot = await Task.Run(() =>
                    {
                        var config = localSaves.Config(game.Id);
                        return config.AutoBackup && config.Sources.Count > 0 ? localSaves.Backup(game, "游戏退出", true) : null;
                    });
                    if (snapshot != null) Post(new { @event = "backup", id = game.Id, message = game.Title + " 的存档已备份" });
                }
                finally { saveGate.Release(); }
            }
            catch (Exception error)
            {
                Post(new { @event = "backup", id = game.Id, message = game.Title + " 自动备份未完成：" + error.Message });
            }
            finally { saveOperations.Remove(game.Id); }
        }

        private async Task<object> ToolsAction(string method, Dictionary<string, object> args)
        {
            switch (method)
            {
                case "tools.settings":
                    return new { Settings = utilityTools.Settings, Modes = utilityTools.MagpieModes() };
                case "tools.save":
                    utilityTools.Save(json.ConvertToType<ToolSettings>(Value(args, "settings")));
                    return new { Settings = utilityTools.Settings, Modes = utilityTools.MagpieModes() };
                case "tools.folder":
                    string purpose = Read(args, "purpose");
                    string directory = FolderPicker.Choose(Handle);
                    if (directory == null) return null;
                    var settings = json.Deserialize<ToolSettings>(json.Serialize(utilityTools.Settings));
                    if (purpose == "download") settings.DownloadDirectory = directory;
                    else if (purpose == "extract") settings.ExtractDirectory = directory;
                    else throw new InvalidOperationException("目录用途无效。");
                    utilityTools.Save(settings);
                    return new { Settings = utilityTools.Settings, Modes = utilityTools.MagpieModes() };
                case "tools.start":
                    await utilityTools.Start(Read(args, "tool"));
                    return true;
                case "tools.locale":
                    await Launch(Read(args, "gameId"), true);
                    return library.State;
                case "tools.extract":
                    if (choosing) throw new InvalidOperationException("正在准备另一项导入，请稍候。");
                    choosing = true;
                    try
                    {
                        string selected = PickFile(utilityTools.Settings.ExtractDirectory ?? library.DataPath,
                            "选择游戏压缩包", "游戏压缩包|*.zip;*.7z;*.rar;*.001;*.z01;*.r00|所有文件|*.*");
                        if (selected == null) return null;
                        string parent = utilityTools.Settings.ExtractDirectory;
                        if (String.IsNullOrWhiteSpace(parent)) parent = FolderPicker.Choose(Handle);
                        if (parent == null) return null;
                        string extracted = await utilityTools.Extract(selected, parent, Read(args, "password"));
                        draft = await Task.Run(() => GameScanner.Scan(extracted));
                        return new { Draft = draft, Directory = extracted };
                    }
                    finally { choosing = false; }
                case "tools.download":
                    string url = Read(args, "url");
                    Uri uri;
                    if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
                        throw new InvalidOperationException("请输入 HTTP 或 HTTPS 下载地址。");
                    string name = Path.GetFileName(uri.LocalPath);
                    if (String.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) name = "download.bin";
                    using (var picker = new SaveFileDialog { Title = "保存下载文件", FileName = name,
                        InitialDirectory = utilityTools.Settings.DownloadDirectory, RestoreDirectory = true })
                    {
                        if (picker.ShowDialog(this) != DialogResult.OK) return null;
                        return downloads.Start(url, picker.FileName, utilityTools.Settings.Connections);
                    }
                case "tools.jobs": return downloads.Status();
                case "tools.cancel":
                    downloads.Cancel(Read(args, "jobId"));
                    return downloads.Status();
                case "tools.licenses":
                    OpenFolder(Path.Combine(AppBundle.Root, "tools"));
                    return null;
                default: throw new InvalidOperationException("无法识别此工具操作。");
            }
        }

        private Draft DraftItem(int index)
        {
            if (draft == null || index < 0 || index >= draft.Items.Count)
                throw new InvalidOperationException("导入会话已结束，请重新选择文件夹。");
            return draft.Items[index];
        }

        private Candidate BrowseExecutable(string root)
        {
            if (!Directory.Exists(root)) throw new InvalidOperationException("找不到原来的游戏文件夹。");
            string file = PickFile(root, "选择 Windows 启动程序", "Windows 可执行程序 (*.exe)|*.exe");
            return file == null ? null : GameScanner.ManualCandidate(root, file);
        }

        private string PickFile(string initial, string title, string filter)
        {
            using (var picker = new OpenFileDialog
            {
                Title = title, InitialDirectory = initial, Filter = filter,
                CheckFileExists = true, RestoreDirectory = true, DereferenceLinks = false
            })
                return picker.ShowDialog(this) == DialogResult.OK ? picker.FileName : null;
        }

        private static string ValidTitle(string value)
        {
            string title = value.Trim();
            if (title.Length == 0 || title.Length > 140) throw new InvalidOperationException("请输入 1–140 个字符的游戏名称。");
            return title;
        }

        private static object Value(Dictionary<string, object> node, string name)
        {
            object value;
            return node.TryGetValue(name, out value) ? value : null;
        }

        private static string Read(Dictionary<string, object> node, string name)
        {
            return Value(node, name) as string ?? "";
        }

        private void Post(object message)
        {
            if (!IsDisposed && view != null && view.CoreWebView2 != null) view.CoreWebView2.PostWebMessageAsJson(json.Serialize(message));
        }

        private static void Shell(string target)
        {
            using (var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })) { }
        }

        private static void OpenFolder(string directory)
        {
            if (!Directory.Exists(directory)) throw new InvalidOperationException("找不到原来的文件夹。");
            Shell(directory);
        }

        private void WindowControl(string action)
        {
            switch (action)
            {
                case "minimize": SendMessage(Handle, WmSysCommand, (IntPtr)ScMinimize, IntPtr.Zero); break;
                case "maximize":
                    int command = WindowState == FormWindowState.Maximized ? ScRestore : ScMaximize;
                    SendMessage(Handle, WmSysCommand, (IntPtr)command, IntPtr.Zero);
                    break;
                case "close": SendMessage(Handle, WmSysCommand, (IntPtr)ScClose, IntPtr.Zero); break;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmNcCalcSize && message.WParam != IntPtr.Zero)
            {
                // Keep a native, resizable window while allowing WebView2 to render its title bar.
                if (IsZoomed(message.HWnd))
                {
                    var working = Screen.FromHandle(message.HWnd).WorkingArea;
                    var bounds = new NativeRect { Left = working.Left, Top = working.Top, Right = working.Right, Bottom = working.Bottom };
                    Marshal.StructureToPtr(bounds, message.LParam, false);
                }
                message.Result = IntPtr.Zero;
                return;
            }
            if (message.Msg == WmNcHitTest && WindowState == FormWindowState.Normal)
            {
                int point = message.LParam.ToInt32();
                var client = PointToClient(new Point((short)(point & 0xFFFF), (short)(point >> 16)));
                bool left = client.X < 4, right = client.X >= ClientSize.Width - 4;
                bool top = client.Y < 4, bottom = client.Y >= ClientSize.Height - 4;
                int hit = top ? (left ? 13 : right ? 14 : 12) : bottom ? (left ? 16 : right ? 17 : 15) : left ? 10 : right ? 11 : 0;
                message.Result = (IntPtr)(hit == 0 ? 1 : hit);
                return;
            }
            base.WndProc(ref message);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr first, IntPtr second);
    }

    internal static class FolderPicker
    {
        public static string Choose(IntPtr window)
        {
            var picker = (IFileDialog)new FileOpenDialog();
            try
            {
                picker.SetOptions(0x20 | 0x40 | 0x800 | 0x02000000);
                picker.SetTitle("选择游戏文件夹");
                picker.SetOkButtonLabel("扫描文件夹");
                int result = picker.Show(window);
                if (result == unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(result);
                IShellItem selected;
                picker.GetResult(out selected);
                try
                {
                    IntPtr path;
                    selected.GetDisplayName(0x80058000, out path);
                    try { return Marshal.PtrToStringUni(path); }
                    finally { Marshal.FreeCoTaskMem(path); }
                }
                finally { Marshal.ReleaseComObject(selected); }
            }
            finally { Marshal.ReleaseComObject(picker); }
        }

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        private class FileOpenDialog { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes();
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            void SetOptions(uint options);
            void GetOptions();
            void SetDefaultFolder();
            void SetFolder();
            void GetFolder();
            void GetCurrentSelection();
            void SetFileName();
            void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void SetFileNameLabel();
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            void GetDisplayName(uint kind, out IntPtr name);
        }
    }
}
