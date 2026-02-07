"""
CSV handling utilities for Link Matcher

Provides consistent CSV reading/writing with proper encoding.
"""

import csv
from pathlib import Path
from typing import Dict, List, Iterator, Optional


class CSVHandler:
    """Handles CSV file operations with proper encoding"""

    DEFAULT_ENCODING = 'utf-8-sig'

    @classmethod
    def read_all(cls, path: Path, encoding: str = None) -> List[Dict]:
        """
        Read all rows from CSV file.

        Args:
            path: Path to CSV file
            encoding: File encoding (default: utf-8-sig)

        Returns:
            List of row dictionaries
        """
        encoding = encoding or cls.DEFAULT_ENCODING
        with open(path, 'r', encoding=encoding, newline='') as f:
            reader = csv.DictReader(f)
            return list(reader)

    @classmethod
    def read_iter(cls, path: Path, encoding: str = None) -> Iterator[Dict]:
        """
        Read CSV file as iterator (memory-efficient for large files).

        Args:
            path: Path to CSV file
            encoding: File encoding (default: utf-8-sig)

        Yields:
            Row dictionaries
        """
        encoding = encoding or cls.DEFAULT_ENCODING
        with open(path, 'r', encoding=encoding, newline='') as f:
            reader = csv.DictReader(f)
            for row in reader:
                yield row

    @classmethod
    def write(cls, path: Path, rows: List[Dict], fieldnames: List[str] = None,
              encoding: str = None) -> int:
        """
        Write rows to CSV file.

        Args:
            path: Output path
            rows: List of row dictionaries
            fieldnames: Column order (default: keys from first row)
            encoding: File encoding (default: utf-8-sig)

        Returns:
            Number of rows written
        """
        if not rows:
            return 0

        encoding = encoding or cls.DEFAULT_ENCODING
        fieldnames = fieldnames or list(rows[0].keys())

        with open(path, 'w', encoding=encoding, newline='') as f:
            writer = csv.DictWriter(f, fieldnames=fieldnames)
            writer.writeheader()
            writer.writerows(rows)

        return len(rows)

    @classmethod
    def get_fieldnames(cls, path: Path, encoding: str = None) -> List[str]:
        """
        Get column names from CSV file.

        Args:
            path: Path to CSV file
            encoding: File encoding

        Returns:
            List of column names
        """
        encoding = encoding or cls.DEFAULT_ENCODING
        with open(path, 'r', encoding=encoding, newline='') as f:
            reader = csv.DictReader(f)
            return reader.fieldnames or []

    @classmethod
    def count_rows(cls, path: Path, encoding: str = None) -> int:
        """
        Count rows in CSV file (excluding header).

        Args:
            path: Path to CSV file
            encoding: File encoding

        Returns:
            Row count
        """
        count = 0
        for _ in cls.read_iter(path, encoding):
            count += 1
        return count

    @classmethod
    def filter_rows(cls, path: Path, condition: callable,
                    encoding: str = None) -> List[Dict]:
        """
        Read and filter rows from CSV.

        Args:
            path: Path to CSV file
            condition: Function that takes row dict and returns bool
            encoding: File encoding

        Returns:
            List of rows matching condition
        """
        return [row for row in cls.read_iter(path, encoding) if condition(row)]

    @classmethod
    def merge_csv_files(cls, paths: List[Path], output_path: Path,
                        encoding: str = None) -> int:
        """
        Merge multiple CSV files with same structure.

        Args:
            paths: List of input CSV paths
            output_path: Output merged CSV path
            encoding: File encoding

        Returns:
            Total rows written
        """
        if not paths:
            return 0

        encoding = encoding or cls.DEFAULT_ENCODING
        all_rows = []
        fieldnames = None

        for path in paths:
            if not fieldnames:
                fieldnames = cls.get_fieldnames(path, encoding)
            all_rows.extend(cls.read_all(path, encoding))

        return cls.write(output_path, all_rows, fieldnames, encoding)

    @classmethod
    def update_column(cls, path: Path, column: str, update_fn: callable,
                      output_path: Path = None, encoding: str = None) -> int:
        """
        Update a single column in CSV.

        Args:
            path: Input CSV path
            column: Column name to update
            update_fn: Function(row, current_value) -> new_value
            output_path: Output path (default: overwrite input)
            encoding: File encoding

        Returns:
            Number of rows updated
        """
        rows = cls.read_all(path, encoding or cls.DEFAULT_ENCODING)
        updated = 0

        for row in rows:
            if column in row:
                old_val = row[column]
                new_val = update_fn(row, old_val)
                if new_val != old_val:
                    row[column] = new_val
                    updated += 1

        cls.write(output_path or path, rows, encoding=encoding)
        return updated
