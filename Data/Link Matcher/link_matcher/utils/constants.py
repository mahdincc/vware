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

# =============================================================================
# MODEL MATCHING CONFIGURATION (Reusable across all suppliers)
# =============================================================================

# Distinctive tokens that MUST match if present in the source product
# Missing these in a candidate is a strong signal of wrong product
DISTINCTIVE_TOKENS = {
    # Model suffixes (common across brands)
    'fe', 'se', 'pro', 'max', 'plus', 'mini', 'lite', 'ultra', 'edge',
    'note', 'fold', 'flip', 'active', 'classic', 'standard',

    # Version suffixes (e.g., A05 vs A05s, Redmi 13X vs Redmi 13)
    's',  # Samsung A05s vs A05
    'x',  # Redmi 13X vs Redmi 13
    'c',  # Redmi 13C vs Redmi 13
    'a',  # POCO M6 vs POCO M6A
    't',  # Xiaomi 14T vs Xiaomi 14

    # Generation markers
    '2', '3', '4', '5', '6',  # Buds 2, Buds 3, etc.

    # Connectivity variants
    'wifi', 'cellular', 'lte',

    # Special editions
    'upgraded',

    # Anker/Soundcore series
    'life', 'liberty', 'space', 'sport', 'motion',
    'r500', 'q30', 'q35', 'q20', 'p2i', 'p41i', 'k20i', 'r50i',

    # Noise canceling variants (important for earbuds)
    'nc', 'anc', 'noisecanceling', 'noisecancelling',
}

# Model number tokens - if these appear in source, candidate MUST have matching number
# These are extracted as standalone tokens and must match exactly
MODEL_NUMBER_TOKENS = {
    # Two-digit model numbers (phones, tablets, watches)
    '05', '07', '11', '12', '13', '14', '15', '16', '17',  # Samsung A05, A07, iPad 11, iPhone 14-17
    '50', '51', '52', '53', '54', '55', '56',  # Samsung A50-A56, Realme Note 50
    '60', '61', '63', '65', '67', '75',  # Realme C61, C63, C65, C67, C75, Note 60
    '23', '24', '25', '36',  # Samsung S23, S24, S25, A36

    # Watch sizes (mm)
    '40', '41', '42', '44', '45', '46', '47', '49',

    # Anker/Soundcore model numbers
    '20', '30', '35',  # Q20, Q30, Q35
    '500',  # R500
}

