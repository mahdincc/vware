namespace VWare.TelegramBot.Service.Model
{
    public class FromBody_OtpLogin
    {
        public string phoneNumber { get; set; }

        public string code { get; set; }
    }

    public class FromBody_GetCategories
    {
        public string token { get; set; }

        public string shopCode { get; set; }
    }

    public class FromBody_ProductList
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public int page { get; set; }

        public bool? activeStatus { get; set; } = null;

        public string? categoryId { get; set; } = null;
    }

    public class FromBody_ProductChangeStatus
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public string productId { get; set; }

        public SnappShopAdmin.Enums.Status status { get; set; }
    }

    public class FromBody_SearchInfo
    {
        public string token { get; set; }

        public string productId { get; set; }
    }

    public class FromBody_ProductInsert
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public SnappShopAdmin.Models.Product product { get; set; }
    }

    public class FromBody_AllInfo
    {
        public string token { get; set; }

        public string productCode { get; set; }
    }

    public class FromBody_ProductInfo
    {
        public string productCode { get; set; }
    }

    public class FromBody_ChangeAllProductStock
    {
        public string token { get; set; }
        public string shopCode { get; set; }
        public int stock { get; set; }
    }
}
