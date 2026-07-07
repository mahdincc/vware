import json
import os
import sys
import time
from pathlib import Path

from selenium import webdriver
from selenium.common.exceptions import TimeoutException
from selenium.webdriver.common.by import By
from selenium.webdriver.support import expected_conditions as EC
from selenium.webdriver.support.ui import WebDriverWait

VENDOR_URL = "https://vendor.tapsi.shop"
LOGIN_URL = f"{VENDOR_URL}/auth/signin/"
COOKIE_FILE = Path(__file__).with_name("vendor_session_cookies.json")

TAPSI_USERNAME = os.environ.get("TAPSI_USERNAME")
TAPSI_PASSWORD = os.environ.get("TAPSI_PASSWORD")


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
    log("Clearing cookies and storage before login...")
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
    log(f"Cookies saved to {COOKIE_FILE}")
    return len(cookies_to_save)


def has_required_vendor_cookies(driver: webdriver.Chrome) -> bool:
    cookies = driver.get_cookies() or []
    names = {cookie.get("name", "") for cookie in cookies}
    if "auth-token" in names and "refresh-token" in names:
        return True

    if any(name.startswith("__Secure-next-auth.session-token") for name in names):
        return True

    if "next-auth.session-token" in names:
        return True

    return False


def find_login_button(driver: webdriver.Chrome):
    selectors = [
        "//button[contains(., 'ورود') or contains(., 'login') or contains(., 'Login')]",
        "//button[@type='submit']",
    ]
    for selector in selectors:
        try:
            button = driver.find_element(By.XPATH, selector)
            return button
        except Exception:
            continue

    return None


def try_auto_login_with_credentials(driver: webdriver.Chrome) -> bool:
    log("Attempting automatic login with stored credentials...")
    driver.get(LOGIN_URL)

    try:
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

        log("Filling username and password.")
        phone_input.clear()
        phone_input.send_keys(TAPSI_USERNAME)

        password_input.clear()
        password_input.send_keys(TAPSI_PASSWORD)

        login_button = find_login_button(driver)
        if login_button is None:
            log("Unable to locate the login button.")
            return False

        login_button.click()

        try:
            wait.until(lambda d: has_valid_session(d))
        except TimeoutException:
            log("Login did not redirect away from the login page in time.")
            return False

        if not has_valid_session(driver):
            log("Automatic login did not result in a valid session.")
            return False

        if not has_required_vendor_cookies(driver):
            log("Login succeeded but required vendor cookies are missing.")
            return False

        saved = capture_and_save_cookies(driver)
        return saved > 0
    except Exception as ex:
        log(f"Automatic login failed with exception: {ex}")
        return False


def run_manual_login(driver: webdriver.Chrome) -> bool:
    log("Switching to manual login mode. Please log in via the opened browser window.")
    driver.get(LOGIN_URL)

    print(
        "\n\n"
        "=====================================================\n"
        "  1) In the opened Chrome window, log into vendor.tapsi.shop\n"
        "     using your credentials or OTP as needed.\n"
        "  2) Wait until the Seller Panel dashboard is fully loaded.\n"
        "  3) Return to this console and press ENTER.\n"
        "=====================================================\n"
    )
    input("When dashboard is loaded and you are logged in, press ENTER here... ")

    time.sleep(2)

    if not has_valid_session(driver):
        log("Manual login did not reach the dashboard. Aborting.")
        return False

    if not has_required_vendor_cookies(driver):
        log("Manual login succeeded but vendor cookies are missing.")
        return False

    saved = capture_and_save_cookies(driver)
    return saved > 0


def main() -> None:
    log("Starting login helper (automatic mode)...")

    if not TAPSI_USERNAME or not TAPSI_PASSWORD:
        log("Missing TAPSI_USERNAME or TAPSI_PASSWORD environment variables. Unable to perform automatic login.")
        sys.exit(2)

    options = webdriver.ChromeOptions()
    driver = webdriver.Chrome(options=options)
    success = False
    try:
        clear_session_state(driver)

        if try_auto_login_with_credentials(driver):
            log("Login helper completed successfully with automatic login.")
            success = True
        else:
            log("Automatic login failed. Switching to manual login mode...")
            if run_manual_login(driver):
                log("Login helper completed successfully after manual login.")
                success = True
            else:
                log("Manual login failed. Please try again.")
    finally:
        time.sleep(2)
        driver.quit()
        log("Chrome closed.")

        if not success:
            sys.exit(1)


if __name__ == "__main__":
    main()
