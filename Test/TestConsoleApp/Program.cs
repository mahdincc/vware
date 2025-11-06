using Crawler.Core;
using Crawler.Creators;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using System.Text.RegularExpressions;

namespace TestConsoleApp
{
    public class Program
    {
        #region Mobile140
        private static List<string> urlsMobile140 = new List<string>()
            {
                "https://www.mobile140.com/fa/product/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84/13023-%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%A7%D9%BE%D9%84-%D9%85%D8%AF%D9%84-Iphone-13-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-4-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%86%D8%A7%D9%86-%D8%A7%DA%A9%D8%AA%DB%8C%D9%88-%7C-%D9%BE%D8%A7%D8%B1%D8%AA-%D9%86%D8%A7%D9%85%D8%A8%D8%B1-HN-A-%D8%AA%DA%A9-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA.html",
                "https://www.mobile140.com/fa/product/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84/1xcxc193-%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-Galaxy-A15-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-6-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85.html",
                "https://www.mobile140.com/fa/product/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84/6554-%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-Galaxy-S23-Ultra-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-12-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%7C-5G---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85.html"
            };
        #endregion

        #region SnappShop
        private static List<string> urlsSnappShop = new List<string>()
            {
                //"https://snappshop.ir/product/snp-5031396673434366434",
                //"https://snappshop.ir/product/snp-92036395",
                //"https://snappshop.ir/product/snp-1672486627",
                //"https://snappshop.ir/product/snp-503139667",
                //"https://snappshop.ir/product/snp-1972082104",
                //"https://snappshop.ir/product/snp-1454460930",
                //"https://snappshop.ir/product/snp-368520028",
                //"https://snappshop.ir/product/snp-1755035933",
                //"https://snappshop.ir/product/snp-451791052",
                //"https://snappshop.ir/product/snp-1746011470",
                //"https://snappshop.ir/product/snp-1173353111",
                //"https://snappshop.ir/product/snp-2105465185",
                //"https://snappshop.ir/product/snp-988520349",
                //"https://snappshop.ir/product/snp-201976360",
                //"https://snappshop.ir/product/snp-1138093365sds",
                //"https://snappshop.ir/product/snp-1138093365",
                //"https://snappshop.ir/product/snp-2139308648",
                //"https://snappshop.ir/product/snp-767406157",
                //"https://snappshop.ir/product/snp-1026294369",
                //"https://snappshop.ir/product/snp-1932302373",
                //"https://snappshop.ir/product/snp-64011675",
                //"https://snappshop.ir/product/snp-335238048",
                //"https://snappshop.ir/product/snp-1008594955",
                //"https://snappshop.ir/product/snp-617401709",
                //"https://snappshop.ir/product/snp-1676062921",
                //"https://snappshop.ir/product/snp-1241089781",
                //"https://snappshop.ir/product/snp-1629502156",
                //"https://snappshop.ir/product/snp-1118678053",
                //"https://snappshop.ir/product/snp-342933197",
                //"https://snappshop.ir/product/snp-1431117297",
                //"https://snappshop.ir/product/snp-1327041642",
                //"https://snappshop.ir/product/snp-903462880",
                //"https://snappshop.ir/product/snp-1944414142",
                //"https://snappshop.ir/product/snp-372174862",
                //"https://snappshop.ir/product/snp-219907743",
                //"https://snappshop.ir/product/snp-1263091429",
                //"https://snappshop.ir/product/snp-85163653",  //  non
                //"https://snappshop.ir/product/snp-19341894",
                //"https://snappshop.ir/product/snp-1263091429",
                //"https://snappshop.ir/product/snp-837089531",
                //"https://snappshop.ir/product/snp-1638809649",
                //"https://snappshop.ir/product/snp-49182616",
                //"https://snappshop.ir/product/snp-1267917979",
                //"https://snappshop.ir/product/snp-999633819",
                //"https://snappshop.ir/product/snp-49182616",
                //"https://snappshop.ir/product/snp-251533486",
                "https://snappshop.ir/product/snp-1148586738"
            };

