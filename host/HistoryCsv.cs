using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace GGamer
{
    internal static class HistoryCsv
    {
        private static readonly string[] Headers = { "game_id", "title", "last_played_utc", "played_seconds", "launch_count" };

        public static void Write(string path, IEnumerable<PlayRecord> records)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(temporary, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine(String.Join(",", Headers));
                    foreach (var record in records)
                    {
                        string title = record.Title;
                        if (SpreadsheetPrefix(title)) title = "'" + title;
                        writer.WriteLine(String.Join(",", new [] { record.Id, Quote(title), record.LastPlayed ?? "",
                            record.PlayedSeconds.ToString(CultureInfo.InvariantCulture), record.LaunchCount.ToString(CultureInfo.InvariantCulture) }));
                    }
                }
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static List<PlayRecord> Read(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 8 * 1024 * 1024) throw new InvalidOperationException("CSV 超过 8 MB。");
                using (var reader = new TextFieldParser(stream, new UTF8Encoding(false, true), true))
                {
                    reader.SetDelimiters(",");
                    reader.HasFieldsEnclosedInQuotes = true;
                    reader.TrimWhiteSpace = false;
                    var headers = reader.ReadFields();
                    if (headers == null || !Headers.SequenceEqual(headers))
                        throw new InvalidOperationException("CSV 表头不匹配，请使用 GGamer 导出的格式。");
                    var result = new Dictionary<string, PlayRecord>(StringComparer.OrdinalIgnoreCase);
                    while (!reader.EndOfData)
                    {
                        long line = reader.LineNumber;
                        try
                        {
                            var row = reader.ReadFields();
                            if (row == null) break;
                            var record = Parse(row);
                            PlayRecord previous;
                            if (result.TryGetValue(record.Id, out previous)) previous.Merge(record);
                            else result.Add(record.Id, record);
                        }
                        catch (Exception error)
                        {
                            if (!(error is FormatException) && !(error is MalformedLineException)) throw;
                            throw new InvalidOperationException("CSV 第 " + line + " 行的游玩记录格式不正确。");
                        }
                    }
                    return result.Values.ToList();
                }
            }
        }

        private static PlayRecord Parse(string[] row)
        {
            Guid id;
            long seconds;
            int launches;
            if (row.Length != Headers.Length || !Guid.TryParse(row[0], out id) ||
                !Int64.TryParse(row[3], NumberStyles.None, CultureInfo.InvariantCulture, out seconds) ||
                seconds > 3155760000L || !Int32.TryParse(row[4], NumberStyles.None, CultureInfo.InvariantCulture, out launches))
                throw new FormatException();
            string title = row[1];
            if (title.StartsWith("'", StringComparison.Ordinal) && SpreadsheetPrefix(title.Substring(1))) title = title.Substring(1);
            if (String.IsNullOrWhiteSpace(title) || title.Length > 140) throw new FormatException();
            string played = null;
            if (row[2].Length != 0)
            {
                DateTimeOffset parsed;
                if (!DateTimeOffset.TryParseExact(row[2], "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed) &&
                    !DateTimeOffset.TryParseExact(row[2], "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out parsed))
                    throw new FormatException();
                played = parsed.UtcDateTime.ToString("o", CultureInfo.InvariantCulture);
            }
            var record = new PlayRecord { Id = id.ToString("N"), Title = title, LastPlayed = played, PlayedSeconds = seconds, LaunchCount = launches };
            if (!record.HasHistory) throw new FormatException();
            return record;
        }

        private static bool SpreadsheetPrefix(string title)
        {
            return title.Length > 0 && ("'=+-@\t\r\n".IndexOf(title[0]) >= 0 ||
                title.TrimStart().StartsWith("=", StringComparison.Ordinal) ||
                title.TrimStart().StartsWith("+", StringComparison.Ordinal) ||
                title.TrimStart().StartsWith("-", StringComparison.Ordinal) ||
                title.TrimStart().StartsWith("@", StringComparison.Ordinal));
        }

        private static string Quote(string value) { return "\"" + value.Replace("\"", "\"\"") + "\""; }
    }
}
