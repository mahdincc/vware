import argparse
import json
import os
import sys
from typing import Optional
from urllib.parse import urlparse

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

IMAGE_SELECTORS = [
    "img[data-testid='product-image']",
    "div[class*='gallery'] img",
    "div[class*='ProductMedia'] img",
    "img[class*='ProductImage']",
    "img[src*='/product/']",
]


def log(msg: str) -> None:
    print(f"[fetch_product_info] {msg}", file=sys.stderr, flush=True)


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


def extract_hsin_from_url(url: str) -> Optional[str]:
    hsin = None
    try:
        parsed = urlparse(url)
        parts = [part for part in parsed.path.split("/") if part]
        if len(parts) >= 2 and parts[0] == "product":
            hsin = parts[1]
    except Exception as ex:
        log(f"Failed to parse URL for HSIN: {ex}")

    return hsin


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

def extract_product_price(driver):
    print(
        "[fetch_product_info] Skipping detailed price extraction (pricing handled by V-Ware).",
        file=sys.stderr,
        flush=True,
    )
    return "", None, "", None


def extract_color_variants(driver):
    """
    Extract color variants from the product page.
    Return: [{"colorName": "..."}]
    If nothing is detected, return an empty list.
    """
    variants = []
    try:
        container_candidates = driver.find_elements(By.XPATH, "//*[contains(text(),'رنگ') or contains(text(),'انتخاب رنگ')]")
        search_root = container_candidates[0] if container_candidates else driver

        elements = search_root.find_elements(By.XPATH, ".//button | .//span | .//div | .//label")

        seen = set()
        for el in elements:
            text = (el.text or "").strip()
            if not text:
                continue
            if len(text) > 25:
                continue
            if text in seen:
                continue
            seen.add(text)
            variants.append({"colorName": text})

    except Exception as e:
        print(f"[fetch_product_info] Failed to extract color variants: {e}", file=sys.stderr, flush=True)

    print(f"[fetch_product_info] Found {len(variants)} color variants: {variants}", file=sys.stderr, flush=True)
    return variants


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

        hsin = extract_hsin_from_url(url)
        store_id = None

        name = extract_product_name(driver, wait)
        price_text, final_price, original_price_text, original_price = extract_product_price(driver)
        image_url = extract_product_image(driver)
        variants = extract_color_variants(driver)

        product_info = {
            "hsin": hsin,
            "storeId": store_id,
            "name": name,
            "priceText": price_text,
            "finalPrice": final_price,
            "originalPriceText": original_price_text,
            "originalPrice": original_price,
            "imageUrl": image_url,
            "url": url,
            "variants": variants,
        }

        log(
            f"Extracted HSIN={hsin}, name='{name}', finalPrice={final_price}, priceText='{price_text}', variants={len(variants)}"
        )
        return product_info
    finally:
        driver.quit()
        log("Chrome closed.")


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
