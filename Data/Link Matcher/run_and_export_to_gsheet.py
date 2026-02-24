"""
Link Matcher - Run and Export to Google Sheets

This script:
1. Reads product data from Result_Template.csv
2. Runs link matcher for each supplier
3. Writes results to Google Sheets (link_matcher_result sheet)
"""

import sys
import csv
import json
from pathlib import Path
from datetime import datetime

# Add link_matcher to path
sys.path.insert(0, str(Path(__file__).parent))

from google.oauth2 import service_account
from googleapiclient.discovery import build

from link_matcher.core.tokenizer import Tokenizer
from link_matcher.core.scorer import ProductScorer
from link_matcher.core.indexer import ProductIndex
from link_matcher.core.tokenizer import TokenResult

# Configuration
SCOPES = ['https://www.googleapis.com/auth/spreadsheets']
CREDS_PATH = r'D:\Games\V Ware\codex\VWare\Client\VWare.Crawler.Service\credentials\client_secrets.json'
SPREADSHEET_ID = '1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0'
SHEET_NAME = 'link_matcher_result'

# Supplier configuration: (supplier_key, index_file, link_column_in_csv)
SUPPLIERS = [
    ('mobile140', 'mobile140_index.json', '21-Mobile140 Links'),
    ('farnaa', 'farnaa_index.json', '34-Farnaa Link'),
    ('technolife', 'technolife_index.json', '37-Technolife Link'),
    ('lipak', 'lipak_index.json', '30-Lipak Link'),
    ('gooshishop', 'gooshishop_index.json', '25-Gooshi Shop Links'),
    ('gooshionline', 'gooshionline_index.json', '54-Gooshi Online Links'),
    ('gooshiplaza', 'gooshiplaza_index.json', '59-Gooshi Plaza Links'),
    ('hamrahseeb', 'hamrahseeb_index.json', '71-Hamrahseeb Links'),
    ('kalamik', 'kalamik_index.json', '74-Kalamik Links'),
    ('kalatik', 'kalatik_index.json', 'kalatik link'),
    ('avaneed', 'avaneed_index.json', '45-Avaneed Link'),
    ('barsamgd', 'barsamgd_index.json', 'Barsam Links'),
    ('19kala', '19kala_index.json', '19kala.com Link'),
    ('zitro', 'zitro_index.json', 'Zitro Links'),
]

def get_sheets_service():
    """Initialize Google Sheets API service"""
    creds = service_account.Credentials.from_service_account_file(CREDS_PATH, scopes=SCOPES)
    return build('sheets', 'v4', credentials=creds)

def load_snappshop_names(service):
    """Load Snappshop names from Robot - Data Model sheet (column H)"""
    print("Loading Snappshop names from Robot - Data Model...")

    # Read Snappshop ID (column F) and Snappshop Name (column H)
    result = service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range='Robot - Data Model!F:H'
    ).execute()

    rows = result.get('values', [])
    snappshop_names = {}

    for row in rows[1:]:  # Skip header
        if len(row) >= 3:
            snappshop_id = row[0].strip() if row[0] else ''
            snappshop_name = row[2].strip() if len(row) > 2 and row[2] else ''
            if snappshop_id and snappshop_name:
                snappshop_names[snappshop_id] = snappshop_name

    print(f"  Loaded {len(snappshop_names)} Snappshop names")
    return snappshop_names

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

def update_sheet(service, products, all_results, snappshop_names):
    """Update the Google Sheet with results"""
    print("\nUpdating Google Sheet...")

    # First, read existing Snappshop IDs from the sheet
    result = service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!A2:A'
    ).execute()
    sheet_ids = [row[0] if row else '' for row in result.get('values', [])]

    print(f"  Found {len(sheet_ids)} rows in sheet")

    # Build rows to update
    rows_to_update = []

    for i, snappshop_id in enumerate(sheet_ids):
        if not snappshop_id:
            rows_to_update.append([''] * 47)  # Empty row (5 base cols + 14 suppliers * 3 cols)
            continue

        product = products.get(snappshop_id, {})

        # Build row: ID, Name (from Robot - Data Model), Brand, Category, Snappshop Link, then supplier results
        row = [
            snappshop_id,
            snappshop_names.get(snappshop_id, ''),  # Column B - Snappshop Name from Robot - Data Model
            product.get('brand', ''),
            product.get('category', ''),
            product.get('snappshop_link', '')  # Column E - Snappshop Link
        ]

        # Add results for each supplier (starting from column F)
        supplier_names = ['mobile140', 'farnaa', 'technolife', 'lipak', 'gooshishop',
                         'gooshionline', 'gooshiplaza', 'hamrahseeb', 'kalamik',
                         'kalatik', 'avaneed', 'barsamgd', '19kala', 'zitro']

        for supplier_key in supplier_names:
            supplier_results = all_results.get(supplier_key, {})
            match = supplier_results.get(snappshop_id, {'url': '', 'score': 0, 'confidence': 'NONE'})
            row.extend([
                match['url'],
                str(match['score']) if match['score'] else '',
                ''  # QC column - left empty for team to fill
            ])

        rows_to_update.append(row)

    # Update in batches
    batch_size = 500
    for i in range(0, len(rows_to_update), batch_size):
        batch = rows_to_update[i:i+batch_size]
        start_row = i + 2  # +2 because row 1 is header

        body = {'values': batch}
        service.spreadsheets().values().update(
            spreadsheetId=SPREADSHEET_ID,
            range=f'{SHEET_NAME}!A{start_row}',
            valueInputOption='RAW',
            body=body
        ).execute()

        print(f"  Updated rows {start_row} to {start_row + len(batch) - 1}")

    print("Done!")

