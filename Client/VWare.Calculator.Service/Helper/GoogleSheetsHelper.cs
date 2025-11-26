using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Configuration;

namespace VWare.Calculator.Service.Helper;

public class GoogleSheetsHelper
{
    public SheetsService Service { get; }
    private readonly string _credentialsPath;
    private const string APPLICATION_NAME = "Viravin Calculator Service";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    private static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };

    public GoogleSheetsHelper(IConfiguration configuration)
    {
        // CredentialsPath مستقیماً زیر Settings است
        _credentialsPath = configuration["Settings:CredentialsPath"]
                           ?? "client_secrets.json";

        Service = InitializeService();
        Service.HttpClient.Timeout = DefaultTimeout;
    }


    private SheetsService InitializeService()
    {
        var credential = GetCredentialsFromFile();
        return new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = APPLICATION_NAME
        });
    }

    private GoogleCredential GetCredentialsFromFile()
    {
        var normalizedPath = _credentialsPath.Replace('/', Path.DirectorySeparatorChar);

        var absolutePath = Path.IsPathRooted(normalizedPath)
            ? normalizedPath
            : Path.Combine(AppContext.BaseDirectory, normalizedPath);

        if (!File.Exists(absolutePath))
            throw new FileNotFoundException($"GoogleSheet credentials file not found: {absolutePath}");

        using var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);

        return GoogleCredential.FromStream(stream).CreateScoped(Scopes);
    }
}
