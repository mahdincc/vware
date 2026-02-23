"""
Indexer - Build searchable product index from sitemap data

Creates multiple lookup structures:
- by_brand: Products grouped by brand
- by_token: Inverted index of tokens to URLs
- by_model: Products grouped by model code
- all_urls: List of all product URLs
"""

import json
from typing import Dict, List, Set, Optional
from pathlib import Path
from dataclasses import dataclass, field
from collections import defaultdict

from .tokenizer import Tokenizer, TokenResult


@dataclass
class ProductEntry:
    """A product in the index"""
    url: str
    slug: str
    tokens: Set[str] = field(default_factory=set)
    brand: Optional[str] = None
    model: Optional[str] = None
    model_number: Optional[str] = None  # Extracted number (e.g., "61" from C61)
    model_suffix: Optional[str] = None  # Extracted suffix (e.g., "pro", "fe")
    storage_gb: Optional[int] = None
    ram_gb: Optional[int] = None
    category: Optional[str] = None
    detected_category: Optional[str] = None  # Category detected from URL
    is_persian: bool = False
    is_secondhand: bool = False  # True if appears to be used/refurbished
    distinctive_tokens: Set[str] = field(default_factory=set)  # Must-match tokens
    network_type: Optional[str] = None  # wifi, cellular, 5g, etc.


@dataclass
class IndexStats:
    """Statistics about the product index"""
    total_products: int = 0
    brands: Dict[str, int] = field(default_factory=dict)
    categories: Dict[str, int] = field(default_factory=dict)
    tokens_count: int = 0
    avg_tokens_per_product: float = 0.0


