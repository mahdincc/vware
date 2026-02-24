"""
Link Matcher - Export to CSV

Runs link matcher for all suppliers and exports results to CSV.
Bypasses Google Sheets API - uses local CSV as input.
"""

import sys
import csv
from pathlib import Path
from datetime import datetime

# Add link_matcher to path
sys.path.insert(0, str(Path(__file__).parent))

from link_matcher.core.tokenizer import Tokenizer, TokenResult
from link_matcher.core.scorer import ProductScorer
from link_matcher.core.indexer import ProductIndex

# Supplier configuration
SUPPLIERS = [
    ('mobile140', 'mobile140_index.json'),
    ('farnaa', 'farnaa_index.json'),
    ('technolife', 'technolife_index.json'),
    ('lipak', 'lipak_index.json'),
    ('gooshishop', 'gooshishop_index.json'),
    ('gooshionline', 'gooshionline_index.json'),
    ('gooshiplaza', 'gooshiplaza_index.json'),
    ('hamrahseeb', 'hamrahseeb_index.json'),
    ('kalamik', 'kalamik_index.json'),
    ('kalatik', 'kalatik_index.json'),
    ('avaneed', 'avaneed_index.json'),
    ('barsamgd', 'barsamgd_index.json'),
    ('19kala', '19kala_index.json'),
    ('zitro', 'zitro_index.json'),
]


def load_products_from_csv():
    """Load product data from Result_Template.csv"""
    csv_path = Path(__file__).parent / 'Result_Template.csv'
    products = {}

    with open(csv_path, 'r', encoding='utf-8') as f:
        reader = csv.DictReader(f)
        for row in reader:
            snappshop_id = row.get('6-Snappshop ID', '').strip()
            if snappshop_id:
                products[snappshop_id] = {
                    'name': row.get('2-Normallized Name', '').strip(),
                    'brand': row.get('4-Brand', '').strip(),
                    'category': row.get('3-Category', '').strip(),
                    'snappshop_link': row.get('10-Snappshop Link', '').strip(),
                    'row': row
                }

    return products


def run_matcher_for_supplier(supplier_key, index_file, products):
    """Run link matcher for a single supplier"""
    print(f"  Running {supplier_key}...")

    index_path = Path(__file__).parent / index_file
    if not index_path.exists():
        print(f"    Index file not found: {index_file}")
        return {}

    # Load index
    index = ProductIndex(supplier_key)
    index.build_from_json(index_path)
    print(f"    Loaded {len(index)} products from index")

    tokenizer = Tokenizer()
    scorer = ProductScorer()

    results = {}
    matched_count = 0

    for snappshop_id, product_data in products.items():
        row = product_data['row']

        # Tokenize row
        row_tokens = tokenizer.tokenize_row(row)

        # Get candidates
        candidates = index.get_candidates_for_row(row_tokens, limit=100)

        if not candidates:
            results[snappshop_id] = {'url': '', 'score': 0, 'confidence': 'NONE'}
            continue

        # Score each candidate
        best_match = None
        best_score = 0.0
        best_confidence = 'NONE'

        for candidate in candidates:
            candidate_tokens = TokenResult(
                tokens=candidate.tokens,
                brand=candidate.brand,
                model=candidate.model,
                storage_gb=candidate.storage_gb,
                ram_gb=candidate.ram_gb,
            )

            score_result = scorer.score(row_tokens, candidate_tokens)

            if score_result.passed_gates and score_result.score > best_score:
                best_score = score_result.score
                best_match = candidate.url
                best_confidence = score_result.confidence

        if best_match and best_score >= 35:  # Min score threshold
            results[snappshop_id] = {
                'url': best_match,
                'score': round(best_score, 1),
                'confidence': best_confidence
            }
            matched_count += 1
        else:
            results[snappshop_id] = {'url': '', 'score': 0, 'confidence': 'NONE'}

    print(f"    Matched: {matched_count}/{len(products)}")
    return results


def export_to_csv(products, all_results, output_path):
    """Export results to CSV"""
    print(f"\nExporting to {output_path}...")

    # Build header
    header = ['Snappshop ID', 'Product Name', 'Brand', 'Category', 'Snappshop Link']
    for supplier_key, _ in SUPPLIERS:
        header.extend([f'{supplier_key}_link', f'{supplier_key}_score', f'{supplier_key}_qc'])

    # Build rows
    rows = []
    for snappshop_id, product in products.items():
        row = [
            snappshop_id,
            product.get('name', ''),
            product.get('brand', ''),
            product.get('category', ''),
            product.get('snappshop_link', '')
        ]

        for supplier_key, _ in SUPPLIERS:
            supplier_results = all_results.get(supplier_key, {})
            match = supplier_results.get(snappshop_id, {'url': '', 'score': 0, 'confidence': 'NONE'})
            row.extend([
                match['url'],
                str(match['score']) if match['score'] else '',
                ''  # QC column - empty
            ])

        rows.append(row)

    # Write CSV
    with open(output_path, 'w', encoding='utf-8', newline='') as f:
        writer = csv.writer(f)
        writer.writerow(header)
        writer.writerows(rows)

    print(f"Exported {len(rows)} products")


def main():
    """Main entry point"""
    print(f"\n{'='*60}")
    print("Link Matcher - Export to CSV")
    print(f"{'='*60}")

    # Parse arguments
    suppliers_to_run = []
    if len(sys.argv) > 1:
        supplier_arg = sys.argv[1].lower()
        if supplier_arg == 'all':
            suppliers_to_run = SUPPLIERS
        else:
            for s in SUPPLIERS:
                if s[0] == supplier_arg:
                    suppliers_to_run = [s]
                    break
            if not suppliers_to_run:
                print(f"Unknown supplier: {supplier_arg}")
                print(f"Available: {', '.join(s[0] for s in SUPPLIERS)}, all")
                return
    else:
        suppliers_to_run = SUPPLIERS

    # Load products
    print("\nLoading products from CSV...")
    products = load_products_from_csv()
    print(f"Loaded {len(products)} products")

    # Run matcher for each supplier
    all_results = {}
    for supplier_key, index_file in suppliers_to_run:
        results = run_matcher_for_supplier(supplier_key, index_file, products)
        all_results[supplier_key] = results

    # Export to CSV
    timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')
    if len(suppliers_to_run) == 1:
        output_file = f'link_matcher_result_{suppliers_to_run[0][0]}_{timestamp}.csv'
    else:
        output_file = f'link_matcher_result_all_{timestamp}.csv'

    output_path = Path(__file__).parent / output_file
    export_to_csv(products, all_results, output_path)

    print(f"\nDone! Output: {output_path}")


if __name__ == '__main__':
    main()
