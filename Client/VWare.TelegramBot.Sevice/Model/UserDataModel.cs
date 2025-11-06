using VWare.TelegramBot.Service.Enums;

namespace VWare.TelegramBot.Service.Model;

public class UserDataModel
{
    public string ChatId { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Message { get; set; }
    public string? Token { get; set; }
    public Status Status { get; set; }
    public string? Command { get; set; }
}
