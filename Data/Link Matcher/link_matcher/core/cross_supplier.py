"""
Cross-Supplier Index - Build token index from existing matched links

This module implements the transitive matching principle:
If a=b (SnappShop matched to Supplier A) and b=c (Supplier A URL ≈ Supplier B URL)
Then a=c (SnappShop can be matched to Supplier B)
"""

import re
from typing import Dict, List, Set, Optional, Tuple
from dataclasses import dataclass, field
from urllib.parse import unquote


@dataclass
class CrossSupplierData:
    """Data extracted from existing supplier links for a SnappShop product"""
    snappshop_id: str
    tokens: Set[str] = field(default_factory=set)
    links: Dict[str, str] = field(default_factory=dict)  # supplier_key -> url
    storage_gb: Optional[int] = None
    ram_gb: Optional[int] = None
    brand: Optional[str] = None
    category: Optional[str] = None
    supplier_count: int = 0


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

# Brand aliases for normalization
BRAND_ALIASES = {
    'samsung': 'Samsung', 'apple': 'Apple', 'xiaomi': 'Xiaomi',
    'honor': 'Honor', 'realme': 'Realme', 'nothing': 'Nothing',
    'huawei': 'Huawei', 'nokia': 'Nokia', 'motorola': 'Motorola',
    'oppo': 'Oppo', 'oneplus': 'OnePlus', 'sony': 'Sony',
    'jbl': 'JBL', 'anker': 'Anker', 'lenovo': 'Lenovo',
    'asus': 'Asus', 'google': 'Google', 'poco': 'Xiaomi',
    'redmi': 'Xiaomi', 'amazfit': 'Amazfit', 'mibro': 'Mibro',
    'haylou': 'Haylou', 'soundcore': 'Anker', 'lg': 'LG',
    'htc': 'HTC', 'vivo': 'Vivo', 'infinix': 'Infinix',
    'tecno': 'Tecno', 'energizer': 'Energizer',
}

PERSIAN_BRAND_MAP = {
    'سامسونگ': 'Samsung', 'اپل': 'Apple', 'شیائومی': 'Xiaomi',
    'آنر': 'Honor', 'نوکیا': 'Nokia', 'هواوی': 'Huawei',
    'ریلمی': 'Realme', 'ناتینگ': 'Nothing', 'موتورولا': 'Motorola',
    'سونی': 'Sony', 'انکر': 'Anker', 'آمازفیت': 'Amazfit',
    'گوگل': 'Google', 'ردمی': 'Xiaomi', 'پوکو': 'Xiaomi',
}

# Noise tokens to exclude
NOISE_TOKENS = {
    'gb', 'tb', 'ram', 'dual', 'sim', 'mobile', 'phone', 'stock',
    'html', 'edition', 'version', 'original', 'wireless', 'bluetooth',
    'product', 'capacity', 'model', 'gen', 'generation', 'inch',
    'active', 'with', 'wifi', 'of', 'ch', 'lp', 'and', 'phones',
    'loc', 'url', 'www', 'com', 'ir', 'net', 'single', 'categories',
    'fa', 'en', 'the', 'for', 'new', 'pro', 'max', 'plus', 'ultra',
}

# Product line words for compound token creation
PRODUCT_LINE_WORDS = {
    'iphone', 'ipad', 'airpods', 'airpod', 'watch', 'note', 'tab', 'buds',
    'band', 'gt', 'gts', 'gtr', 'series', 'galaxy', 'redmi', 'poco',
}


