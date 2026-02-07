"""
Base Supplier Configuration

Defines supplier configurations and registry for all supported suppliers.
Supports loading from JSON config files (Phase 2) or Python constants (legacy).
"""

from typing import Dict, List, Optional
from pathlib import Path
from dataclasses import dataclass, field

from ..utils.constants import SUPPLIER_COLUMNS, URL_PREFIXES


@dataclass
class SupplierConfig:
    """Configuration for a supplier"""
    key: str
    name: str
    link_column: str
    color_column: str
    domain: str = ''
    url_prefix: str = ''
    sitemap_path: Optional[Path] = None
    index_path: Optional[Path] = None

    # Matching options
    use_cross_supplier: bool = True
    min_score: float = 35.0

    # URL patterns
    product_url_pattern: str = ''

    # Category filters (only match these categories)
    allowed_categories: List[str] = field(default_factory=list)

    # Brand aliases specific to this supplier
    brand_aliases: Dict[str, str] = field(default_factory=dict)

    # Sitemap configuration
    sitemap_fixture_dir: str = ''
    sitemap_format: str = 'xml'

    # Filter configuration
    include_hints: List[str] = field(default_factory=list)
    exclude_patterns: List[str] = field(default_factory=list)


class SupplierRegistry:
    """
    Registry of all supplier configurations.

    Provides lookup and configuration for all supported suppliers.
    """

    # All known suppliers
    SUPPLIERS: Dict[str, SupplierConfig] = {}

    @classmethod
    def _init_suppliers(cls) -> None:
        """Initialize supplier configurations from constants"""
        if cls.SUPPLIERS:
            return

        for key, (link_col, color_col) in SUPPLIER_COLUMNS.items():
            url_prefix = URL_PREFIXES.get(key, '')

            # Extract domain from URL prefix
            domain = ''
            if url_prefix:
                parts = url_prefix.split('/')
                if len(parts) >= 3:
                    domain = parts[2]

            cls.SUPPLIERS[key] = SupplierConfig(
                key=key,
                name=key.title().replace('_', ' '),
                link_column=link_col,
                color_column=color_col,
                domain=domain,
                url_prefix=url_prefix,
            )

        # Add supplier-specific configurations
        cls._configure_technolife()
        cls._configure_farnaa()
        cls._configure_gooshishop()
        cls._configure_mobile140()
        cls._configure_digikala()

    @classmethod
    def _configure_technolife(cls) -> None:
        """Configure Technolife-specific settings"""
        config = cls.SUPPLIERS.get('technolife')
        if config:
            config.domain = 'technolife.com'
            config.product_url_pattern = r'/product-\d+/'

    @classmethod
    def _configure_farnaa(cls) -> None:
        """Configure Farnaa-specific settings"""
        config = cls.SUPPLIERS.get('farnaa')
        if config:
            config.domain = 'farnaa.com'
            config.product_url_pattern = r'/product/'

    @classmethod
    def _configure_gooshishop(cls) -> None:
        """Configure Gooshishop-specific settings"""
        config = cls.SUPPLIERS.get('gooshishop')
        if config:
            config.domain = 'gooshishop.com'
            config.product_url_pattern = r'/gsp-\d+/'

    @classmethod
    def _configure_mobile140(cls) -> None:
        """Configure Mobile140-specific settings"""
        config = cls.SUPPLIERS.get('mobile140')
        if config:
            config.domain = 'mobile140.com'
            config.product_url_pattern = r'/product-single/'

    @classmethod
    def _configure_digikala(cls) -> None:
        """Configure Digikala-specific settings"""
        config = cls.SUPPLIERS.get('digikala')
        if config:
            config.domain = 'digikala.com'
            config.product_url_pattern = r'/product/dkp-\d+/'

    @classmethod
    def get(cls, key: str) -> Optional[SupplierConfig]:
        """
        Get supplier configuration by key.

        Args:
            key: Supplier identifier (e.g., 'technolife')

        Returns:
            SupplierConfig or None if not found
        """
        cls._init_suppliers()
        return cls.SUPPLIERS.get(key)

    @classmethod
    def all(cls) -> Dict[str, SupplierConfig]:
        """
        Get all supplier configurations.

        Returns:
            Dict of key -> SupplierConfig
        """
        cls._init_suppliers()
        return cls.SUPPLIERS.copy()

    @classmethod
    def keys(cls) -> List[str]:
        """
        Get all supplier keys.

        Returns:
            List of supplier keys
        """
        cls._init_suppliers()
        return list(cls.SUPPLIERS.keys())

    @classmethod
    def with_index(cls, data_dir: Path) -> List[SupplierConfig]:
        """
        Get suppliers that have index files in the data directory.

        Args:
            data_dir: Directory to check for index files

        Returns:
            List of SupplierConfig with available indices
        """
        cls._init_suppliers()
        available = []

        for key, config in cls.SUPPLIERS.items():
            index_path = data_dir / f'{key}_index.json'
            if index_path.exists():
                config.index_path = index_path
                available.append(config)

        return available

    @classmethod
    def configure(cls, key: str, **kwargs) -> SupplierConfig:
        """
        Configure a supplier with custom settings.

        Args:
            key: Supplier key
            **kwargs: Configuration options

        Returns:
            Updated SupplierConfig
        """
        cls._init_suppliers()

        if key not in cls.SUPPLIERS:
            raise ValueError(f"Unknown supplier: {key}")

        config = cls.SUPPLIERS[key]

        for attr, value in kwargs.items():
            if hasattr(config, attr):
                setattr(config, attr, value)

        return config

    @classmethod
    def from_json(cls, json_path: Path) -> Dict[str, SupplierConfig]:
        """
        Load supplier configurations from JSON file.

        Args:
            json_path: Path to suppliers.json

        Returns:
            Dict of key -> SupplierConfig
        """
        import json

        with open(json_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        for key, settings in data.items():
            if key in cls.SUPPLIERS:
                config = cls.SUPPLIERS[key]
                for attr, value in settings.items():
                    if hasattr(config, attr):
                        setattr(config, attr, value)
            else:
                # Create new config
                cls.SUPPLIERS[key] = SupplierConfig(
                    key=key,
                    name=settings.get('name', key.title()),
                    link_column=settings.get('link_column', ''),
                    color_column=settings.get('color_column', ''),
                    domain=settings.get('domain', ''),
                    url_prefix=settings.get('url_prefix', ''),
                )

        return cls.SUPPLIERS

    @classmethod
    def load_from_config(cls, config_dir: Path = None) -> Dict[str, SupplierConfig]:
        """
        Load supplier configurations from config directory (Phase 2).

        Args:
            config_dir: Path to config directory containing suppliers.json

        Returns:
            Dict of key -> SupplierConfig
        """
        from ..config import get_config, ConfigLoader

        if config_dir:
            loader = ConfigLoader(config_dir)
        else:
            loader = get_config()

        # Load suppliers from JSON
        supplier_data = loader.load_suppliers()

        # Convert to SupplierConfig objects
        for key, data in supplier_data.items():
            columns = data.columns
            url_config = data.url_config
            matching = data.matching
            sitemap = data.sitemap
            filters = data.filters

            cls.SUPPLIERS[key] = SupplierConfig(
                key=key,
                name=data.name,
                link_column=columns.get('link', ''),
                color_column=columns.get('color', ''),
                domain=url_config.get('domain', ''),
                url_prefix=url_config.get('prefix', ''),
                product_url_pattern=url_config.get('product_pattern', ''),
                use_cross_supplier=matching.get('use_cross_supplier', True),
                min_score=matching.get('min_score', 35.0),
                sitemap_fixture_dir=sitemap.get('fixture_dir', ''),
                sitemap_format=sitemap.get('format', 'xml'),
                include_hints=filters.get('include_hints', []),
                exclude_patterns=filters.get('exclude_patterns', []),
                brand_aliases=data.brand_typos,
            )

        return cls.SUPPLIERS

    @classmethod
    def reload(cls, config_dir: Path = None) -> Dict[str, SupplierConfig]:
        """
        Reload all supplier configurations.

        Clears the cache and reloads from config files if available.
        """
        cls.SUPPLIERS = {}

        # Try loading from JSON config first
        try:
            return cls.load_from_config(config_dir)
        except Exception:
            # Fall back to Python constants
            cls._init_suppliers()
            return cls.SUPPLIERS
