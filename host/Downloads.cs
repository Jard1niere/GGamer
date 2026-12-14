using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace GGamer
{
    internal sealed class DownloadJob
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Status { get; set; }
        public string Error { get; set; }
        public long Received;
        public long Total { get; set; }
        public int Connections { get; set; }
        internal string Target;
        internal CancellationTokenSource Cancellation = new CancellationTokenSource();
    }

    internal sealed class Downloads : IDisposable
    {
        private readonly List<DownloadJob> jobs = new List<DownloadJob>();
        public object Status()
        {
            return jobs.Select(job => new { job.Id, job.Name, job.Status, job.Error, Received = Interlocked.Read(ref job.Received), job.Total, job.Connections }).ToArray();
        }

        public string Start(string url, string target, int connections)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || (uri.Scheme != "http" && uri.Scheme != "https") || uri.UserInfo.Length > 0)
                throw new InvalidOperationException("请输入 HTTP 或 HTTPS 下载地址。");
            if (connections < 1 || connections > 16) throw new InvalidOperationException("连接数应为 1–16。");
            if (jobs.Any(entry => entry.Status == "下载中" && String.Equals(entry.Target, target, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("已有任务正在保存到这个文件。");
            var job = new DownloadJob { Id = Guid.NewGuid().ToString("N"), Name = Path.GetFileName(target), Target = target, Status = "下载中", Connections = 1 };
            jobs.Add(job);
            Run(job, uri, connections);
            return job.Id;
        }

        public void Cancel(string id)
        {
            var job = jobs.FirstOrDefault(item => item.Id == id);
            if (job != null && job.Status == "下载中") job.Cancellation.Cancel();
        }

        private async void Run(DownloadJob job, Uri uri, int connections)
        {
            string temporary = job.Target + ".ggamer-" + job.Id + ".partial";
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.None }) { Timeout = TimeSpan.FromSeconds(60) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("GGamer/1.0");
                    http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("identity");
                    long size = 0;
                    string entity = null;
                    DateTimeOffset? modified = null;
                    using (var probe = new HttpRequestMessage(HttpMethod.Get, uri))
                    {
                        probe.Headers.Range = new RangeHeaderValue(0, 0);
                        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(job.Cancellation.Token))
                        {
                            timeout.CancelAfter(TimeSpan.FromSeconds(30));
                            using (var response = await http.SendAsync(probe, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                            {
                                response.EnsureSuccessStatusCode();
                                var range = response.Content.Headers.ContentRange;
                                if (response.StatusCode == HttpStatusCode.PartialContent && range != null && range.From == 0 && range.To == 0 && range.Length > 0)
                                {
                                    size = range.Length.Value;
                                    if (response.Headers.ETag != null && !response.Headers.ETag.IsWeak) entity = response.Headers.ETag.ToString();
                                    modified = response.Content.Headers.LastModified;
                                }
                            }
                        }
                    }
                    if (size > 1024 * 1024 && connections > 1 && (entity != null || modified.HasValue))
                    {
                        job.Total = size;
                        job.Connections = connections;
                        using (var file = File.Create(temporary)) file.SetLength(size);
                        bool fallback = false;
                        try
                        {
                            var tasks = Enumerable.Range(0, connections).Select(async index =>
                            {
                                long from = size * index / connections;
                                long to = size * (index + 1) / connections - 1;
                                using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
                                {
                                    request.Headers.Range = new RangeHeaderValue(from, to);
                                    if (entity != null) request.Headers.TryAddWithoutValidation("If-Range", entity);
                                    else request.Headers.IfRange = new RangeConditionHeaderValue(modified.Value);
                                    using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, job.Cancellation.Token).ConfigureAwait(false))
                                    {
                                        var range = response.Content.Headers.ContentRange;
                                        if (response.StatusCode != HttpStatusCode.PartialContent || range == null || range.From != from || range.To != to || range.Length != size)
                                            throw new IOException("服务器的分段响应发生变化，请重试。");
                                        using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                        using (var output = new FileStream(temporary, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 65536, true))
                                        {
                                            output.Position = from;
                                            await Copy(input, output, to - from + 1, job).ConfigureAwait(false);
                                        }
                                    }
                                }
                            }).ToArray();
                            await Task.WhenAll(tasks).ConfigureAwait(false);
                        }
                        catch
                        {
                            job.Cancellation.Token.ThrowIfCancellationRequested();
                            // Retry through one ordinary response when the server refuses stable ranges.
                            Interlocked.Exchange(ref job.Received, 0);
                            job.Connections = 1;
                            fallback = true;
                        }
                        if (fallback) await Single(http, uri, temporary, job).ConfigureAwait(false);
                    }
                    else await Single(http, uri, temporary, job).ConfigureAwait(false);
                }
                job.Cancellation.Token.ThrowIfCancellationRequested();
                if (File.Exists(job.Target)) File.Replace(temporary, job.Target, null);
                else File.Move(temporary, job.Target);
                job.Status = "已完成";
            }
            catch (OperationCanceledException) { job.Status = job.Cancellation.IsCancellationRequested ? "已取消" : "下载失败"; job.Error = "请求已取消或连接超时。"; }
            catch (Exception error) { job.Status = "下载失败"; job.Error = error.Message; }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static async Task Single(HttpClient http, Uri uri, string target, DownloadJob job)
        {
            using (var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, job.Cancellation.Token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                job.Total = response.Content.Headers.ContentLength ?? 0;
                job.Connections = 1;
                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                    await Copy(input, output, job.Total > 0 ? job.Total : -1, job).ConfigureAwait(false);
            }
        }

        private static async Task Copy(Stream input, Stream output, long expected, DownloadJob job)
        {
            long received = 0;
            var buffer = new byte[65536];
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(job.Cancellation.Token))
            {
                int count;
                while (true)
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(60));
                    count = await input.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false);
                    if (count == 0) break;
                    received += count;
                    if (expected >= 0 && received > expected) throw new IOException("服务器返回的文件大小不一致。");
                    await output.WriteAsync(buffer, 0, count, timeout.Token).ConfigureAwait(false);
                    Interlocked.Add(ref job.Received, count);
                }
                if (expected >= 0 && received != expected) throw new IOException("下载未完成，请重试。");
            }
        }

        public void Dispose()
        {
            foreach (var job in jobs.Where(item => item.Status == "下载中")) job.Cancellation.Cancel();
        }
    }
}