class CrossSupplierIndex:
    """
    Build and query an index of tokens from existing matched supplier links.

    This enables transitive matching: if we know SnappShop product X matches
    Mobile140 URL A and Lipak URL B, we can use the tokens from A and B to
    find matching URLs in other suppliers like Technolife.
    """

    def __init__(self):
        self.by_snappshop_id: Dict[str, CrossSupplierData] = {}
        self.stats = {
            'total_rows': 0,
            'rows_with_links': 0,
            'total_tokens': 0,
            'suppliers_seen': set(),
        }

    def build_from_csv(self, rows: List[Dict], exclude_supplier: str = None) -> 'CrossSupplierIndex':
        """
        Build cross-supplier index from CSV rows.

        Args:
            rows: List of CSV row dictionaries
            exclude_supplier: Supplier to exclude (the one we're matching for)

        Returns:
            Self for chaining
        """
        self.stats['total_rows'] = len(rows)

        for row in rows:
            snappshop_id = row.get('6-Snappshop ID', '').strip()
            if not snappshop_id:
                continue

            # Initialize cross-supplier data
            cross_data = CrossSupplierData(snappshop_id=snappshop_id)

            # Get brand and category from CSV
            cross_data.brand = row.get('4-Brand', '').strip()
            cross_data.category = row.get('3-Category', '').strip()

            # Process each supplier's link
            for supplier_key, (link_col, color_col) in SUPPLIER_COLUMNS.items():
                # Skip the supplier we're trying to match
                if supplier_key == exclude_supplier:
                    continue

                link = row.get(link_col, '').strip()
                color = row.get(color_col, '').strip()

                if not link:
                    continue

                # Skip byBot links (machine-generated, not human-verified)
                if 'byBot' in color:
                    continue

                # This is a pre-existing (human-verified or high-confidence) link
                cross_data.links[supplier_key] = link
                self.stats['suppliers_seen'].add(supplier_key)

                # Extract tokens from this link
                slug = self._extract_slug(link, supplier_key)
                tokens = self._tokenize_slug(slug)
                cross_data.tokens.update(tokens)

                # Extract specs from slug
                specs = self._extract_specs_from_slug(slug)
                if specs['storage_gb'] and not cross_data.storage_gb:
                    cross_data.storage_gb = specs['storage_gb']
                if specs['ram_gb'] and not cross_data.ram_gb:
                    cross_data.ram_gb = specs['ram_gb']

            # Only add if we have at least one link
            if cross_data.links:
                cross_data.supplier_count = len(cross_data.links)
                self.by_snappshop_id[snappshop_id] = cross_data
                self.stats['rows_with_links'] += 1
                self.stats['total_tokens'] += len(cross_data.tokens)

        return self

    def get_cross_data(self, snappshop_id: str) -> Optional[CrossSupplierData]:
        """Get cross-supplier data for a SnappShop ID"""
        return self.by_snappshop_id.get(snappshop_id)

    def has_cross_data(self, snappshop_id: str) -> bool:
        """Check if cross-supplier data exists for a SnappShop ID"""
        return snappshop_id in self.by_snappshop_id

    def get_stats(self) -> Dict:
        """Get index statistics"""
        return {
            **self.stats,
            'indexed_products': len(self.by_snappshop_id),
            'avg_tokens_per_product': (
                self.stats['total_tokens'] / max(len(self.by_snappshop_id), 1)
            ),
            'suppliers_seen': list(self.stats['suppliers_seen']),
        }

    def _extract_slug(self, url: str, supplier_key: str) -> str:
        """Extract slug from supplier URL"""
        url = unquote(url)
        prefix = URL_PREFIXES.get(supplier_key, '')

        if prefix and url.startswith(prefix):
            path = url[len(prefix):]
            # Handle URLs with numeric ID prefix (e.g., gsp-12345/slug)
            if '/' in path:
                parts = path.split('/', 1)
                # If first part is numeric, take the second part
                if parts[0].isdigit() or parts[0].startswith('gsp-'):
                    return parts[1] if len(parts) > 1 else parts[0]
                return path
            return path

        # Fallback: extract path from URL
        if '://' in url:
            path = url.split('://', 1)[1]
            if '/' in path:
                path = path.split('/', 1)[1]
            return path

        return url

    def _tokenize_slug(self, slug: str) -> Set[str]:
        """Extract meaningful tokens from a slug"""
        tokens = set()

        # Extract English tokens
        eng_tokens = re.findall(r'[A-Za-z][A-Za-z0-9.+]*', slug)
        for token in eng_tokens:
            t_lower = token.lower()
            if len(t_lower) > 1 and t_lower not in NOISE_TOKENS:
                tokens.add(t_lower)

        # Extract model numbers (e.g., a54, s24, m52)
        model_codes = re.findall(r'\b([a-z]\d{1,2}[a-z]?)\b', slug.lower())
        tokens.update(model_codes)

        # Create compound tokens (e.g., iphone + 14 -> iphone14)
        parts = re.split(r'[-_/\s]+', slug.lower())
        for i, part in enumerate(parts):
            if part in PRODUCT_LINE_WORDS and i + 1 < len(parts):
                next_part = parts[i + 1]
                if next_part.isdigit():
                    tokens.add(part + next_part)

        # Extract standalone numbers that might be model identifiers
        numbers = re.findall(r'\b(\d{1,3})\b', slug)
        spec_numbers = {6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}
        for num in numbers:
            n = int(num)
            if 2 <= n <= 99 and n not in spec_numbers:
                tokens.add(num)

        return tokens

    def _extract_specs_from_slug(self, slug: str) -> Dict:
        """Extract storage and RAM from slug"""
        specs = {'storage_gb': None, 'ram_gb': None}
        slug_lower = slug.lower()

        # Find GB values
        gb_matches = re.findall(r'(\d+)(?:gb|-gb|گیگابایت)', slug_lower)
        gb_values = [int(m) for m in gb_matches]

        # Also check for patterns like ظرفیت-256, رم-8
        storage_match = re.search(r'ظرفیت[_-]?(\d+)', slug_lower)
        if storage_match:
            val = int(storage_match.group(1))
            if val not in gb_values:
                gb_values.append(val)

        ram_match = re.search(r'رم[_-]?(\d+)', slug_lower)
        if ram_match:
            val = int(ram_match.group(1))
            if val not in gb_values:
                gb_values.append(val)

        # Heuristic: larger value is storage, smaller is RAM
        if len(gb_values) >= 2:
            specs['storage_gb'] = max(gb_values)
            specs['ram_gb'] = min(gb_values)
        elif len(gb_values) == 1 and gb_values[0] >= 32:
            specs['storage_gb'] = gb_values[0]

        return specs

    def _extract_brand_from_slug(self, slug: str) -> Optional[str]:
        """Extract brand from slug"""
        slug_lower = slug.lower()

        # Check Persian brand names
        for persian, english in PERSIAN_BRAND_MAP.items():
            if persian in slug_lower:
                return english

        # Check English brand aliases
        for alias, brand in BRAND_ALIASES.items():
            if alias in slug_lower.split('-'):
                return brand

        # Check product-specific patterns
        if 'iphone' in slug_lower or 'airpods' in slug_lower or 'ipad' in slug_lower:
            return 'Apple'
        if 'galaxy' in slug_lower:
            return 'Samsung'

        return None


def build_cross_supplier_index(
    csv_path: str,
    exclude_supplier: str = None
) -> CrossSupplierIndex:
    """
    Convenience function to build cross-supplier index from CSV file.

    Args:
        csv_path: Path to the master CSV file
        exclude_supplier: Supplier to exclude from indexing

    Returns:
        CrossSupplierIndex instance
    """
    import csv

    with open(csv_path, 'r', encoding='utf-8-sig') as f:
        reader = csv.DictReader(f)
        rows = list(reader)

    index = CrossSupplierIndex()
    index.build_from_csv(rows, exclude_supplier=exclude_supplier)

    return index
