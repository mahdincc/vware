using Crawler.Core;
using Crawler.Provider;
using Crawler.Providers;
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
            "https://lipak.com/product/samsung-tablet-galaxy-tab-a9-4g-sm-x115-4gb-64gb/"
        };
        #endregion

        #region TechnoLife
        private static List<string> urlsTechnoLife = new List<string>()
        {
            "https://www.technolife.ir/product-31023/گوشی-موبايل-سامسونگ-گلکسی-a55-5g-ظرفیت-256-گیگابایت-رم-8-گیگابایت---ویتنام"
        };
        #endregion

        #region HamrahTel
        private static List<string> urlsHamrahTel = new List<string>()
        {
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
            "https://farnaa.com/product/43146/mobile/samsung-galaxy-a16-4g-128gb-and-4gb-ram-mobile-phone"
        };
        #endregion

        #region Avaneed
        private static List<string> urlsAvaneed = new List<string>()
        {
            "https://avaneed.com/product/samsung-galaxy-a05s-128-4/",
            "https://avaneed.com/product/موبایل-سامسونگ-گلکسی-a05s-حافظه-64-4gb/"
        };
        #endregion

        #region Barsam
        private static List<string> urlsBarsam = new List<string>()
        {
            "https://barsamgd.com/product/samsung-galaxy-a25-5g-256-8gb/"
        };
        #endregion

        #region Ctelecom
        private static List<string> urlsCtelecom = new List<string>()
        {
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
            "https://gooshi.online/xiaomi-poco-x7-pro-5g-256gb-8gb-ram-dual-sim-mobile-phone"
        };
        #endregion

        #region Digikala
        private static List<string> urlsDigikala = new List<string>()
        {
            "https://www.digikala.com/product/dkp-13981188/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a25-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85/",
            "https://www.digikala.com/product/dkp-17464492/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8C%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a16-4g-%D8%AF%D9%88-%D8%B3%DB%8C%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8C%D8%AA-256-%DA%AF%DB%8C%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8A%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%DB%8C%D8%AA-%D9%88%DB%8C%D8%AA%D9%86%D8%A7%D9%85/",
            "https://www.digikala.com/product/dkp-16552106/%DA%AF%D9%88%D8%B4%DB%8C-%D9%85%D9%88%D8%A8%D8%A7%DB%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a06-%D8%AF%D9%88-%D8%B3%DB%8A%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8A%D8%AA-128-%DA%AF%DB%8A%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA-%D9%88-%D8%B1%D9%85-6-%DA%AF%DB%8A%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA/",
            "https://www.digikala.com/product/dkp-16132015/%DA%AF%D9%88%D8%B4%DB%8A-%D9%85%D9%88%D8%A8%D8%A7%D9%8A%D9%84-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%85%D8%AF%D9%84-galaxy-a35-%D8%AF%D9%88-%D8%B3%D9%8A%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8A%D8%AA-256-%DA%AF%DB%8A%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA-%D8%B1%D9%85-8-%DA%AF%DB%8A%DA%AF%D8%A7%D8%A8%D8%A7%DB%8A%D8%AA-%D8%A8%D9%87-%D9%87%D9%85%D8%B1%D8%A7%D9%87-%D8%B4%D8%A7%D8%B1%DA%98%D8%B1-25%D9%88%D8%A7%D8%AA-%D8%B3%D8%A7%D9%85%D8%B3%D9%88%D9%86%DA%AF-%D9%88%D9%8A%D8%AA%D9%86%D8%A7%D9%85/",
            "https://www.digikala.com/product/dkp-16552147/گوشی-موبایل-سامسونگ-مدل-galaxy-a06-دو-سیم-کارت-ظرفیت-128-گیگابایت-و-رم-4-گیگابایت/",
            "https://www.digikala.com/product/dkp-13981188/گوشی-موبایل-سامسونگ-مدل-galaxy-a25-دو-سیم-کارت-ظرفیت-256-گیگابایت-و-رم-8-گیگابایت-ویتنام/",
            "https://www.digikala.com/product/dkp-8123707/%DA%AF%D9%88%D8%B4%DB%8ی-%D9%85%D9%88%D8%A8%D8%A7%DB%8ی%D9%84-%D8%B4%DB%8ی%D8%A7%D8%A6%D9%88%D9%85%DB%8ی-%D9%85%D8%AF%D9%84-poco-x4-pro-5g-2201116pg-%D8%AF%D9%88-%D8%B3%DB%8ی%D9%85-%DA%A9%D8%A7%D8%B1%D8%AA-%D8%B8%D8%B1%D9%81%DB%8ی%D8%AA-256-%DA%AF%DB%8ی%DA%AF%D8%A7%D8%A8%D8%A7%DB%8C%D8%AA-%D9%88-%D8%B1%D9%85-8-%DA%AF%DB%8ی%DA%AF%D8%A7%D8%A8%D8%A7%DB%8ی%D8%AA/"
        };
        #endregion

        #region GooshiPlaza
        private static List<string> urlsGooshiPlaza = new List<string>()
        {
            "https://gooshiplaza.com/product/samsung-galaxy-tab-a9-4g-64gb-4gb-tablet/"
        };
        #endregion

        #region TellStar
        private static List<string> urlsTellStar = new List<string>()
        {
            "https://tellstar.ir/product/Apple-iPhone-16-Pro--512-8GB_گوشی-آیفون-16-پرو-حافظه512-گیگابایت-رم-8-گیگابایت-",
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
            "https://hamrahseeb.net/product/ایرپاد-بلوتوثی-نسل-3/"
        };
        #endregion

        #region PershiaMobile
        private static List<string> urlsPershiaMobile = new List<string>()
        {
            "https://pershiamobile.com/product/pm-2415/xiaomi",
            "https://pershiamobile.com/product/pm-2539/samsung"
        };
        #endregion

        #region SanaHamrah
        private static List<string> urlsSanaHamrah = new List<string>()
        {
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
            "https://www.kalamik.com/fa/product/گوشی-موبایل-سامسونگ-galaxy-a16-ظرفیت-128-گیگابایت-و-رم-6-گیگابایت-ویتنام"
        };
        #endregion

        public static Dictionary<Shop, (List<string> urls, ShopCreator creator)> ShopMappings()
        {
            return new Dictionary<Shop, (List<string> urls, ShopCreator creator)>
            {
                // ONLY ACTIVE SHOPS FOR NOW
                { Shop.SnappShop, (urlsSnappShop, new ShopCreator<SnappShopProvider>   { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.Api }}) },
                { Shop.TechnoLife,(urlsTechnoLife,new ShopCreator<TechnoLifeProvider> { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.HamrahTel, (urlsHamrahTel, new ShopCreator<HamrahTelProvider>  { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.Api }}) },
                { Shop.Farnaa,    (urlsFarnaa,    new ShopCreator<FarnaaProvider>     { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.Ctelecom,  (urlsCtelecom,  new ShopCreator<CtelecomProvider>   { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.Digikala,  (urlsDigikala,  new ShopCreator<DigikalaProvider>   { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.Api }}) },
                { Shop.Kalamik,   (urlsKalamik,   new ShopCreator<KalamikProvider>    { IsActive = true,  Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },

                // INACTIVE / BROKEN SHOPS (SKIPPED IN MAIN)
                { Shop.Mobile140,    (urlsMobile140,   new ShopCreator<Mobile140Provider>   { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.Selenium }}) },
                { Shop.GooshiShop,   (urlsGooshiShop,  new ShopCreator<GooshiShopProvider>  { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.Lipak,        (urlsLipak,       new ShopCreator<LipakProvider>       { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.Selenium }}) },
                { Shop.Avaneed,      (urlsAvaneed,     new ShopCreator<AvaneedProvider>     { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.Barsam,       (urlsBarsam,      new ShopCreator<BarsamProvider>      { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.GooshiOnline, (urlsGooshiOnline,new ShopCreator<GooshiOnlineProvider>
                    {
                        IsActive = false,
                        Options = new CrawlerOptions
                        {
                            Method = CrawlerMethod.Selenium,
                            ShowChrome = true
                        }
                    })
                },
                { Shop.GooshiPlaza,  (urlsGooshiPlaza, new ShopCreator<GooshiPlazaProvider> { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.TellStar,     (urlsTellStar,    new ShopCreator<TellStarProvider>    { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.HamrahSeeb,   (urlsHamrahSeeb,  new ShopCreator<HamrahSeebProvider>  { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.PershiaMobile,(urlsPershiaMobile,new ShopCreator<PershiaMobileProvider> { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
                { Shop.SanaHamrah,   (urlsSanaHamrah,  new ShopCreator<SanaHamrahProvider>  { IsActive = false, Options = new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack }}) },
            };
        }

        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            var mappings = ShopMappings();
            var workingShops = new List<Shop>();
            var noDataShops = new List<Shop>();
            var errorShops = new List<Shop>();

            var globalStopwatch = System.Diagnostics.Stopwatch.StartNew();
            int globalCount = 0;

            foreach (var kvp in mappings)
            {
                var shop = kvp.Key;
                var urls = kvp.Value.urls;
                var creator = kvp.Value.creator;

                if (!creator.IsActive)
                {
                    Console.WriteLine();
                    Console.WriteLine("============================================================");
                    Console.WriteLine($"SKIP (INACTIVE) => Shop: {shop}");
                    Console.WriteLine("============================================================");
                    continue;
                }

                Console.WriteLine();
                Console.WriteLine("============================================================");
                Console.WriteLine($"START TEST => Shop: {shop} | URLs: {urls.Count}");
                Console.WriteLine("============================================================");

                if (urls == null || urls.Count == 0)
                {
                    Console.WriteLine($"[{shop}] Skipped: no URLs configured.");
                    noDataShops.Add(shop);
                    continue;
                }

                var shopStopwatch = System.Diagnostics.Stopwatch.StartNew();
                int batchSize = 1;

                List<List<ProductShopViewModel>> list = new();
                bool hadError = false;

                for (int index = 0; index < urls.Count; index += batchSize)
                {
                    var linkBatchList = urls.Skip(index).Take(batchSize).ToList();
                    var tasks = new List<Task<List<ProductShopViewModel>>>();

                    foreach (var link in linkBatchList)
                    {
                        tasks.Add(creator.GetDataAsync(link));
                    }

                    try
                    {
                        List<ProductShopViewModel>[] result = await Task.WhenAll(tasks);
                        if (result.Length > 0)
                        {
                            list.AddRange(result);
                        }
                    }
                    catch (Exception ex)
                    {
                        hadError = true;
                        Console.WriteLine($"[ERROR] Shop: {shop} | Batch starting index {index} | {ex.Message}");
                        if (ex.InnerException != null)
                        {
                            Console.WriteLine($"[INNER] {ex.InnerException.Message}");
                        }
                    }
                }

                shopStopwatch.Stop();
                var du = shopStopwatch.Elapsed;

                Console.WriteLine();
                Console.WriteLine($"--- Results for {shop} ---");

                int cnt = 0;
                foreach (var items in list)
                {
                    if (items == null) continue;

                    cnt += items.Count;
                    foreach (var item in items)
                    {
                        var enName = item.EnName ?? "";
                        var colorRaw = item.Color ?? "";
                        var colorFixed = NormalizeColor(colorRaw);
                        Console.WriteLine($"{shop} | {enName} | {colorFixed} | {item.IsInBox} | {item.Price} | {item.PriceWithDiscount} | {item.PriceDiscountPercent}%");
                    }
                }

                globalCount += cnt;

                Console.WriteLine(" ");
                Console.WriteLine("-----------------------------------------------------------------------------");
                Console.WriteLine($"Shop: {shop} | Duration: {du} | Items Count: {cnt}");
                Console.WriteLine("-----------------------------------------------------------------------------");
                Console.WriteLine(" ");

                if (cnt > 0)
                {
                    workingShops.Add(shop);
                }
                else if (hadError)
                {
                    errorShops.Add(shop);
                }
                else
                {
                    noDataShops.Add(shop);
                }
            }

            globalStopwatch.Stop();
            var globalDu = globalStopwatch.Elapsed;

            Console.WriteLine();
            Console.WriteLine("############################################################");
            Console.WriteLine("GLOBAL SUMMARY");
            Console.WriteLine("############################################################");
            Console.WriteLine($"Total Duration: {globalDu}");
            Console.WriteLine($"Total Items (all shops): {globalCount}");
            Console.WriteLine();

            Console.WriteLine("Working shops (>=1 item):");
            if (workingShops.Count > 0)
            {
                foreach (var s in workingShops)
                    Console.WriteLine($" - {s}");
            }
            else
            {
                Console.WriteLine(" - NONE");
            }

            Console.WriteLine();
            Console.WriteLine("Shops with errors (exceptions, 0 item):");
            if (errorShops.Count > 0)
            {
                foreach (var s in errorShops)
                    Console.WriteLine($" - {s}");
            }
            else
            {
                Console.WriteLine(" - NONE");
            }

            Console.WriteLine();
            Console.WriteLine("Shops with no data (0 item, no exception or no URLs):");
            if (noDataShops.Count > 0)
            {
                foreach (var s in noDataShops)
                    Console.WriteLine($" - {s}");
            }
            else
            {
                Console.WriteLine(" - NONE");
            }

            Console.WriteLine();
            Console.WriteLine("Done! Press any key to exit.");
            Console.ReadKey();
        }

        private static Array GetTitle()
        {
            string input = @"V Ware	کد کالا آسان	نام کالا آسان	رنگ آسان (remove)	دسته بندی	برند	Status	Snappshop ID	checksum (remove)	Snappshop Product Code (remove)	Snappshop Name (remove)	Snappshop Edit Link (remove)	Snappshop Link	Color	Snappshop Guarantee	Tapsishop Status	Tapsi Shop HSIN (remove)	Tapsishop ID (remove)	Tapsishop Name (remove)	Mobile140 Status	Mobile140	color	Mobile140 Name	Gooshishop Status	Gooshi Shop	Color	Gooshishop Name	Torob Link	Lipak Status	Lipak Links	Lipak Color	Lipak Name	Farnaa Status	Farnaa Link	Farnaa Color	Technolife Status	Technolife Link	Technolife Color	Hamrahtel Status	Hamrahtel Link	Hamrahtel Color	Viravin	SKU	Avaneed Status	Avaneed Link	Avaneed Color	BarsamGD Status	Barsam GD Link	Barsam GD Color	CTelecom	Ctelecom Links	Ctelecom color	Gooshi Online Status	Gooshi Online Links	Gooshi Online Color	Gooshi Plaza	Gooshi Plaza Links	Gooshi Plaza Color	Pershiamobile Status	Pershia mobile Links	Pershia Mobile Color	Tellstar Status	Tellstar Links	Tellstar Color	Hamrahseeb Status	Hamrahseeb Links	Hamrahseeb Color	Kalamik Status	Kalamik Links	Kalamik Color	Digikala Status	Digikala Links	Digikala Color	plus.kasrapars.ir	Kasra Link	Kasra Color	sadraland.com	Sadraland Link	Sadraland Color	123kharid.com	123kharid Link	123kharid Color	afratelecom.com	akamdigi.com	banikan.com		cetiaco.com				dgtamin.com	digido.ir	farako.com	ferfere.com		hamechionline.ir	ithome.ir	jibistore.com	jijimoo.com	kalamik.com	kart.ir	karzintel.com	kazhol.com	maadshop.com	mobeel.ir	mobiletandis.ir	mobilex.ir	nazdikeh.com	nikoutel.com	persam.ir		pishrotel.com	rakiano.com	rastatel.ir	roztel.com	segalino.com	shata20.com	shop.tandisservice.ir	telecom.ir		yaranstore.ir	zitro.ir	zoodsood.com	alogoshi.com	atramart.com	avandmobile.com	darsoo.com	dgkade.com	dgland.com	ekalato.com	fikoshop.ir			itmall.ir	jananhamrah.com	kalaamad.com	kalaoma.com	kharidnab.com	meghdadit.com	mobilenab.com	sorinhamrah.ir	ttaria.com	vistahamrah.com	vitmob.com	vitrindigital.com	plazadigital.ir	samsungchi.com	barintech.com	dostell.com	hamrahrasam.com	rayansaba.com	pooyahamrah.com";

            string[] dataArray = input.Split('\t');
            return dataArray;
        }

        private static string NormalizeColor(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return input
                .Replace("گ", "ک")
                .Trim();
        }
    }
}
