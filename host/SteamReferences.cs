using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace GGamer
{
    internal sealed partial class LauncherWindow
    {
        private readonly Dictionary<string, Task<object>> pendingReferences = new Dictionary<string, Task<object>>();

        private async Task<object> UpdateSteamReference(string id, bool force)
        {
            Task<object> existing;
            if (pendingReferences.TryGetValue(id, out existing)) return await existing;
            var task = ReadSteamReference(id, force);
            pendingReferences.Add(id, task);
            try { return await task; }
            finally { pendingReferences.Remove(id); }
        }

        internal static bool NeedsSteamReference(string checkedAt, int minutes, DateTime now)
        {
            DateTime checkedUtc;
            if (!DateTime.TryParseExact(checkedAt, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out checkedUtc))
                return true; // Also covers imports made before reference lookup was available.
            var age = now - checkedUtc.ToUniversalTime();
            return age < TimeSpan.Zero || age >= TimeSpan.FromDays(minutes > 0 ? 30 : 7);
        }

        private PlayRecord FindSteamRecord(string id)
        {
            var game = library.State.Games.FirstOrDefault(g => g.Id == id && g.SteamAppId > 0);
            return game == null ? library.State.PlayHistory.FirstOrDefault(r => r.Id == id && r.SteamAppId > 0)
                                : PlayRecord.FromGame(game);
        }

        private async Task<object> ReadSteamReference(string id, bool force)
        {
            var record = FindSteamRecord(id);
            if (record == null) return null;
            if (force || NeedsSteamReference(record.SteamReferenceCheckedAt, record.ReferenceMinutes, DateTime.UtcNow))
            {
                var details = await catalog.SteamReference(record.SteamAppId, record.Title,
                    record.SteamOriginalTitle, record.KunId);
                if (IsDisposed || Disposing) return null;
                var current = FindSteamRecord(id);
                if (current == null || current.SteamAppId != record.SteamAppId || current.Title != record.Title ||
                    current.KunId != record.KunId || manualCovers.Contains(id)) return null;

                // A temporary absence of remote data must not discard a valid prior measurement.
                int minutes = details.ReferenceMinutes > 0 ? details.ReferenceMinutes : current.ReferenceMinutes;
                string site = details.ReferenceMinutes > 0 ? details.ReferenceSite : current.ReferenceSite;
                string stamp = GameLibrary.Now();
                library.Update(next =>
                {
                    var game = next.Games.FirstOrDefault(g => g.Id == id);
                    if (game != null)
                    {
                        game.ReferenceMinutes = minutes;
                        game.ReferenceSite = site;
                        game.ReferenceChecked = true;
                        game.SteamReferenceCheckedAt = stamp;
                    }
                    else
                    {
                        var history = next.PlayHistory.Single(r => r.Id == id);
                        history.ReferenceMinutes = minutes;
                        history.ReferenceSite = site;
                        history.ReferenceChecked = true;
                        history.SteamReferenceCheckedAt = stamp;
                    }
                });
                record = FindSteamRecord(id);
            }
            return new { record.Id, record.ReferenceMinutes, record.ReferenceSite, record.ReferenceChecked,
                record.SteamReferenceCheckedAt };
        }
    }
}
