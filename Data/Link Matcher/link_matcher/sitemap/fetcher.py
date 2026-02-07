"""
Sitemap Fetcher - Fetch fresh sitemaps from supplier websites

Supports:
- Async HTTP fetching (requires aiohttp)
- Sync HTTP fetching (uses urllib)
- Sitemap index parsing
- Product sitemap extraction
- Retry logic for failed requests
"""

import asyncio
import re
from typing import Dict, List, Optional, Tuple
from pathlib import Path
from dataclasses import dataclass, field
from datetime import datetime
import json
import urllib.request
import urllib.error
import ssl

# Optional async support
try:
    import aiohttp
    HAS_AIOHTTP = True
except ImportError:
    HAS_AIOHTTP = False

from .parser import SitemapParser, SitemapFormat


@dataclass
class FetchResult:
    """Result of fetching a sitemap"""
    success: bool
    supplier: str
    urls: List[str] = field(default_factory=list)
    error: Optional[str] = None
    fetch_time: float = 0.0
    url_count: int = 0
    sitemap_urls: List[str] = field(default_factory=list)

    def __post_init__(self):
        self.url_count = len(self.urls)


@dataclass
class SitemapSource:
    """Configuration for a sitemap source"""
    supplier: str
    sitemap_url: str
    product_patterns: List[str] = field(default_factory=list)
    exclude_patterns: List[str] = field(default_factory=list)
    enabled: bool = True


