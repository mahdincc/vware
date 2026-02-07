"""
Sitemap Standardizer - Convert various sitemap formats to standard XML

Supports converting from:
- Plain text URL lists
- Alternating URL/date format
- JSON product indices
- Non-standard XML formats

Outputs:
- Standard XML sitemap format
- Filtered for product URLs only
"""

from typing import List, Optional, Set, Callable
from pathlib import Path
from dataclasses import dataclass
from datetime import datetime
import re
import json

from .parser import SitemapParser, SitemapFormat, SitemapEntry


@dataclass
class StandardizeResult:
    """Result of standardization"""
    success: bool
    input_path: Path
    output_path: Optional[Path] = None
    input_format: SitemapFormat = SitemapFormat.UNKNOWN
    input_count: int = 0
    output_count: int = 0
    filtered_count: int = 0
    error: Optional[str] = None


class SitemapStandardizer:
    """
    Convert various sitemap formats to standard XML.

    Features:
    - Automatic format detection
    - URL filtering (product URLs only)
    - Deduplication
    - Standard XML output
    """

    # Default product URL patterns
    PRODUCT_URL_PATTERNS = [
        r'/product[-/]',
        r'/products/',
        r'/item/',
        r'/p/',
        r'/gsp-\d+',
        r'/dkp-\d+',
        r'product-single',
        r'/محصول/',
    ]

    # URLs to exclude
    EXCLUDE_PATTERNS = [
        r'/category/',
        r'/categories/',
        r'/tag/',
        r'/blog/',
        r'/news/',
        r'/page/',
        r'/about',
        r'/contact',
        r'/cart',
        r'/checkout',
        r'/account',
        r'/login',
        r'/register',
        r'/search',
        r'\.(jpg|jpeg|png|gif|pdf|css|js)$',
    ]

    def __init__(
        self,
        filter_products: bool = True,
        custom_include_patterns: List[str] = None,
        custom_exclude_patterns: List[str] = None
    ):
        """
        Initialize standardizer.

        Args:
            filter_products: Whether to filter for product URLs only
            custom_include_patterns: Additional patterns to include
            custom_exclude_patterns: Additional patterns to exclude
        """
        self.filter_products = filter_products
        self.parser = SitemapParser()

        # Compile patterns
        include_patterns = self.PRODUCT_URL_PATTERNS.copy()
        if custom_include_patterns:
            include_patterns.extend(custom_include_patterns)
        self.include_patterns = [re.compile(p, re.IGNORECASE) for p in include_patterns]

        exclude_patterns = self.EXCLUDE_PATTERNS.copy()
        if custom_exclude_patterns:
            exclude_patterns.extend(custom_exclude_patterns)
        self.exclude_patterns = [re.compile(p, re.IGNORECASE) for p in exclude_patterns]

    def standardize(
        self,
        input_path: Path,
        output_path: Path = None,
        supplier: str = None
    ) -> StandardizeResult:
        """
        Convert sitemap to standard XML format.

        Args:
            input_path: Path to input sitemap
            output_path: Path for output XML (auto-generated if None)
            supplier: Supplier name for output filename

        Returns:
            StandardizeResult with conversion details
        """
        input_path = Path(input_path)

        if not input_path.exists():
            return StandardizeResult(
                success=False,
                input_path=input_path,
                error=f"Input file not found: {input_path}"
            )

        try:
            # Read and detect format
            with open(input_path, 'r', encoding='utf-8') as f:
                content = f.read()

            format = self.parser.detect_format(content, input_path)

            # Parse entries
            entries = self.parser.parse(content, format)
            input_count = len(entries)

            # Extract URLs
            urls = [e.url for e in entries if e.url]

            # Filter if enabled
            if self.filter_products:
                filtered_urls = self._filter_product_urls(urls)
                filtered_count = input_count - len(filtered_urls)
            else:
                filtered_urls = urls
                filtered_count = 0

            # Deduplicate
            filtered_urls = list(dict.fromkeys(filtered_urls))

            # Generate output path
            if output_path is None:
                name = supplier or input_path.stem
                output_path = input_path.parent / f"{name}_standardized.xml"

            output_path = Path(output_path)

            # Write XML
            self._write_xml(filtered_urls, output_path)

            return StandardizeResult(
                success=True,
                input_path=input_path,
                output_path=output_path,
                input_format=format,
                input_count=input_count,
                output_count=len(filtered_urls),
                filtered_count=filtered_count,
            )

        except Exception as e:
            return StandardizeResult(
                success=False,
                input_path=input_path,
                error=str(e)
            )

    def standardize_multiple(
        self,
        input_paths: List[Path],
        output_dir: Path,
        supplier: str = None
    ) -> StandardizeResult:
        """
        Combine and standardize multiple sitemap files.

        Args:
            input_paths: List of input sitemap paths
            output_dir: Directory for output file
            supplier: Supplier name for output filename

        Returns:
            StandardizeResult with combined conversion details
        """
        all_urls = set()
        total_input = 0
        formats = set()

        for input_path in input_paths:
            try:
                with open(input_path, 'r', encoding='utf-8') as f:
                    content = f.read()

                format = self.parser.detect_format(content, input_path)
                formats.add(format)

                entries = self.parser.parse(content, format)
                total_input += len(entries)

                urls = [e.url for e in entries if e.url]
                all_urls.update(urls)

            except Exception:
                continue

        # Filter
        if self.filter_products:
            filtered_urls = self._filter_product_urls(list(all_urls))
        else:
            filtered_urls = list(all_urls)

        # Generate output path
        name = supplier or 'combined'
        output_path = Path(output_dir) / f"{name}_standardized.xml"
        output_path.parent.mkdir(parents=True, exist_ok=True)

        # Write XML
        self._write_xml(filtered_urls, output_path)

        return StandardizeResult(
            success=True,
            input_path=input_paths[0] if input_paths else Path('.'),
            output_path=output_path,
            input_format=list(formats)[0] if len(formats) == 1 else SitemapFormat.UNKNOWN,
            input_count=total_input,
            output_count=len(filtered_urls),
            filtered_count=total_input - len(filtered_urls),
        )

    def convert_format(
        self,
        input_path: Path,
        output_format: str,
        output_path: Path = None
    ) -> StandardizeResult:
        """
        Convert sitemap to a specific format.

        Args:
            input_path: Path to input sitemap
            output_format: Target format ('xml', 'txt', 'json')
            output_path: Path for output file

        Returns:
            StandardizeResult
        """
        input_path = Path(input_path)

        try:
            with open(input_path, 'r', encoding='utf-8') as f:
                content = f.read()

            entries = self.parser.parse(content)
            urls = [e.url for e in entries if e.url]

            if self.filter_products:
                urls = self._filter_product_urls(urls)

            # Generate output path
            if output_path is None:
                suffix = {'xml': '.xml', 'txt': '.txt', 'json': '.json'}
                output_path = input_path.with_suffix(suffix.get(output_format, '.txt'))

            output_path = Path(output_path)

            # Write output
            if output_format == 'xml':
                self._write_xml(urls, output_path)
            elif output_format == 'txt':
                self._write_text(urls, output_path)
            elif output_format == 'json':
                self._write_json(urls, output_path)
            else:
                raise ValueError(f"Unknown format: {output_format}")

            return StandardizeResult(
                success=True,
                input_path=input_path,
                output_path=output_path,
                input_count=len(entries),
                output_count=len(urls),
            )

        except Exception as e:
            return StandardizeResult(
                success=False,
                input_path=input_path,
                error=str(e)
            )

    def _filter_product_urls(self, urls: List[str]) -> List[str]:
        """Filter URLs to only include product pages"""
        filtered = []

        for url in urls:
            # Check exclusions first
            excluded = False
            for pattern in self.exclude_patterns:
                if pattern.search(url):
                    excluded = True
                    break

            if excluded:
                continue

            # Check inclusions
            included = False
            for pattern in self.include_patterns:
                if pattern.search(url):
                    included = True
                    break

            if included:
                filtered.append(url)

        return filtered

    def _write_xml(self, urls: List[str], output_path: Path) -> None:
        """Write URLs as standard XML sitemap"""
        lines = [
            '<?xml version="1.0" encoding="UTF-8"?>',
            '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">',
        ]

        lastmod = datetime.now().strftime('%Y-%m-%d')

        for url in urls:
            # Escape special XML characters
            url_escaped = (
                url.replace('&', '&amp;')
                   .replace('<', '&lt;')
                   .replace('>', '&gt;')
                   .replace('"', '&quot;')
                   .replace("'", '&apos;')
            )
            lines.append('  <url>')
            lines.append(f'    <loc>{url_escaped}</loc>')
            lines.append(f'    <lastmod>{lastmod}</lastmod>')
            lines.append('  </url>')

        lines.append('</urlset>')

        with open(output_path, 'w', encoding='utf-8') as f:
            f.write('\n'.join(lines))

    def _write_text(self, urls: List[str], output_path: Path) -> None:
        """Write URLs as plain text"""
        with open(output_path, 'w', encoding='utf-8') as f:
            for url in urls:
                f.write(url + '\n')

    def _write_json(self, urls: List[str], output_path: Path) -> None:
        """Write URLs as JSON"""
        data = {
            'generated_at': datetime.now().isoformat(),
            'url_count': len(urls),
            'urls': urls,
        }

        with open(output_path, 'w', encoding='utf-8') as f:
            json.dump(data, f, indent=2, ensure_ascii=False)

    def add_include_pattern(self, pattern: str) -> None:
        """Add a URL pattern to include"""
        self.include_patterns.append(re.compile(pattern, re.IGNORECASE))

    def add_exclude_pattern(self, pattern: str) -> None:
        """Add a URL pattern to exclude"""
        self.exclude_patterns.append(re.compile(pattern, re.IGNORECASE))

    def filter_urls_for_supplier(
        self,
        urls: List[str],
        supplier: str
    ) -> List[str]:
        """
        Filter URLs for a specific supplier.

        Uses supplier-specific patterns if available.
        """
        # Supplier-specific domain patterns
        domain_patterns = {
            'technolife': r'technolife\.com',
            'farnaa': r'farnaa\.com',
            'digikala': r'digikala\.com',
            'mobile140': r'mobile140\.com',
            'lipak': r'lipak\.com',
            'zitro': r'zitro\.ir',
        }

        pattern = domain_patterns.get(supplier)
        if pattern:
            regex = re.compile(pattern, re.IGNORECASE)
            urls = [u for u in urls if regex.search(u)]

        return self._filter_product_urls(urls)
