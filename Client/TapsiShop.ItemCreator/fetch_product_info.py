import argparse
import json
import os
import re
import sys
from typing import Optional, Tuple
from urllib.parse import parse_qs, urlparse

from selenium import webdriver
from selenium.webdriver.chrome.options import Options
from selenium.webdriver.common.by import By
from selenium.webdriver.support import expected_conditions as EC
from selenium.webdriver.support.ui import WebDriverWait

COOKIE_FILE = "vendor_session_cookies.json"
BASE_URL = "https://tapsi.shop"
TEST_URL = (
    "https://tapsi.shop/product/1439973400851148801/"
    "%D8%B3%D8%A7%D8%B9%D8%AA-%D9%87%D9%88%D8%B4%D9%85%D9%86%D8%AF-%D9%85%D8%B4%DA%A9%DB%8C-"
    "%D9%85%DB%8C%D8%A8%D8%B1%D9%88-%D9%85%D8%AF%D9%84-Mibro-Lite-3"
    "?store_id=1435175362507452416&latin_name=HIT578679"
)

NAME_SELECTORS = [
    "h1[data-testid='product-title']",
    "h1[class*='ProductTitle']",
    "h1[class*='title']",
    "h1",
    "[data-testid='product-title']",
]

PRICE_SELECTORS = [
    "[data-testid='product-price']",
    "div[class*='ProductPrice'] span",
    "div[class*='Price'] span",
    "span[class*='price']",
    "div[class*='tradePrice'] span",
]

IMAGE_SELECTORS = [
    "img[data-testid='product-image']",
    "div[class*='gallery'] img",
    "div[class*='ProductMedia'] img",
    "img[class*='ProductImage']",
    "img[src*='/product/']",
]

PERSIAN_DIGITS = "۰۱۲۳۴۵۶۷۸۹"
ARABIC_DIGITS = "٠١٢٣٤٥٦٧٨٩"
DIGIT_TRANSLATION = {
    **{ord(ch): str(i) for i, ch in enumerate(PERSIAN_DIGITS)},
    **{ord(ch): str(i) for i, ch in enumerate(ARABIC_DIGITS)},
    ord("،"): ",",
    ord("٬"): ",",
}


def log(msg: str) -> None:
    print(f"[fetch_product_info] {msg}", file=sys.stderr, flush=True)


def normalize_price_text(text: str) -> str:
    if not text:
        return ""
    translated = text.translate(DIGIT_TRANSLATION)
    cleaned = re.sub(r"[^\d,]", "", translated)
    cleaned = re.sub(r",{2,}", ",", cleaned)
    return cleaned.strip(", ")


def parse_price_to_int(text: str) -> Optional[int]:
    digits_only = re.sub(r"[^\d]", "", text or "")
    if not digits_only:
        return None
    try:
        return int(digits_only)
    except ValueError:
        return None


def load_cookies(driver) -> bool:
    if not os.path.exists(COOKIE_FILE):
        log(f"Cookie file not found: {COOKIE_FILE}")
        return False

    log(f"Loading cookies from {COOKIE_FILE} ...")
    with open(COOKIE_FILE, "r", encoding="utf-8") as f:
        cookies = json.load(f)

    driver.get(BASE_URL)
    try:
        WebDriverWait(driver, 10).until(EC.presence_of_element_located((By.CSS_SELECTOR, "body")))
    except Exception:
        log("Timed out waiting for base page while loading cookies.")

    for c in cookies:
        cookie = {
            "name": c.get("name"),
            "value": c.get("value"),
        }
        if "domain" in c:
            cookie["domain"] = c["domain"]
        if "path" in c:
            cookie["path"] = c["path"]
        if "expiry" in c:
            cookie["expiry"] = c["expiry"]
        try:
            driver.add_cookie(cookie)
        except Exception as ex:
            log(f"Failed to add cookie {cookie.get('name')}: {ex}")

    log("Cookies loaded into browser.")
    return True


def extract_from_url(url: str) -> Tuple[Optional[str], Optional[str]]:
    hsin = None
    store_id = None
    try:
        parsed = urlparse(url)
        parts = [part for part in parsed.path.split("/") if part]
        if len(parts) >= 2 and parts[0] == "product":
            hsin = parts[1]
        query = parse_qs(parsed.query)
        if "store_id" in query and query["store_id"]:
            store_id = query["store_id"][0]
    except Exception as ex:
        log(f"Failed to parse URL for HSIN/store_id: {ex}")

    return hsin, store_id