        private static List<string> urlsSnappShop2 = new List<string>()
            {
                "https://snappshop.ir/product/snp-1148586738",
                "https://snappshop.ir/product/snp-1754223895"
            };
        #endregion

        #region GooshiShop
        private static List<string> urlsGooshiShop = new List<string>()
            {
                //"https://gooshishop.com/gsp-11sdsd751/xiaomi-poco-x6-256-12", //404
                //"https://gooshishop.com/gsp-10313/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D9%BE%D9%88%DA%A9%D9%88-f5-%D9%BE%D8%B1%D9%88-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-5g-xiaomi-poco-f5-pro-5g", // unavailable
                "https://gooshishop.com/gsp-11751/xiaomi-poco-x6-256-12",
                "https://gooshishop.com/gsp-11433/xiaomi-redmi-note-13-pro-plus-12gb-512gb",
                "https://gooshishop.com/gsp-10961/%DA%AF%D9%88%D8%B4%DB%8C-%D9%BE%D9%88%DA%A9%D9%88-c65-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-4g-%D8%AD%D8%A7%D9%81%D8%B8%D9%87-256-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-xiaomi-poco-c65-4g",
                "https://gooshishop.com/gsp-10496/%D9%87%D9%86%D8%AF%D8%B2%D9%81%D8%B1%DB%8C-%D8%A8%D9%84%D9%88%D8%AA%D9%88%D8%AB-%DA%A9%DB%8C%D9%88-%D8%B3%DB%8C-%D9%88%D8%A7%DB%8C-ailypods-%D9%85%D8%AF%D9%84-t20-qcy-ailypods-wireless-headphones",
                "https://gooshishop.com/gsp-1040s2/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%A7%D9%BE%D9%84-%D8%A2%DB%8C%D9%81%D9%88%D9%86-13-%D9%BE%D8%B1%D9%88-5g-apple-iphone-13-pro-5gsd",
                "https://gooshishop.com/gsp-10402/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%A7%D9%BE%D9%84-%D8%A2%DB%8C%D9%81%D9%88%D9%86-13-%D9%BE%D8%B1%D9%88-5g-apple-iphone-13-pro-5g",
                "https://gooshishop.com/gsp-12129/samsung-galaxy-a35-vietnam-128-8",
                "https://gooshishop.com/gsp-8868/%D8%B3%D8%A7%D8%B9%D8%AA-%D9%87%D9%88%D8%B4%D9%85%D9%86%D8%AF-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%DA%AF%D9%84%DA%A9%D8%B3%DB%8C-%D9%88%D8%A7%DA%86-5-samsung-galaxy-watch-5",
                "https://gooshishop.com/gsp-13315/%D9%87%D9%86%D8%AF%D8%B2%D9%81%D8%B1%DB%8C-%D8%A8%DB%8C%E2%80%8C-%D8%B3%DB%8C%D9%85-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-%D9%85%D8%AF%D9%84-redmi-buds-4-pro",
                "https://gooshishop.com/gsp-14342/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-%D8%B1%D8%AF%D9%85%DB%8C-%D9%85%D8%AF%D9%84-13-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA",
                "https://gooshishop.com/gsp-17214/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-%D9%85%D8%AF%D9%84-%D9%BE%D9%88%DA%A9%D9%88-c75-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA"
            };

        #endregion

        #region Lipak
        private static List<string> urlsLipak = new List<string>()
            {
                //"https://lipak.com/product/mobile-daria-bond-5g-8-2561/", // 404
                //"https://lipak.com/product/گوشی-موبایل-سامسونگ-مدل-galaxy-s21-fe-5g-دو-سیم-کارت/",
                //"https://lipak.com/product/asus-vivobook-s-15-oled-s5507qa-ma049w-snapdragon-xelite-x1e78100-32gb-1tssd-sahred/",
                //"https://lipak.com/product/mobile-samsung-s24-fe-5g-8-256-vietnam/", // multi color - multi warranty
                //"https://lipak.com/product/mobile-samsung-galaxy-a35-5g-8-256-vietnam/",
                //"https://lipak.com/product/mobile-xiaomi-poco-f6-pro-12-512/",
                //"https://lipak.com/product/xiaomi-smart-watch-mibro-lite-3/",
                //"https://lipak.com/product/mobile-xiaomi-14t-5g-12gb-256gb/",
                //"https://lipak.com/product/samsung-handsfree-galaxy-buds3-sm-r530/",
                "https://lipak.com/product/samsung-tablet-galaxy-tab-a9-4g-sm-x115-4gb-64gb/"
            };
        #endregion

