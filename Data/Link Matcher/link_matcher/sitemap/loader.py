"""
Sitemap Loader - Load sitemaps from files or URLs

Handles:
- Local file loading
- Multiple file formats (via parser)
- URL list extraction
"""

from typing import List, Optional
from pathlib import Path

from .parser import SitemapParser, SitemapEntry, SitemapFormat


class SitemapLoader:
    """
    Load sitemaps from various sources.

    Supports loading from:
    - Local files (XML, text, JSON)
    - Directories (loads all sitemap files)
    """

    def __init__(self):
        self.parser = SitemapParser()

    def load_file(self, file_path: Path) -> List[SitemapEntry]:
        """
        Load sitemap from file.

        Args:
            file_path: Path to sitemap file

        Returns:
            List of SitemapEntry objects
        """
        return self.parser.parse_file(file_path)

    def load_urls(self, file_path: Path) -> List[str]:
        """
        Load URLs from sitemap file.

        Args:
            file_path: Path to sitemap file

        Returns:
            List of URL strings
        """
        entries = self.load_file(file_path)
        return [e.url for e in entries]

    def load_directory(self, dir_path: Path, pattern: str = '*sitemap*') -> List[SitemapEntry]:
        """
        Load all sitemaps from a directory.

        Args:
            dir_path: Directory path
            pattern: Glob pattern for sitemap files

        Returns:
            Combined list of SitemapEntry objects
        """
        entries = []

        for file_path in dir_path.glob(pattern):
            if file_path.is_file():
                try:
                    file_entries = self.load_file(file_path)
                    entries.extend(file_entries)
                except Exception as e:
                    print(f"Warning: Failed to load {file_path}: {e}")

        return entries

    def load_json_index(self, json_path: Path) -> List[str]:
        """
        Load URLs from a JSON index file.

        Expects format:
        {
            "Products": [{"Url": "..."}, ...]
        }

        Args:
            json_path: Path to JSON index

        Returns:
            List of URLs
        """
        import json

        with open(json_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        urls = []
        products = data.get('Products', [])
        for p in products:
            url = p.get('Url', '')
            if url:
                urls.append(url)

        return urls

    def load_multiple_files(self, file_paths: List[Path]) -> List[str]:
        """
        Load URLs from multiple files.

        Args:
            file_paths: List of file paths

        Returns:
            Combined list of URLs (deduplicated)
        """
        all_urls = set()

        for file_path in file_paths:
            try:
                urls = self.load_urls(file_path)
                all_urls.update(urls)
            except Exception as e:
                print(f"Warning: Failed to load {file_path}: {e}")

        return list(all_urls)

    def detect_format(self, file_path: Path) -> SitemapFormat:
        """
        Detect format of sitemap file.

        Args:
            file_path: Path to sitemap file

        Returns:
            Detected SitemapFormat
        """
        with open(file_path, 'r', encoding='utf-8') as f:
            content = f.read(1000)  # Read first 1000 chars

        return self.parser.detect_format(content, file_path)

    def count_urls(self, file_path: Path) -> int:
        """
        Count URLs in sitemap file.

        Args:
            file_path: Path to sitemap file

        Returns:
            Number of URLs
        """
        urls = self.load_urls(file_path)
        return len(urls)
