using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Domains;

public class SnappShopProduct :
    Entity,
    IEntityHasIsActive
{
    #region Constructor

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    public SnappShopProduct() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
        IsActive = true;
        // شاپ‌کد ثابت SnappShop
        ShopCode = "q7eWZN";

        // Set both for backwards compatibility during migration period
        var utcNow = DateTime.UtcNow;
        InsertDateTimeUtc = utcNow;
#pragma warning disable CS0618 // Type or member is obsolete
        InsertDateTime = utcNow;
#pragma warning restore CS0618
    }

    #endregion /Constructor

    /// <summary>
    /// کلید یونیک متنی (روی آن ایندکس یونیک داریم)
    /// dbo.SnappShopProducts.UniqId (nvarchar(450), NOT NULL)
    /// </summary>
    [Required]
    public string UniqId { get; set; }

    /// <summary>
    /// عنوان فارسی محصول
    /// </summary>
    [Required]
    public string Title { get; set; }

    /// <summary>
    /// عنوان انگلیسی (ممکن است خالی باشد)
    /// </summary>
    [AllowNull]
    public string? TitleEn { get; set; }

    /// <summary>
    /// شناسه متنی محصول در SnappShop (معمولاً همان ProductNumber به‌صورت رشته)
    /// dbo.SnappShopProducts.ProductId (nvarchar)
    /// </summary>
    [Required]
    public string ProductId { get; set; }

    /// <summary>
    /// شماره عددی محصول در SnappShop
    /// dbo.SnappShopProducts.ProductNumber (bigint, NOT NULL)
    /// </summary>
    [Required]
    public long ProductNumber { get; set; }

    /// <summary>
    /// شناسه متنی والد (برای واریانت‌ها)
    /// dbo.SnappShopProducts.ParentProductId (nvarchar, NOT NULL)
    /// </summary>
    [Required]
    public string ParentProductId { get; set; }

    /// <summary>
    /// SKU داخلی (ممکن است خالی باشد)
    /// </summary>
    [AllowNull]
    public string? Sku { get; set; }

    /// <summary>
    /// لینک صفحه محصول در SnappShop
    /// </summary>
    [Required]
    public string Link { get; set; }

    /// <summary>
    /// شناسه دسته‌بندی (فعلاً به‌صورت رشته ذخیره شده)
    /// </summary>
    [Required]
    public string CategoryId { get; set; }

    /// <summary>
    /// عنوان دسته‌بندی
    /// </summary>
    [Required]
    public string CategoryTitle { get; set; }

    /// <summary>
    /// شناسه گارانتی (در صورت وجود)
    /// </summary>
    [AllowNull]
    public string? WarrantyId { get; set; }

    /// <summary>
    /// عنوان گارانتی (در صورت وجود)
    /// </summary>
    [AllowNull]
    public string? WarrantyTitle { get; set; }

    /// <summary>
    /// رنگ (در صورت وجود)
    /// </summary>
    [AllowNull]
    public string? Color { get; set; }

    /// <summary>
    /// وضعیت فعال بودن در سیستم خودمان
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// قیمت فعلی محصول در SnappShop (تومان)
    /// dbo.SnappShopProducts.Price (decimal(18,2), NOT NULL)
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// قیمت BuyBox (اگر از SnappShop خوانده شود، ممکن است NULL باشد)
    /// dbo.SnappShopProducts.BuyBox (decimal(18,2), NULL)
    /// </summary>
    [AllowNull]
    public decimal? BuyBox { get; set; }

    /// <summary>
    /// موجودی فروش (Stock)
    /// dbo.SnappShopProducts.Stock (int, NOT NULL)
    /// </summary>
    public int Stock { get; set; }

    /// <summary>
    /// موجودی انبار (WarehouseStock)
    /// dbo.SnappShopProducts.WarehouseStock (int, NOT NULL)
    /// </summary>
    public int WarehouseStock { get; set; }

    /// <summary>
    /// کد فروشگاه / شاپ در SnappShop (مثل q7eWZN)
    /// dbo.SnappShopProducts.ShopCode (nvarchar(50), NOT NULL)
    /// </summary>
    [Required]
    public string ShopCode { get; set; }

    /// <summary>
    /// [OBSOLETE] Use InsertDateTimeUtc instead.
    /// زمان آخرین بارگذاری/به‌روزرسانی از crawler (UTC).
    /// dbo.SnappShopProducts.InsertDateTime (datetime2, NOT NULL)
    /// </summary>
    [Required]
    [Obsolete("Use InsertDateTimeUtc instead. This property will be removed in a future release.")]
    public new DateTime InsertDateTime { get; set; }

    /// <summary>
    /// زمان آخرین بارگذاری/به‌روزرسانی از crawler (UTC).
    /// dbo.SnappShopProducts.InsertDateTimeUtc (datetime2, NOT NULL, default SYSUTCDATETIME())
    /// All new writes should use this property. DB default is SYSUTCDATETIME().
    /// </summary>
    [Required]
    public DateTime InsertDateTimeUtc { get; set; }
}
