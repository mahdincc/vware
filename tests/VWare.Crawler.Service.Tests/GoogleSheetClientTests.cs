using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VWare.Crawler.Service.Infrastructure;
using Xunit;

namespace VWare.Crawler.Service.Tests
{
    public class GoogleSheetClientTests
    {
        [Theory]
        [InlineData("Robot - Data Model", "A:ZZ", "Robot - Data Model!A:ZZ")]
        [InlineData("Robot - Data Model", "Robot - Data Model!B:C", "Robot - Data Model!B:C")]
        public void NormalizeRange_ReturnsExpectedFormat(string sheet, string range, string expected)
        {
            var result = GoogleSheetClient.NormalizeRange(sheet, range);
            Assert.Equal(expected, result);
        }
    }
}
