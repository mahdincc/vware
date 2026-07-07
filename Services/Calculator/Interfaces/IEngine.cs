using Domains.Enums;
using Domains.Models.Calculator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Calculator.Interfaces
{
    public interface IEngine
    {
        public EnginePriceModel? CalculateSnappShopPrice(
            Dictionary<Shop, PriceModel?>? priceDataList,
            SettingsModel settings,
            ExtraPriceModel? extraPrice = null,
            CategoryPricingProfile? categoryProfile = null,
            decimal? buyPriceOverride = null);
    }
}
