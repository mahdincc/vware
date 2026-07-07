using Domains.ViewModels.TapsiShop;
using Viravin.TapsiShop.Service.Core;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiUpdateResponseParserTests
    {
        [Fact]
        public void Parse_Returns_Items_With_Status_And_Messages()
        {
            var model = new TapsiResultViewModel
            {
                Success = true,
                Data = new DataResult
                {
                    Status = true,
                    Data = new List<ItemResult>
                    {
                        new ItemResult
                        {
                            Id = "SKU001",
                            Status = true,
                            Messages = new List<object>(),
                            CurrentOriginalPrice = 1_000_000,
                            CurrentFinalPrice = 950_000,
                            CurrentOnHandQuantity = 3,
                            ReferenceCode = "ref-1"
                        },
                        new ItemResult
                        {
                            Sku = "SKU002",
                            Status = false,
                            Messages = new List<object> { "Invalid price", "  " },
                            CurrentOriginalPrice = 2_000_000,
                            CurrentFinalPrice = 1_800_000,
                            CurrentOnHandQuantity = 0,
                            ReferenceCode = "ref-2"
                        }
                    }
                }
            };

            var parsed = TapsiUpdateResponseParser.Parse(model);

            Assert.True(parsed.Success);
            Assert.True(parsed.DataStatus);
            Assert.Equal(2, parsed.Items.Count);

            var okItem = parsed.Items[0];
            Assert.True(okItem.Status);
            Assert.Equal("SKU001", okItem.Id);
            Assert.Equal("ref-1", okItem.ReferenceCode);

            var failItem = parsed.Items[1];
            Assert.False(failItem.Status);
            Assert.Equal("SKU002", failItem.Sku);
            Assert.Contains("Invalid price", failItem.Messages);
            Assert.Single(failItem.Messages);
        }

        [Fact]
        public void Parse_Handles_Null_Model()
        {
            var parsed = TapsiUpdateResponseParser.Parse(null);
            Assert.False(parsed.Success);
            Assert.Null(parsed.DataStatus);
            Assert.Empty(parsed.Items);
        }
    }
}
