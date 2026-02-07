"""
Sitemap Parser - Parse different sitemap formats

Supports:
- Standard XML sitemaps
- Plain text URL lists
- Alternating URL/lastmod format
- JSON product indices
"""

import re
import json
from typing import List, Optional
from pathlib import Path
from dataclasses import dataclass
from enum import Enum


class SitemapFormat(Enum):
    """Supported sitemap formats"""
    XML = 'xml'
    TEXT = 'text'
    ALTERNATING = 'alternating'  # URL then lastmod on alternating lines
    JSON = 'json'
    UNKNOWN = 'unknown'


@dataclass
class SitemapEntry:
    """A single entry from a sitemap"""
    url: str
    lastmod: Optional[str] = None
    priority: Optional[float] = None
    changefreq: Optional[str] = None


class SitemapParser:
    """
    Parse sitemaps in various formats.

    Automatically detects format and extracts URLs.
    """

    def detect_format(self, content: str, file_path: Path = None) -> SitemapFormat:
        """
        Detect sitemap format from content.

        Args:
            content: File content
            file_path: Optional file path for extension hint

        Returns:
            Detected SitemapFormat
        """
        # Check file extension
        if file_path:
            suffix = file_path.suffix.lower()
            if suffix == '.xml':
                return SitemapFormat.XML
            if suffix == '.json':
                return SitemapFormat.JSON

        # Check content
        content_start = content[:500].strip()

        # XML check
        if content_start.startswith('<?xml') or '<urlset' in content_start:
            return SitemapFormat.XML

        # JSON check
        if content_start.startswith('{') or content_start.startswith('['):
            try:
                json.loads(content)
                return SitemapFormat.JSON
            except json.JSONDecodeError:
                pass

        # Check for alternating format (URL then date)
        lines = content.strip().split('\n')
        if len(lines) >= 4:
            # Check if odd lines are URLs and even lines are dates
            if (lines[0].startswith('http') and
                not lines[1].startswith('http') and
                lines[2].startswith('http')):
                return SitemapFormat.ALTERNATING

        # Plain text (one URL per line)
        if lines and lines[0].startswith('http'):
            return SitemapFormat.TEXT

        return SitemapFormat.UNKNOWN

    def parse(self, content: str, format: SitemapFormat = None) -> List[SitemapEntry]:
        """
        Parse sitemap content.

        Args:
            content: Sitemap content
            format: Optional format hint (auto-detected if not provided)

        Returns:
            List of SitemapEntry objects
        """
        if format is None:
            format = self.detect_format(content)

        if format == SitemapFormat.XML:
            return self._parse_xml(content)
        elif format == SitemapFormat.JSON:
            return self._parse_json(content)
        elif format == SitemapFormat.ALTERNATING:
            return self._parse_alternating(content)
        elif format == SitemapFormat.TEXT:
            return self._parse_text(content)
        else:
            # Try text format as fallback
            return self._parse_text(content)

    def parse_file(self, file_path: Path) -> List[SitemapEntry]:
        """
        Parse sitemap file.

        Args:
            file_path: Path to sitemap file

        Returns:
            List of SitemapEntry objects
        """
        with open(file_path, 'r', encoding='utf-8') as f:
            content = f.read()

        format = self.detect_format(content, file_path)
        return self.parse(content, format)

    def _parse_xml(self, content: str) -> List[SitemapEntry]:
        """Parse XML sitemap"""
        entries = []

        # Extract URLs with regex (avoids lxml dependency)
        url_pattern = r'<loc>\s*([^<]+)\s*</loc>'
        lastmod_pattern = r'<lastmod>\s*([^<]+)\s*</lastmod>'
        priority_pattern = r'<priority>\s*([^<]+)\s*</priority>'
        changefreq_pattern = r'<changefreq>\s*([^<]+)\s*</changefreq>'

        # Split by <url> tags
        url_blocks = re.split(r'<url[^>]*>', content)

        for block in url_blocks[1:]:  # Skip first empty block
            url_match = re.search(url_pattern, block)
            if not url_match:
                continue

            url = url_match.group(1).strip()

            lastmod_match = re.search(lastmod_pattern, block)
            priority_match = re.search(priority_pattern, block)
            changefreq_match = re.search(changefreq_pattern, block)

            entries.append(SitemapEntry(
                url=url,
                lastmod=lastmod_match.group(1).strip() if lastmod_match else None,
                priority=float(priority_match.group(1)) if priority_match else None,
                changefreq=changefreq_match.group(1).strip() if changefreq_match else None,
            ))

        return entries

    def _parse_json(self, content: str) -> List[SitemapEntry]:
        """Parse JSON sitemap/index"""
        entries = []
        data = json.loads(content)

        # Handle different JSON structures
        if isinstance(data, dict):
            # Check for Products array
            products = data.get('Products', data.get('products', []))
            if products:
                for p in products:
                    url = p.get('Url', p.get('url', ''))
                    if url:
                        entries.append(SitemapEntry(url=url))
            # Check for urls array
            urls = data.get('urls', data.get('Urls', []))
            for url in urls:
                if isinstance(url, str):
                    entries.append(SitemapEntry(url=url))
                elif isinstance(url, dict):
                    entries.append(SitemapEntry(
                        url=url.get('url', url.get('Url', '')),
                        lastmod=url.get('lastmod'),
                    ))
        elif isinstance(data, list):
            for item in data:
                if isinstance(item, str):
                    entries.append(SitemapEntry(url=item))
                elif isinstance(item, dict):
                    url = item.get('Url', item.get('url', ''))
                    if url:
                        entries.append(SitemapEntry(url=url))

        return entries

    def _parse_alternating(self, content: str) -> List[SitemapEntry]:
        """Parse alternating URL/lastmod format"""
        entries = []
        lines = content.strip().split('\n')

        i = 0
        while i < len(lines):
            line = lines[i].strip()
            if line.startswith('http'):
                lastmod = None
                if i + 1 < len(lines) and not lines[i + 1].strip().startswith('http'):
                    lastmod = lines[i + 1].strip()
                    i += 1
                entries.append(SitemapEntry(url=line, lastmod=lastmod))
            i += 1

        return entries

    def _parse_text(self, content: str) -> List[SitemapEntry]:
        """Parse plain text URL list"""
        entries = []

        for line in content.strip().split('\n'):
            line = line.strip()
            if line.startswith('http'):
                entries.append(SitemapEntry(url=line))

        return entries

    def extract_urls(self, content: str, format: SitemapFormat = None) -> List[str]:
        """
        Extract just URLs from sitemap.

        Convenience method that returns only URL strings.
        """
        entries = self.parse(content, format)
        return [e.url for e in entries]
