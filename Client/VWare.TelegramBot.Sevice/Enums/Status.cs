namespace VWare.TelegramBot.Service.Enums;

public enum Status : int
{
    WaitingForLogin = 0,
    WaitingForMessage = 1,
    WaitingForNumber = 2,
    WaitingForOtp = 3,
    WaitingForLink = 4,
    WaitingForCommand = 5,
}
