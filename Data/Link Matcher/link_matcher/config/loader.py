"""
Configuration Loader

Loads and caches configuration from JSON files.
"""

import json
from typing import Dict, Any, Optional
from pathlib import Path
from dataclasses import dataclass, field


# Default config directory (relative to package root)
_DEFAULT_CONFIG_DIR = Path(__file__).parent.parent.parent / 'config'

# Global config cache
_config_cache: Dict[str, Any] = {}


@dataclass
class BrandConfig:
    """Brand configuration loaded from brands.json"""
    aliases: Dict[str, str] = field(default_factory=dict)
    persian_map: Dict[str, str] = field(default_factory=dict)
    subbrands: Dict[str, list] = field(default_factory=dict)
    typos: Dict[str, str] = field(default_factory=dict)
    product_lines: Dict[str, Any] = field(default_factory=dict)

    def get_canonical(self, brand: str) -> Optional[str]:
        """Get canonical brand name from alias"""
        brand_lower = brand.lower()

        # Check direct aliases
        if brand_lower in self.aliases:
            return self.aliases[brand_lower]

        # Check Persian map
        if brand in self.persian_map:
            return self.persian_map[brand]

        # Check typos
        if brand_lower in self.typos:
            return self.typos[brand_lower]

        return None

    def is_subbrand(self, child: str, parent: str) -> bool:
        """Check if child is a sub-brand of parent"""
        parent_lower = parent.lower()
        child_lower = child.lower()

        if parent_lower in self.subbrands:
            return child_lower in self.subbrands[parent_lower]

        return False


@dataclass
class CategoryConfig:
    """Category configuration loaded from categories.json"""
    major_categories: list = field(default_factory=list)
    persian_map: Dict[str, str] = field(default_factory=dict)
    hints: Dict[str, Any] = field(default_factory=dict)
    hints_ordered: list = field(default_factory=list)
    cross_category_conflicts: Dict[str, list] = field(default_factory=dict)

    def get_category(self, text: str) -> Optional[str]:
        """Detect category from text using hints"""
        text_lower = text.lower()

        # Check ordered hints (higher priority first)
        for item in self.hints_ordered:
            hint = item.get('hint', '').lower()
            if hint and hint in text_lower:
                return item.get('category')

        # Check Persian map
        for persian, category in self.persian_map.items():
            if persian in text:
                return category

        return None


@dataclass
class FilterConfig:
    """Filter configuration loaded from filters.json"""
    non_snappshop_products: Dict[str, Any] = field(default_factory=dict)
    accessory_patterns: Dict[str, Any] = field(default_factory=dict)
    snappshop_hints: Dict[str, Any] = field(default_factory=dict)
    noise_tokens: Dict[str, Any] = field(default_factory=dict)
    exclusion_rules: Dict[str, Any] = field(default_factory=dict)
    special_handling: Dict[str, Any] = field(default_factory=dict)
    product_line_words: Dict[str, Any] = field(default_factory=dict)
    spec_patterns: Dict[str, Any] = field(default_factory=dict)

    def get_all_noise_tokens(self) -> set:
        """Get all noise tokens as a set"""
        tokens = set()
        for category in self.noise_tokens.values():
            if isinstance(category, list):
                tokens.update(category)
        return tokens

    def get_product_line_words(self) -> set:
        """Get all product line words as a set"""
        words = set()
        for category in self.product_line_words.values():
            if isinstance(category, list):
                words.update(category)
        return words


@dataclass
class SupplierConfigData:
    """Supplier configuration loaded from suppliers.json"""
    key: str
    name: str
    enabled: bool = True
    columns: Dict[str, str] = field(default_factory=dict)
    url_config: Dict[str, str] = field(default_factory=dict)
    sitemap: Dict[str, Any] = field(default_factory=dict)
    matching: Dict[str, Any] = field(default_factory=dict)
    filters: Dict[str, Any] = field(default_factory=dict)
    brand_typos: Dict[str, str] = field(default_factory=dict)
    notes: str = ''

    @property
    def link_column(self) -> str:
        return self.columns.get('link', '')

    @property
    def color_column(self) -> str:
        return self.columns.get('color', '')

    @property
    def domain(self) -> str:
        return self.url_config.get('domain', '')

    @property
    def url_prefix(self) -> str:
        return self.url_config.get('prefix', '')


