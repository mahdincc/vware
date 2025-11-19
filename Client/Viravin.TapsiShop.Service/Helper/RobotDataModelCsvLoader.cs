using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Helper
{
    internal static class RobotDataModelCsvLoader
    {
        private static readonly ILogger _logger = Log.ForContext(typeof(RobotDataModelCsvLoader));

        private static List<string> ParseCsvLine(string line)
        {
            var values = new List<string>();
            if (string.IsNullOrEmpty(line))
                return values;

            var sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(sb.ToString());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }

            values.Add(sb.ToString());
            return values;
        }

        public static List<List<object>> LoadFromCsv(string path)
        {
            var result = new List<List<object>>();

            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    _logger.Error("RobotDataModelCsvLoader: CsvPath is null or empty.");
                    return result;
                }

                if (!File.Exists(path))
                {
                    _logger.Error("RobotDataModelCsvLoader: CSV file not found at path: {Path}", path);
                    return result;
                }

                using var reader = new StreamReader(path, Encoding.UTF8);
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    var columns = ParseCsvLine(line);
                    var row = columns.Cast<object>().ToList();
                    result.Add(row);
                }

                _logger.Information(
                    "RobotDataModelCsvLoader: Loaded {RowCount} rows from CSV file: {Path}",
                    result.Count,
                    path);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    msg += $", Inner: {ex.InnerException.Message}";

                _logger.Error("RobotDataModelCsvLoader: Error while reading CSV. {Message}", msg);
            }

            return result;
        }
    }
}