def run_single_supplier(supplier_key):
    """Run link matcher for a single supplier and update sheet"""
    print(f"\n{'='*60}")
    print(f"Link Matcher - Running {supplier_key}")
    print(f"{'='*60}")

    # Find supplier config
    supplier_config = None
    for config in SUPPLIERS:
        if config[0] == supplier_key:
            supplier_config = config
            break

    if not supplier_config:
        print(f"Unknown supplier: {supplier_key}")
        return

    # Load products
    print("\nLoading products from CSV...")
    products = load_products_from_csv()
    print(f"Loaded {len(products)} products")

    # Run matcher
    print(f"\nRunning matcher for {supplier_key}...")
    results = run_matcher_for_supplier(
        supplier_config[0],
        supplier_config[1],
        products
    )

    # Update sheet
    service = get_sheets_service()

    # Find column index for this supplier
    supplier_names = ['mobile140', 'farnaa', 'technolife', 'lipak', 'gooshishop',
                     'gooshionline', 'gooshiplaza', 'hamrahseeb', 'kalamik',
                     'kalatik', 'avaneed', 'barsamgd', '19kala', 'zitro']

    supplier_idx = supplier_names.index(supplier_key)
    col_offset = 5 + (supplier_idx * 3)  # A=ID, B=Name, C=Brand, D=Category, E=SnappshopLink, then 3 cols per supplier

    # Column letter conversion
    def col_to_letter(col):
        result = ""
        while col >= 0:
            result = chr(col % 26 + ord('A')) + result
            col = col // 26 - 1
        return result

    link_col = col_to_letter(col_offset)
    score_col = col_to_letter(col_offset + 1)

    print(f"\nUpdating columns {link_col} and {score_col}...")

    # Read existing Snappshop IDs
    result = service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!A2:A'
    ).execute()
    sheet_ids = [row[0] if row else '' for row in result.get('values', [])]

    # Build update data
    link_values = []
    score_values = []

    for snappshop_id in sheet_ids:
        match = results.get(snappshop_id, {'url': '', 'score': 0})
        link_values.append([match['url']])
        score_values.append([str(match['score']) if match['score'] else ''])

    # Update link column
    service.spreadsheets().values().update(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!{link_col}2',
        valueInputOption='RAW',
        body={'values': link_values}
    ).execute()

    # Update score column
    service.spreadsheets().values().update(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!{score_col}2',
        valueInputOption='RAW',
        body={'values': score_values}
    ).execute()

    matched = sum(1 for r in results.values() if r.get('url'))
    print(f"\nCompleted {supplier_key}: {matched}/{len(sheet_ids)} matched")

def main():
    """Main entry point"""
    import sys

    if len(sys.argv) > 1:
        # Run single supplier
        supplier_key = sys.argv[1].lower()
        run_single_supplier(supplier_key)
    else:
        # Run all suppliers
        print(f"\n{'='*60}")
        print("Link Matcher - Running All Suppliers")
        print(f"{'='*60}")

        # Load products
        print("\nLoading products from CSV...")
        products = load_products_from_csv()
        print(f"Loaded {len(products)} products")

        # Run matcher for each supplier
        all_results = {}
        for supplier_key, index_file, _ in SUPPLIERS:
            results = run_matcher_for_supplier(supplier_key, index_file, products)
            all_results[supplier_key] = results

        # Update sheet
        service = get_sheets_service()
        snappshop_names = load_snappshop_names(service)
        update_sheet(service, products, all_results, snappshop_names)

if __name__ == '__main__':
    main()