class ProductIndex:
    """
    Searchable product index built from sitemap data.

    Supports multiple lookup strategies:
    - Brand-based filtering
    - Token-based search (inverted index)
    - Model code lookup
    """

    def __init__(self, supplier_key: str = None):
        self.supplier_key = supplier_key
        self.tokenizer = Tokenizer()

        # Main storage
        self.products: List[ProductEntry] = []

        # Lookup structures
        self.by_brand: Dict[str, List[int]] = defaultdict(list)  # brand -> product indices
        self.by_token: Dict[str, List[int]] = defaultdict(list)  # token -> product indices
        self.by_model: Dict[str, List[int]] = defaultdict(list)  # model -> product indices
        self.url_to_idx: Dict[str, int] = {}  # url -> product index

        # Stats
        self._stats = IndexStats()

    def build_from_urls(self, urls: List[str]) -> 'ProductIndex':
        """
        Build index from list of URLs.

        Args:
            urls: List of product URLs

        Returns:
            Self for chaining
        """
        for url in urls:
            self.add_product(url)

        self._compute_stats()
        return self

    def build_from_json(self, json_path: Path) -> 'ProductIndex':
        """
        Build index from JSON file (e.g., supplier_index.json).

        Expects JSON format:
        {
            "Products": [
                {"Url": "...", "Brand": "...", "StorageGb": 128, ...},
                ...
            ]
        }
        """
        with open(json_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        products = data.get('Products', [])
        for p in products:
            url = p.get('Url', '')
            if url:
                # Use pre-extracted data if available
                entry = ProductEntry(
                    url=url,
                    slug=p.get('Slug', ''),
                    brand=p.get('Brand'),
                    storage_gb=p.get('StorageGb'),
                    ram_gb=p.get('RamGb'),
                    category=p.get('Category'),
                    is_persian=p.get('IsPersian', False),
                )

                # Tokenize
                token_result = self.tokenizer.tokenize_url(url, self.supplier_key)
                entry.tokens = token_result.tokens
                entry.model = entry.model or token_result.model

                self._add_entry(entry)

        self._compute_stats()
        return self

    def add_product(self, url: str) -> int:
        """
        Add a product URL to the index.

        Args:
            url: Product URL

        Returns:
            Index of the added product
        """
        # Tokenize URL
        token_result = self.tokenizer.tokenize_url(url, self.supplier_key)

        entry = ProductEntry(
            url=url,
            slug=url.split('/')[-1] if '/' in url else url,
            tokens=token_result.tokens,
            brand=token_result.brand,
            model=token_result.model,
            model_number=token_result.model_number,
            model_suffix=token_result.model_suffix,
            storage_gb=token_result.storage_gb,
            ram_gb=token_result.ram_gb,
            is_persian=token_result.is_persian,
            is_secondhand=token_result.is_secondhand,
            distinctive_tokens=token_result.distinctive_tokens or set(),
            detected_category=token_result.detected_category,
            network_type=token_result.network_type,
        )

        return self._add_entry(entry)

    def _add_entry(self, entry: ProductEntry) -> int:
        """Add a ProductEntry to the index"""
        idx = len(self.products)
        self.products.append(entry)
        self.url_to_idx[entry.url] = idx

        # Update lookups
        if entry.brand:
            self.by_brand[entry.brand.lower()].append(idx)

        if entry.model:
            self.by_model[entry.model.lower()].append(idx)

        for token in entry.tokens:
            self.by_token[token].append(idx)

        return idx

    def search(
        self,
        tokens: Set[str] = None,
        brand: str = None,
        model: str = None,
        storage_gb: int = None,
        ram_gb: int = None,
        limit: int = 100
    ) -> List[ProductEntry]:
        """
        Search for products matching criteria.

        Args:
            tokens: Required tokens (finds products with any matching token)
            brand: Filter by brand
            model: Filter by model
            storage_gb: Filter by storage
            ram_gb: Filter by RAM
            limit: Maximum results

        Returns:
            List of matching ProductEntry objects
        """
        candidates = None

        # Brand filter
        if brand:
            brand_indices = set(self.by_brand.get(brand.lower(), []))
            candidates = brand_indices if candidates is None else candidates & brand_indices

        # Model filter
        if model:
            model_indices = set(self.by_model.get(model.lower(), []))
            candidates = model_indices if candidates is None else candidates & model_indices

        # Token filter (union of all token matches)
        if tokens:
            token_indices = set()
            for token in tokens:
                token_indices.update(self.by_token.get(token, set()))
            candidates = token_indices if candidates is None else candidates & token_indices

        # If no filters, use all products
        if candidates is None:
            candidates = set(range(len(self.products)))

        # Apply spec filters
        results = []
        for idx in candidates:
            product = self.products[idx]

            # Storage filter
            if storage_gb and product.storage_gb and product.storage_gb != storage_gb:
                continue

            # RAM filter
            if ram_gb and product.ram_gb and product.ram_gb != ram_gb:
                continue

            results.append(product)

            if len(results) >= limit:
                break

        return results

    def get_candidates_for_row(
        self,
        row_tokens: TokenResult,
        limit: int = 500
    ) -> List[ProductEntry]:
        """
        Get candidate products for a CSV row.

        Uses brand filtering if available, otherwise token-based search.
        Ranks candidates by token overlap count for better matching.
        """
        # Get all matching candidates first
        # Use high limit to ensure we don't miss good matches before ranking
        search_limit = max(limit * 20, 500)

        if row_tokens.brand:
            candidates = self.search(
                tokens=row_tokens.tokens,
                brand=row_tokens.brand,
                storage_gb=row_tokens.storage_gb,
                ram_gb=row_tokens.ram_gb,
                limit=search_limit
            )
            if not candidates:
                # Fall back to token-based search without brand
                candidates = self.search(
                    tokens=row_tokens.tokens,
                    storage_gb=row_tokens.storage_gb,
                    ram_gb=row_tokens.ram_gb,
                    limit=search_limit
                )
        else:
            candidates = self.search(
                tokens=row_tokens.tokens,
                storage_gb=row_tokens.storage_gb,
                ram_gb=row_tokens.ram_gb,
                limit=search_limit
            )

        if not candidates:
            return []

        # Distinctive tokens that MUST match if present in query
        # These are product-specific identifiers
        distinctive_tokens = {'fe', 'ultra', 'classic', 'pro', 'max', 'plus', 'mini',
                             'lite', 'note', 'fold', 'flip', 'se', 'edge', 'active'}

        # Year tokens - must match if present
        year_tokens = {'2020', '2021', '2022', '2023', '2024', '2025', '2026'}

        # Size tokens (mm) - must match if present
        size_tokens = {'40mm', '41mm', '42mm', '43mm', '44mm', '45mm', '46mm', '47mm', '49mm'}

        # Product type tokens that indicate category
        product_type_tokens = {'watch', 'phone', 'mobile', 'tablet', 'buds', 'pods',
                              'smartwatch', 'earbuds', 'headphone', 'charger', 'cable'}

        # Find distinctive tokens in the query
        query_distinctive = row_tokens.tokens & distinctive_tokens
        query_product_type = row_tokens.tokens & product_type_tokens
        query_years = row_tokens.tokens & year_tokens
        query_sizes = row_tokens.tokens & size_tokens

        # Rank by weighted token overlap (higher is better)
        def overlap_score(product: ProductEntry) -> float:
            overlap = row_tokens.tokens & product.tokens
            score = float(len(overlap))

            # Big bonus if candidate has ALL distinctive tokens from query
            if query_distinctive:
                candidate_distinctive = product.tokens & distinctive_tokens
                matched_distinctive = query_distinctive & candidate_distinctive
                if matched_distinctive == query_distinctive:
                    score += 10  # All distinctive tokens match
                elif matched_distinctive:
                    score += 5 * len(matched_distinctive)  # Partial match
                # Penalty if query has distinctive but candidate doesn't
                missing = query_distinctive - candidate_distinctive
                if missing:
                    score -= 5 * len(missing)

            # Year tokens must match exactly if present
            if query_years:
                candidate_years = product.tokens & year_tokens
                if query_years == candidate_years:
                    score += 15  # Year matches exactly
                elif query_years & candidate_years:
                    score += 5  # Partial year match
                else:
                    score -= 20  # Year mismatch - strong penalty

            # Size tokens must match exactly if present
            if query_sizes:
                candidate_sizes = product.tokens & size_tokens
                if query_sizes == candidate_sizes:
                    score += 15  # Size matches exactly
                elif query_sizes & candidate_sizes:
                    score += 5  # Partial size match
                else:
                    score -= 20  # Size mismatch - strong penalty

            # Bonus for matching product type tokens (e.g., 'watch' in both)
            if query_product_type:
                candidate_product_type = product.tokens & product_type_tokens
                matched_type = query_product_type & candidate_product_type
                score += 3 * len(matched_type)  # +3 for each matching type token

            # Bonus for model match
            if row_tokens.model and product.model:
                if row_tokens.model.lower() == product.model.lower():
                    score += 10

            return score

        candidates.sort(key=overlap_score, reverse=True)
        return candidates[:limit]

    def get_all_urls(self) -> List[str]:
        """Get all URLs in the index"""
        return [p.url for p in self.products]

    def get_product(self, url: str) -> Optional[ProductEntry]:
        """Get product by URL"""
        idx = self.url_to_idx.get(url)
        return self.products[idx] if idx is not None else None

    def _compute_stats(self) -> None:
        """Compute index statistics"""
        self._stats.total_products = len(self.products)

        # Brand counts
        for brand, indices in self.by_brand.items():
            self._stats.brands[brand] = len(indices)

        # Token count
        self._stats.tokens_count = len(self.by_token)

        # Avg tokens per product
        total_tokens = sum(len(p.tokens) for p in self.products)
        self._stats.avg_tokens_per_product = (
            total_tokens / max(len(self.products), 1)
        )

    def get_stats(self) -> IndexStats:
        """Get index statistics"""
        return self._stats

    def __len__(self) -> int:
        return len(self.products)

    def __iter__(self):
        return iter(self.products)
