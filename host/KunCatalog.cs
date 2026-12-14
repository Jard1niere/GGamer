using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GGamer
{
    internal sealed class CoverMatch
    {
        public long Id { get; set; }
        public string Title { get; set; }
        public string Alias { get; set; }
        internal string English;
    }

    internal sealed class PosterData
    {
        public byte[] Bytes { get; set; }
        public string Extension { get; set; }
        public string Source { get; set; }
    }

    internal sealed class WorkDetails
    {
        internal int[] SteamIds = new int[0];
        public string Developer { get; set; }
        public string PosterUrl { get; set; }
        public int ReferenceMinutes { get; set; }
        public string ReferenceSite { get; set; }
    }

    internal sealed class KunCatalog
    {
        public const string Site = "https://www.kungal.com";
        public const int MaxImageBytes = 18 * 1024 * 1024;
        private readonly HttpClient http;

        public KunCatalog()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false, UseCookies = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(18) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GGamer/1.0 (Windows game library)");
        }

        public async Task<List<CoverMatch>> Search(string query)
        {
            query = query.Trim();
            if (query.Length == 0 || query.Length > 140) throw new InvalidOperationException("请输入 1–140 个字符的游戏名称。");
            string route = Site + "/api/v1/search/works?limit=15&include_nsfw=true&q=" + Uri.EscapeDataString(query);
            var body = await ReadJson(route).ConfigureAwait(false);
            var rows = Value(body, "items") as object[];
            if (rows == null) throw new InvalidOperationException("鲲 Galgame 返回了无法识别的搜索结果。");
            var result = new List<CoverMatch>();
            foreach (var row in rows.OfType<Dictionary<string, object>>())
            {
                long id;
                if (!Int64.TryParse(Text(row, "id"), out id) || id <= 0) continue;
                string original = Text(row, "display_name");
                string title = Localized(row, "zh-Hans");
                if (String.IsNullOrEmpty(title)) title = original;
                if (String.IsNullOrEmpty(title)) continue;
                result.Add(new CoverMatch { Id = id, Title = title, Alias = original, English = Localized(row,"en") });
            }
            return result.Take(12).ToList();
        }

        public async Task<WorkDetails> GetWorkDetails(long id, string savedSource = null)
        {
            var work = await ReadJson(Site + "/api/v1/works/" + id.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            if (Text(work, "id") != id.ToString(CultureInfo.InvariantCulture))
                throw new InvalidOperationException("鲲 Galgame 返回了不同的作品。");
            var gallery = (Value(work, "covers") as object[] ?? new object[0]).OfType<Dictionary<string, object>>()
                .OrderBy(row => Number(row, "sort_order")).ToList();
            var primary = Object(work, "cover") ?? Object(gallery.FirstOrDefault(row => Text(row, "cover_slot") == "main"), "image");
            var frontCovers = gallery.Where(row => Text(row, "cover_slot") != "pkgback" && Text(row, "cover_slot") != "pkgmed")
                .Select(row => Object(row, "image"));
            var ordered = new[] { primary }.Concat(frontCovers).Concat(gallery.Select(row => Object(row, "image")))
                .Select(image => new { Url = ImageUrl(image), Width = Number(image, "width"), Height = Number(image, "height") })
                .Where(image => image.Url != null).ToList();
            var preferred = ordered.FirstOrDefault(image => image.Url == savedSource)
                ?? ordered.FirstOrDefault(image => image.Height > 0 && image.Width >= image.Height * .55 && image.Width <= image.Height * .82)
                ?? ordered.FirstOrDefault(image => image.Width > 0 && image.Width < image.Height)
                ?? ordered.FirstOrDefault();
            var companies = (Value(work, "companies") as object[] ?? new object[0]).OfType<Dictionary<string, object>>();
            var developers = companies.Where(company =>
                    (Value(company, "attribution_roles") as object[] ?? new object[0]).Contains("developer"))
                .Select(company => Text(company, "display_name").Trim()).Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var times = (Value(work, "playtimes") as object[] ?? new object[0]).OfType<Dictionary<string, object>>()
                .Where(row => Number(row, "minutes") > 0).ToList();
            var reference = times.FirstOrDefault(row => Text(row, "site") == "nextmoe")
                ?? times.FirstOrDefault(row => Text(row, "site") == "vndb") ?? times.FirstOrDefault();
            return new WorkDetails
            {
                SteamIds = (Value(work, "external_refs") as object[] ?? new object[0])
                    .OfType<Dictionary<string, object>>().Where(r => Text(r, "site") == "steam")
                    .Select(r => Number(r, "external_id"))
                    .Concat((Value(work,"links") as object[] ?? new object[0]).OfType<Dictionary<string,object>>()
                        .Where(r => Text(r,"site") == "steam").Select(r => Number(r,"page_id")))
                    .Where(v => v > 0).Distinct().ToArray(),
                Developer = developers.Length > 0 ? String.Join("、", developers) : null,
                PosterUrl = preferred == null ? null : preferred.Url,
                ReferenceMinutes = Number(reference, "minutes"),
                ReferenceSite = reference == null ? null : Text(reference, "site")
            };
        }

        internal static bool SameTitle(CoverMatch candidate, string query)
        {
            string normalized = Normalize(query);
            if (normalized.Length == 0) return false;
            return new[] { candidate.Title, candidate.Alias, candidate.English }
                .Where(t => !String.IsNullOrWhiteSpace(t))
                .SelectMany(t => t.Split('|', '｜')).Any(t => Normalize(t) == normalized);
        }

        public async Task<WorkDetails> SteamReference(int appId, string title, string original, long linkedId)
        {
            // Explicitly linked works (including manually chosen covers) take precedence.
            if (linkedId > 0) return await GetWorkDetails(linkedId).ConfigureAwait(false);
            var queries = new[] {title, original}.Where(q => !String.IsNullOrWhiteSpace(q) && q.Length <= 140)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var seen = new HashSet<long>();
            WorkDetails exact = null;
            foreach (string query in queries)
            {
                var candidates = await Search(query).ConfigureAwait(false);
                // A broad match for a short title may be a different game. Check the store identity first.
                var ranked = candidates.OrderByDescending(c => queries.Any(q => SameTitle(c,q)))
                    .Where(c => !seen.Contains(c.Id)).Take(3);
                foreach (var candidate in ranked)
                {
                    seen.Add(candidate.Id);
                    WorkDetails work;
                    try { work = await GetWorkDetails(candidate.Id).ConfigureAwait(false); }
                    catch (InvalidOperationException) { if (exact != null) return exact; throw; }
                    if (work.SteamIds.Contains(appId)) return work;
                    if (work.SteamIds.Length == 0 && exact == null && queries.Any(q => SameTitle(candidate,q)))
                        exact = work;
                }
            }
            return exact ?? new WorkDetails();
        }

        public async Task<PosterData> DownloadCover(string url)
        {
            if (url == null) return null;
            byte[] bytes = await Response(url, MaxImageBytes, "image/*").ConfigureAwait(false);
            string extension = ImageExtension(bytes);
            if (extension == null) throw new InvalidOperationException("无法识别此条目的海报格式。");
            return new PosterData { Bytes = bytes, Extension = extension, Source = url };
        }

        private async Task<Dictionary<string, object>> ReadJson(string route)
        {
            const int limit = 4 * 1024 * 1024;
            byte[] bytes = await Response(route, limit, "application/json").ConfigureAwait(false);
            var json = new JavaScriptSerializer { MaxJsonLength = limit };
            var body = json.DeserializeObject(Encoding.UTF8.GetString(bytes)) as Dictionary<string, object>;
            if (body == null) throw new InvalidOperationException("鲲 Galgame 返回了无法识别的数据。");
            return body;
        }

        private async Task<byte[]> Response(string url, int limit, string accept)
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    request.Headers.Accept.ParseAdd(accept);
                    if (accept.StartsWith("image/", StringComparison.Ordinal)) request.Headers.Referrer = new Uri(Site + "/");
                    using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidOperationException("鲲 Galgame 暂时无法返回此请求（HTTP " + (int)response.StatusCode + "）。");
                        if (response.Content.Headers.ContentLength > limit)
                            throw new InvalidOperationException("服务器响应超出大小限制。");
                        using (var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(22)))
                        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var buffer = new MemoryStream())
                        {
                            var block = new byte[32768];
                            int read;
                            while ((read = await stream.ReadAsync(block, 0, block.Length, timeout.Token).ConfigureAwait(false)) != 0)
                            {
                                if (buffer.Length + read > limit) throw new InvalidOperationException("服务器响应超出大小限制。");
                                buffer.Write(block, 0, read);
                            }
                            return buffer.ToArray();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!(ex is HttpRequestException) && !(ex is TaskCanceledException) && !(ex is IOException)) throw;
                throw new InvalidOperationException("暂时无法连接鲲 Galgame，请检查网络后重试。", ex);
            }
        }

        internal static string ImageExtension(byte[] bytes)
        {
            if (bytes.Length < 16) return null;
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
            if (bytes[0] == 0x89 && Encoding.ASCII.GetString(bytes, 1, 3) == "PNG") return ".png";
            if (Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP") return ".webp";
            if (Encoding.ASCII.GetString(bytes, 0, 4) == "GIF8") return ".gif";
            if (bytes[0] == 'B' && bytes[1] == 'M') return ".bmp";
            return null;
        }

        public static string Normalize(string name)
        {
            var normalized = new StringBuilder();
            foreach (char character in (name ?? "").Normalize(NormalizationForm.FormKC).ToLowerInvariant())
            {
                if (Char.IsLetterOrDigit(character)) normalized.Append(character);
            }
            return normalized.ToString();
        }

        private static string ImageUrl(Dictionary<string, object> image)
        {
            if (image == null) return null;
            var rating = Text(image, "sexual");
            if (!String.IsNullOrEmpty(rating) && rating != "safe") return null;
            Uri url;
            var trustedHosts = new [] { "image.kungal.iloveren.link", "image.kungal.com", "www.kungal.com" };
            if (!Uri.TryCreate(Text(image, "url"), UriKind.Absolute, out url) ||
                url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
                !trustedHosts.Contains(url.Host, StringComparer.OrdinalIgnoreCase)) return null;
            return url.AbsoluteUri;
        }

        private static string Localized(Dictionary<string, object> row, string language)
        {
            return Text(Object(Object(row, "localized"), language), "value");
        }

        private static object Value(Dictionary<string, object> node, string key)
        {
            object value;
            return node != null && node.TryGetValue(key, out value) ? value : null;
        }

        private static Dictionary<string, object> Object(Dictionary<string, object> node, string key)
        {
            return Value(node, key) as Dictionary<string, object>;
        }

        private static string Text(Dictionary<string, object> node, string key)
        {
            return Convert.ToString(Value(node, key), CultureInfo.InvariantCulture);
        }

        private static int Number(Dictionary<string, object> node, string key)
        {
            int number;
            return Int32.TryParse(Text(node, key), out number) ? number : 0;
        }
    }
}
