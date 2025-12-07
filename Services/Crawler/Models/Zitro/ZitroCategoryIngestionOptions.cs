using Crawler.Services.Zitro;

namespace Crawler.Models.Zitro
{
    public class ZitroCategoryIngestionOptions
    {
        public string CategoryUrl { get; set; } = string.Empty;

        public int MaxPages { get; set; } = 20;

        public bool WriteToSheet { get; set; }

        public int DegreeOfParallelism { get; set; } = 5;

        public ZitroSheetService? SheetService { get; set; }
    }
}