# Model series patterns - brand-specific model extraction patterns
# Format: (brand, pattern_name, regex_pattern, group_format)
MODEL_SERIES_PATTERNS = [
    # Samsung Galaxy Buds
    ('samsung', 'buds', r'(?:galaxy\s*)?buds\s*(\d+)?\s*(pro|fe|plus|live)?', 'buds{0}{1}'),

    # Samsung Galaxy A series (A05, A05s, A07, A17, A36, A55, A56)
    ('samsung', 'galaxy_a', r'galaxy\s*a\s*(\d+)\s*(s)?', 'a{0}{1}'),

    # Samsung Galaxy S series (S23, S24, S25 + Ultra/Plus/FE)
    ('samsung', 'galaxy_s', r'galaxy\s*s\s*(\d+)\s*(ultra|plus|fe)?', 's{0}{1}'),

    # Samsung Galaxy M series
    ('samsung', 'galaxy_m', r'galaxy\s*m\s*(\d+)', 'm{0}'),

    # Samsung Galaxy Z Fold/Flip
    ('samsung', 'galaxy_z', r'galaxy\s*z\s*(fold|flip)\s*(\d+)?', 'z{0}{1}'),

    # iPhone (14, 15, 16 + Pro/Max/Plus)
    ('apple', 'iphone', r'iphone\s*(\d+)\s*(pro\s*max|pro|plus|mini)?', 'iphone{0}{1}'),

    # Apple Watch (Series 9, SE, Ultra)
    ('apple', 'watch', r'(?:apple\s*)?watch\s*(?:series\s*)?(\d+|se|ultra)\s*(\d+mm)?', 'watch{0}{1}'),

    # AirPods (Pro, Max, 2, 3)
    ('apple', 'airpods', r'airpods?\s*(pro|max)?\s*(\d+)?', 'airpods{0}{1}'),

    # iPad (Pro, Air, Mini + generation)
    ('apple', 'ipad', r'ipad\s*(pro|air|mini)?\s*(\d+)?', 'ipad{0}{1}'),

    # Realme C series (C61, C63, C65, C67, C75)
    ('realme', 'c_series', r'(?:realme\s*)?c\s*(\d+)', 'c{0}'),

    # Realme Note series (Note 50, Note 60)
    ('realme', 'note', r'(?:realme\s*)?note\s*(\d+)', 'note{0}'),

    # Realme GT series
    ('realme', 'gt', r'(?:realme\s*)?gt\s*(\d+)?\s*(pro|neo|master)?', 'gt{0}{1}'),

    # Realme number series (Realme 12, Realme 13)
    ('realme', 'number', r'realme\s*(\d+)\s*(pro|plus)?', 'realme{0}{1}'),

    # Xiaomi numbered series (Xiaomi 14, 14T, 14T Pro)
    ('xiaomi', 'number', r'xiaomi\s*(\d+)\s*(t)?\s*(pro|ultra)?', 'xiaomi{0}{1}{2}'),

    # Redmi Note series
    ('xiaomi', 'redmi_note', r'redmi\s*note\s*(\d+)\s*(pro|plus|s)?', 'redminote{0}{1}'),

    # Redmi number series
    ('xiaomi', 'redmi', r'redmi\s*(\d+)\s*(a|c|pro)?', 'redmi{0}{1}'),

    # POCO series
    ('xiaomi', 'poco', r'poco\s*([a-z]?\d+|[a-z]+)\s*(pro|plus)?', 'poco{0}{1}'),

    # Honor series
    ('honor', 'number', r'honor\s*(\d+)\s*(pro|lite)?', 'honor{0}{1}'),

    # Nothing Phone
    ('nothing', 'phone', r'(?:nothing\s*)?phone\s*\(?(\d+)\)?\s*(a|pro)?', 'phone{0}{1}'),

    # Anker/Soundcore earbuds and headphones
    ('anker', 'soundcore', r'(?:soundcore\s*)?(life|liberty|space|sport)\s*(p\d+[a-z]*|a\d+|q\d+|r\d+)?\s*(mini|plus|nc|i)?', '{0}{1}{2}'),

    # Anker chargers and powerbanks (model codes like A2637, A1287, B2640)
    ('anker', 'charger', r'(?:anker\s*)?([ab]\d{4}[a-z]?\d*)', '{0}'),

    # Anker model codes standalone (R500, Q30, Q35, P2i, P41i, K20i)
    ('anker', 'model', r'(?:anker\s*|soundcore\s*)?([rpqk]\d+[a-z]*)', '{0}'),
]

# =============================================================================
# CATEGORY MATCHING CONFIGURATION
# =============================================================================

# Category incompatibility matrix - if source is X, candidate cannot be Y
# Format: source_category -> set of incompatible candidate categories
CATEGORY_INCOMPATIBLE = {
    'mobile': {'tablet', 'laptop', 'accessory', 'earbuds', 'powerbank', 'charger', 'cable'},
    'tablet': {'mobile', 'laptop', 'earbuds', 'powerbank', 'charger'},
    'watch': {'mobile', 'tablet', 'laptop', 'earbuds', 'powerbank', 'charger'},
    'earbuds': {'mobile', 'tablet', 'laptop', 'watch', 'powerbank', 'charger', 'speaker'},
    'laptop': {'mobile', 'tablet', 'watch', 'earbuds', 'powerbank'},
    'powerbank': {'mobile', 'tablet', 'watch', 'earbuds', 'laptop', 'charger'},
    'charger': {'mobile', 'tablet', 'watch', 'earbuds', 'laptop', 'powerbank'},
    'speaker': {'mobile', 'tablet', 'watch', 'earbuds', 'laptop'},
}

# Keywords that indicate a category in URL/product name
CATEGORY_KEYWORDS = {
    'mobile': {'mobile', 'phone', 'smartphone', 'گوشی', 'موبایل'},
    'tablet': {'tablet', 'tab', 'ipad', 'تبلت', 'آیپد'},
    'watch': {'watch', 'smartwatch', 'ساعت', 'band', 'بند'},
    'earbuds': {'buds', 'airpods', 'earbuds', 'earphone', 'headphone', 'handsfree',
                'هندزفری', 'ایرپاد', 'هدفون', 'ایرفون', 'هدست'},
    'laptop': {'laptop', 'notebook', 'macbook', 'لپتاپ'},
    'accessory': {'case', 'cover', 'glass', 'protector', 'holder', 'گیره',
                  'کاور', 'قاب', 'گلس', 'محافظ', 'نگهدارنده'},
    'powerbank': {'powerbank', 'power bank', 'پاوربانک', 'شارژر همراه', 'پاور بانک'},
    'charger': {'charger', 'شارژر', 'شارژر دیواری', 'شارژر فندکی', 'آداپتور'},
    'cable': {'cable', 'کابل'},
    'speaker': {'speaker', 'اسپیکر', 'بلندگو'},
}