        #region TechnoLife
        private static List<string> urlsTechnoLife = new List<string>()
            {
                //"https://www.technolife.ir/product-31712666/", // Redirect to firstpage
                //"https://www.technolife.ir/produasdadadct-31712/", // 404
                //"https://www.technolife.ir/product-66779/گوشی-موبایل-اپل-مدل-آیفون-15-pro-ظرفیت-512-گیگابایت-رم-8-گیگابایت", // Unavailable
                //"https://www.technolife.ir/product-57219/%D9%85%DA%86-%D8%A8%D9%86%D8%AF-%D9%87%D9%88%D8%B4%D9%85%D9%86%D8%AF-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-%D9%85%D8%AF%D9%84-mi-band-9---%DA%AF%D9%84%D9%88%D8%A8%D8%A7%D9%84",
                //"https://www.technolife.ir/product-31018/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a35-5g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85",
                //"https://www.technolife.ir/product-31712/گوشی-موبايل-سامسونگ-مدل-galaxy-a05-4g-ظرفیت-64-گیگابایت-رم-4-گیگابایت",
                //"https://www.technolife.ir/product-14997/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%DA%AF%D9%84%DA%A9%D8%B3%DB%8C-s23-ultra-5g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-12-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85",
                //"https://www.technolife.ir/product-11149/-%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a04e-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-64-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-3-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA",
                //"https://www.technolife.ir/product-29449/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a05-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-6-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA",
                //"https://www.technolife.ir/product-32171/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a05s-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-64-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-4-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85",
                //"https://www.technolife.ir/product-49733/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a05s-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-64-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-4-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%A8%D9%87-%D9%87%D9%85%D8%B1%D8%A7%D9%87-%D8%B4%D8%A7%D8%B1%DA%98%D8%B1-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-ep-ta800xweggb",
                //"https://www.technolife.ir/product-57991/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a06-4g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-64-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-4-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA",
                //"https://www.technolife.ir/product-31018/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a35-5g-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA---%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85?query_id=6693C1537BB49B41&position=1",
                "https://www.technolife.ir/product-31023/گوشی-موبايل-سامسونگ-گلکسی-a55-5g-ظرفیت-256-گیگابایت-رم-8-گیگابایت---ویتنام"
        };
        #endregion

        #region HamrahTel
        private static List<string> urlsHamrahTel = new List<string>()
            {
                //"https://hamrahtel.com/products/1001020967sdsd", // 404
                //"", // Unavailable
                "https://hamrahtel.com/products/1001020967",
                "https://hamrahtel.com/products/samsung-galaxy-a16-128gb-ram-4gb-vietnam",
                "https://hamrahtel.com/products/1001013099",
                "https://hamrahtel.com/products/1001012826",
                "https://hamrahtel.com/products/1001020960",
                "https://hamrahtel.com/products/1001017181",
                "https://hamrahtel.com/products/1001019706",
                "https://hamrahtel.com/products/redmi-14c-128gb-ram-6gb-indonesia",
                "https://hamrahtel.com/products/iphone-13-128gb-ch-non-active",
                "https://hamrahtel.com/products/1001020770",
                "https://hamrahtel.com/products/1001013106",
                "https://hamrahtel.com/products/galaxy-z-flip4-512gb-ram-8gb-vitenam-silicone-cover",
                "https://hamrahtel.com/products/1001010846",
                "https://hamrahtel.com/products/1001021979",
                "https://hamrahtel.com/products/hndzfry-blwtwthy-shyaewmy-mdl-redmi-buds-5-ba-garanty-18-mahh-shrkty",
                "https://hamrahtel.com/products/1001010154",
                "https://hamrahtel.com/products/samsung-galaxy-watch-ultra-47mm-smart-watch-with-18-months-corporate-warranty"
            };
        #endregion