def create_driver(headless: bool) -> webdriver.Chrome:
    chrome_options = Options()
    if headless:
        chrome_options.add_argument("--headless=new")
    chrome_options.add_argument("--incognito")
    chrome_options.add_argument("--disable-gpu")
    chrome_options.add_argument("--no-sandbox")
    chrome_options.add_argument("--disable-dev-shm-usage")
    chrome_options.add_argument("--start-maximized")
    return webdriver.Chrome(options=chrome_options)


def extract_product_name(driver, wait: WebDriverWait) -> str:
    for selector in NAME_SELECTORS:
        try:
            element = wait.until(EC.presence_of_element_located((By.CSS_SELECTOR, selector)))
            text = (element.text or "").strip()
            if text:
                return text
        except Exception:
            continue
    title = (driver.title or "").strip()
    if title:
        left = title.split("|", 1)[0].strip()
        prefix = "قیمت و خرید"
        if left.startswith(prefix):
            left = left[len(prefix) :].strip()
        if left:
            log(f"Falling back to title-based name: {left}")
            return left

    log("Failed to extract product name with selectors and title fallback.")
    return ""

def extract_product_price(driver, wait: WebDriverWait) -> Tuple[str, Optional[int]]:
    for selector in PRICE_SELECTORS:
        try:
            element = wait.until(EC.presence_of_element_located((By.CSS_SELECTOR, selector)))
            raw = element.text.strip()
            if not raw:
                continue
            normalized = normalize_price_text(raw)
            final_price = parse_price_to_int(normalized)
            return normalized, final_price
        except Exception:
            continue

    log("Failed to extract product price with configured selectors.")
    return "", None


def extract_product_image(driver) -> str:
    for selector in IMAGE_SELECTORS:
        try:
            img_el = driver.find_element(By.CSS_SELECTOR, selector)
            src = (img_el.get_attribute("src") or "").strip()
            if src:
                return src
        except Exception:
            continue
    log("Failed to extract product image with configured selectors.")
    return ""


def run_scraper_for_url(url: str, headless: bool = False) -> dict:
    log(f"Fetching product info for URL: {url}")
    driver = create_driver(headless)

    try:
        if not load_cookies(driver):
            log("Session invalid or cookies missing. Please run tapsi_shop_login.py first.")
            return {"error": "SESSION_MISSING"}

        log("Opening product page...")
        driver.get(url)
        wait = WebDriverWait(driver, 25)
        wait.until(EC.presence_of_element_located((By.CSS_SELECTOR, "body")))

        current_url = driver.current_url
        if "login" in current_url or "auth" in current_url:
            log("Redirected to login page. Session appears invalid.")
            return {"error": "SESSION_INVALID"}

        name = extract_product_name(driver, wait)
        price_text, final_price = extract_product_price(driver, wait)
        image_url = extract_product_image(driver)
        hsin, store_id = extract_from_url(url)

        product_info = {
            "hsin": hsin,
            "storeId": store_id,
            "name": name,
            "priceText": price_text,
            "finalPrice": final_price,
            "imageUrl": image_url,
            "url": url,
        }

        log(
            f"Extracted HSIN={hsin}, storeId={store_id}, name='{name}', finalPrice={final_price}, priceText='{price_text}'"
        )
        return product_info
    finally:
        driver.quit()
        log("Chrome closed.")


def report_test_result(scraped: dict) -> None:
    expected = {
        "hsin": "1439973400851148801",
        "storeId": "1435175362507452416",
        "name": "ساعت هوشمند میبرو مدل Mibro Lite 3 مشکی",
        "priceText": "4,500,000",
        "finalPrice": 4500000,
    }

    errors = []
    for key in ["hsin", "storeId", "name", "priceText"]:
        if scraped.get(key) != expected[key]:
            errors.append(f"[TEST] {key} mismatch: {scraped.get(key)!r} != {expected[key]!r}")

    if scraped.get("finalPrice") != expected["finalPrice"]:
        errors.append(
            f"[TEST] finalPrice mismatch: {scraped.get('finalPrice')!r} != {expected['finalPrice']!r}"
        )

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
    parser.add_argument("--headless", action="store_true", help="Run Chrome in headless mode.")
    parser.add_argument(
        "--test-tapsi-lite-3",
        action="store_true",
        help="Run the built-in regression test for the Mibro Lite 3 link.",
    )
    args = parser.parse_args()

    if args.test_tapsi_lite_3:
        scraped = run_scraper_for_url(TEST_URL, headless=True)
        report_test_result(scraped)
        print(json.dumps(scraped, ensure_ascii=False))
        return

    if not args.url:
        parser.error("--url is required unless --test-tapsi-lite-3 is used.")

    scraped = run_scraper_for_url(args.url, headless=args.headless)
    print(json.dumps(scraped, ensure_ascii=False))


if __name__ == "__main__":
    main()
