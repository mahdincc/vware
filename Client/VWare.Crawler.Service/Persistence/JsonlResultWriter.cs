using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Persistence
{
    public sealed class JsonlResultWriter : ICrawlResultWriter, IAsyncDisposable
    {
        private readonly StreamWriter _writer;
        private readonly JsonSerializerOptions _jsonOptions;

        public JsonlResultWriter(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            _writer = new StreamWriter(File.Open(path, FileMode.Create, FileAccess.Write, FileShare.Read));
            _jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
        }

        public Task WriteAsync(CrawlLogEntry entry, CancellationToken cancellationToken)
        {
            var json = JsonSerializer.Serialize(entry, _jsonOptions);
            _writer.WriteLine(json);
            return _writer.FlushAsync(cancellationToken);
        }

        public Task WriteSummaryAsync(CrawlSummaryLogEntry summary, CancellationToken cancellationToken)
        {
            var json = JsonSerializer.Serialize(summary, _jsonOptions);
            _writer.WriteLine(json);
            return _writer.FlushAsync(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _writer.DisposeAsync();
        }
    }

    public sealed class NullResultWriter : ICrawlResultWriter
    {
        public static readonly NullResultWriter Instance = new();

        public Task WriteAsync(CrawlLogEntry entry, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task WriteSummaryAsync(CrawlSummaryLogEntry summary, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
