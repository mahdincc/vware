using System.Text;
using System.Text.Json;

namespace Viravin.TapsiShop.Service.Core
{
    public static class TapsiReportWriter
    {
        public static string WriteUpdateReport(TapsiRunReport report, string directory, string prefix)
        {
            if (report == null)
            {
                return string.Empty;
            }

            var path = BuildPath(directory, prefix, report.StartedAt, report.RunId, "csv");
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            builder.AppendLine("Sku,ReferenceCode,TargetOriginalPriceRial,TargetFinalPriceRial,TargetStock,Outcome,Reason,CurrentOriginalPriceRial,CurrentFinalPriceRial,CurrentStock");

            foreach (var row in report.Rows)
            {
                builder.Append(CsvEscape(row.Sku)).Append(',');
                builder.Append(CsvEscape(row.ReferenceCode)).Append(',');
                builder.Append(row.TargetOriginalPriceRial).Append(',');
                builder.Append(row.TargetFinalPriceRial).Append(',');
                builder.Append(row.TargetStock).Append(',');
                builder.Append(CsvEscape(row.Outcome)).Append(',');
                builder.Append(CsvEscape(row.Reason)).Append(',');
                builder.Append(row.CurrentOriginalPriceRial?.ToString() ?? string.Empty).Append(',');
                builder.Append(row.CurrentFinalPriceRial?.ToString() ?? string.Empty).Append(',');
                builder.Append(row.CurrentStock?.ToString() ?? string.Empty);
                builder.AppendLine();
            }

            WriteFile(path, builder.ToString());
            return path;
        }

        public static string WriteReconciliationReport(TapsiReconciliationReport report, string directory, string prefix)
        {
            if (report == null)
            {
                return string.Empty;
            }

            var path = BuildPath(directory, prefix, DateTimeOffset.UtcNow, string.Empty, "json");
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            WriteFile(path, json);
            return path;
        }

        private static string BuildPath(string directory, string prefix, DateTimeOffset timestamp, string runId, string extension)
        {
            var safePrefix = string.IsNullOrWhiteSpace(prefix) ? "tapsi-report" : prefix.Trim();
            foreach (var ch in Path.GetInvalidFileNameChars())
            {
                safePrefix = safePrefix.Replace(ch, '-');
            }

            var fileName = string.IsNullOrWhiteSpace(runId)
                ? $"{safePrefix}-{timestamp:yyyyMMdd-HHmmss}.{extension}"
                : $"{safePrefix}-{timestamp:yyyyMMdd-HHmmss}-{runId}.{extension}";

            var baseDir = string.IsNullOrWhiteSpace(directory)
                ? AppDomain.CurrentDomain.BaseDirectory
                : Path.IsPathRooted(directory)
                    ? directory
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, directory);

            Directory.CreateDirectory(baseDir);
            return Path.Combine(baseDir, fileName);
        }

        private static void WriteFile(string path, string content)
        {
            var tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content);
            File.Copy(tempPath, path, true);
            File.Delete(tempPath);
        }

        private static string CsvEscape(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
            {
                return value;
            }

            var escaped = value.Replace("\"", "\"\"");
            return $"\"{escaped}\"";
        }
    }
}
