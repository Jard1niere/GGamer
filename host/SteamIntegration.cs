using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows.Forms;

namespace GGamer
{
    internal sealed partial class LauncherWindow
    {
        private SteamCatalog steamPreview;
        private bool steamBusy;
        private DateTime lastSteamRead;
        private readonly Dictionary<int, DateTime> pendingSteam = new Dictionary<int, DateTime>();
        private readonly HashSet<int> activeSteam = new HashSet<int>();
        private readonly Timer steamTimer = new Timer { Interval = 3000 };

        private static bool SteamRunning(int appId)
        {
            if (appId <= 0) return false;
            try
            {
                var value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\Apps\" + appId,"Running",0);
                return value is int && (int)value != 0;
            }
            catch (System.Security.SecurityException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // Check only games launched here, and only while a Steam session is pending or running.
        private async void CheckSteamSessions(object sender, EventArgs args)
        {
            if (IsDisposed || Disposing) return;
            bool ended = false;
            var started = new HashSet<int>();
            var now = DateTime.UtcNow;
            foreach (var pair in pendingSteam.ToArray())
            {
                if (SteamRunning(pair.Key))
                {
                    pendingSteam.Remove(pair.Key);
                    activeSteam.Add(pair.Key);
                    started.Add(pair.Key);
                }
                else if (now > pair.Value) pendingSteam.Remove(pair.Key);
            }
            foreach (var id in activeSteam.ToArray())
            {
                if (SteamRunning(id)) continue;
                activeSteam.Remove(id);
                var game = library.State.Games.FirstOrDefault(g=>g.SteamAppId==id);
                if (game!=null) AutoBackup(game);
                ended = true;
            }
            if (pendingSteam.Count==0 && activeSteam.Count==0) steamTimer.Stop();
            if (ended || started.Count>0)
            {
                try
                {
                    if (started.Count>0) library.Update(next=>{
                        foreach (var g in next.Games.Where(g=>started.Contains(g.SteamAppId)))
                        {g.LaunchCount++;g.LastPlayed=GameLibrary.Now();}
                    });
                    if(ended)
                    {
                        await Task.Delay(1800);
                        if(IsDisposed||Disposing)return;
                        await SyncSteam(false);
                    }
                    if(!IsDisposed)Post(new {@event="state",value=library.State});
                }
                catch(Exception error){if(!IsDisposed)Post(new {@event="notice",message="Steam 同步未完成。"+error.Message});}
            }
        }


        private async Task<object> SteamAction(string method,Dictionary<string,object> args)
        {
            if(method=="steam.reference")return await UpdateSteamReference(Read(args,"id"),true.Equals(Value(args,"force")));
            if(method=="steam.sync")return await SyncSteam(false);
            if(steamBusy)throw new InvalidOperationException("Steam 正在同步，请稍候。");
            steamBusy=true;
            try
            {
                if(method=="steam.list"||method=="steam.browse")
                {
                    string root=method=="steam.browse"?FolderPicker.Choose(Handle):SteamCatalog.Locate(library.State.SteamRoot);
                    if(root==null)return null;
                    if(!Directory.Exists(Path.Combine(root,"steamapps")))throw new IOException("请选择包含 steamapps 的 Steam 安装目录。");
                    var profile=library.State.SteamAccount;
                    steamPreview=await Task.Run(()=>SteamCatalog.Read(root,profile));
                    var ids=new HashSet<int>(library.State.Games.Select(g=>g.SteamAppId));
                    foreach(var e in steamPreview.Items.Values)e.Added=ids.Contains(e.AppId);
                    return new { Games=steamPreview.Items.Values.OrderByDescending(e=>e.Suggested).ThenBy(e=>e.Added)
                        .ThenByDescending(e=>e.Installed).ThenByDescending(e=>e.LastPlayed)
                        .ThenBy(e=>e.Title).ToArray(), HasProfile=steamPreview.HasProfile };
                }
                if(method!="steam.add")throw new InvalidOperationException("未知的 Steam 操作。");
                var selection=Value(args,"ids") as IList;
                if(steamPreview==null||selection==null||selection.Count==0)throw new InvalidOperationException("请重新选择要添加的游戏。");
                var chosen=selection.Cast<object>().Select(v=>Convert.ToInt32(v)).Distinct().Select(appId=>{
                    SteamEntry e;
                    if(!steamPreview.Items.TryGetValue(appId,out e))throw new InvalidOperationException("Steam 库已变化，请重新打开。");
                    return e;
                }).ToArray();
                if(library.State.Games.Any(g=>sessions.ContainsKey(g.Id)&&chosen.Any(e=>String.Equals(e.Root,g.Root,StringComparison.OrdinalIgnoreCase))))
                    throw new InvalidOperationException("请先退出正在运行的同目录游戏。");
                var copies=await Task.Run(()=>chosen.ToDictionary(e=>e.AppId,e=>SteamCatalog.SaveCover(library.PostersPath,e.Cover)));
                int added=0;
                try
                {
                    library.Update(next=>{
                        next.SteamRoot=steamPreview.Root;
                        next.SteamAccount=steamPreview.Account??next.SteamAccount;
                        foreach(var entry in chosen)
                        {
                            var game=next.Games.FirstOrDefault(g=>g.SteamAppId==entry.AppId || String.Equals(g.Root,entry.Root,StringComparison.OrdinalIgnoreCase));
                            if(game==null)
                            {
                                var saved=next.PlayHistory.FirstOrDefault(r=>r.SteamAppId==entry.AppId);
                                if(saved!=null)saved.Root=entry.Root;
                                game=next.AddGame(entry.Root,"",entry.Title);
                                next.IncludeFolder(entry.Root);
                            }
                            if(game.SteamAppId==0||!entry.Added)added++;
                            game.SteamAppId=entry.AppId;
                            game.SteamInstalled=entry.Installed;
                            game.SteamOriginalTitle=entry.Original??game.SteamOriginalTitle;
                            game.SteamTags=entry.Tags??game.SteamTags;
                            if(!String.IsNullOrEmpty(entry.Developer)&&String.IsNullOrEmpty(game.Developer))game.Developer=entry.Developer;
                            game.DeveloperChecked=true;
                            game.ReferenceChecked=game.ReferenceMinutes>0;
                            if(!library.HasUsablePoster(game)&&copies[entry.AppId]!=null)
                            {
                                game.PosterFile=copies[entry.AppId];
                                game.CustomPoster=false;
                                game.CoverRevision=Game.MainCoverRevision;
                                game.CoverChecked=true;
                            }
                            ApplySteamTime(game,entry);
                        }
                    });
                }
                finally
                {
                    foreach(string filename in copies.Values)
                        if(filename!=null&&!library.State.Games.Any(g=>g.PosterFile==filename))library.DeletePoster(filename);
                }
                steamPreview=null;
                return new {State=library.State,Added=added};
            }
            finally {steamBusy=false;}
        }

        internal static void ApplySteamTime(Game game,SteamEntry entry)
        {
            // Steam reports cumulative minutes. Preserve existing imports without replaying their hours.
            if(entry.HasTime)
            {
                game.SteamHasTime=true;
                game.SteamSeconds=Math.Max(game.SteamSeconds,entry.PlayedSeconds);
                game.PlayedSeconds=Math.Max(game.PlayedSeconds,game.SteamSeconds);
            }
            if(String.CompareOrdinal(entry.LastPlayed,game.LastPlayed)>0)game.LastPlayed=entry.LastPlayed;
        }

        private async Task<object> SyncSteam(bool refresh)
        {
            if(steamBusy)return new { State=library.State,Count=0,Busy=true };
            var games=library.State.Games.Where(g=>g.SteamAppId>0).ToArray();
            if(games.Length==0)return new {State=library.State,Count=0};
            steamBusy=true;
            try
            {
                string root=SteamCatalog.Locate(library.State.SteamRoot);
                var profile=library.State.SteamAccount;
                bool metadata=refresh||games.Any(g=>g.SteamTags==null||String.IsNullOrEmpty(g.SteamOriginalTitle));
                var catalog=await Task.Run(()=>SteamCatalog.Read(root,profile,true,metadata));
                var covers=new Dictionary<int,string>();
                if(refresh)
                {
                    covers=await Task.Run(()=>games.Where(g=>!library.HasUsablePoster(g)).GroupBy(g=>g.SteamAppId)
                        .ToDictionary(g=>g.Key,g=>SteamCatalog.SaveCover(library.PostersPath,SteamCatalog.CoverFile(root,g.Key))));
                }
                lastSteamRead=DateTime.UtcNow;
                int count=0;
                var changed=new HashSet<int>();
                foreach(var g in library.State.Games.Where(item=>item.SteamAppId>0))
                {
                    SteamEntry e;
                    catalog.Items.TryGetValue(g.SteamAppId,out e);
                    if(e!=null&&e.HasTime)count++;
                    string img;
                    if((metadata && e!=null && e.Tags!=null && (g.SteamTags==null || !g.SteamTags.SequenceEqual(e.Tags) ||
                         (!String.IsNullOrEmpty(e.Original) && e.Original!=g.SteamOriginalTitle))) ||
                        g.SteamInstalled!=(e!=null&&e.Installed) ||
                        (e!=null&&((e.HasTime&&(!g.SteamHasTime||e.PlayedSeconds>g.SteamSeconds))||
                            String.CompareOrdinal(e.LastPlayed,g.LastPlayed)>0||
                            (e.Installed&&!String.Equals(g.Root,e.Root,StringComparison.OrdinalIgnoreCase))))||
                        (covers.TryGetValue(g.SteamAppId,out img)&&img!=null))changed.Add(g.SteamAppId);
                }
                if(changed.Count>0||(!String.IsNullOrEmpty(catalog.Account)&&String.IsNullOrEmpty(profile)))
                    library.Update(next=>{
                        next.SteamAccount=catalog.Account??next.SteamAccount;
                        foreach(var g in next.Games.Where(item=>changed.Contains(item.SteamAppId)))
                        {
                            SteamEntry e;
                            catalog.Items.TryGetValue(g.SteamAppId,out e);
                            g.SteamInstalled=e!=null&&e.Installed;
                            if(metadata && e!=null && e.Tags!=null)
                            {
                                g.SteamTags=e.Tags;
                                if(!String.IsNullOrEmpty(e.Original))g.SteamOriginalTitle=e.Original;
                            }
                            if(g.SteamInstalled)g.Root=e.Root;
                            if(e!=null)ApplySteamTime(g,e);
                            string img;
                            if(covers.TryGetValue(g.SteamAppId,out img)&&img!=null&&!library.HasUsablePoster(g))
                            {g.PosterFile=img;g.CoverRevision=Game.MainCoverRevision;g.CoverChecked=true;}
                        }
                    });
                return new {State=library.State,Count=count,Changed=changed.Count,HasProfile=catalog.HasProfile};
            }
            finally {steamBusy=false;}
        }

        private async void OnSteamActivated(object sender,EventArgs args)
        {
            if(view.CoreWebView2==null || steamBusy || (DateTime.UtcNow-lastSteamRead).TotalSeconds<15 ||
                !library.State.Games.Any(g=>g.SteamAppId>0))return;
            try
            {
                var before=library.State;
                await SyncSteam(false);
                if(before!=library.State&&!IsDisposed)Post(new {@event="state",value=library.State});
            }
            catch(IOException){} catch(UnauthorizedAccessException){} catch(ArgumentException){} catch(InvalidOperationException){}
        }

        private async Task LaunchSteam(Game game)
        {
            if (SteamRunning(game.SteamAppId) || activeSteam.Contains(game.SteamAppId))
                throw new InvalidOperationException("这部游戏已在 Steam 中运行。");
            if (pendingSteam.ContainsKey(game.SteamAppId))
                throw new InvalidOperationException("Steam 正在启动这部游戏。");
            if(game.SteamInstalled)
            {
                if(utilityTools.Settings.MagpieAuto)await utilityTools.Start("magpie");
                if(utilityTools.Settings.LunaAuto)await utilityTools.Start("luna");
            }
            if(IsDisposed||Disposing)return;
            Shell((game.SteamInstalled ? "steam://rungameid/" : "steam://install/") + game.SteamAppId);
            if(!game.SteamInstalled)return;
            pendingSteam[game.SteamAppId]=DateTime.UtcNow.AddMinutes(2);
            steamTimer.Start();
            lastSteamRead=DateTime.MinValue;
        }
    }
}
