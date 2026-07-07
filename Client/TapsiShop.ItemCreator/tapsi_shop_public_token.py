import json
import sys
import time
from pathlib import Path

from selenium import webdriver


TAPSI_URL = "https://tapsi.shop"
OUTPUT_FILE = Path.cwd() / "public_guest_token.json"
QCOMMERCE_HOST = "qcommercegw.tapsi.shop"
TIMEOUT_SECONDS = 60


def log(msg: str) -> None:
    print(f"[tapsi_shop_public_token] {msg}", flush=True)


def extract_token_from_entry(entry: dict) -> str:
    """
    Try to pull an Authorization header from a Chrome performance log entry.
    """
    try:
        message = json.loads(entry.get("message", "{}"))
        inner = message.get("message", {})
        method = inner.get("method", "")
        params = inner.get("params", {})

        url = ""
        headers = {}

        if method == "Network.requestWillBeSent":
            request = params.get("request", {}) or {}
            url = request.get("url", "") or ""
            headers = request.get("headers", {}) or {}
        elif method == "Network.requestWillBeSentExtraInfo":
            url = params.get("url", "") or ""
            headers = params.get("headers", {}) or {}

        if not url or QCOMMERCE_HOST not in url:
            return ""

        token = headers.get("authorization") or headers.get("Authorization") or ""
        return token or ""
    except Exception:
        return ""


def capture_public_token() -> str:
    log("Starting Chrome to capture public/guest Authorization header...")
    options = webdriver.ChromeOptions()
    # Uncomment to run headless:
    # options.add_argument("--headless=new")
    options.set_capability("goog:loggingPrefs", {"performance": "ALL"})

    driver = webdriver.Chrome(options=options)
    try:
        driver.get(TAPSI_URL)
        deadline = time.time() + TIMEOUT_SECONDS
        token = ""

        while time.time() < deadline and not token:
            time.sleep(1)
            try:
                logs = driver.get_log("performance")
            except Exception:
                logs = []

            for entry in logs:
                token = extract_token_from_entry(entry)
                if token:
                    break

        return token
    finally:
        time.sleep(1)
        driver.quit()
        log("Chrome closed.")


def main() -> None:
    token = capture_public_token()
    if not token:
        log(f"Failed to capture Authorization header for {QCOMMERCE_HOST} within {TIMEOUT_SECONDS}s.")
        sys.exit(1)

    OUTPUT_FILE.write_text(json.dumps({"token": token}, ensure_ascii=False, indent=2), encoding="utf-8")
    log(f"Captured public token and saved to {OUTPUT_FILE}")
    print(token)


if __name__ == "__main__":
    main()
