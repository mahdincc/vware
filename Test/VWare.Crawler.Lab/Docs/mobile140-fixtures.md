# Mobile140 Fixtures Inventory

## API Product/Preview captures
- `services-mobile140-com-client-Product-Preview status 200 in stock mobile product page.txt`
  - slug: `samsung-galaxy-a36-128gb-ram-8gb-5g-vietnam`
  - request body includes `types: [null, "zarinplus"]`
  - response JSON has variants with cash + zarinplus options
- `services-mobile140-com-client-Product-Preview status 200.txt`
  - slug: `samsung-galaxy-s25-ultra-512gb-ram-12gb-mobile-phone-5g-vietnam`
  - HTTP 200 response JSON
- `services-mobile140-com-client-Product-Preview in stock smartwatch product page.txt`
  - slug: `glorimi-gx-classic-fit-limited-edition-smart-watch`
  - HTTP 200 response JSON
- `services-mobile140-com-client-Product-Preview in stock handsfree product page.txt`
  - slug: `anker-soundcore-p40i-a3955-anc-wireless-headset`
  - HTTP 200 response JSON
- `services-mobile140-com-client-Product-Preview.txt`
  - OPTIONS preflight request/response (no JSON body)
- `services-mobile140-com-client-Product-Preview status 204.txt`
  - OPTIONS preflight response (HTTP 204)

## HTML product pages (contain `__NEXT_DATA__` -> `props.pageProps.pageData`)
- `تاچ ال سی دی سامسونگ M20 2019 (M205) - in stock mobile part product page.html`
  - url: `https://mobile140.com/product-single/samsung-m20-2019-m205-lcd-touch-screen-s-p-quality`
  - slug: `samsung-m20-2019-m205-lcd-touch-screen-s-p-quality`
  - in-stock; cash amount 759000
- `پاوربانک شیائومی مدل P16ZM Lite ظرفیت 10000 میلی_آمپر ساعت - in stock powerbank product page.html`
  - url: `https://mobile140.com/product-single/xiaomi-power-bank-p16zm-lite-10000mah`
  - slug: `xiaomi-power-bank-p16zm-lite-10000mah`
  - in-stock; cash amount 2109000 with rebate 611610 (net 1497390)
- `ساعت هوشمند گلوریمی مدل GX Classic Fit Limited Edition in stock smartwatch product page.html`
  - url: `https://mobile140.com/product-single/glorimi-gx-classic-fit-limited-edition-smart-watch`
  - slug: `glorimi-gx-classic-fit-limited-edition-smart-watch`
  - in-stock
- `گوشی موبایل سامسونگ مدل A17 ظرفیت 128 گیگابایت رم 6 گیگابایت - ویتنام - in stock mobile product page.html`
  - url: `https://mobile140.com/product-single/samsung-galaxy-a17-128gb-6gb-mobile-phone`
  - slug: `samsung-galaxy-a17-128gb-6gb-mobile-phone`
  - in-stock; 3 color variants (blue/grey/black)
- `گوشی موبایل سامسونگ مدل Galaxy A05 ظرفیت 128 گیگابایت رم 6 گیگابایت - out of stock mobile product page.html`
  - url: `https://mobile140.com/product-single/samsung-a05-128gb-6ram`
  - slug: `samsung-a05-128gb-6ram`
  - out-of-stock; cash option stock=`noStock`

## Other product HTML fixtures (out-of-stock examples)
- `پاوربانک گرین لاین مدل Ultra Compact ظرفیت 20000 میلی آمپر ساعت - out of stock powerbank product page.html`
- `آداپتور شارژر سامسونگ 45 وات مدل EP-T4510 - out of stock mobile charger adaptor.html`
- `ساعت هوشمند اپل سری 6 مدل Milanese Loop 44mm - mobile140 out of stock smartwatch product page.html`
- `هندزفری بلوتوث سامسونگ مدل Galaxy Buds 3 Pro - out of stock handsfree product page.html`
- `گوشی موبایل اپل مدل آیفون 17 پرو ظرفیت 1 ترابایت رم 12 گیگابایت - نان اکتیو _ پارت نامبر CH_A - out of stock apple iphone product page.html`

## Sample slugs
- `samsung-m20-2019-m205-lcd-touch-screen-s-p-quality`
- `xiaomi-power-bank-p16zm-lite-10000mah`
- `glorimi-gx-classic-fit-limited-edition-smart-watch`
- `samsung-galaxy-a17-128gb-6gb-mobile-phone`
- `samsung-a05-128gb-6ram`
- `samsung-galaxy-a36-128gb-ram-8gb-5g-vietnam`
- `samsung-galaxy-s25-ultra-512gb-ram-12gb-mobile-phone-5g-vietnam`
- `anker-soundcore-p40i-a3955-anc-wireless-headset`
