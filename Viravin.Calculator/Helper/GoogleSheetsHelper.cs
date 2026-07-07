using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;

namespace Viravin.Calculator.Helper
{
    public class GoogleSheetsHelper
    {
        #region Fields and Variables
        public SheetsService Service { get; set; }
        const string APPLICATION_NAME = "Viravin Calculator Service";
        static readonly string[] Scopes = { SheetsService.Scope.Spreadsheets };
        #endregion

        #region Constructor and Initializer
        public GoogleSheetsHelper()
        {
            InitializeService();
        }

        private void InitializeService()
        {
            var credential = GetCredentialsFromFile();
            Service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = APPLICATION_NAME
            });
        }
        #endregion

        #region Methods
        private GoogleCredential GetCredentialsFromFile()
        {
            GoogleCredential credential;
            using (var stream = new FileStream("client_secrets.json", FileMode.Open, FileAccess.Read))
            {
                credential = GoogleCredential.FromStream(stream).CreateScoped(Scopes);
            }

            return credential;
        }
        #endregion
    }
}
