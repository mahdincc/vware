import argparse
import json
import re
import sys
import urllib.error
import urllib.request
from typing import List
from urllib.parse import parse_qsl, quote, urlencode, urlparse, urlsplit, urlunsplit

TEST_URL = (
    "https://tapsi.shop/product/1439973400851148801/"
    "%D8%B3%D8%A7%D8%B9%D8%AA-%D9%87%D9%88%D8%B4%D9%85%D9%86%D8%AF-%D9%85%D8%B4%DA%A9%DB%8C-"
    "%D9%85%DB%8C%D8%A8%D8%B1%D9%88-%D9%85%D8%AF%D9%84-Mibro-Lite-3"
    "?store_id=1435175362507452416&latin_name=HIT578679"
)


def log(msg: str) -> None:
    print(f"[fetch_product_info] {msg}", file=sys.stderr, flush=True)


def normalize_url(url: str) -> str:
    parts = urlsplit(url)
    encoded_path = quote(parts.path, safe="/")
    if parts.query:
        query_pairs = parse_qsl(parts.query, keep_blank_values=True)
        encoded_query = urlencode(query_pairs, doseq=True)
    else:
        encoded_query = ""
    return urlunsplit(
        (parts.scheme, parts.netloc, encoded_path, encoded_query, parts.fragment)
    )


def fetch_html(url: str) -> str:
    log(f"Fetching HTML via HTTP (original): {url}")
    normalized_url = normalize_url(url)
    log(f"Normalized URL for HTTP request: {normalized_url}")
    req = urllib.request.Request(
        normalized_url,
        headers={
            "User-Agent": "Mozilla/5.0 (compatible; VWare-TapsiScraper/1.0)"
        },
    )
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            charset = resp.headers.get_content_charset() or "utf-8"
            html = resp.read().decode(charset, errors="replace")
            return html
    except urllib.error.URLError as ex:
        log(f"Failed to fetch HTML: {ex}")
        raise


def extract_hsin_from_url(url: str) -> str:
    parsed = urlparse(url)
    match = re.search(r"/product/(\d+)", parsed.path)
    if match:
        return match.group(1)
    log("Could not extract HSIN from URL path; leaving hsin empty.")
    return ""


def clean_html_text(text: str) -> str:
    return (
        text.replace("&nbsp;", " ")
        .replace("&amp;", "&")
        .replace("&quot;", '"')
        .strip()
    )


def extract_product_name_from_html(html: str) -> str:
    match = re.search(r"<title[^>]*>(.*?)</title>", html, re.IGNORECASE | re.DOTALL)
    if not match:
        log("No <title> tag found; returning empty name.")
        return ""

    raw_title = clean_html_text(match.group(1))
    prefix = "قیمت و خرید"
    if raw_title.startswith(prefix):
        raw_title = raw_title[len(prefix):].strip()

    log(f"Extracted name from <title>: {raw_title}")
    return raw_title


def extract_color_variants_from_html(html: str) -> List[dict]:
    variants: List[dict] = []
    try:
        color_names = [
            "آبی آسمانی",
            "آبی تیره",
            "آبی روشن",
            "آبی سفید",
            "آبی یخی",
            "آبی",
            "ابي",
            "آبى",
            "نقره ای آبی",
            "نقرآبی",
            "بژ خیلی روشن",
            "بژ روشن",
            "بژ",
            "بنفش روشن",
            "بنفش-SP09",
            "بنفش",
            "یاسی",
            "خاکستری روشن",
            "خاکستری",
            "خاكستري",
            "خاکسنری",
            "زغالی",
            "طوسی",
            "زرد لیمویی",
            "زرد",
            "لیمویی متالیک",
            "لیمویی",
            "سبز تیره",
            "سبز روشن",
            "سبز زیتونی",
            "سبز نعنایی",
            "سبز",
            "سفید صدفی",
            "سفید طوسی",
            "سفید نقره ای",
            "سفید",
            "صدفی",
            "صورتی روشن",
            "صورتی",
            "برنز",
            "رزگلد",
            "مسی",
            "نقره ای",
            "نقره‌ای",
            "نقره اي",
            "نقره ايی",
            "استارلایت",
            "بدون رنگ",
            "زرشکی",
            "سرمه ای",
            "سرمه‌ای",
            "طلایی",
            "قرمز",
            "قهوه ای",
            "کرم",
            "نارنجی",
            "یخی",
            "مشکی",
            "سیاه",
        ]

        seen = set()
        for cname in color_names:
            if cname in html and cname not in seen:
                seen.add(cname)
                variants.append({"colorName": cname})
    except Exception as ex:
        log(f"Failed to extract color variants from HTML: {ex}")

    log(f"Found {len(variants)} color variants (HTML scan): {variants}")
    return variants


