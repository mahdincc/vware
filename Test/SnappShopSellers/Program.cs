using SnappShopSellers.Infrastructure;
using SnappShopSellers.Model;

namespace SnappShopSellers
{
    public class Program
    {
        #region Links
        private static List<string> urls = new List<string>()
            {
                "https://snappshop.ir/seller/02BoX4",
                "https://snappshop.ir/seller/02nbPA",
                "https://snappshop.ir/seller/02rzQZ",
                "https://snappshop.ir/seller/097pjZ",
                "https://snappshop.ir/seller/097wpy",
                "https://snappshop.ir/seller/09eoMy",
                "https://snappshop.ir/seller/09jvvq",
                "https://snappshop.ir/seller/09xdjZ",
                "https://snappshop.ir/seller/0KE3lL",
                "https://snappshop.ir/seller/0KEWJQ",
                "https://snappshop.ir/seller/0KZL85",
                "https://snappshop.ir/seller/0M19ej",
                "https://snappshop.ir/seller/0M5LJQ",
                "https://snappshop.ir/seller/0MpORy",
                "https://snappshop.ir/seller/0Mpnpn",
                "https://snappshop.ir/seller/0MykBL",
                "https://snappshop.ir/seller/0QW2Bo",
                "https://snappshop.ir/seller/0Qwrr7",
                "https://snappshop.ir/seller/0V2LjZ",
                "https://snappshop.ir/seller/0VJv7X",
                "https://snappshop.ir/seller/0VWAnq",
                "https://snappshop.ir/seller/0Vnxl6",
                "https://snappshop.ir/seller/0W6nyg",
                "https://snappshop.ir/seller/0W9Nzy",
                "https://snappshop.ir/seller/0WO7vO",
                "https://snappshop.ir/seller/0WVbjY",
                "https://snappshop.ir/seller/0X3anP",
                "https://snappshop.ir/seller/0X5OOP",
                "https://snappshop.ir/seller/0XYMVA",
                "https://snappshop.ir/seller/0XZ8X7",
                "https://snappshop.ir/seller/0XeGVO",
                "https://snappshop.ir/seller/0XeMYP",
                "https://snappshop.ir/seller/0XmAlq",
                "https://snappshop.ir/seller/0XmYbq",
                "https://snappshop.ir/seller/0a63Zq",
                "https://snappshop.ir/seller/0aYkyJ",
                "https://snappshop.ir/seller/0ad78L",
                "https://snappshop.ir/seller/0ad7nO",
                "https://snappshop.ir/seller/0adQ7e",
                "https://snappshop.ir/seller/0adQbe",
                "https://snappshop.ir/seller/0al22W",
                "https://snappshop.ir/seller/0dEy2L",
                "https://snappshop.ir/seller/0dyBby",
                "https://snappshop.ir/seller/0dyzJn",
                "https://snappshop.ir/seller/0kKa8N",
                "https://snappshop.ir/seller/0kz75E",
                "https://snappshop.ir/seller/0kz7W1",
                "https://snappshop.ir/seller/0rNrkp",
                "https://snappshop.ir/seller/0rRmPl",
                "https://snappshop.ir/seller/0rRrae",
                "https://snappshop.ir/seller/0rZ1je",
                "https://snappshop.ir/seller/0rxP3z",
                "https://snappshop.ir/seller/D17xyk",
                "https://snappshop.ir/seller/D1Wa7n",
                "https://snappshop.ir/seller/D1nPGW",
                "https://snappshop.ir/seller/D5796V",
                "https://snappshop.ir/seller/D5PZRM",
                "https://snappshop.ir/seller/D5RKV5",
                "https://snappshop.ir/seller/D5RQnk",
                "https://snappshop.ir/seller/DB136d",
                "https://snappshop.ir/seller/DBAB8q",
                "https://snappshop.ir/seller/DBJ5N9",
                "https://snappshop.ir/seller/DBXo1y",
                "https://snappshop.ir/seller/DBZNMZ",
                "https://snappshop.ir/seller/DBmEm8",
                "https://snappshop.ir/seller/DL38AL",
                "https://snappshop.ir/seller/DL79rL",
                "https://snappshop.ir/seller/DL7EPL",
                "https://snappshop.ir/seller/DLR5YP",
                "https://snappshop.ir/seller/DLwnOP",
                "https://snappshop.ir/seller/DYJX9v",
                "https://snappshop.ir/seller/Db3pBb",
                "https://snappshop.ir/seller/Db3ybY",
                "https://snappshop.ir/seller/DbGwJg",
                "https://snappshop.ir/seller/DbYK3O",
                "https://snappshop.ir/seller/Dbk746",
                "https://snappshop.ir/seller/DbkwMb",
                "https://snappshop.ir/seller/Dja6Xy",
                "https://snappshop.ir/seller/DjanGX",
                "https://snappshop.ir/seller/Do3Kpd",
                "https://snappshop.ir/seller/Do8aeg",
                "https://snappshop.ir/seller/DoL6w7",
                "https://snappshop.ir/seller/DoW8Ka",
                "https://snappshop.ir/seller/DolYJd",
                "https://snappshop.ir/seller/Dxk8mp",
                "https://snappshop.ir/seller/DxlMbQ",
                "https://snappshop.ir/seller/Dz9GVP",
                "https://snappshop.ir/seller/DzAXOM",
                "https://snappshop.ir/seller/DzM45M",
                "https://snappshop.ir/seller/DzMrVQ",
                "https://snappshop.ir/seller/DzYRww",
                "https://snappshop.ir/seller/DzYeN4",
                "https://snappshop.ir/seller/g3BA12",
                "https://snappshop.ir/seller/g3BK4d",
                "https://snappshop.ir/seller/g3YWXQ",
                "https://snappshop.ir/seller/g832JQ",
                "https://snappshop.ir/seller/g87Azv",
                "https://snappshop.ir/seller/gAdyry",
                "https://snappshop.ir/seller/gG5KV6",
                "https://snappshop.ir/seller/gGbee2",
                "https://snappshop.ir/seller/gGoYOE",
                "https://snappshop.ir/seller/gN17ye",
                "https://snappshop.ir/seller/gN1dYL",
                "https://snappshop.ir/seller/gNZnMg",
                "https://snappshop.ir/seller/gNe9dr",
                "https://snappshop.ir/seller/gNkoMK",
                "https://snappshop.ir/seller/gRW4aV",
                "https://snappshop.ir/seller/gRp28G",
                "https://snappshop.ir/seller/gRp5wW",
                "https://snappshop.ir/seller/geBk11",
                "https://snappshop.ir/seller/geEpaZ",
                "https://snappshop.ir/seller/gee2ZM",
                "https://snappshop.ir/seller/gm8z18",
                "https://snappshop.ir/seller/gmOApL",
                "https://snappshop.ir/seller/gmOb39",
                "https://snappshop.ir/seller/gmObNx",
                "https://snappshop.ir/seller/gmVOaE",
                "https://snappshop.ir/seller/gp9Pd1",
                "https://snappshop.ir/seller/gpA9kb",
                "https://snappshop.ir/seller/gpLmGG",
                "https://snappshop.ir/seller/gpLmkG",
                "https://snappshop.ir/seller/gpLwQl",
                "https://snappshop.ir/seller/gv6OYB",
                "https://snappshop.ir/seller/gvlVvp",
                "https://snappshop.ir/seller/gvo5lB",
                "https://snappshop.ir/seller/gw4b17",
                "https://snappshop.ir/seller/gw9ZbB",
                "https://snappshop.ir/seller/gwEQe7",
                "https://snappshop.ir/seller/gwl2kP",
                "https://snappshop.ir/seller/gyKojo",
                "https://snappshop.ir/seller/gymVXb",
                "https://snappshop.ir/seller/lgwvrD",
                "https://snappshop.ir/seller/q6NOpe",
                "https://snappshop.ir/seller/q6NkXj",
                "https://snappshop.ir/seller/q6VV4z",
                "https://snappshop.ir/seller/q6xaEj",
                "https://snappshop.ir/seller/q75ZnO",
                "https://snappshop.ir/seller/q7Vy4w",
                "https://snappshop.ir/seller/q7Zvk6",
                "https://snappshop.ir/seller/qEKl6B",
                "https://snappshop.ir/seller/qENdj2",
                "https://snappshop.ir/seller/qJ1X7Z",
                "https://snappshop.ir/seller/qJ5VYn",
                "https://snappshop.ir/seller/qJ7W1y",
                "https://snappshop.ir/seller/qJOmQo",
                "https://snappshop.ir/seller/qJOpjy",
                "https://snappshop.ir/seller/qJeAJZ",
                "https://snappshop.ir/seller/qJo5GX",
                "https://snappshop.ir/seller/qJwJoD",
                "https://snappshop.ir/seller/qO3ZNq",
                "https://snappshop.ir/seller/qOXWlK",
                "https://snappshop.ir/seller/qOa1bp",
                "https://snappshop.ir/seller/qOe786",
                "https://snappshop.ir/seller/qOeKjp",
                "https://snappshop.ir/seller/qOewA1",
                "https://snappshop.ir/seller/qPLEPX",
                "https://snappshop.ir/seller/qPQ7nQ",
                "https://snappshop.ir/seller/qPQmMw",
                "https://snappshop.ir/seller/qPk9L3",
                "https://snappshop.ir/seller/qPn7VX",
                "https://snappshop.ir/seller/qPo2Aw",
                "https://snappshop.ir/seller/qPwle6",
                "https://snappshop.ir/seller/qPyRGw",
                "https://snappshop.ir/seller/qZ5B5o",
                "https://snappshop.ir/seller/qZBjdd",
                "https://snappshop.ir/seller/qlP7PJ",
                "https://snappshop.ir/seller/qlXzeB",
                "https://snappshop.ir/seller/qnRe69",
                "https://snappshop.ir/seller/qnRm2R",
                "https://snappshop.ir/seller/qnZemy",
                "https://snappshop.ir/seller/qnjRbq",
                "https://snappshop.ir/seller/qnkKQy",
                "https://snappshop.ir/seller/x0Q8Lg",

            };
        #endregion

        public static async Task Main(string[] args)
        {
            DateTime start = DateTime.Now;
            Console.WriteLine("Start Process...");

            CrawlerOptions option = new()
            {
                BatchSizeForRunTasks = 10,
            };

            Provider provider = new Provider();

            List<SellerInfo> list = new();
            for (int index = 0; index < urls.Count; index += option.BatchSizeForRunTasks)
            {
                var linkBatchList = urls.Skip(index).Take(option.BatchSizeForRunTasks).ToList();
                var tasks = new List<Task<SellerInfo>>();
                foreach (var link in linkBatchList)
                {
                    tasks.Add(Task.Run(() => provider.GetDataAsync(link, option)));
                }
                SellerInfo[] result = await Task.WhenAll(tasks);
                if (result.Count() > 0)
                {
                    list.AddRange(result);
                }
            }

            if (list.Count > 0) 
            {
                await new Excel().GenerateExcelWithFormatAsync(list, "SnappShopSellerList", "D:\\ViravinExcels\\");
            }

            DateTime end = DateTime.Now;
            var du = end - start;

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine("Duration: " + du);
            Console.WriteLine("Done!");
            Console.ReadKey();
        }
    }
}
