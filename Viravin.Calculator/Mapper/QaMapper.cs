using Domains.Models.Calculator;

namespace Viravin.Calculator.Mapper
{
    public static class QaMapper
    {
        public static List<object> CreateHeader()
        {
            var objectList = new List<object>()
            {
                "SnappShop ID",
                "SnappShop Link",
                "SnappShop Name",
                "SnappShop Color",
                "SnappShop Express Price",
                "SnappShop Normal Price",
                "SnappShop Ex/Nl Price",
                "Mobile140 Link",
                "Mobile140 Price",
                "GooshiShop Link",
                "GooshiShop Price",
                "Lipak Link",
                "Lipak Price"
            };
            return objectList;
        }

        public static IList<IList<object>> MapToRangeData(List<QaExcelModel> items, bool withHeader = false)
        {
            var rangeData = new List<IList<object>>();
            if (withHeader)
            {
                rangeData.Add(CreateHeader());
            }
            foreach (QaExcelModel item in items)
            {
                var objectList = new List<object>()
                {
                    item.SnappShopID,
                    item.SnappShopLink,
                    item.SnappShopName,
                    item.SnappShopColor,
                    item.SnappShopExpressPrice,
                    item.SnappShopNormalPrice,
                    item.SnappShopExNlPrice,
                    item.Mobile140Link,
                    item.Mobile140Price,
                    item.GooshiShopLink,
                    item.GooshiShopPrice,
                    item.LipakLink,
                    item.LipakPrice
                };
                rangeData.Add(objectList);
            }

            return rangeData;
        }

        public static List<object> CreateWithCalculateHeader()
        {
            var objectList = new List<object>()
            {
                "SnappShop ID",
                "SnappShop Link",
                "SnappShop Name",
                "SnappShop Color",
                "SnappShop Express Price",
                "SnappShop Normal Price",
                "SnappShop Ex/Nl Price",
                "Best Purchase Price",
                "Best Purchase Link",
                "Viravin Express Price",
                "Viravin Express Min Price",
                "Viravin Express Benefit",
                "Viravin Normal Price",
                "Viravin Normal Min Price",
                "Viravin Normal Benefit",
                "Viravin Ex/Nl Price",
                "Viravin Ex/Nl Min Price",
                "Viravin Ex/Nl Benefit"
            };
            return objectList;
        }

        public static IList<IList<object>> MapToRangeDataWithCalculate(List<QaExcelModel> items, bool withHeader = false)
        {
            var rangeData = new List<IList<object>>();
            if (withHeader)
            {
                rangeData.Add(CreateWithCalculateHeader());
            }
            foreach (QaExcelModel item in items)
            {
                var objectList = new List<object>()
                {
                    item.SnappShopID,
                    item.SnappShopLink,
                    item.SnappShopName,
                    item.SnappShopColor,
                    item.SnappShopExpressPrice,
                    item.SnappShopNormalPrice,
                    item.SnappShopExNlPrice,
                    item.BestPurchaseLink,
                    item.BestPurchasePrice,
                    item.ViravinExpressPrice,
                    item.ViravinExpressMinPrice,
                    item.ViravinExpressBenefit,
                    item.ViravinNormalPrice,
                    item.ViravinNormalMinPrice,
                    item.ViravinNormalBenefit,
                    item.ViravinExNlPrice,
                    item.ViravinExNlMinPrice,
                    item.ViravinExNlBenefit
                };
                rangeData.Add(objectList);
            }

            return rangeData;
        }
    }
}
