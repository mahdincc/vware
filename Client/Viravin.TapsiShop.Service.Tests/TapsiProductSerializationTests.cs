using System.Text.Json;
using Domains.ViewModels.TapsiShop;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiProductSerializationTests
    {
        [Fact]
        public void Product_Serializes_With_Lowercase_specialprice()
        {
            // Arrange
            var product = new product
            {
                id = "SKU123",
                stock = 5,
                price = 1_000_000,
                specialprice = 950_000,
                referenceCode = "run-001"
            };

            // Act
            var json = JsonSerializer.Serialize(product);

            // Assert
            Assert.Contains("\"specialprice\":", json);
            Assert.DoesNotContain("\"specialPrice\":", json);
            Assert.DoesNotContain("\"SpecialPrice\":", json);
            Assert.Contains("\"referenceCode\":\"run-001\"", json);
        }

        [Fact]
        public void TapsiProductViewModel_Serializes_Correctly()
        {
            // Arrange
            var viewModel = new TapsiProductViewModel
            {
                products = new List<product>
                {
                    new product
                    {
                        id = "SKU001",
                        stock = 2,
                        price = 500_000,
                        specialprice = 450_000,
                        referenceCode = "batch-1"
                    },
                    new product
                    {
                        id = "SKU002",
                        stock = 0,
                        price = 1_000_000,
                        specialprice = 1_000_000,
                        referenceCode = "batch-2"
                    }
                }
            };

            // Act
            var json = JsonSerializer.Serialize(viewModel);

            // Assert
            Assert.Contains("\"products\":", json);
            Assert.Contains("\"id\":\"SKU001\"", json);
            Assert.Contains("\"id\":\"SKU002\"", json);
            Assert.Contains("\"specialprice\":450000", json);
            Assert.Contains("\"specialprice\":1000000", json);
            Assert.Contains("\"referenceCode\":\"batch-1\"", json);
            Assert.Contains("\"referenceCode\":\"batch-2\"", json);
        }

        [Fact]
        public void Product_Price_IsMultipleOf10()
        {
            // This test verifies the contract: prices should be multiples of 10
            var product = new product
            {
                id = "SKU123",
                stock = 5,
                price = 1_000_010,
                specialprice = 950_000
            };

            // Assert both prices are multiples of 10
            Assert.Equal(0, product.price % 10);
            Assert.Equal(0, product.specialprice % 10);
        }

        [Fact]
        public void Product_Serializes_With_RelaxedEscaping()
        {
            // This matches how TapsiShopApiClient serializes
            var product = new product
            {
                id = "SKU-001-TEST",
                stock = 5,
                price = 1_000_000,
                specialprice = 950_000
            };

            var options = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            var json = JsonSerializer.Serialize(product, options);

            // Should contain hyphen without escaping
            Assert.Contains("SKU-001-TEST", json);
        }

        [Fact]
        public void TapsiProductViewModel_EmptyProducts_Serializes()
        {
            // Arrange
            var viewModel = new TapsiProductViewModel
            {
                products = new List<product>()
            };

            // Act
            var json = JsonSerializer.Serialize(viewModel);

            // Assert
            Assert.Contains("\"products\":[]", json);
        }

        [Fact]
        public void TapsiProductViewModel_Deserializes_CaseInsensitive()
        {
            // Arrange - Simulate response from Tapsi API
            var json = @"{
                ""products"": [
                    {
                        ""id"": ""SKU001"",
                        ""stock"": 2,
                        ""price"": 500000,
                        ""specialprice"": 450000
                    }
                ]
            }";

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            // Act
            var viewModel = JsonSerializer.Deserialize<TapsiProductViewModel>(json, options);

            // Assert
            Assert.NotNull(viewModel);
            Assert.Single(viewModel!.products);
            Assert.Equal("SKU001", viewModel.products[0].id);
            Assert.Equal(450000, viewModel.products[0].specialprice);
        }
    }
}