        #region Farnaa
        private static List<string> urlsFarnaa = new List<string>()
            {
                //"https://farnaa.com/product/3198ss", // 404
                //"https://farnaa.com/product/32266/mobile/realme-11-4g-256gb-and-8gb-ram-mobile-phone", // Unavailable
                //"https://farnaa.com/product/31987/smart-watch/samsung-galaxy-watch6-classic-r960-47mm",
                //"https://farnaa.com/product/43237/mobile/samsung-galaxy-a16-4g-128gb-and-6gb-ram-mobile-phone",
                //"https://farnaa.com/product/42610/mobile/samsung-galaxy-a55-5g-128gb-and-8gb-ram-mobile-phone", // Multi Color
                //"https://farnaa.com/product/32513/tablet/samsung-galaxy-tab-a9-x115-4g-64gb-and-4gb-ram-tablet", // Takhfif
                "https://farnaa.com/product/43146/mobile/samsung-galaxy-a16-4g-128gb-and-4gb-ram-mobile-phone",
                //"https://farnaa.com/product/32470/mobile/samsung-galaxy-a15-4g-256gb-and-8gb-ram-mobile-phone"
            };
        #endregion

        #region Avaneed
        private static List<string> urlsAvaneed = new List<string>()
            {
                //"https://avaneed.com/product/samsung-galaxy-a16-5g-128-4eerer", // 404
                //"https://avaneed.com/product/samsung-galaxy-a16-5g-128-4/", // Unavailable
                //"https://avaneed.com/product/samsung-galaxy-a16-4g-128-4/",
                //"https://avaneed.com/product/samsung-galaxy-s24-fe-5g-256-8/",
                //"https://avaneed.com/product/samsung-galaxy-a55-256-8/", // Multi Color
                //"https://avaneed.com/product/printer-brother-dcp-l2540dw/",
                //"https://avaneed.com/product/%d9%85%d9%88%d8%a8%d8%a7%db%8c%d9%84-%d8%b3%d8%a7%d9%85%d8%b3%d9%88%d9%86%da%af-a16-4g-%d8%ad%d8%a7%d9%81%d8%b8%d9%87-256-8gb-%d9%88%db%8c%d8%aa%d9%86%d8%a7%d9%85/",
                //"https://avaneed.com/product/samsung-galaxy-s24-fe-5g-256-8/",
                "https://avaneed.com/product/samsung-galaxy-a05s-128-4/",
                "https://avaneed.com/product/موبایل-سامسونگ-گلکسی-a05s-حافظه-64-4gb/"
            };
        #endregion

        #region Barsam
        private static List<string> urlsBarsam = new List<string>()
            {
                //"https://barsamgd.com/product/samsung-gaalxy-a15-128-6gbsdssd", // 404
                //"https://barsamgd.com/product/realme-c67-4g-256-8gb/",// Unavailable
                //"https://barsamgd.com/product/samsung-gaalxy-a15-128-6gb/",
                //"https://barsamgd.com/product/anker-soundcore-r50i-bluetooth-earbuds/",
                //"https://barsamgd.com/product/samsung-galaxy-tab-a9-x115-64-4gb/", // Multi Color Discount
                //"https://barsamgd.com/product/samsung-galaxy-s21-fe-5g-256-8-gigabyte-mobile/",
                //"https://barsamgd.com/product/گوشی-سامسونگ-مدل-galaxy-a06-با-حافظه-128-و-رم-4-گیگاب/",
                "https://barsamgd.com/product/samsung-galaxy-a25-5g-256-8gb/"
            };
        #endregion

