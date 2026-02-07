"""
Constants and mappings for Link Matcher

Contains brand aliases, category hints, noise tokens, and other shared constants.
"""

# Brand aliases for normalization (lowercase -> canonical)
BRAND_ALIASES = {
    # Apple
    'apple': 'Apple',
    'اپل': 'Apple',

    # Samsung
    'samsung': 'Samsung',
    'سامسونگ': 'Samsung',

    # Xiaomi and sub-brands
    'xiaomi': 'Xiaomi',
    'شیائومی': 'Xiaomi',
    'redmi': 'Xiaomi',
    'ردمی': 'Xiaomi',
    'poco': 'Xiaomi',
    'پوکو': 'Xiaomi',

    # Honor
    'honor': 'Honor',
    'آنر': 'Honor',

    # Realme
    'realme': 'Realme',
    'ریلمی': 'Realme',

    # Nothing
    'nothing': 'Nothing',
    'ناتینگ': 'Nothing',

    # Huawei
    'huawei': 'Huawei',
    'هواوی': 'Huawei',

    # Nokia
    'nokia': 'Nokia',
    'نوکیا': 'Nokia',

    # Motorola
    'motorola': 'Motorola',
    'موتورولا': 'Motorola',

    # Sony
    'sony': 'Sony',
    'سونی': 'Sony',

    # Oppo
    'oppo': 'Oppo',
    'اوپو': 'Oppo',

    # OnePlus
    'oneplus': 'OnePlus',
    'وان‌پلاس': 'OnePlus',

    # Google
    'google': 'Google',
    'گوگل': 'Google',

    # LG
    'lg': 'LG',
    'ال‌جی': 'LG',

    # HTC
    'htc': 'HTC',
    'اچ‌تی‌سی': 'HTC',

    # Vivo
    'vivo': 'Vivo',
    'ویوو': 'Vivo',

    # Infinix
    'infinix': 'Infinix',
    'اینفینیکس': 'Infinix',

    # Tecno
    'tecno': 'Tecno',
    'تکنو': 'Tecno',

    # Asus
    'asus': 'Asus',
    'ایسوس': 'Asus',

    # Lenovo
    'lenovo': 'Lenovo',
    'لنوو': 'Lenovo',

    # Audio brands
    'jbl': 'JBL',
    'جی‌بی‌ال': 'JBL',
    'anker': 'Anker',
    'انکر': 'Anker',
    'soundcore': 'Anker',

    # Wearable brands
    'amazfit': 'Amazfit',
    'آمازفیت': 'Amazfit',
    'mibro': 'Mibro',
    'haylou': 'Haylou',

    # Other
    'energizer': 'Energizer',
    'cat': 'CAT',
    'blackview': 'Blackview',
    'doogee': 'Doogee',
    'oukitel': 'Oukitel',
    'ulefone': 'Ulefone',
    'cubot': 'Cubot',
    'umidigi': 'UMIDIGI',
    'oscal': 'Oscal',
}

# Persian brand name to English mapping
PERSIAN_BRAND_MAP = {
    'سامسونگ': 'Samsung',
    'اپل': 'Apple',
    'شیائومی': 'Xiaomi',
    'آنر': 'Honor',
    'نوکیا': 'Nokia',
    'هواوی': 'Huawei',
    'ریلمی': 'Realme',
    'ناتینگ': 'Nothing',
    'موتورولا': 'Motorola',
    'سونی': 'Sony',
    'انکر': 'Anker',
    'آمازفیت': 'Amazfit',
    'گوگل': 'Google',
    'ردمی': 'Xiaomi',
    'پوکو': 'Xiaomi',
    'اوپو': 'Oppo',
    'وان‌پلاس': 'OnePlus',
}

# Category hints for URL classification
CATEGORY_HINTS = {
    'mobile': [
        'گوشی', 'موبایل', 'mobile', 'phone', 'smartphone',
        'گوشی-موبایل', 'موبايل',
    ],
    'tablet': [
        'تبلت', 'tablet', 'tab', 'ipad', 'آیپد',
    ],
    'watch': [
        'ساعت', 'watch', 'smartwatch', 'band', 'بند',
        'ساعت-هوشمند',
    ],
    'earbuds': [
        'هندزفری', 'ایرپاد', 'airpods', 'earbuds', 'buds',
        'هدفون', 'headphone', 'earphone', 'tws',
    ],
    'accessory': [
        'کاور', 'گارد', 'case', 'cover', 'قاب',
        'شارژر', 'charger', 'کابل', 'cable',
        'گلس', 'glass', 'محافظ', 'protector',
        'پاوربانک', 'powerbank', 'باتری', 'battery',
    ],
    'laptop': [
        'لپتاپ', 'laptop', 'notebook', 'macbook',
    ],
}

