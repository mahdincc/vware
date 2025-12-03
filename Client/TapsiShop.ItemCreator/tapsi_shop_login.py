import json
import os
import sys
import time
from pathlib import Path
from typing import Dict, Optional, Tuple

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
    """
    Very simple check:
    - We are on vendor.tapsi.shop
    - URL is not the login page
    """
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


def extract_local_storage(driver: webdriver.Chrome) -> Dict[str, str]:
    try:
        return driver.execute_script(
            """
            var s = {};
            for (var i = 0; i < window.localStorage.length; i++) {
                var k = window.localStorage.key(i);
                s[k] = window.localStorage.getItem(k);
            }
            return s;
            """
        ) or {}
    except Exception as ex:
        log(f"Failed to read localStorage: {ex}")
        return {}


def extract_auth_token(driver: webdriver.Chrome) -> Optional[str]:
    local_storage_items = extract_local_storage(driver)
    if not local_storage_items:
        log("localStorage is empty after login; no auth token found.")
        return None

    log("localStorage contents after login (values trimmed):")
    for key, value in local_storage_items.items():
        display_value = value or ""
        if len(display_value) > 20:
            display_value = f"{display_value[:6]}...{display_value[-4:]}"
        log(f"  {key} = {display_value}")

    for candidate_key in ("accessToken", "token", "authToken", "authorization", "auth-token", "vendorToken"):
        token = local_storage_items.get(candidate_key)
        if token:
            log(f"Selected auth token from localStorage key '{candidate_key}'.")
            return token

    log("No known auth token key found in localStorage.")
    return None


def save_session(driver: webdriver.Chrome, auth_token: Optional[str]) -> None:
    log("Saving session cookies...")
    cookies = driver.get_cookies() or []
    if auth_token:
        cookies.append(
            {
                "domain": "vendorgw.tapsi.shop",
                "httpOnly": False,
                "name": "auth-token",
                "path": "/",
                "sameSite": "Lax",
                "secure": True,
                "value": auth_token,
            }
        )
    COOKIE_FILE.write_text(json.dumps(cookies, ensure_ascii=False, indent=2), encoding="utf-8")
    log(f"Cookies saved to {COOKIE_FILE}")


def try_auto_login_with_credentials(driver: webdriver.Chrome) -> Tuple[bool, Optional[str]]:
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
            auth_token = extract_auth_token(driver)
            save_session(driver, auth_token)
            if not auth_token:
                log("No auth token extracted after automatic login.")
                return False, None
            return True, auth_token

        log("Automatic login did not result in a valid session.")
        return False, None

    except Exception as ex:
        log(f"Automatic login failed with exception: {ex}")
        return False, None


def interactive_login_flow(driver: webdriver.Chrome) -> Tuple[bool, Optional[str]]:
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
        return False, None

    auth_token = extract_auth_token(driver)
    save_session(driver, auth_token)
    if not auth_token:
        log("Manual login detected but no auth token extracted.")
        return False, None

    return True, auth_token


def main() -> None:
    log("Starting login helper...")

    options = webdriver.ChromeOptions()
    # Uncomment for headless:
    # options.add_argument("--headless=new")

    driver = webdriver.Chrome(options=options)

    success = False
    try:
        clear_session_state(driver)

        auto_success, auto_token = try_auto_login_with_credentials(driver)
        if auto_success and auto_token:
            log("Login helper completed successfully with automatic login.")
            success = True
            return

        if auto_success and not auto_token:
            log("Automatic login reached dashboard but no auth token was found; continuing to manual flow.")

        clear_session_state(driver)
        manual_success, manual_token = interactive_login_flow(driver)
        if manual_success and manual_token:
            log("Login helper completed successfully after manual login.")
            success = True
        else:
            log("Login helper finished, but session is not valid or token missing. Please try again.")

    finally:
        time.sleep(2)
        driver.quit()
        log("Chrome closed.")
        if not success:
            sys.exit(1)


if __name__ == "__main__":
    main()
