namespace VWare.SnappShop.Service.Models
{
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
        public string userAgent { get; set; }
        public int stock { get; set; }
    }

    public class FromBody_SearchInfo
    {
        public string token { get; set; }

        public string productId { get; set; }
    }

    public class FromBody_GetCategories
    {
        public string token { get; set; }

        public string shopCode { get; set; }
    }

    public class FromBody_PreLogin
    {
        public string phoneNumber { get; set; }
    }

    public class FromBody_OtpLogin
    {
        public string phoneNumber { get; set; }

        public string code { get; set; }
    }

    public class FromBody_OrderList
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public int page { get; set; }

        public string startDate { get; set; }

        public string endDate { get; set; }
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

    public class FromBody_ProductInsert
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public SnappShopAdmin.Models.Product product { get; set; }
    }

    public class FromBody_ProductUpdate
    {
        public string token { get; set; }

        public string shopCode { get; set; }

        public string productId { get; set; }

        public SnappShopAdmin.Models.ProductUpdateModel product { get; set; }
    }

    public class FromBody_GetOtp
    {
        public string code { get; set; }
    }
}
