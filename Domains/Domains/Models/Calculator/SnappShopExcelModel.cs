using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace Domains.Models.Calculator
{
    public class SnappShopExcelModel
    {
        // ID
        public string Id { get; set; }

        // دسته بندی
        public string Category { get; set; }

        // عنوان کالا
        public string ProductTitle { get; set; }

        // کد فروشنده
        [DefaultValue("")]
        public string SellerCode { get; set; }

        // کد محصول
        public int ProductCode { get; set; }

        // فعال
        [DefaultValue(1)]
        public int Active { get; set; }

        // بازه ارسال به انبار (روز)
        public int DeliveryPeriodToWarehouseDay { get; set; }

        // امکان ارسال اکسپرس
        public int PossibilityExpressDelivery { get; set; }

        // قیمت به تومان
        public long Price { get; set; }

        // کمترین قیمت
        [DefaultValue(null)]
        public long? LowestPrice { get; set; }

        // موجودی فروشگاه
        public int StoreInventory { get; set; }

        // موجودی انبار
        [DefaultValue(0)]
        public int WarehouseStock { get; set; }

        // تخفیف دارد
        [DefaultValue(1)]
        public int HasDiscount { get; set; }

        // قیمت بعد از تخفیف به تومان
        public long PriceAfterDiscount { get; set; }

        // موجود در تخفیف
        public int AvailableOnDiscount { get; set; }

        // تاریخ شروع تخفیف
        public string DiscountStartDate { get; set; }

        // زمان شروع تخفیف
        public string DiscountStartTime { get; set; }

        // تاریخ پایان تخفیف
        public string DiscountEndDate { get; set; }

        // زمان پایان تخفیف
        public string DiscountEndTime { get; set; }

        // checksum
        public string Checksum { get; set; }

        //public string SnappShopLink { get; set; }
        //public string Mobile140Link { get; set; }
        //public string GooshiShopLink { get; set; }
    }
}
