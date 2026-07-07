using SnappshopLinkFiller.Services;
using VWare.SnappShop.Client;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests.SnappshopLinkFiller
{
    public class ResolversTests
    {
        [Fact]
        public void ResolveCategory_Handsfree_ReturnsHandsfree()
        {
            var result = CategoryResolver.Resolve("هندزفری بلوتوث");

            Assert.Equal("Handsfree", result);
        }

        [Fact]
        public void ResolveBrand_Xiaomi_ReturnsXiaomi()
        {
            var result = BrandResolver.Resolve("گوشی شیائومی مدل Redmi");

            Assert.Equal("Xiaomi", result);
        }

        [Fact]
        public void ResolveGuarantee_Contains18_Returns18()
        {
            var result = GuaranteeResolver.Resolve("گارانتی 18 ماهه");

            Assert.Equal("18", result);
        }

        [Fact]
        public void ResolveGuarantee_NoMatch_ReturnsAuthenticity()
        {
            var result = GuaranteeResolver.Resolve("بدون گارانتی");

            Assert.Equal("اصالت", result);
        }

        [Fact]
        public void ResolveGuaranteeMonths_WarrantyTitleContainsMonths_ReturnsMonths()
        {
            var result = GuaranteeResolver.ResolveMonths("گارانتی ۱۸ ماهه شرکتی", "fallback");

            Assert.Equal("18", result);
        }

        [Fact]
        public void ResolveGuaranteeMonths_NoMonths_ReturnsEmpty()
        {
            var result = GuaranteeResolver.ResolveMonths("بدون گارانتی", null);

            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void ResolveColor_AttributePreferred_ReturnsAttributeValue()
        {
            var attributes = new List<VendorProductVariationAttribute>
            {
                new()
                {
                    AttributeTitle = "رنگ",
                    ValueTitle = "مشکی"
                }
            };

            var result = ColorResolver.Resolve("سفید", attributes);

            Assert.Equal("مشکی", result);
        }

        [Fact]
        public void ResolveColor_NameFallback_ReturnsMatchedColor()
        {
            var result = ColorResolver.Resolve("سبز", null);

            Assert.Equal("سبز", result);
        }
    }
}
