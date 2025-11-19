namespace Viravin.TapsiShop.Service.Options
{
    public class GoogleSheetOptions
    {
        public bool Enabled { get; set; } = true;

        public string CsvPath { get; set; } = @"D:\Games\V Ware\codex\VWare\Data\Vware-Robot-DataModel.csv";

        public string CredentialsPath { get; set; } =
            @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json";
    }
}
