"""
Quality Control - Validate matches and generate QC reports

Checks:
1. URL format validation
2. Brand consistency
3. Spec consistency (storage/RAM)
4. Duplicate detection
5. Cross-supplier validation
"""

import re
import json
from typing import Dict, List, Optional, Set, Tuple
from pathlib import Path
from dataclasses import dataclass, field
from collections import defaultdict
from urllib.parse import unquote

from .matcher import MatchResult
from .tokenizer import Tokenizer
from ..utils.persian import normalize_persian


@dataclass
class QCIssue:
    """A quality control issue"""
    snappshop_id: str
    issue_type: str  # url_format, brand_mismatch, spec_mismatch, duplicate, etc.
    severity: str  # error, warning, info
    message: str
    details: Dict = field(default_factory=dict)


@dataclass
class QCResult:
    """Result of quality control check"""
    total_checked: int = 0
    passed: int = 0
    failed: int = 0
    issues: List[QCIssue] = field(default_factory=list)
    by_type: Dict[str, int] = field(default_factory=dict)
    by_severity: Dict[str, int] = field(default_factory=dict)


class QualityChecker:
    """
    Validate matches and identify quality issues.

    Performs multiple checks:
    - URL format validation
    - Brand consistency (CSV brand vs URL brand)
    - Spec consistency (CSV specs vs URL specs)
    - Duplicate URL detection
    - Cross-supplier validation
    """

    def __init__(self, supplier_key: str = None):
        self.supplier_key = supplier_key
        self.tokenizer = Tokenizer()
        self._seen_urls: Set[str] = set()

    def validate_all(
        self,
        rows: List[Dict],
        results: List[MatchResult],
        link_column: str
    ) -> QCResult:
        """
        Validate all matches.

        Args:
            rows: Original CSV rows
            results: Matching results
            link_column: Column name for links

        Returns:
            QCResult with all issues
        """
        qc_result = QCResult()
        self._seen_urls.clear()

        for row, match_result in zip(rows, results):
            issues = self.validate_match(row, match_result, link_column)
            qc_result.issues.extend(issues)

            if issues:
                qc_result.failed += 1
            else:
                qc_result.passed += 1

            qc_result.total_checked += 1

            # Count by type and severity
            for issue in issues:
                qc_result.by_type[issue.issue_type] = (
                    qc_result.by_type.get(issue.issue_type, 0) + 1
                )
                qc_result.by_severity[issue.severity] = (
                    qc_result.by_severity.get(issue.severity, 0) + 1
                )

        return qc_result

    def validate_match(
        self,
        row: Dict,
        match_result: MatchResult,
        link_column: str
    ) -> List[QCIssue]:
        """
        Validate a single match.

        Args:
            row: CSV row
            match_result: Matching result
            link_column: Column name for links

        Returns:
            List of QCIssues (empty if valid)
        """
        issues = []
        snappshop_id = match_result.snappshop_id
        url = match_result.url

        if not url:
            return issues

        # Check 1: URL format
        url_issues = self._check_url_format(snappshop_id, url)
        issues.extend(url_issues)

        # Check 2: Brand consistency
        brand_issues = self._check_brand_consistency(snappshop_id, row, url)
        issues.extend(brand_issues)

        # Check 3: Spec consistency
        spec_issues = self._check_spec_consistency(snappshop_id, row, url)
        issues.extend(spec_issues)

        # Check 4: Duplicate detection
        if url in self._seen_urls:
            issues.append(QCIssue(
                snappshop_id=snappshop_id,
                issue_type='duplicate_url',
                severity='warning',
                message=f'URL assigned to multiple products',
                details={'url': url}
            ))
        self._seen_urls.add(url)

        # Check 5: Confidence-based warning
        if match_result.confidence == 'LOW':
            issues.append(QCIssue(
                snappshop_id=snappshop_id,
                issue_type='low_confidence',
                severity='warning',
                message=f'Low confidence match (score: {match_result.score:.1f})',
                details={
                    'score': match_result.score,
                    'method': match_result.method,
                    'reasons': match_result.reasons
                }
            ))

        # Check 6: Conflict detection
        if match_result.conflict:
            issues.append(QCIssue(
                snappshop_id=snappshop_id,
                issue_type='match_conflict',
                severity='warning',
                message='Direct and cross-supplier methods disagreed',
                details={
                    'selected': url,
                    'conflict': match_result.conflict,
                    'method': match_result.method
                }
            ))

        return issues

    def _check_url_format(self, snappshop_id: str, url: str) -> List[QCIssue]:
        """Check URL format validity"""
        issues = []

        # Basic URL validation
        if not url.startswith('http'):
            issues.append(QCIssue(
                snappshop_id=snappshop_id,
                issue_type='url_format',
                severity='error',
                message='URL does not start with http',
                details={'url': url}
            ))

        # Check for common URL issues
        if ' ' in url:
            issues.append(QCIssue(
                snappshop_id=snappshop_id,
                issue_type='url_format',
                severity='error',
                message='URL contains spaces',
                details={'url': url}
            ))

        # Check for product URL pattern
        if self.supplier_key:
            expected_patterns = {
                'technolife': r'/product-\d+/',
                'farnaa': r'/product/',
                'gooshishop': r'/gsp-\d+/',
                'mobile140': r'/product-single/',
            }
            if self.supplier_key in expected_patterns:
                pattern = expected_patterns[self.supplier_key]
                if not re.search(pattern, url):
                    issues.append(QCIssue(
                        snappshop_id=snappshop_id,
                        issue_type='url_format',
                        severity='warning',
                        message=f'URL does not match expected pattern for {self.supplier_key}',
                        details={'url': url, 'expected_pattern': pattern}
                    ))

        return issues

    def _check_brand_consistency(
        self,
        snappshop_id: str,
        row: Dict,
        url: str
    ) -> List[QCIssue]:
        """Check brand consistency between CSV and URL"""
        issues = []

        csv_brand = row.get('4-Brand', '').strip().lower()
        if not csv_brand:
            return issues

        # Extract brand from URL
        url_tokens = self.tokenizer.tokenize_url(url, self.supplier_key)
        url_brand = url_tokens.brand

        if not url_brand:
            return issues

        url_brand_lower = url_brand.lower()

        # Check for mismatch
        if csv_brand != url_brand_lower:
            # Allow sub-brand matches
            sub_brands = {
                'xiaomi': ['redmi', 'poco'],
                'anker': ['soundcore'],
            }

            is_subbrand_match = False
            for parent, subs in sub_brands.items():
                if csv_brand == parent and url_brand_lower in subs:
                    is_subbrand_match = True
                    break
                if url_brand_lower == parent and csv_brand in subs:
                    is_subbrand_match = True
                    break

            if not is_subbrand_match:
                issues.append(QCIssue(
                    snappshop_id=snappshop_id,
                    issue_type='brand_mismatch',
                    severity='error',
                    message=f'Brand mismatch: CSV={csv_brand}, URL={url_brand}',
                    details={
                        'csv_brand': csv_brand,
                        'url_brand': url_brand,
                        'url': url
                    }
                ))

        return issues

    def _check_spec_consistency(
        self,
        snappshop_id: str,
        row: Dict,
        url: str
    ) -> List[QCIssue]:
        """Check spec consistency (storage, RAM)"""
        issues = []

        # Tokenize URL to get specs
        url_tokens = self.tokenizer.tokenize_url(url, self.supplier_key)

        # Tokenize row to get CSV specs
        row_tokens = self.tokenizer.tokenize_row(row)

        # Storage check
        if row_tokens.storage_gb and url_tokens.storage_gb:
            if row_tokens.storage_gb != url_tokens.storage_gb:
                issues.append(QCIssue(
                    snappshop_id=snappshop_id,
                    issue_type='storage_mismatch',
                    severity='error',
                    message=f'Storage mismatch: CSV={row_tokens.storage_gb}GB, URL={url_tokens.storage_gb}GB',
                    details={
                        'csv_storage': row_tokens.storage_gb,
                        'url_storage': url_tokens.storage_gb,
                        'url': url
                    }
                ))

        # RAM check
        if row_tokens.ram_gb and url_tokens.ram_gb:
            if row_tokens.ram_gb != url_tokens.ram_gb:
                issues.append(QCIssue(
                    snappshop_id=snappshop_id,
                    issue_type='ram_mismatch',
                    severity='error',
                    message=f'RAM mismatch: CSV={row_tokens.ram_gb}GB, URL={url_tokens.ram_gb}GB',
                    details={
                        'csv_ram': row_tokens.ram_gb,
                        'url_ram': url_tokens.ram_gb,
                        'url': url
                    }
                ))

        return issues

    def generate_report(
        self,
        qc_result: QCResult,
        output_path: Path
    ) -> None:
        """
        Generate QC report as JSON.

        Args:
            qc_result: QC result to report
            output_path: Path for output JSON
        """
        report = {
            'summary': {
                'total_checked': qc_result.total_checked,
                'passed': qc_result.passed,
                'failed': qc_result.failed,
                'pass_rate': f'{qc_result.passed / max(qc_result.total_checked, 1) * 100:.1f}%',
            },
            'by_type': qc_result.by_type,
            'by_severity': qc_result.by_severity,
            'issues': [
                {
                    'snappshop_id': issue.snappshop_id,
                    'type': issue.issue_type,
                    'severity': issue.severity,
                    'message': issue.message,
                    'details': issue.details,
                }
                for issue in qc_result.issues
            ]
        }

        with open(output_path, 'w', encoding='utf-8') as f:
            json.dump(report, f, indent=2, ensure_ascii=False)

    def filter_errors_only(self, qc_result: QCResult) -> List[QCIssue]:
        """Get only error-level issues"""
        return [issue for issue in qc_result.issues if issue.severity == 'error']

    def get_issues_by_type(
        self,
        qc_result: QCResult,
        issue_type: str
    ) -> List[QCIssue]:
        """Get issues of a specific type"""
        return [issue for issue in qc_result.issues if issue.issue_type == issue_type]
