using Crawler.Core;
using Crawler.Provider;
using Crawler.Providers;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using System.Runtime;
using System.Text.RegularExpressions;
//using Viravin.Calculator.Cache;

namespace Viravin.Calculator.Base
{
    public abstract class BaseClass
    {
        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
        {
            return this.GetType().FullName + "." + memberName + "()";
        }

        public long RoundPrice(decimal price, long nearest)
        {
            //return (long)(Math.Round(price / nearest) * nearest);
            return (long)(Math.Floor(price / nearest) * nearest);
        }

        public string ReverseString(string text)
        {
            return new string(text.Reverse().ToArray());
        }

        public string ReverseStringWithNumbers(string input)
        {
            // Use regex to find all numbers in the string
            var matches = Regex.Matches(input, @"\d+");
            string reversed = Regex.Replace(input, @"\d", ""); // Remove all numbers
            char[] reversedArray = reversed.ToCharArray();
            Array.Reverse(reversedArray);
            reversed = new string(reversedArray);

            // Insert the numbers back into their original positions
            foreach (Match match in matches)
            {
                reversed = reversed.Insert(match.Index, match.Value);
            }

            return reversed;
        }

        public Dictionary<Shop, (int linkIndex, int colorIndex, ShopCreator shopCreator)> ShopMappings(SettingsModel settings)
        {
            var columnIndex = settings.GoogleSheet.ColumnIndex;
            var shop = settings.Calculator;

            return new Dictionary<Shop, (int linkIndex, int colorIndex, ShopCreator shopCreator)>
                {
                    { Shop.SnappShop, (columnIndex.SnappShopLink, columnIndex.SnappShopColor, new ShopCreator<SnappShopProvider>() {IsActive = shop.SnappShop.IsActive, Options =  new CrawlerOptions {Delay = shop.SnappShop.TaskDelay, Method = shop.SnappShop.Method, RepeatCount = shop.SnappShop.NumberCrawlAttempts, ShowChrome = shop.SnappShop.ShowChrome, BatchSizeForRunTasks = shop.SnappShop.BatchSizeForRunTasks  } }) },
                    { Shop.Mobile140, (columnIndex.Mobile140Link, columnIndex.Mobile140Color, new ShopCreator<Mobile140Provider>() {IsActive = shop.Mobile140.IsActive, Options =  new CrawlerOptions {Delay = shop.Mobile140.TaskDelay, Method = shop.Mobile140.Method, RepeatCount = shop.Mobile140.NumberCrawlAttempts, ShowChrome = shop.Mobile140.ShowChrome, BatchSizeForRunTasks = shop.Mobile140.BatchSizeForRunTasks } }) },
                    { Shop.GooshiShop, (columnIndex.GooshiShopLink, columnIndex.GooshiShopColor, new ShopCreator<GooshiShopProvider>() {IsActive = shop.GooshiShop.IsActive, Options =  new CrawlerOptions {Delay = shop.GooshiShop.TaskDelay, Method = shop.GooshiShop.Method, RepeatCount = shop.GooshiShop.NumberCrawlAttempts, ShowChrome = shop.GooshiShop.ShowChrome, BatchSizeForRunTasks = shop.GooshiShop.BatchSizeForRunTasks } }) },
                    { Shop.Lipak, (columnIndex.LipakLink, columnIndex.LipakColor, new ShopCreator<LipakProvider>() {IsActive = shop.Lipak.IsActive, Options =  new CrawlerOptions {Delay = shop.Lipak.TaskDelay, Method = shop.Lipak.Method, RepeatCount = shop.Lipak.NumberCrawlAttempts, ShowChrome = shop.Lipak.ShowChrome, BatchSizeForRunTasks = shop.Lipak.BatchSizeForRunTasks } }) },
                    { Shop.TechnoLife, (columnIndex.TechnoLifeLink, columnIndex.TechnoLifeColor, new ShopCreator<TechnoLifeProvider>() {IsActive = shop.TechnoLife.IsActive, Options =  new CrawlerOptions {Delay = shop.TechnoLife.TaskDelay, Method = shop.TechnoLife.Method, RepeatCount = shop.TechnoLife.NumberCrawlAttempts, ShowChrome = shop.TechnoLife.ShowChrome, BatchSizeForRunTasks = shop.TechnoLife.BatchSizeForRunTasks } }) },
                    { Shop.HamrahTel, (columnIndex.HamrahTelLink, columnIndex.HamrahTelColor, new ShopCreator<HamrahTelProvider>() {IsActive = shop.HamrahTel.IsActive, Options =  new CrawlerOptions {Delay = shop.HamrahTel.TaskDelay, Method = shop.HamrahTel.Method, RepeatCount = shop.HamrahTel.NumberCrawlAttempts, ShowChrome = shop.HamrahTel.ShowChrome, BatchSizeForRunTasks = shop.HamrahTel.BatchSizeForRunTasks } }) },
                    { Shop.Farnaa, (columnIndex.FarnaaLink, columnIndex.FarnaaColor, new ShopCreator<FarnaaProvider>() {IsActive = shop.Farnaa.IsActive, Options =  new CrawlerOptions {Delay = shop.Farnaa.TaskDelay, Method = shop.Farnaa.Method, RepeatCount = shop.Farnaa.NumberCrawlAttempts, ShowChrome = shop.Farnaa.ShowChrome, BatchSizeForRunTasks = shop.Farnaa.BatchSizeForRunTasks } }) },
                    { Shop.Avaneed, (columnIndex.AvaneedLink, columnIndex.AvaneedColor, new ShopCreator<AvaneedProvider>() {IsActive = shop.Avaneed.IsActive, Options =  new CrawlerOptions {Delay = shop.Avaneed.TaskDelay, Method = shop.Avaneed.Method, RepeatCount = shop.Avaneed.NumberCrawlAttempts, ShowChrome = shop.Avaneed.ShowChrome, BatchSizeForRunTasks = shop.Avaneed.BatchSizeForRunTasks } }) },
                    { Shop.Barsam, (columnIndex.BarsamLink, columnIndex.BarsamColor, new ShopCreator<BarsamProvider>() {IsActive = shop.Barsam.IsActive, Options =  new CrawlerOptions {Delay = shop.Barsam.TaskDelay, Method = shop.Barsam.Method, RepeatCount = shop.Barsam.NumberCrawlAttempts, ShowChrome = shop.Barsam.ShowChrome, BatchSizeForRunTasks = shop.Barsam.BatchSizeForRunTasks } }) },
                    { Shop.Ctelecom, (columnIndex.CtelecomLink, columnIndex.CtelecomColor, new ShopCreator<CtelecomProvider>() {IsActive = shop.Ctelecom.IsActive, Options =  new CrawlerOptions {Delay = shop.Ctelecom.TaskDelay, Method = shop.Ctelecom.Method, RepeatCount = shop.Ctelecom.NumberCrawlAttempts, ShowChrome = shop.Ctelecom.ShowChrome, BatchSizeForRunTasks = shop.Ctelecom.BatchSizeForRunTasks } }) },
                    { Shop.GooshiOnline, (columnIndex.GooshiOnlineLink, columnIndex.GooshiOnlineColor, new ShopCreator<GooshiOnlineProvider>() {IsActive = shop.GooshiOnline.IsActive, Options =  new CrawlerOptions {Delay = shop.GooshiOnline.TaskDelay, Method = shop.GooshiOnline.Method, RepeatCount = shop.GooshiOnline.NumberCrawlAttempts, ShowChrome = shop.GooshiOnline.ShowChrome, BatchSizeForRunTasks = shop.GooshiOnline.BatchSizeForRunTasks } }) },
                    { Shop.Digikala, (columnIndex.DigikalaLink, columnIndex.DigikalaColor, new ShopCreator<DigikalaProvider>() {IsActive = shop.Digikala.IsActive, Options =  new CrawlerOptions {Delay = shop.Digikala.TaskDelay, Method = shop.Digikala.Method, RepeatCount = shop.Digikala.NumberCrawlAttempts, ShowChrome = shop.Digikala.ShowChrome, BatchSizeForRunTasks = shop.Digikala.BatchSizeForRunTasks } }) },
                    { Shop.GooshiPlaza, (columnIndex.GooshiPlazaLink, columnIndex.GooshiPlazaColor, new ShopCreator<GooshiPlazaProvider>() {IsActive = shop.GooshiPlaza.IsActive, Options =  new CrawlerOptions {Delay = shop.GooshiPlaza.TaskDelay, Method = shop.GooshiPlaza.Method, RepeatCount = shop.GooshiPlaza.NumberCrawlAttempts, ShowChrome = shop.GooshiPlaza.ShowChrome, BatchSizeForRunTasks = shop.GooshiPlaza.BatchSizeForRunTasks } }) },
                    { Shop.TellStar, (columnIndex.TellStarLink, columnIndex.TellStarColor, new ShopCreator<TellStarProvider>() {IsActive = shop.TellStar.IsActive, Options =  new CrawlerOptions {Delay = shop.TellStar.TaskDelay, Method = shop.TellStar.Method, RepeatCount = shop.TellStar.NumberCrawlAttempts, ShowChrome = shop.TellStar.ShowChrome, BatchSizeForRunTasks = shop.TellStar.BatchSizeForRunTasks } }) },
                    { Shop.HamrahSeeb, (columnIndex.HamrahSeebLink, columnIndex.HamrahSeebColor, new ShopCreator<HamrahSeebProvider>() {IsActive = shop.HamrahSeeb.IsActive, Options =  new CrawlerOptions {Delay = shop.HamrahSeeb.TaskDelay, Method = shop.HamrahSeeb.Method, RepeatCount = shop.HamrahSeeb.NumberCrawlAttempts, ShowChrome = shop.HamrahSeeb.ShowChrome, BatchSizeForRunTasks = shop.HamrahSeeb.BatchSizeForRunTasks } }) },
                };
        }
    }
}