def extract_image_url_from_html(html: str) -> str:
    match = re.search(r'<img[^>]+src=["\']([^"\']+)["\']', html, re.IGNORECASE)
    if not match:
        log("No <img> src found for product image; leaving empty.")
        return ""
    image_url = match.group(1)
    log(f"Extracted image URL: {image_url}")
    return image_url


def run_scraper_for_url(url: str) -> dict:
    log(f"Fetching product info for URL: {url}")
    html = fetch_html(url)

    hsin = extract_hsin_from_url(url)
    name = extract_product_name_from_html(html)
    variants = extract_color_variants_from_html(html)
    image_url = extract_image_url_from_html(html)

    product_info = {
        "hsin": hsin,
        "storeId": None,
        "name": name,
        "priceText": "",
        "finalPrice": None,
        "originalPriceText": "",
        "originalPrice": None,
        "imageUrl": image_url,
        "url": url,
        "variants": variants,
    }

    log(
        f"Extracted HSIN={hsin}, name='{name}', variants={len(variants)}, imageUrl={'set' if image_url else 'empty'}"
    )

    return product_info


def report_test_result(scraped: dict) -> None:
    expected_hsin = "1439973400851148801"
    errors = []
    if scraped.get("hsin") != expected_hsin:
        errors.append(f"[TEST] hsin mismatch: {scraped.get('hsin')!r} != {expected_hsin!r}")
    if scraped.get("storeId") is not None:
        errors.append(f"[TEST] storeId should be None, got {scraped.get('storeId')!r}")
    if scraped.get("priceText"):
        errors.append(f"[TEST] priceText expected to be empty, got {scraped.get('priceText')!r}")
    if scraped.get("finalPrice") is not None:
        errors.append(f"[TEST] finalPrice expected to be None, got {scraped.get('finalPrice')!r}")

    if errors:
        print("[TEST] Mibro Lite 3 product scrape FAILED", file=sys.stderr)
        for error in errors:
            print(error, file=sys.stderr)
    else:
        print("[TEST] Mibro Lite 3 product scrape PASSED", file=sys.stderr)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Fetch product metadata from a public Tapsi Shop product page."
    )
    parser.add_argument("--url", help="Public Tapsi product URL (https://tapsi.shop/product/...)")
    parser.add_argument(
        "--test-tapsi-lite-3",
        action="store_true",
        help="Run the built-in regression test for the Mibro Lite 3 link.",
    )
    args = parser.parse_args()

    if args.test_tapsi_lite_3:
        scraped = run_scraper_for_url(TEST_URL)
        report_test_result(scraped)
        print(json.dumps(scraped, ensure_ascii=False))
        return

    if not args.url:
        parser.error("--url is required unless --test-tapsi-lite-3 is used.")

    scraped = run_scraper_for_url(args.url)
    print(json.dumps(scraped, ensure_ascii=False))


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass

    try:
        sys.stderr.reconfigure(encoding="utf-8")
    except Exception:
        pass

    main()
