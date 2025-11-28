import json
import time
from pathlib import Path

from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait
from selenium.webdriver.support import expected_conditions as EC


VENDOR_URL = "https://vendor.tapsi.shop"
COOKIE_FILE = Path(__file__).with_name("vendor_session_cookies.json")

# ⚠️ Credentials are hard-coded for now (LOCAL USE ONLY).
TAPSI_USERNAME = "09336441097"
TAPSI_PASSWORD = "A1234a1@1"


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


def load_cookies_if_any(driver: webdriver.Chrome) -> bool:
    """
    Try to load existing cookies and see if they still give us a logged-in session.
    """
    if not COOKIE_FILE.exists():
        log("No existing cookie file found.")
        return False

    try:
        log(f"Loading cookies from {COOKIE_FILE} ...")
        cookies = json.loads(COOKIE_FILE.read_text(encoding="utf-8"))
    except Exception as ex:
        log(f"Failed to read cookie file: {ex}")
        return False

    driver.get(VENDOR_URL)
    time.sleep(2)

    for cookie in cookies:
        cookie_dict = {
            k: v
            for k, v in cookie.items()
            if k in {"name", "value", "domain", "path", "expiry", "secure", "httpOnly", "sameSite"}
        }
        try:
            driver.add_cookie(cookie_dict)
        except Exception:
            # Ignore cookies Selenium doesn't like
            pass

    log("Cookies applied, refreshing to validate session...")
    driver.get(VENDOR_URL)

    try:
        WebDriverWait(driver, 10).until(
            lambda d: "vendor.tapsi.shop" in d.current_url
        )
    except Exception:
        pass

    if has_valid_session(driver):
        log("Existing session cookies are valid. Login not needed.")
        return True

    log("Existing cookies are invalid; deleting cookie file.")
    try:
        COOKIE_FILE.unlink(missing_ok=True)
    except Exception:
        pass
    return False


def save_cookies(driver: webdriver.Chrome) -> None:
    log("Saving session cookies...")
    cookies = driver.get_cookies()
    COOKIE_FILE.write_text(json.dumps(cookies, ensure_ascii=False, indent=2), encoding="utf-8")
    log(f"Cookies saved to {COOKIE_FILE}")


def try_auto_login_with_credentials(driver: webdriver.Chrome) -> bool:
    """
    Attempt to log in using the fixed username/password.
    If this fails for any reason, return False so we can fall back to manual.
    """
    log("Attempting automatic login with fixed credentials...")
    driver.get(VENDOR_URL)

    try:
        # اگر همین الان لاگین هستی، مستقیم کوکی‌ها را ذخیره کن
        time.sleep(2)
        if has_valid_session(driver):
            log("Already logged in, no need to enter credentials.")
            save_cookies(driver)
            return True

        wait = WebDriverWait(driver, 30)

        # تلاش برای پیدا کردن فیلد موبایل (tel یا text با name حاوی mobile/phone)
        phone_input = wait.until(
            EC.presence_of_element_located(
                (
                    By.CSS_SELECTOR,
                    "input[type='tel'], input[name*='mobile'], input[name*='phone']",
                )
            )
        )

        # تلاش برای پیدا کردن فیلد پسورد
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

        # تلاش برای کلیک روی دکمه ورود
        log("Trying to submit login form...")
        try:
            # دکمه‌هایی که متن 'ورود' یا 'Login' دارند
            login_button = driver.find_element(
                By.XPATH,
                "//button[contains(., 'ورود') or contains(., 'login') or contains(., 'Login')]",
            )
            login_button.click()
        except Exception:
            # اگر دکمه پیدا نشد، Enter روی فیلد پسورد
            from selenium.webdriver.common.keys import Keys

            password_input.send_keys(Keys.ENTER)

        # صبر تا یا URL عوض شود یا دیگر صفحه لاگین نباشد
        time.sleep(3)
        try:
            wait.until(lambda d: "login" not in d.current_url.lower())
        except Exception:
            pass

        if has_valid_session(driver):
            log("Automatic login succeeded.")
            save_cookies(driver)
            return True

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

    save_cookies(driver)
    return True


def main() -> None:
    log("Starting login helper...")

    options = webdriver.ChromeOptions()
    # اگر خواستی headless باشد، این خط را فعال کن:
    # options.add_argument("--headless=new")

    driver = webdriver.Chrome(options=options)

    try:
        # 1) اگر کوکی قبلی داریم و سالمه، از همون استفاده کن
        if load_cookies_if_any(driver):
            log("Login helper completed successfully with existing session.")
            return

        # 2) اگر کوکی نداشتیم یا خراب بود، سعی کن با یوزر/پس لاگین کنی
        if try_auto_login_with_credentials(driver):
            log("Login helper completed successfully with automatic login.")
            return

        # 3) اگر اتوماتیک هم نشد، می‌ریم روی فلوی دستی
        if interactive_login_flow(driver):
            log("Login helper completed successfully after manual login.")
        else:
            log("Login helper finished, but session is not valid. Please try again.")

    finally:
        time.sleep(2)
        driver.quit()
        log("Chrome closed.")


if __name__ == "__main__":
    main()
