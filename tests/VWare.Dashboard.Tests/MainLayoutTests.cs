using Bunit;
using Xunit;
using VWare.Dashboard.Shared;

namespace VWare.Dashboard.Tests
{
    public class MainLayoutTests : TestContext
    {
        [Fact]
        public void MainLayout_Renders_BrandText()
        {
            // Render the MainLayout component and assert the brand text is present
            var cut = RenderComponent<MainLayout>();
            cut.Markup.Contains("VWare Dashboard");
        }
    }
}