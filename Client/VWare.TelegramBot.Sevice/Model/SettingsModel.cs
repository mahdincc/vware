namespace VWare.TelegramBot.Service.Model
{
    public class SettingsModel
    {
        public string Token { get; set; }
        public string ShopCode { get; set; }
        public string SnappShopToken { get; set; }
        public string BaseApiUrl { get; set; }
        public string SpreadSheetId { get; set; }
        public string SpreadSheetName { get; set; }
        public List<UserAdmin> Users { get; set; }
    }

    public class UserAdmin
    {
        public string Name { get; set; }
        public string Phone { get; set; }
    }
}
