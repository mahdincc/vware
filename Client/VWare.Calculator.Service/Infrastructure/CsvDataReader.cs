using System.Text;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Service for reading and parsing CSV files.
/// Extracted from Core.cs to improve maintainability and testability.
/// </summary>
public class CsvDataReader : BaseClass
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<CsvDataReader>();

    /// <summary>
    /// Parses a single CSV line handling quoted fields and escaped quotes.
    /// </summary>
    /// <param name="line">The CSV line to parse.</param>
    /// <returns>List of string values from the line.</returns>
    public static List<string> ParseCsvLine(string line)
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
                    // "" => "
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

    /// <summary>
    /// Loads a CSV file and returns data as a list of rows (each row is a list of objects).
    /// </summary>
    /// <param name="path">Path to the CSV file.</param>
    /// <returns>List of rows, where each row is a list of objects (strings).</returns>
    public List<List<object>> LoadValuesFromCsv(string path)
    {
        var result = new List<List<object>>();

        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                _logger.Error("{Method}: CsvPath is null or empty.", GetThis());
                return result;
            }

            if (!File.Exists(path))
            {
                _logger.Error("{Method}: CSV file not found at path: {Path}", GetThis(), path);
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
                "{Method}: Loaded {RowCount} rows from CSV file: {Path}",
                GetThis(),
                result.Count,
                path);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: Error while reading CSV. {Message}", GetThis(), msg);
        }

        return result;
    }
}