class SitemapFetcher:
    """
    Fetch fresh sitemaps from supplier websites.

    Supports async fetching of multiple sitemaps with retry logic.
    """

    # Default sitemap sources
    DEFAULT_SOURCES = {
        'technolife': 'https://www.technolife.com/sitemap.xml',
        'farnaa': 'https://farnaa.com/sitemap.xml',
        'lipak': 'https://lipak.com/__sitemap__/sitemap_index.xml',
        'zitro': 'https://zitro.ir/sitemap.xml',
        'mobile140': 'https://mobile140.com/sitemap.xml',
        'digikala': 'https://www.digikala.com/sitemap.xml',
        'gooshishop': 'https://gooshishop.com/sitemap.xml',
        'kalamik': 'https://www.kalamik.com/sitemap.xml',
        'avaneed': 'https://avaneed.com/sitemap.xml',
        'hamrahseeb': 'https://hamrahseeb.net/sitemap.xml',
        'gooshiplaza': 'https://gooshiplaza.com/sitemap.xml',
        '19kala': 'https://www.19kala.com/sitemap.xml',
        'kalatik': 'https://kalatik.com/sitemap.xml',
        'barsamgd': 'https://barsamgd.com/sitemap.xml',
    }

    # Patterns to identify product sitemaps
    PRODUCT_PATTERNS = [
        'product', 'pdp', 'item', 'goods', 'محصول',
        'products-sitemap', 'product-sitemap', 'sitemap-product',
    ]

    # Patterns to exclude (non-product sitemaps)
    EXCLUDE_PATTERNS = [
        'category', 'tag', 'blog', 'post', 'page', 'author',
        'news', 'article', 'static', 'image', 'media',
    ]

    def __init__(
        self,
        sources: Dict[str, str] = None,
        timeout: int = 30,
        max_retries: int = 3,
        user_agent: str = None
    ):
        """
        Initialize fetcher.

        Args:
            sources: Dict of supplier -> sitemap URL
            timeout: Request timeout in seconds
            max_retries: Max retry attempts for failed requests
            user_agent: Custom user agent string
        """
        self.sources = sources or self.DEFAULT_SOURCES
        self.timeout = timeout
        self.max_retries = max_retries
        self.user_agent = user_agent or (
            'Mozilla/5.0 (compatible; VWareLinkMatcher/2.0; '
            '+https://snappshop.ir)'
        )
        self.parser = SitemapParser()

    async def fetch_all(
        self,
        suppliers: List[str] = None,
        parallel: bool = True
    ) -> Dict[str, FetchResult]:
        """
        Fetch sitemaps for all or specified suppliers.

        Args:
            suppliers: List of supplier keys (None for all)
            parallel: Whether to fetch in parallel

        Returns:
            Dict of supplier -> FetchResult
        """
        if not HAS_AIOHTTP:
            raise ImportError(
                "aiohttp is required for async fetching. "
                "Install with: pip install aiohttp"
            )

        if suppliers is None:
            suppliers = list(self.sources.keys())

        results = {}

        connector = aiohttp.TCPConnector(limit=10, ssl=False)
        timeout = aiohttp.ClientTimeout(total=self.timeout)

        async with aiohttp.ClientSession(
            connector=connector,
            timeout=timeout,
            headers={'User-Agent': self.user_agent}
        ) as session:
            if parallel:
                tasks = [
                    self.fetch_supplier(session, supplier)
                    for supplier in suppliers
                    if supplier in self.sources
                ]
                fetch_results = await asyncio.gather(*tasks, return_exceptions=True)

                for supplier, result in zip(suppliers, fetch_results):
                    if isinstance(result, Exception):
                        results[supplier] = FetchResult(
                            success=False,
                            supplier=supplier,
                            error=str(result)
                        )
                    else:
                        results[supplier] = result
            else:
                for supplier in suppliers:
                    if supplier in self.sources:
                        try:
                            result = await self.fetch_supplier(session, supplier)
                            results[supplier] = result
                        except Exception as e:
                            results[supplier] = FetchResult(
                                success=False,
                                supplier=supplier,
                                error=str(e)
                            )

        return results

    async def fetch_supplier(
        self,
        session: aiohttp.ClientSession,
        supplier: str
    ) -> FetchResult:
        """
        Fetch sitemap for a single supplier.

        Args:
            session: aiohttp session
            supplier: Supplier key

        Returns:
            FetchResult with URLs
        """
        start_time = datetime.now()
        sitemap_url = self.sources.get(supplier)

        if not sitemap_url:
            return FetchResult(
                success=False,
                supplier=supplier,
                error=f"No sitemap URL configured for {supplier}"
            )

        try:
            # Fetch sitemap index
            content = await self._fetch_url(session, sitemap_url)
            if not content:
                return FetchResult(
                    success=False,
                    supplier=supplier,
                    error="Empty response from sitemap URL"
                )

            # Check if it's a sitemap index
            sitemap_urls = self._extract_sitemap_urls(content)

            all_urls = []

            if sitemap_urls:
                # It's an index, fetch product sitemaps
                product_sitemaps = self._filter_product_sitemaps(sitemap_urls)

                for sm_url in product_sitemaps:
                    try:
                        sm_content = await self._fetch_url(session, sm_url)
                        if sm_content:
                            urls = self.parser.extract_urls(sm_content)
                            all_urls.extend(urls)
                    except Exception:
                        continue  # Skip failed sub-sitemaps
            else:
                # It's a direct sitemap
                all_urls = self.parser.extract_urls(content)

            # Deduplicate
            all_urls = list(set(all_urls))

            elapsed = (datetime.now() - start_time).total_seconds()

            return FetchResult(
                success=True,
                supplier=supplier,
                urls=all_urls,
                fetch_time=elapsed,
                sitemap_urls=sitemap_urls or [sitemap_url]
            )

        except Exception as e:
            elapsed = (datetime.now() - start_time).total_seconds()
            return FetchResult(
                success=False,
                supplier=supplier,
                error=str(e),
                fetch_time=elapsed
            )

    async def _fetch_url(
        self,
        session: aiohttp.ClientSession,
        url: str
    ) -> Optional[str]:
        """Fetch URL with retry logic"""
        for attempt in range(self.max_retries):
            try:
                async with session.get(url) as response:
                    if response.status == 200:
                        return await response.text()
                    elif response.status == 404:
                        return None
                    else:
                        if attempt == self.max_retries - 1:
                            return None
                        await asyncio.sleep(1 * (attempt + 1))
            except asyncio.TimeoutError:
                if attempt == self.max_retries - 1:
                    raise
                await asyncio.sleep(1 * (attempt + 1))
            except Exception:
                if attempt == self.max_retries - 1:
                    raise
                await asyncio.sleep(1 * (attempt + 1))

        return None

    def _extract_sitemap_urls(self, content: str) -> List[str]:
        """Extract sitemap URLs from sitemap index"""
        urls = []

        # Check if it's a sitemap index
        if '<sitemapindex' not in content and '<sitemap>' not in content:
            return []

        # Extract sitemap locations
        pattern = r'<loc>\s*([^<]+\.xml[^<]*)\s*</loc>'
        matches = re.findall(pattern, content)

        for url in matches:
            url = url.strip()
            if url:
                urls.append(url)

        return urls

    def _filter_product_sitemaps(self, sitemap_urls: List[str]) -> List[str]:
        """Filter to only product-related sitemaps"""
        product_sitemaps = []

        for url in sitemap_urls:
            url_lower = url.lower()

            # Check exclusion patterns first
            excluded = False
            for pattern in self.EXCLUDE_PATTERNS:
                if pattern in url_lower:
                    excluded = True
                    break

            if excluded:
                continue

            # Check if it matches product patterns
            is_product = False
            for pattern in self.PRODUCT_PATTERNS:
                if pattern in url_lower:
                    is_product = True
                    break

            if is_product:
                product_sitemaps.append(url)

        # If no product sitemaps found, return all (some sites don't use clear naming)
        if not product_sitemaps and sitemap_urls:
            return sitemap_urls

        return product_sitemaps

    def fetch_sync(self, suppliers: List[str] = None) -> Dict[str, FetchResult]:
        """
        Synchronous fetching using urllib (no async).

        Use this when aiohttp is not available or in sync context.
        """
        if suppliers is None:
            suppliers = list(self.sources.keys())

        results = {}

        for supplier in suppliers:
            if supplier in self.sources:
                result = self._fetch_supplier_sync(supplier)
                results[supplier] = result

        return results

    def _fetch_supplier_sync(self, supplier: str) -> FetchResult:
        """Fetch sitemap for a single supplier synchronously"""
        start_time = datetime.now()
        sitemap_url = self.sources.get(supplier)

        if not sitemap_url:
            return FetchResult(
                success=False,
                supplier=supplier,
                error=f"No sitemap URL configured for {supplier}"
            )

        try:
            # Fetch sitemap
            content = self._fetch_url_sync(sitemap_url)
            if not content:
                return FetchResult(
                    success=False,
                    supplier=supplier,
                    error="Empty response from sitemap URL"
                )

            # Check if it's a sitemap index
            sitemap_urls = self._extract_sitemap_urls(content)

            all_urls = []

            if sitemap_urls:
                # It's an index, fetch product sitemaps
                product_sitemaps = self._filter_product_sitemaps(sitemap_urls)

                for sm_url in product_sitemaps:
                    try:
                        sm_content = self._fetch_url_sync(sm_url)
                        if sm_content:
                            urls = self.parser.extract_urls(sm_content)
                            all_urls.extend(urls)
                    except Exception:
                        continue
            else:
                # It's a direct sitemap
                all_urls = self.parser.extract_urls(content)

            # Deduplicate
            all_urls = list(set(all_urls))

            elapsed = (datetime.now() - start_time).total_seconds()

            return FetchResult(
                success=True,
                supplier=supplier,
                urls=all_urls,
                fetch_time=elapsed,
                sitemap_urls=sitemap_urls or [sitemap_url]
            )

        except Exception as e:
            elapsed = (datetime.now() - start_time).total_seconds()
            return FetchResult(
                success=False,
                supplier=supplier,
                error=str(e),
                fetch_time=elapsed
            )

    def _fetch_url_sync(self, url: str) -> Optional[str]:
        """Fetch URL synchronously using urllib"""
        # Create SSL context that doesn't verify certificates (for testing)
        ctx = ssl.create_default_context()
        ctx.check_hostname = False
        ctx.verify_mode = ssl.CERT_NONE

        headers = {'User-Agent': self.user_agent}
        request = urllib.request.Request(url, headers=headers)

        for attempt in range(self.max_retries):
            try:
                with urllib.request.urlopen(request, timeout=self.timeout, context=ctx) as response:
                    if response.status == 200:
                        return response.read().decode('utf-8')
                    elif response.status == 404:
                        return None
            except urllib.error.HTTPError as e:
                if e.code == 404:
                    return None
                if attempt == self.max_retries - 1:
                    raise
            except Exception:
                if attempt == self.max_retries - 1:
                    raise

        return None

    def fetch_async(self, suppliers: List[str] = None) -> Dict[str, FetchResult]:
        """
        Async wrapper - runs fetch_all in asyncio event loop.

        Requires aiohttp to be installed.
        """
        if not HAS_AIOHTTP:
            raise ImportError(
                "aiohttp is required for async fetching. "
                "Use fetch_sync() instead or install: pip install aiohttp"
            )
        return asyncio.run(self.fetch_all(suppliers))

    def load_sources_from_config(self, config_path: Path) -> None:
        """
        Load sitemap sources from config file.

        Args:
            config_path: Path to sitemaps.json
        """
        with open(config_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        sources = data.get('sources', {})
        for supplier, config in sources.items():
            if isinstance(config, str):
                self.sources[supplier] = config
            elif isinstance(config, dict):
                url = config.get('url', config.get('sitemap_url', ''))
                if url and config.get('enabled', True):
                    self.sources[supplier] = url

    def save_result(
        self,
        result: FetchResult,
        output_dir: Path,
        format: str = 'json'
    ) -> Path:
        """
        Save fetch result to file.

        Args:
            result: FetchResult to save
            output_dir: Directory to save to
            format: Output format ('json', 'txt', 'xml')

        Returns:
            Path to saved file
        """
        output_dir = Path(output_dir)
        output_dir.mkdir(parents=True, exist_ok=True)

        timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')

        if format == 'json':
            output_path = output_dir / f"{result.supplier}_urls_{timestamp}.json"
            data = {
                'supplier': result.supplier,
                'success': result.success,
                'url_count': result.url_count,
                'fetch_time': result.fetch_time,
                'fetched_at': datetime.now().isoformat(),
                'urls': result.urls,
            }
            with open(output_path, 'w', encoding='utf-8') as f:
                json.dump(data, f, indent=2, ensure_ascii=False)

        elif format == 'txt':
            output_path = output_dir / f"{result.supplier}_urls_{timestamp}.txt"
            with open(output_path, 'w', encoding='utf-8') as f:
                for url in result.urls:
                    f.write(url + '\n')

        elif format == 'xml':
            output_path = output_dir / f"{result.supplier}_sitemap_{timestamp}.xml"
            xml_content = self._urls_to_xml(result.urls)
            with open(output_path, 'w', encoding='utf-8') as f:
                f.write(xml_content)

        else:
            raise ValueError(f"Unknown format: {format}")

        return output_path

    def _urls_to_xml(self, urls: List[str]) -> str:
        """Convert URLs to standard XML sitemap format"""
        lines = [
            '<?xml version="1.0" encoding="UTF-8"?>',
            '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">',
        ]

        for url in urls:
            lines.append('  <url>')
            lines.append(f'    <loc>{url}</loc>')
            lines.append(f'    <lastmod>{datetime.now().strftime("%Y-%m-%d")}</lastmod>')
            lines.append('  </url>')

        lines.append('</urlset>')
        return '\n'.join(lines)
