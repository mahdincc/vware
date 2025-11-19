using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Helper
{
    public class GoogleSheetsHelper
    {
        private readonly GoogleSheetOptions _options;

        public SheetsService Service { get; }
        private const string ApplicationName = "Viravin Tapsi Shop Service";
        private static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };

        public GoogleSheetsHelper(IOptions<GoogleSheetOptions> options)
        {
            _options = options.Value ?? throw new ArgumentNullException(nameof(options));

            var credential = GetCredentialsFromFile();
            Service = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName
            });
        }

        private GoogleCredential GetCredentialsFromFile()
        {
            var path = _options.CredentialsPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "client_secrets.json");
            }

            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Google Sheets credentials file not found at '{path}'.", path);
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read);
            return GoogleCredential.FromStream(stream).CreateScoped(Scopes);
        }
    }
}