        #region Ctelecom
        private static List<string> urlsCtelecom = new List<string>()
            {
                //"https://shop.ctelecom.ir/dsadad",
                //"https://shop.ctelecom.ir/گوش32424ی-موبایل-سامسونگ-مدل-galaxy-a14-دو-سیم-کارت-ظرفیت-64-گیگابایت-و-رم-4-گیگابasdadaایت-2", // 404
                //"https://shop.ctelecom.ir/هدفون-بلوتوثی-اپل-مدل-airpods-4", // Unavailable
                "https://shop.ctelecom.ir/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a25-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-6-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85",
                "https://shop.ctelecom.ir/گوشی-موبایل-ناتینگ-مدل-phone-2a-دو-سیم-کارت-ظرفیت-256-گیگابایت-و-رم-12-گیگابایت",
                "https://shop.ctelecom.ir/گوشی-موبایل-سامسونگ-مدل-galaxy-a55-5g-دو-سیم-کارت-ظرفیت-256-گیگابایت-و-رم-8-گیگابایت-ویتنام",
                "https://shop.ctelecom.ir/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a05s-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-4-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%DA%86%DB%8C%D9%86",
                "https://shop.ctelecom.ir/گوشی-موبایل-سامسونگ-مدل-s24-fe-دو-سیم-کارت-ظرفیت-256-گیگابایت-و-رم-8-گیگابایت-ویتنام",
                "https://shop.ctelecom.ir/cmfphone1"
            };
        #endregion

        #region GooshiOnline
        private static List<string> urlsGooshiOnline = new List<string>()
            {
                //"https://gooshi.online/sdsds", // 404
                //"https://gooshi.online/jbl-wave-beam-wireless-earbuds", // Unavailable
                //"https://gooshi.online/anker-soundcore-liberty-4nc--bluetooth-headphones-2",
                //"https://gooshi.online/product-964-2-2",
                //"https://gooshi.online/xiaomi-poco-m5s-4g-256gb-8gb-ram-dual-sim-mobile-phones-2",
                //"https://gooshi.online/apple-watch-series-10-46mm",
                //"https://gooshi.online/apple-watch-series-9-45mm",
                "https://gooshi.online/samsung-galaxy-tab-a9-plus-5g-64gb-4gb-tablet"
            };
        #endregion

        #region Digikala
        private static List<string> urlsDigikala = new List<string>()
            {
                //"https://www.digikala.com/product/dk16132015/", // 404
                "https://www.digikala.com/product/dkp-13981188/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a25-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85/", // Unavailable
                "https://www.digikala.com/product/dkp-17464492/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a16-4g-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85/",
                "https://www.digikala.com/product/dkp-16552106/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a06-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-6-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA/",
                "https://www.digikala.com/product/dkp-16132015/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a35-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D8%A8%D9%87-%D9%87%D9%85%D8%B1%D8%A7%D9%87-%D8%B4%D8%A7%D8%B1%DA%98%D8%B1-25%D9%88%D8%A7%D8%AA-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85/",
                "https://www.digikala.com/product/dkp-16552147/گوشی-موبایل-سامسونگ-مدل-galaxy-a06-دو-سیم-کارت-ظرفیت-128-گیگابایت-و-رم-4-گیگابایت/ ",
                "https://www.digikala.com/product/dkp-13981188/گوشی-موبایل-سامسونگ-مدل-galaxy-a25-دو-سیم-کارت-ظرفیت-256-گیگابایت-و-رم-8-گیگابایت-ویتنام/",
                "https://www.digikala.com/product/dkp-8123707/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-%D9%85%D8%AF%D9%84-poco-x4-pro-5g-2201116pg-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA/"
            };
        #endregion

        #region GooshiPlaza
        private static List<string> urlsGooshiPlaza = new List<string>()
            {
                //"https://gooshiplaza.com/product/9-45mm/", // 404
                //"https://gooshiplaza.com/product/apple-watch-series-9-45mm/", // Unavailable
                //"https://gooshiplaza.com/product/samsung-galaxy-a55-5g-128gb-8gb/",
                //"https://gooshiplaza.com/product/samsung-galaxy-s24-fe-5g-256gb-8gb/",
                //"https://gooshiplaza.com/product/samsung-galaxy-s23-fe-256gb-8gb/",
                //"https://gooshiplaza.com/product/samsung-galaxy-a25-5g-128gb-6gb/",
                //"https://gooshiplaza.com/product/samsung-galaxy-s24-fe-5g-256gb-8gb/",
                //"https://gooshiplaza.com/product/xiaomi-redmi-note-13-4g-256gb-8gb/",
                "https://gooshiplaza.com/product/samsung-galaxy-tab-a9-4g-64gb-4gb-tablet/"
            };
        #endregion

