using System.Text;
using Android.Util;
using Newtonsoft.Json;

public static class SmsSender
{
    
    private static readonly string botToken = "7103938733:AAHSNfcHJTt0Zt5_BgyNv-nItSuxo3CHuKE";
    private static readonly string chatId = "110065448";
    private static readonly string telegramApiUrl = $"https://api.telegram.org/bot{botToken}/sendMessage";

    public static async Task SendToServerAsync(string code)
    {
        string apiUrl = $"/api/information/all-info";
        try
        {
            using (HttpClient client = new HttpClient())
            {
                var smsData = new
                {
                    code = code
                };

                string jsonData = JsonConvert.SerializeObject(smsData);
                StringContent content = new StringContent(jsonData, Encoding.UTF8, "application/json");
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Content = content;
                HttpResponseMessage response = await client.SendAsync(request);
                //response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    Log.Debug("SmsSender", "پیامک با موفقیت به سرور ارسال شد.");
                }
                else
                {
                    Log.Error("SmsSender", $"خطا در ارسال پیامک به سرور: {response.StatusCode}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("SmsSender", $"استثنا در ارسال پیامک: {ex.Message}");
        }
    }

    public static async Task SendToTelegramBotAsync(string sender, string code)
    {
        try
        {
            using (HttpClient client = new HttpClient())
            {
                // پارامترهای ارسال درخواست
                var parameters = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("chat_id", chatId),
                    new KeyValuePair<string, string>("text", code)
                });

                // ارسال پیام به تلگرام
                HttpResponseMessage response = await client.PostAsync(telegramApiUrl, parameters);

                if (response.IsSuccessStatusCode)
                {
                    Log.Debug("SmsSender", "پیامک با موفقیت به تلگرام ارسال شد.");
                }
                else
                {
                    Log.Error("SmsSender", $"خطا در ارسال پیامک به تلگرام: {response.StatusCode}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("SmsSender", $"استثنا در ارسال پیامک: {ex.Message}");
        }
    }
}