# Noise tokens to exclude from matching
NOISE_TOKENS = {
    # Size/spec units
    'gb', 'tb', 'mb', 'ram', 'rom',

    # Generic words
    'dual', 'sim', 'mobile', 'phone', 'stock',
    'html', 'edition', 'version', 'original', 'wireless', 'bluetooth',
    'product', 'capacity', 'model', 'gen', 'generation', 'inch',
    'active', 'with', 'wifi', 'of', 'ch', 'lp', 'and', 'phones',
    'single', 'official', 'global', 'international', 'vietnam',
    'type', 'nd', 'handsfree', 'headphones', 'earbuds', 'headset',

    # URL parts
    'loc', 'url', 'www', 'com', 'ir', 'net', 'https', 'http',
    'fa', 'en', 'categories', 'product',

    # Persian noise - warranty and general
    'ظرفیت', 'رم', 'گیگابایت', 'دو', 'سیم', 'کارت',
    'رنگ', 'مدل', 'سری', 'نسخه', 'گارانتی', 'ماهه', 'ماه',
    'شرکتی', 'سفید', 'مشکی', 'آبی', 'قرمز', 'سبز', 'بنفش',
    'طلایی', 'نقره', 'صورتی', 'خاکستری', 'بژ', 'کرم',
    'هدفون', 'ایرفون', 'بلوتوثی', 'بی', 'سیم', 'دارای',
    'با', 'و', 'از', 'به', 'در', 'که', 'این', 'آن',
}

# Product line words for compound tokens
PRODUCT_LINE_WORDS = {
    # Apple
    'iphone', 'ipad', 'airpods', 'airpod', 'watch', 'macbook', 'imac',

    # Samsung
    'galaxy', 'note', 'tab', 'buds', 'fold', 'flip', 'fit',

    # Xiaomi
    'redmi', 'poco', 'band', 'buds',

    # Generic
    'gt', 'gts', 'gtr', 'series', 'pro', 'plus', 'ultra', 'max', 'lite',
}

# Spec numbers to exclude from model detection
SPEC_NUMBERS = {6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}

# Network types
NETWORK_TYPES = {'5g', '4g', 'lte', '3g'}

# Supplier column mappings
SUPPLIER_COLUMNS = {
    'mobile140': ('21-Mobile140 Links', '22-Mobile140 color'),
    'gooshishop': ('25-Gooshi Shop Links', '26-Gooshi Shop Color'),
    'lipak': ('30-Lipak Link', '31-Lipak Color'),
    'farnaa': ('34-Farnaa Link', '35-Farnaa Color'),
    'technolife': ('37-Technolife Link', '38-Technolife Color'),
    'hamrahtel': ('40-Hamrahtel Link', '41-Hamrahtel Color'),
    'avaneed': ('45-Avaneed Link', '46-Avaneed Color'),
    'barsamgd': ('Barsam Links', '49-Barsam GD Color'),
    'ctelecom': ('51-Ctelecom Links', '52-Ctelecom color'),
    'gooshionline': ('54-Gooshi Online Links', '55-Gooshi Online Color'),
    'gooshiplaza': ('59-Gooshi Plaza Links', '60-Gooshi Plaza Color'),
    'persiamobile': ('64-Pershia mobile Links', '65-Pershia Mobile Color'),
    'tellstar': ('67-Tellstar Links', '68-Tellstar Color'),
    'hamrahseeb': ('71-Hamrahseeb Links', '72-Hamrahseeb Color'),
    'kalamik': ('74-Kalamik Links', '75-Kalamik Color'),
    'digikala': ('77-Digikala Links', '78-Digikala Color'),
    'sanahamrah': ('sanahamrah Link', 'sanahamrah Color'),
    'zitro': ('Zitro Links', 'Zitro Color'),
    'ttaria': ('81-TTAria Link', '82-TTAria Color'),
    'ubile': ('85-ubile Link', '86-ubile Color'),
    '19kala': ('19kala.com Link', '19kala.com color'),
    'sadraland': ('Sadraland Link', 'Sadraland Color'),
    'kalatik': ('kalatik link', 'kalatik color'),
}

# Token aliases for terminology normalization
# Maps query terms to index terms (both directions checked)
TOKEN_ALIASES = {
    # Noise canceling variants (English)
    'noise': 'anc',
    'canceling': 'anc',
    'cancelling': 'anc',
    'noisecanceling': 'anc',
    'noisecancelling': 'anc',

    # Noise canceling variants (Persian)
    'نویز': 'anc',
    'کنسلینگ': 'anc',
    'نویزکنسلینگ': 'anc',

    # Wireless variants
    'wireless': 'bluetooth',
    'bt': 'bluetooth',

    # Active variants
    'active': 'anc',
}

# URL prefixes for slug extraction
URL_PREFIXES = {
    'mobile140': 'https://mobile140.com/product-single/',
    'gooshishop': 'https://gooshishop.com/gsp-',
    'lipak': 'https://lipak.com/categories/',
    'farnaa': 'https://farnaa.com/product/',
    'technolife': 'https://www.technolife.com/product-',
    'avaneed': 'https://avaneed.com/product/',
    'gooshionline': 'https://gooshi.online/',
    'gooshiplaza': 'https://gooshiplaza.com/product/',
    'hamrahseeb': 'https://hamrahseeb.net/product/',
    'kalamik': 'https://www.kalamik.com/fa/product/',
    'zitro': 'https://zitro.ir/products/',
    '19kala': 'https://www.19kala.com/',
    'kalatik': 'https://kalatik.com/product/',
    'barsamgd': 'https://barsamgd.com/product/',
}