        #region TellStar
        private static List<string> urlsTellStar = new List<string>()
            {
                //"https://tellstar.ir/product/Samsung-Galaxysdfsf", // 404
                "https://tellstar.ir/product/Apple-iPhone-16-Pro--512-8GB_گوشی-آیفون-16-پرو-حافظه512-گیگابایت-رم-8-گیگابایت-", // Unavailable
                "https://tellstar.ir/product/Samsung-Galaxy-S24-FE-256-8_گوشی-موبایل-سامنونگ-گلکسی-اس-بیت-و-چهار-اف-ای-حافظه-256-گیگابایت-رم-8--گیگابایت-",
                "https://tellstar.ir/product/Xiaomi-Redmi-Buds-6-Active_هدفون-شیائومی-ردمی-بادز-6-اکتیو",
                "https://tellstar.ir/product/apple-ipad-10-10-9-64gb-wifi-2022-تبلت-اپل-آیپد-10-10٫9-اینچ64-گیگیابای",
                "https://tellstar.ir/product/Samsung-Galaxy-S23-FE-256-8-GB-5G-VIT--گوشی-سامسونگ-گلکسی-اس-23-اف-ای-ویتنام--",
                "https://tellstar.ir/product/Samsung-Galaxy-A25--128-6--GB-5G--گوشی-سامسونگ-A25-حافظه-128گیگابایت--رم-6گیگابایت-فایو-جی"
            };
        #endregion

        #region HamrahSeeb
        private static List<string> urlsHamrahSeeb = new List<string>()
            {
                //"https://hamrahseeb.net/productd/", // 404
                //"https://hamrahseeb.net/product/گوشی-موبایل-اپل-مدل-ایفون-11/", // Unavailable
                //"https://hamrahseeb.net/product/ایرپاد-بلوتوثی-پرو-نسل-2/",
                //"https://hamrahseeb.net/product/samsung-galaxy-a15-capacity-256-ram-8/",
                //"https://hamrahseeb.net/product/galaxy-a16-5g-128-gb-ram-6/",
                //"https://hamrahseeb.net/product/airpods-4-wireless-hands-free/",
                "https://hamrahseeb.net/product/ایرپاد-بلوتوثی-نسل-3/"
            };
        #endregion

        #region PershiaMobile
        private static List<string> urlsPershiaMobile = new List<string>()
            {
                //"https://pershiamobile.com/product/pm-2630s/samsung", // 404
                //"https://pershiamobile.com/product/pm-2630/samsung", // Unavailable
                //"https://pershiamobile.com/product/pm-2403/xiaomi",
                //"https://pershiamobile.com/product/pm-2539/samsung",
                //"https://pershiamobile.com/product/pm-2385/samsung",
                //"https://pershiamobile.com/product/pm-2352/samsung",
                "https://pershiamobile.com/product/pm-2415/xiaomi",
                "https://pershiamobile.com/product/pm-2539/samsung",
                //"https://pershiamobile.com/product/pm-2633/samsung"
            };
        #endregion

        #region SanaHamrah
        private static List<string> urlsSanaHamrah = new List<string>()
            {
                //"https://www.sanahamrah.com/products-phone-samsung-a05-64-4sdsd", // 404
                //"https://www.sanahamrah.com/products-phone-samsung-a05-64-4", // Unavailable
                //"https://www.sanahamrah.com/شیائومی-poco-c75-حافظه-256-گیگ-رم-8-گیگ",
                "https://www.sanahamrah.com/products-phone-xiaomi-14c-256-8",
                "https://www.sanahamrah.com/products-phone-xiaomi-note-14-pro-5g-512-12",
                "https://www.sanahamrah.com/products-phone-xiaomi-note13-256-8",
                "https://www.sanahamrah.com/products-phone-xiaomi-note-13-512-8",
                "https://www.sanahamrah.com/products-phone-xiaomi-note-13-512-8",
                "https://www.sanahamrah.com/products-phone-xiaomi-note12s-256-8",
                "https://www.sanahamrah.com/products-phone-xiaomi-note13-pro-4g-512-12",
                "https://www.sanahamrah.com/products-phone-samsung-a05s-128-4",
                "https://www.sanahamrah.com/سامسونگ-گلکسی-a05s-حافظه-128-گیگ-رم-6-گیگ",
                "https://www.sanahamrah.com/products-phone-samsung-a05s-64-4",
                "https://www.sanahamrah.com/products-phone-samsung-a06-128-4",
                "https://www.sanahamrah.com/products-phone-samsung-a06-128-6",
                "https://www.sanahamrah.com/products-phone-samsung-a06-64-4"
            };
        #endregion