class ConfigLoader:
    """
    Load and cache configuration from JSON files.

    Usage:
        loader = ConfigLoader()
        brands = loader.load_brands()
        categories = loader.load_categories()
        suppliers = loader.load_suppliers()
    """

    def __init__(self, config_dir: Path = None):
        """
        Initialize config loader.

        Args:
            config_dir: Path to config directory. Defaults to ./config
        """
        self.config_dir = Path(config_dir) if config_dir else _DEFAULT_CONFIG_DIR

    def load_json(self, filename: str) -> Dict[str, Any]:
        """Load a JSON config file"""
        filepath = self.config_dir / filename

        # Check cache
        cache_key = str(filepath)
        if cache_key in _config_cache:
            return _config_cache[cache_key]

        if not filepath.exists():
            return {}

        with open(filepath, 'r', encoding='utf-8') as f:
            data = json.load(f)

        _config_cache[cache_key] = data
        return data

    def load_brands(self) -> BrandConfig:
        """Load brand configuration"""
        data = self.load_json('brands.json')

        return BrandConfig(
            aliases=data.get('aliases', {}),
            persian_map=data.get('persian_map', {}),
            subbrands=data.get('subbrands', {}),
            typos=data.get('typos', {}),
            product_lines=data.get('product_lines', {}),
        )

    def load_categories(self) -> CategoryConfig:
        """Load category configuration"""
        data = self.load_json('categories.json')

        return CategoryConfig(
            major_categories=data.get('major_categories', []),
            persian_map=data.get('persian_map', {}),
            hints=data.get('hints', {}),
            hints_ordered=data.get('hints_ordered', []),
            cross_category_conflicts=data.get('cross_category_conflicts', {}),
        )

    def load_filters(self) -> FilterConfig:
        """Load filter configuration"""
        data = self.load_json('filters.json')

        return FilterConfig(
            non_snappshop_products=data.get('non_snappshop_products', {}),
            accessory_patterns=data.get('accessory_patterns', {}),
            snappshop_hints=data.get('snappshop_hints', {}),
            noise_tokens=data.get('noise_tokens', {}),
            exclusion_rules=data.get('exclusion_rules', {}),
            special_handling=data.get('special_handling', {}),
            product_line_words=data.get('product_line_words', {}),
            spec_patterns=data.get('spec_patterns', {}),
        )

    def load_suppliers(self) -> Dict[str, SupplierConfigData]:
        """Load supplier configurations"""
        data = self.load_json('suppliers.json')
        suppliers = {}

        for key, config in data.get('suppliers', {}).items():
            suppliers[key] = SupplierConfigData(
                key=key,
                name=config.get('name', key.title()),
                enabled=config.get('enabled', True),
                columns=config.get('columns', {}),
                url_config=config.get('url_config', {}),
                sitemap=config.get('sitemap', {}),
                matching=config.get('matching', {}),
                filters=config.get('filters', {}),
                brand_typos=config.get('brand_typos', {}),
                notes=config.get('notes', ''),
            )

        return suppliers

    def get_supplier(self, key: str) -> Optional[SupplierConfigData]:
        """Get a single supplier configuration"""
        suppliers = self.load_suppliers()
        return suppliers.get(key)

    def clear_cache(self) -> None:
        """Clear the config cache"""
        global _config_cache
        _config_cache = {}


# Global loader instance
_default_loader: Optional[ConfigLoader] = None


def get_config() -> ConfigLoader:
    """Get the default config loader instance"""
    global _default_loader
    if _default_loader is None:
        _default_loader = ConfigLoader()
    return _default_loader


def set_config_dir(config_dir: Path) -> None:
    """Set the config directory for the default loader"""
    global _default_loader
    _default_loader = ConfigLoader(config_dir)
    _default_loader.clear_cache()
