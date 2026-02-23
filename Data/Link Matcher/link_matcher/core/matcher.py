"""
Matcher - Main orchestrator for link matching

Coordinates:
1. Index building from sitemap
2. Cross-supplier correlation (if available)
3. Direct matching with scoring
4. Hybrid matching combining both methods
5. Result output with QC
"""

from typing import Dict, List, Optional, Tuple
from pathlib import Path
from dataclasses import dataclass, field
import json

from .tokenizer import Tokenizer, TokenResult
from .scorer import ProductScorer, ScoreResult, ScoringConfig
from .indexer import ProductIndex, ProductEntry
from .hybrid_matcher import HybridMatcher, HybridMatchResult
from .cross_supplier import CrossSupplierIndex, build_cross_supplier_index
from ..utils.csv_handler import CSVHandler
from ..utils.constants import SUPPLIER_COLUMNS


@dataclass
class MatchResult:
    """Result of matching a single row"""
    snappshop_id: str
    url: Optional[str] = None
    score: float = 0.0
    confidence: str = 'NONE'
    method: str = 'no_match'
    reasons: List[str] = field(default_factory=list)
    conflict: Optional[str] = None
    existing_url: Optional[str] = None
    is_new: bool = False


@dataclass
class MatcherStats:
    """Statistics from a matching run"""
    total_rows: int = 0
    already_filled: int = 0
    new_matches: int = 0
    no_match: int = 0
    conflicts: int = 0
    excluded_urls_loaded: int = 0  # URLs excluded from matching
    by_confidence: Dict[str, int] = field(default_factory=dict)
    by_method: Dict[str, int] = field(default_factory=dict)


@dataclass
class SupplierConfig:
    """Configuration for a supplier"""
    key: str
    name: str
    link_column: str
    color_column: str
    sitemap_path: Optional[Path] = None
    index_path: Optional[Path] = None
    url_prefix: str = ''
    domain: str = ''


