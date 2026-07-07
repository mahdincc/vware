using System.Collections.Generic;

namespace Crawler.Models.Zitro
{
    public class ZitroProductRow
    {
        public ZitroProductRow()
        {
            SourceJson = string.Empty;
        }

        public string? VWareId { get; set; }
        public string? ZitroProductId { get; set; }
        public string? ZitroProductCode { get; set; }
        public string? ZitroSlug { get; set; }
        public string? ZitroCategoryId { get; set; }
        public string? ZitroCategoryName { get; set; }
        public string? ZitroCategorySlug { get; set; }
        public string? ZitroBrandId { get; set; }
        public string? ZitroBrandName { get; set; }
        public string? ZitroBrandSlug { get; set; }
        public string? ProductUrl { get; set; }
        public string? TitleFa { get; set; }
        public string? ShortDescriptionFa { get; set; }
        public string? DescriptionRaw { get; set; }
        public string? MainImageUrl { get; set; }
        public string? GalleryImagesJson { get; set; }
        public string? AttributesRawJson { get; set; }
        public string? FeaturePackJson { get; set; }
        public string? VariantId { get; set; }
        public string? VariantCode { get; set; }
        public string? ColorName { get; set; }
        public string? ColorValue { get; set; }
        public string? WarrantyTitle { get; set; }
        public long? BasePrice { get; set; }
        public long? DiscountPrice { get; set; }
        public long? PromotionPrice { get; set; }
        public long? FinalPrice { get; set; }
        public long? InsuranceBasePrice { get; set; }
        public long? InsurancePrice { get; set; }
        public long? MinBuy { get; set; }
        public long? MaxBuy { get; set; }
        public int? Stock { get; set; }
        public bool? HasSaleAbility { get; set; }
        public bool? IsActive { get; set; }
        public string? PromotionFrom { get; set; }
        public string? PromotionTo { get; set; }
        public string? Status { get; set; }
        public string? CrawledAt { get; set; }
        public string? SourceJson { get; set; }
        public string? VWareZitroStatus { get; set; }
        public string? AutoCrawlingPriority { get; set; }
        public string? DeliveryCost { get; set; }
        public string? DeliveryTime { get; set; }
        public string? Accuracy { get; set; }
        public string? CrawlingMethod { get; set; }
        public string? ErrorFlag { get; set; }
        public string? Notes { get; set; }

        public void PreserveManualFields(IList<object> existingRow)
        {
            VWareId = GetCellValue(existingRow, 0, VWareId);
            ShortDescriptionFa = GetCellValue(existingRow, 12, ShortDescriptionFa);
            DescriptionRaw = GetCellValue(existingRow, 13, DescriptionRaw);
            VWareZitroStatus = GetCellValue(existingRow, 39, VWareZitroStatus);
            AutoCrawlingPriority = GetCellValue(existingRow, 40, AutoCrawlingPriority);
            DeliveryCost = GetCellValue(existingRow, 41, DeliveryCost);
            DeliveryTime = GetCellValue(existingRow, 42, DeliveryTime);
            Accuracy = GetCellValue(existingRow, 43, Accuracy);
            CrawlingMethod = GetCellValue(existingRow, 44, CrawlingMethod);
            Notes = GetCellValue(existingRow, 46, Notes);
        }

        public IList<object> ToRowValues()
        {
            return new List<object>
            {
                VWareId ?? string.Empty,                               // 1.  VWare ID (MANUAL)
                ZitroProductId ?? string.Empty,                        // 2.  Zitro Product Id
                ZitroProductCode ?? string.Empty,                      // 3.  Zitro Product Code
                ZitroSlug ?? string.Empty,                             // 4.  Zitro Slug
                ZitroCategoryId ?? string.Empty,                       // 5.  Zitro Category Id
                ZitroCategoryName ?? string.Empty,                     // 6.  Zitro Category Name
                ZitroCategorySlug ?? string.Empty,                     // 7.  Zitro Category Slug
                ZitroBrandId ?? string.Empty,                          // 8.  Zitro Brand Id
                ZitroBrandName ?? string.Empty,                        // 9.  Zitro Brand Name
                ZitroBrandSlug ?? string.Empty,                        // 10. Zitro Brand Slug
                ProductUrl ?? string.Empty,                            // 11. Zitro Product URL
                TitleFa ?? string.Empty,                               // 12. Zitro Title FA
                ShortDescriptionFa ?? string.Empty,                    // 13. Short Description FA
                DescriptionRaw ?? string.Empty,                        // 14. Description Raw
                MainImageUrl ?? string.Empty,                          // 15. Zitro Main Image Url
                GalleryImagesJson ?? string.Empty,                     // 16. Gallery Images Json
                AttributesRawJson ?? string.Empty,                     // 17. Zitro Attributes Raw (JSON)
                FeaturePackJson ?? string.Empty,                       // 18. Zitro Feature Pack (JSON)
                VariantId ?? string.Empty,                             // 19. Variant Id
                VariantCode ?? string.Empty,                           // 20. Variant Code
                ColorName ?? string.Empty,                             // 21. Color Name
                ColorValue ?? string.Empty,                            // 22. Color Value
                WarrantyTitle ?? string.Empty,                         // 23. Warranty Title
                (object?)BasePrice ?? string.Empty,                    // 24. Base Price
                (object?)DiscountPrice ?? string.Empty,                // 25. Discount Price
                (object?)PromotionPrice ?? string.Empty,               // 26. Promotion Price
                (object?)FinalPrice ?? string.Empty,                   // 27. Final Price
                (object?)InsuranceBasePrice ?? string.Empty,           // 28. Insurance Base Price
                (object?)InsurancePrice ?? string.Empty,               // 29. Insurance Price
                (object?)MinBuy ?? string.Empty,                       // 30. Min Buy
                (object?)MaxBuy ?? string.Empty,                       // 31. Max Buy
                (object?)Stock ?? string.Empty,                        // 32. Stock
                (object?)HasSaleAbility ?? string.Empty,               // 33. Has Sale Ability
                (object?)IsActive ?? string.Empty,                     // 34. Is Active
                PromotionFrom ?? string.Empty,                         // 35. Promotion From
                PromotionTo ?? string.Empty,                           // 36. Promotion To
                Status ?? string.Empty,                                // 37. Status
                CrawledAt ?? string.Empty,                             // 38. Crawled At
                SourceJson ?? string.Empty,                            // 39. Source Json
                VWareZitroStatus ?? string.Empty,                      // 40. VWareZitro Status (MANUAL)
                AutoCrawlingPriority ?? string.Empty,                  // 41. AutoCrawling Priority (MANUAL)
                DeliveryCost ?? string.Empty,                          // 42. Zitro Delivery Cost (MANUAL)
                DeliveryTime ?? string.Empty,                          // 43. Zitro Delivery Time (MANUAL)
                Accuracy ?? string.Empty,                              // 44. Zitro Accuracy (MANUAL)
                CrawlingMethod ?? string.Empty,                        // 45. Crawling Method (MANUAL)
                ErrorFlag ?? string.Empty,                             // 46. Error Flag
                Notes ?? string.Empty                                  // 47. Notes (MANUAL)
            };
        }

        private static string? GetCellValue(IList<object> row, int index, string? currentValue)
        {
            if (row == null || row.Count <= index)
            {
                return currentValue;
            }

            var value = row[index]?.ToString();
            return string.IsNullOrWhiteSpace(value) ? currentValue : value;
        }
    }
}
