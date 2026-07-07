using System.Net;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Configuration;

namespace VWare.Crawler.Service.Sources
{
    public sealed class GoogleSheetsHelper
    {
        private const string ApplicationName = "VWare.Crawler.Service";
        private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60); // Increased from 30 to 60
        private static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };

        private readonly string _credentialsPath;

        public GoogleSheetsHelper(IConfiguration configuration)
        {
            _credentialsPath = configuration["Settings:CredentialsPath"] ?? "client_secrets.json";
            
            // Configure SSL/TLS settings
            ConfigureNetworkSettings();
            
            Service = InitializeService();
            Service.HttpClient.Timeout = DefaultTimeout;
        }

        public SheetsService Service { get; }

        private void ConfigureNetworkSettings()
        {
            // Allow TLS 1.2 and TLS 1.3 (modern protocols)
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls13;
            
            // Increase connection limits
            ServicePointManager.DefaultConnectionLimit = 10;
            ServicePointManager.MaxServicePointIdleTime = 30000;
            
            // Disable expect 100 continue (can cause issues with some servers)
            ServicePointManager.Expect100Continue = false;
        }

        private SheetsService InitializeService()
        {
            var credential = GetCredentialsFromFile();

            return new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName
            });
        }

        private GoogleCredential GetCredentialsFromFile()
        {
            var normalizedPath = _credentialsPath.Replace('/', Path.DirectorySeparatorChar);
            var absolutePath = Path.IsPathRooted(normalizedPath)
                ? normalizedPath
                : Path.Combine(AppContext.BaseDirectory, normalizedPath);

            if (!File.Exists(absolutePath))
            {
                throw new FileNotFoundException($"GoogleSheet credentials file not found: {absolutePath}");
            }

            using var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return GoogleCredential.FromStream(stream).CreateScoped(Scopes);
        }
    }
}