# =============================================================================
# ACCESSORY DETECTION (to prevent matching phones to phone accessories)
# =============================================================================

# Keywords that indicate a product is an ACCESSORY (case, screen protector, etc.)
# If candidate has these but source doesn't, should be rejected
ACCESSORY_INDICATORS = {
    # English
    'case', 'cover', 'glass', 'protector', 'screen protector', 'tempered',
    'holder', 'stand', 'mount', 'grip', 'strap', 'band', 'loop',
    'charger', 'cable', 'adapter', 'dock', 'cradle',
    'skin', 'decal', 'sticker', 'wrap',
    'pouch', 'sleeve', 'bag', 'wallet',
    'lens', 'camera lens', 'filter',

    # Persian
    'گلس', 'محافظ', 'محافظ صفحه', 'گیره', 'نگهدارنده', 'استند',
    'قاب', 'کاور', 'کیف', 'بند', 'لوپ',
    'شارژر', 'کابل', 'آداپتور',
    'برچسب', 'اسکین',
}

# Keywords that indicate a product is the MAIN product (not accessory)
# These help distinguish "iPhone 15" from "iPhone 15 case"
MAIN_PRODUCT_INDICATORS = {
    # English
    'phone', 'mobile', 'smartphone', 'tablet', 'watch', 'smartwatch',
    'earbuds', 'headphone', 'earphone', 'airpods', 'buds',
    'laptop', 'notebook', 'macbook', 'ipad',

    # Persian
    'گوشی', 'موبایل', 'تبلت', 'ساعت', 'هوشمند',
    'هندزفری', 'هدفون', 'ایرپاد', 'ایرفون',
    'لپتاپ',
}

# =============================================================================
# SECOND-HAND / USED PRODUCT FILTERS
# =============================================================================

# URL/text indicators for used/second-hand products (should be excluded)
SECONDHAND_INDICATORS = {
    # English
    'used', 'secondhand', 'second-hand', 'refurbished', 'renewed',
    'pre-owned', 'preowned', 'open-box', 'openbox',

    # Persian
    'کارکرده', 'دست‌دوم', 'دست دوم', 'استوک', 'stock',
    'کار کرده', 'دسته دوم',
}

# =============================================================================
# NETWORK / CONNECTIVITY MATCHING
# =============================================================================

# Network tokens that must match if present (for tablets/watches especially)
NETWORK_TOKENS = {
    'wifi', 'wi-fi', 'cellular', 'lte', '4g', '5g', '3g',
}

# Network incompatibilities - WiFi-only cannot match Cellular and vice versa
NETWORK_INCOMPATIBLE = {
    'wifi': {'cellular', 'lte'},
    'cellular': {'wifi'},
    'lte': {'wifi'},
}

# =============================================================================
# RAM / STORAGE MATCHING CONFIGURATION
# =============================================================================

# Valid RAM sizes (GB)
VALID_RAM_SIZES = {1, 2, 3, 4, 6, 8, 12, 16, 18, 24, 32}

# Valid storage sizes (GB)
VALID_STORAGE_SIZES = {8, 16, 32, 64, 128, 256, 512, 1024, 2048}

# RAM extraction patterns (ordered by priority)
RAM_PATTERNS = [
    r'\br(\d+)\b',                    # R8, R12
    r'ram[_\-\s]*(\d+)\s*g?b?',       # ram-8gb, ram 8, RAM8GB
    r'(\d+)\s*gb?\s*ram',             # 8gb ram, 8 ram
    r'رم[_\-\s]*(\d+)',               # Persian RAM
    r'(\d+)\s*گیگ(?:ابایت)?\s*رم',   # Persian: 8 گیگ رم
]

# Storage extraction patterns (ordered by priority)
STORAGE_PATTERNS = [
    r'(\d+)\s*gb',                    # 256gb, 256 gb
    r'(\d+)-gb',                      # 256-gb (URL format)
    r'(\d+)g\b',                      # 256G
    r'ظرفیت[_\-\s]*(\d+)',            # Persian: ظرفیت 256
    r'(\d+)\s*گیگابایت',              # Persian: 256 گیگابایت
    r'(\d+)\s*گیگ(?!\s*رم)',          # Persian: 256 گیگ (not followed by رم)
]
