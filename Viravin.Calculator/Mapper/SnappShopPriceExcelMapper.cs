using Domains.Models.Calculator;

namespace Viravin.Calculator.Mapper
{
    public static class SnappShopPriceExcelMapper
    {
        public static List<SnappShopExcelModel> MapFromRangeData(IList<IList<object>> values)
        {
            var items = new List<SnappShopExcelModel>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    if (value != null)
                    {
                        SnappShopExcelModel item = new()
                        {
                            Id = (value[0] != null) ? value[0].ToString() : "",
                            ProductTitle = (value[1] != null) ? value[1].ToString() : "",
                            SellerCode = (value[2] != null) ? value[2].ToString() : "",
                            ProductCode = (value[3] != null) ? int.Parse(value[3].ToString()) : 0,
                            Active = (value[4] != null) ? int.Parse(value[4].ToString()) : 0,
                            DeliveryPeriodToWarehouseDay = (value[5] != null) ? int.Parse(value[5].ToString()) : 0,
                            PossibilityExpressDelivery = (value[6] != null) ? int.Parse(value[6].ToString()) : 0,
                            Price = (value[7] != null) ? long.Parse(value[7].ToString()) : 0,
                            LowestPrice = (value[8] != null) ? long.Parse(value[8].ToString()) : null,
                            StoreInventory = (value[9] != null) ? int.Parse(value[9].ToString()) : 0,
                            WarehouseStock = (value[10] != null) ? int.Parse(value[10].ToString()) : 0,
                            HasDiscount = (value[11] != null) ? int.Parse(value[11].ToString()) : 0,
                            PriceAfterDiscount = (value[12] != null) ? long.Parse(value[12].ToString()) : 0,
                            AvailableOnDiscount = (value[13] != null) ? int.Parse(value[13].ToString()) : 0,
                            DiscountStartDate = (value[14] != null) ? value[14].ToString() : "",
                            DiscountStartTime = (value[15] != null) ? value[15].ToString() : "",
                            DiscountEndDate = (value[16] != null) ? value[16].ToString() : "",
                            DiscountEndTime = (value[17] != null) ? value[17].ToString() : "",
                            Checksum = (value[18] != null) ? value[18].ToString() : ""
                        };
                        items.Add(item);
                    }
                }
            }
            return items;
        }

        public static IList<IList<object>> MapToRangeData(List<SnappShopExcelModel> items, bool withHeader = false)
        {
            var rangeData = new List<IList<object>>();
            if (withHeader) 
            {
                rangeData.Add(CreateHeader());
            }
            foreach (SnappShopExcelModel item in items)
            {
                var objectList = new List<object>()
                {
                    item.Id,
                    item.Category,
                    item.ProductTitle,
                    item.SellerCode,
                    item.ProductCode,
                    item.Active,
                    item.DeliveryPeriodToWarehouseDay,
                    item.PossibilityExpressDelivery,
                    item.Price,
                    item.LowestPrice != null ? item.LowestPrice : "",
                    item.StoreInventory,
                    item.WarehouseStock,
                    item.HasDiscount,
                    item.PriceAfterDiscount,
                    item.AvailableOnDiscount,
                    item.DiscountStartDate,
                    item.DiscountStartTime,
                    item.DiscountEndDate,
                    item.DiscountEndTime,
                    item.Checksum
                    //item.SnappShopLink,
                    //item.Mobile140Link,
                    //item.GooshiShopLink
                };
                rangeData.Add(objectList);
            }

            return rangeData;
        }

        public static List<object> CreateHeader()
        {
            var objectList = new List<object>()
            {
                "ID",
                "دسته بندی",
                "عنوان کالا",
                "کد فروشنده",
                "کد محصول",
                "فعال",
                "بازه ارسال به انبار (روز)",
                "امکان ارسال اکسپرس",
                "قیمت به تومان",
                "کمترین قیمت",
                "موجودی فروشگاه",
                "موجودی انبار",
                "تخفیف دارد",
                "قیمت بعد از تخفیف به تومان",
                "موجود در تخفیف",
                "تاریخ شروع تخفیف",
                "زمان شروع تخفیف",
                "تاریخ پایان تخفیف",
                "زمان پایان تخفیف",
                "checksum"
                //"SnappShopLink",
                //"Mobile140Link",
                //"GooshiShopLink"
            };
            return objectList;
        }
    }
}
