import json
import os
import sys
import time
from pathlib import Path

from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait
from selenium.webdriver.support import expected_conditions as EC


VENDOR_URL = "https://vendor.tapsi.shop"
COOKIE_FILE = Path(__file__).with_name("vendor_session_cookies.json")

# Credentials can be supplied via environment variables to avoid hard-coding.
TAPSI_USERNAME = os.environ.get("TAPSI_USERNAME") or "09336441097"
TAPSI_PASSWORD = os.environ.get("TAPSI_PASSWORD") or "A1234a1@1"


def log(msg: str) -> None:
    print(f"[tapsi_shop_login] {msg}", flush=True)


def has_valid_session(driver: webdriver.Chrome) -> bool:
    try:
        current_url = driver.current_url or ""
        if "vendor.tapsi.shop" not in current_url:
            return False
        if "login" in current_url.lower():
            return False
        return True
    except Exception:
        return False


def clear_session_state(driver: webdriver.Chrome) -> None:
    log("Clearing existing cookies and storage to force a fresh login...")
    driver.get(VENDOR_URL)
    time.sleep(1)

    try:
        driver.delete_all_cookies()
    except Exception as ex:
        log(f"Failed to delete cookies: {ex}")

    try:
        driver.execute_script("window.localStorage.clear(); window.sessionStorage.clear();")
    except Exception as ex:
        log(f"Failed to clear storage: {ex}")

    driver.get(VENDOR_URL)
    time.sleep(1)


def capture_and_save_cookies(driver: webdriver.Chrome) -> int:
    log("Capturing session cookies...")
    all_cookies = driver.get_cookies() or []
    tapsi_cookies = [c for c in all_cookies if "tapsi.shop" in (c.get("domain") or "")]
    cookies_to_save = tapsi_cookies or all_cookies

    if not cookies_to_save:
        log("No cookies captured after login.")
        return 0

    COOKIE_FILE.write_text(json.dumps(cookies_to_save, ensure_ascii=False, indent=2), encoding="utf-8")

    if tapsi_cookies:
        log(f"Captured {len(tapsi_cookies)} cookies for tapsi.shop domains.")
    else:
        log(f"Captured {len(cookies_to_save)} cookies (no tapsi.shop-specific cookies found).")

    log(f"Cookies saved to {COOKIE_FILE}")
    return len(cookies_to_save)


def try_auto_login_with_credentials(driver: webdriver.Chrome) -> bool:
    """
    Attempt to log in using the fixed username/password.
    If this fails for any reason, return False so we can fall back to manual.
    """
    log("Attempting automatic login with fixed credentials...")
    driver.get(VENDOR_URL)

    try:
        time.sleep(2)

        wait = WebDriverWait(driver, 30)

        phone_input = wait.until(
            EC.presence_of_element_located(
                (
                    By.CSS_SELECTOR,
                    "input[type='tel'], input[name*='mobile'], input[name*='phone']",
                )
            )
        )

        password_input = wait.until(
            EC.presence_of_element_located(
                (By.CSS_SELECTOR, "input[type='password']")
            )
        )

        log("Filling in username and password fields...")
        phone_input.clear()
        phone_input.send_keys(TAPSI_USERNAME)

        password_input.clear()
        password_input.send_keys(TAPSI_PASSWORD)

        log("Trying to submit login form...")
        try:
            login_button = driver.find_element(
                By.XPATH,
                "//button[contains(., 'ورود') or contains(., 'login') or contains(., 'Login')]",
            )
            login_button.click()
        except Exception:
            from selenium.webdriver.common.keys import Keys

            password_input.send_keys(Keys.ENTER)

        time.sleep(3)
        try:
            wait.until(lambda d: "login" not in d.current_url.lower())
        except Exception:
            pass

        if has_valid_session(driver):
            log("Automatic login succeeded.")
            saved = capture_and_save_cookies(driver)
            return saved > 0

        log("Automatic login did not result in a valid session.")
        return False

    except Exception as ex:
        log(f"Automatic login failed with exception: {ex}")
        return False


def interactive_login_flow(driver: webdriver.Chrome) -> bool:
    """
    Fallback: Let the user log in manually in the browser window, then press Enter.
    """
    log("Falling back to manual login flow.")
    driver.get(VENDOR_URL)

    log(
        "\n\n"
        "=====================================================\n"
        "  1) In the opened Chrome window, log into vendor.tapsi.shop\n"
        "     using your phone number + OTP or password as usual.\n"
        "  2) Wait until the Seller Panel dashboard is fully loaded.\n"
        "  3) Then come back to this console and press ENTER.\n"
        "=====================================================\n"
    )
    input("When dashboard is loaded and you are logged in, press ENTER here... ")

    time.sleep(2)

    if not has_valid_session(driver):
        log("It still looks like you are NOT logged in (login page detected). Aborting without saving cookies.")
        return False

    saved = capture_and_save_cookies(driver)
    return saved > 0


def main() -> None:
    log("Starting login helper...")

    options = webdriver.ChromeOptions()
    # Uncomment for headless:
    # options.add_argument("--headless=new")

    driver = webdriver.Chrome(options=options)

    success = False
    try:
        clear_session_state(driver)

        if try_auto_login_with_credentials(driver):
            log("Login helper completed successfully with automatic login.")
            success = True
            return

        clear_session_state(driver)
        if interactive_login_flow(driver):
            log("Login helper completed successfully after manual login.")
            success = True
        else:
            log("Login helper finished without capturing valid cookies. Please try again.")

    finally:
        time.sleep(2)
        driver.quit()
        log("Chrome closed.")
        if not success:
            sys.exit(1)


if __name__ == "__main__":
    main()
