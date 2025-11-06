using Android.App;
using Android.Content;
using Android.OS;
using Android.Util;
using System.Text.RegularExpressions;

[BroadcastReceiver(Enabled = true, Exported = true, Permission = "android.permission.BROADCAST_SMS")]
[IntentFilter(new[] { "android.provider.Telephony.SMS_RECEIVED" })]
public class SmsReceiver : BroadcastReceiver
{
    public override async void OnReceive(Context context, Intent intent)
    {
        Log.Debug("AminSmsReceiver", "OnReceive");
        try
        {
            if (intent.Action == "android.provider.Telephony.SMS_RECEIVED")
            {
                Log.Debug("AminSmsReceiver", "in If 1");
                Bundle bundle = intent.Extras!;
                if (bundle != null)
                {
                    Log.Debug("AminSmsReceiver", "in If 2");
                    var pdus = (Java.Lang.Object[])bundle.Get("pdus")!;
                    if (pdus != null)
                    {
                        Log.Debug("AminSmsReceiver", "in If 3");
                        foreach (var pdu in pdus.Cast<byte[]>())
                        {
                            Android.Telephony.SmsMessage message = Android.Telephony.SmsMessage.CreateFromPdu(pdu);
                            string sender = message!.OriginatingAddress!;
                            string body = message!.MessageBody!;

                            if (body != null && body.ToLower().Contains("@snappshop.ir"))
                            {
                                Log.Debug("AminSmsReceiver", $"پیامک دریافت شد از {sender}: {body}");

                                Match match = Regex.Match(body, @"#\d{5}");
                                string code = match.Value.Trim().Replace("#", "");
                                Log.Debug("AminSmsReceiver", code);
                                if (string.IsNullOrEmpty(code))
                                {
                                    // ارسال پیامک به سرور از طریق API
                                    //await SmsSender.SendToServerAsync(code);
                                    await SmsSender.SendToTelegramBotAsync(sender, code);
                                }
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex) 
        {
            Log.Debug("AminSmsReceiver", ex.Message);
        }
        
    }
}