        #region Kalamik
        private static List<string> urlsKalamik = new List<string>()
            {
                //"https://www.kalamik.com/fa/product/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B4%DB%8C%D8%A7%D8%A6%D9%88%D9%85%DB%8C-poco-m6-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-128-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-6-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AAsdsdsds", // 404
                //"https://www.kalamik.com/fa/product/گوشی-موبایل-شیائومی-poco-m6-ظرفیت-128-گیگابایت-و-رم-6-گیگابایت", // Unavailable
                //"https://www.kalamik.com/fa/product/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%A7%D9%BE%D9%84-iphone-16-pro-max-za-a-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%86%D8%A7%D8%AA-%D8%A7%DA%A9%D8%AA%DB%8C%D9%88",
                "https://www.kalamik.com/fa/product/گوشی-موبایل-سامسونگ-galaxy-a16-ظرفیت-128-گیگابایت-و-رم-6-گیگابایت-ویتنام"
            };
        #endregion

        public static Dictionary<Shop, (List<string> urls, ShopCreator creator)> ShopMappings(Shop shop)
        {
            return new Dictionary<Shop, (List<string> urls, ShopCreator creator)>
            {
                { Shop.SnappShop, (urlsSnappShop, new SnappShopCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.Api}}) },
                { Shop.Mobile140, (urlsMobile140, new Mobile140Creator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.Selenium}}) },
                { Shop.GooshiShop, (urlsGooshiShop, new GooshiShopCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Lipak, (urlsLipak, new LipakCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.Selenium}}) },
                { Shop.TechnoLife, (urlsTechnoLife, new TechnoLifeCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.HamrahTel, (urlsHamrahTel, new HamrahTelCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.Api}}) },
                { Shop.Farnaa, (urlsFarnaa, new FarnaaCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Avaneed, (urlsAvaneed, new AvaneedCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Barsam, (urlsBarsam, new BarsamCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Ctelecom, (urlsCtelecom, new CtelecomCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.GooshiOnline, (urlsGooshiOnline, new GooshiOnlineCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Digikala, (urlsDigikala, new DigikalaCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.Api}}) },
                { Shop.GooshiPlaza, (urlsGooshiPlaza, new GooshiPlazaCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.TellStar, (urlsTellStar, new TellStarCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.HamrahSeeb, (urlsHamrahSeeb, new HamrahSeebCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.PershiaMobile, (urlsPershiaMobile, new PershiaMobileCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.SanaHamrah, (urlsSanaHamrah, new SanaHamrahCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
                { Shop.Kalamik, (urlsKalamik, new KalamikCreator{IsActive = true, Options = new CrawlerOptions{Method = CrawlerMethod.HtmlAgilityPack}}) },
            };
        }

        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Shop shop = Shop.Avaneed;

            ShopMappings(shop).TryGetValue(shop, out var mapping);
            List<string> urls = mapping.urls;
            ShopCreator creator = mapping.creator;

            DateTime start = DateTime.Now;
            int batchSize = 1;

            //var s = await creator.GetDataAsync(urls[0]);

            List<List<ProductShopViewModel>> list = new();
            for (int index = 0; index < urls.Count; index += batchSize)
            {
                var linkBatchList = urls.Skip(index).Take(batchSize).ToList();
                var tasks = new List<Task<List<ProductShopViewModel>>>();
                foreach (var link in linkBatchList)
                {
                    tasks.Add(Task.Run(() => creator.GetDataAsync(link)));
                }
                List<ProductShopViewModel>[] result = await Task.WhenAll(tasks);
                if (result.Count() > 0)
                {
                    list.AddRange(result);
                }
            }
            DateTime end = DateTime.Now;
            var du = end - start;
            
            Console.WriteLine();

            int cnt = 0;
            foreach (var items in list)
            {
                cnt += items.Count;
                foreach (var item in items)
                {
                    Console.WriteLine($"{item.EnName} | {ReverseStringWithNumbers(item.Color.Replace("گ", "ک"))} | {item.IsInBox} | {item.Price} | {item.PriceWithDiscount} | {item.PriceDiscountPercent}%");
                }
            }

            Console.WriteLine(" ");
            Console.WriteLine("-----------------------------------------------------------------------------");
            Console.WriteLine(" ");
            Console.WriteLine("Duration: " + du);
            Console.WriteLine($"Count = {cnt}");
            Console.WriteLine();
            Console.WriteLine("Done!");
            Console.ReadKey();
        }

        private static Array GetTitle()
        {
            string input = @"V Ware	کد کالا آسان	نام کالا آسان	رنگ آسان (remove)	دسته بندی	برند	Status	Snappshop ID	checksum (remove)	Snappshop Product Code (remove)	Snappshop Name (remove)	Snappshop Edit Link (remove)	Snappshop Link	Color	Snappshop Guarantee	Tapsishop Status	Tapsi Shop HSIN (remove)	Tapsishop ID (remove)	Tapsishop Name (remove)	Mobile140 Status	Mobile140	color	Mobile140 Name	Gooshishop Status	Gooshi Shop	Color	Gooshishop Name	Torob Link	Lipak Status	Lipak Links	Lipak Color	Lipak Name	Farnaa Status	Farnaa Link	Farnaa Color	Technolife Status	Technolife Link	Technolife Color	Hamrahtel Status	Hamrahtel Link	Hamrahtel Color	Viravin	SKU	Avaneed Status	Avaneed Link	Avaneed Color	BarsamGD Status	Barsam GD Link	Barsam GD Color	CTelecom	Ctelecom Links	Ctelecom color	Gooshi Online Status	Gooshi Online Links	Gooshi Online Color	Gooshi Plaza	Gooshi Plaza Links	Gooshi Plaza Color	Pershiamobile Status	Pershia mobile Links	Pershia Mobile Color	Tellstar Status	Tellstar Links	Tellstar Color	Hamrahseeb Status	Hamrahseeb Links	Hamrahseeb Color	Kalamik Status	Kalamik Links	Kalamik Color	Digikala Status	Digikala Links	Digikala Color	plus.kasrapars.ir	Kasra Link	Kasra Color	sadraland.com	Sadraland Link	Sadraland Color	123kharid.com	123kharid Link	123kharid Color	afratelecom.com	akamdigi.com	banikan.com		cetiaco.com				dgtamin.com	digido.ir	farako.com	ferfere.com		hamechionline.ir	ithome.ir	jibistore.com	jijimoo.com	kalamik.com	kart.ir	karzintel.com	kazhol.com	maadshop.com	mobeel.ir	mobiletandis.ir	mobilex.ir	nazdikeh.com	nikoutel.com	persam.ir		pishrotel.com	rakiano.com	rastatel.ir	roztel.com	segalino.com	shata20.com	shop.tandisservice.ir	telecom.ir		yaranstore.ir	zitro.ir	zoodsood.com	alogoshi.com	atramart.com	avandmobile.com	darsoo.com	dgkade.com	dgland.com	ekalato.com	fikoshop.ir			itmall.ir	jananhamrah.com	kalaamad.com	kalaoma.com	kharidnab.com	meghdadit.com	mobilenab.com	sorinhamrah.ir	ttaria.com	vistahamrah.com	vitmob.com	vitrindigital.com	plazadigital.ir	samsungchi.com	barintech.com	dostell.com	hamrahrasam.com	rayansaba.com	pooyahamrah.com";

            // Split the string using '\t' as the delimiter
            string[] dataArray = input.Split('\t');

            return dataArray;

        }

        private static string ReverseStringWithNumbers(string input)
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
    }
}