class LinkMatcher:
    """
    Main link matching orchestrator.

    Supports:
    - Direct matching (token-based)
    - Cross-supplier correlation (hybrid matching)
    - Configurable per supplier
    - URL exclusion (to avoid re-matching already assigned URLs)
    """

    def __init__(
        self,
        supplier_config: SupplierConfig,
        scoring_config: ScoringConfig = None,
        use_cross_supplier: bool = True
    ):
        self.supplier_config = supplier_config
        self.scoring_config = scoring_config or ScoringConfig()
        self.use_cross_supplier = use_cross_supplier

        self.tokenizer = Tokenizer()
        self.scorer = ProductScorer(self.scoring_config)
        self.index: Optional[ProductIndex] = None
        self.hybrid_matcher: Optional[HybridMatcher] = None

        # URLs to exclude from matching (already assigned in Robot sheet)
        self._excluded_urls: set = set()

        self._stats = MatcherStats()

    def load_index(self, source: Path = None) -> 'LinkMatcher':
        """
        Load product index from file.

        Args:
            source: Path to sitemap/index file. If None, uses config path.

        Returns:
            Self for chaining
        """
        source = source or self.supplier_config.index_path or self.supplier_config.sitemap_path

        if not source or not source.exists():
            raise FileNotFoundError(f"Index source not found: {source}")

        self.index = ProductIndex(self.supplier_config.key)

        if source.suffix == '.json':
            self.index.build_from_json(source)
        else:
            # Assume it's a text file with URLs
            urls = self._load_urls_from_file(source)
            self.index.build_from_urls(urls)

        return self

    def load_excluded_urls(self, source) -> 'LinkMatcher':
        """
        Load URLs to exclude from matching.

        These are URLs already assigned in the Robot sheet or other
        sources that should not be suggested again.

        Args:
            source: Can be:
                - Path to text file (one URL per line)
                - Path to CSV file (extracts URLs from link columns)
                - Set or list of URLs
                - Path to JSON file with URL list

        Returns:
            Self for chaining
        """
        if isinstance(source, (set, list)):
            self._excluded_urls.update(self._normalize_urls(source))
            return self

        source = Path(source) if not isinstance(source, Path) else source

        if not source.exists():
            return self  # No exclusion file - continue without

        if source.suffix == '.txt':
            # Text file with one URL per line
            with open(source, 'r', encoding='utf-8') as f:
                urls = [line.strip() for line in f if line.strip().startswith('http')]
            self._excluded_urls.update(self._normalize_urls(urls))

        elif source.suffix == '.csv':
            # CSV file - extract URLs from all link columns
            urls = self._extract_urls_from_csv(source)
            self._excluded_urls.update(self._normalize_urls(urls))

        elif source.suffix == '.json':
            # JSON file with URL list
            with open(source, 'r', encoding='utf-8') as f:
                data = json.load(f)
                if isinstance(data, list):
                    self._excluded_urls.update(self._normalize_urls(data))
                elif isinstance(data, dict) and 'urls' in data:
                    self._excluded_urls.update(self._normalize_urls(data['urls']))

        return self

    def _normalize_urls(self, urls) -> set:
        """Normalize URLs for comparison (lowercase, strip trailing slash)."""
        normalized = set()
        for url in urls:
            if url and isinstance(url, str):
                url = url.lower().strip().rstrip('/')
                if url.startswith('http'):
                    normalized.add(url)
        return normalized

    def _extract_urls_from_csv(self, csv_path: Path) -> List[str]:
        """Extract all URLs from a CSV file's link columns."""
        urls = []
        rows = CSVHandler.read_all(csv_path)

        for row in rows:
            for key, value in row.items():
                # Check if column is a link column
                if 'link' in key.lower() and value:
                    value = str(value).strip()
                    if value.startswith('http'):
                        urls.append(value)

        return urls

    def is_url_excluded(self, url: str) -> bool:
        """Check if a URL is in the exclusion list."""
        if not url:
            return False
        normalized = url.lower().strip().rstrip('/')
        return normalized in self._excluded_urls

    def get_excluded_count(self) -> int:
        """Get the number of excluded URLs."""
        return len(self._excluded_urls)

    def load_cross_supplier_index(self, csv_path: Path) -> 'LinkMatcher':
        """
        Load cross-supplier index for hybrid matching.

        Args:
            csv_path: Path to master CSV with existing links

        Returns:
            Self for chaining
        """
        if not self.use_cross_supplier:
            return self

        cross_index = build_cross_supplier_index(
            csv_path=str(csv_path),
            exclude_supplier=self.supplier_config.key
        )

        self.hybrid_matcher = HybridMatcher(
            cross_index=cross_index,
            supplier_key=self.supplier_config.key,
            scoring_config=self.scoring_config
        )

        return self

    def match_row(self, row: Dict) -> MatchResult:
        """
        Match a single CSV row.

        Args:
            row: CSV row dictionary

        Returns:
            MatchResult with match details
        """
        snappshop_id = row.get('6-Snappshop ID', '').strip()
        existing_url = row.get(self.supplier_config.link_column, '').strip()
        existing_color = row.get(self.supplier_config.color_column, '').strip()

        result = MatchResult(snappshop_id=snappshop_id)
        result.existing_url = existing_url if existing_url else None

        # Skip if already filled (not by bot)
        if existing_url and 'byBot' not in existing_color:
            result.method = 'already_filled'
            result.url = existing_url
            return result

        if not self.index:
            result.method = 'no_index'
            return result

        # Get all candidate URLs
        candidate_urls = self.index.get_all_urls()

        # Use hybrid matching if available
        if self.hybrid_matcher:
            hybrid_result = self.hybrid_matcher.find_match(
                row=row,
                candidate_urls=candidate_urls,
                direct_matcher_func=lambda r: self._direct_match(r)
            )

            result.url = hybrid_result.match
            result.score = hybrid_result.score
            result.confidence = hybrid_result.confidence
            result.method = hybrid_result.method
            result.reasons = hybrid_result.reasons
            result.conflict = hybrid_result.conflict
            result.is_new = hybrid_result.match is not None

        else:
            # Direct matching only
            direct_result = self._direct_match(row)
            result.url = direct_result.match
            result.score = direct_result.score
            result.confidence = 'MEDIUM' if direct_result.score >= 60 else 'LOW'
            result.method = 'direct_only'
            result.reasons = direct_result.reasons
            result.is_new = direct_result.match is not None

        return result

    def match_all(
        self,
        rows: List[Dict],
        progress_callback=None
    ) -> List[MatchResult]:
        """
        Match all rows.

        Args:
            rows: List of CSV row dictionaries
            progress_callback: Optional callback(current, total)

        Returns:
            List of MatchResults
        """
        results = []
        total = len(rows)

        self._stats = MatcherStats(total_rows=total)

        for i, row in enumerate(rows):
            result = self.match_row(row)
            results.append(result)

            # Update stats
            self._update_stats(result)

            if progress_callback and (i + 1) % 100 == 0:
                progress_callback(i + 1, total)

        return results

    def run(
        self,
        input_csv: Path,
        output_dir: Path,
        cross_supplier_csv: Path = None
    ) -> Tuple[Path, MatcherStats]:
        """
        Execute full matching pipeline.

        Args:
            input_csv: Path to input CSV
            output_dir: Directory for output files
            cross_supplier_csv: Optional path to CSV for cross-supplier index

        Returns:
            Tuple of (output_path, stats)
        """
        # Load data
        rows = CSVHandler.read_all(input_csv)

        # Load cross-supplier index if available
        if cross_supplier_csv and self.use_cross_supplier:
            self.load_cross_supplier_index(cross_supplier_csv)

        # Match all rows
        results = self.match_all(rows)

        # Update rows with results
        for row, result in zip(rows, results):
            if result.is_new and result.url:
                row[self.supplier_config.link_column] = result.url
                row[self.supplier_config.color_column] = f'byBot:{result.confidence}'

        # Write output
        output_dir = Path(output_dir)
        output_dir.mkdir(parents=True, exist_ok=True)

        output_path = output_dir / f'Result_Template_{self.supplier_config.key}_filled.csv'
        CSVHandler.write(output_path, rows)

        # Write stats
        stats_path = output_dir / f'{self.supplier_config.key}_stats.json'
        with open(stats_path, 'w') as f:
            json.dump({
                'total_rows': self._stats.total_rows,
                'already_filled': self._stats.already_filled,
                'new_matches': self._stats.new_matches,
                'no_match': self._stats.no_match,
                'conflicts': self._stats.conflicts,
                'excluded_urls_loaded': self.get_excluded_count(),
                'by_confidence': self._stats.by_confidence,
                'by_method': self._stats.by_method,
            }, f, indent=2)

        return output_path, self._stats

    def _direct_match(self, row: Dict) -> 'DirectMatchResult':
        """Perform direct matching for a row"""
        from .hybrid_matcher import DirectMatchResult

        result = DirectMatchResult()

        if not self.index:
            return result

        # Tokenize row
        row_tokens = self.tokenizer.tokenize_row(row)

        # Get candidates
        candidates = self.index.get_candidates_for_row(row_tokens, limit=500)

        if not candidates:
            return result

        # Score each candidate
        best_match = None
        best_score = 0.0
        best_reasons = []

        for candidate in candidates:
            # Skip excluded URLs (already assigned in Robot sheet)
            if self.is_url_excluded(candidate.url):
                continue

            candidate_tokens = TokenResult(
                tokens=candidate.tokens,
                brand=candidate.brand,
                model=candidate.model,
                model_number=candidate.model_number,
                model_suffix=candidate.model_suffix,
                storage_gb=candidate.storage_gb,
                ram_gb=candidate.ram_gb,
                detected_category=candidate.detected_category,
                is_secondhand=candidate.is_secondhand,
                distinctive_tokens=candidate.distinctive_tokens,
                network_type=candidate.network_type,
            )

            score_result = self.scorer.score(row_tokens, candidate_tokens)

            if score_result.passed_gates and score_result.score > best_score:
                best_score = score_result.score
                best_match = candidate.url
                best_reasons = score_result.reasons

        if best_match and best_score >= self.scoring_config.min_score_for_match:
            result.match = best_match
            result.score = best_score
            result.reasons = best_reasons

        return result

    def _update_stats(self, result: MatchResult) -> None:
        """Update matching statistics"""
        if result.method == 'already_filled':
            self._stats.already_filled += 1
        elif result.is_new:
            self._stats.new_matches += 1
        else:
            self._stats.no_match += 1

        if result.conflict:
            self._stats.conflicts += 1

        # Confidence breakdown
        conf = result.confidence
        self._stats.by_confidence[conf] = self._stats.by_confidence.get(conf, 0) + 1

        # Method breakdown
        method = result.method
        self._stats.by_method[method] = self._stats.by_method.get(method, 0) + 1

    def _load_urls_from_file(self, path: Path) -> List[str]:
        """Load URLs from a text file"""
        urls = []
        with open(path, 'r', encoding='utf-8') as f:
            for line in f:
                line = line.strip()
                if line and line.startswith('http'):
                    urls.append(line)
        return urls

    def get_stats(self) -> MatcherStats:
        """Get matching statistics"""
        return self._stats


class MatcherFactory:
    """Factory for creating LinkMatcher instances"""

    @staticmethod
    def create_for_supplier(
        supplier_key: str,
        data_dir: Path,
        use_cross_supplier: bool = True
    ) -> LinkMatcher:
        """
        Create a LinkMatcher for a specific supplier.

        Args:
            supplier_key: Supplier identifier (e.g., 'technolife')
            data_dir: Directory containing index files
            use_cross_supplier: Whether to use cross-supplier correlation

        Returns:
            Configured LinkMatcher instance
        """
        # Get supplier columns
        if supplier_key not in SUPPLIER_COLUMNS:
            raise ValueError(f"Unknown supplier: {supplier_key}")

        link_col, color_col = SUPPLIER_COLUMNS[supplier_key]

        # Build config
        config = SupplierConfig(
            key=supplier_key,
            name=supplier_key.title(),
            link_column=link_col,
            color_column=color_col,
            index_path=data_dir / f'{supplier_key}_index.json',
        )

        return LinkMatcher(
            supplier_config=config,
            use_cross_supplier=use_cross_supplier
        )
