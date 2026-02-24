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
import time
from pathlib import Path
from datetime import datetime

# Add link_matcher to path
sys.path.insert(0, str(Path(__file__).parent))

from google.oauth2 import service_account
from googleapiclient.discovery import build


def retry_api_call(func, max_retries=5, delay=10):
    """Retry an API call with exponential backoff"""
    for attempt in range(max_retries):
        try:
            return func()
        except Exception as e:
            if attempt < max_retries - 1:
                wait_time = delay * (2 ** attempt)
                print(f"  API error (attempt {attempt + 1}/{max_retries}): {type(e).__name__}")
                print(f"  Retrying in {wait_time}s...")
                time.sleep(wait_time)
            else:
                raise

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
    result = retry_api_call(lambda: service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range='Robot - Data Model!F:H'
    ).execute())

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


def load_products_from_robot_data_model(service, supplier_key=None):
    """
    Load products from Robot - Data Model sheet with filtering.

    Filters:
    1. Snappshop Status (column E) = "ok"
    2. If supplier_key is provided, only items without existing supplier link

    Returns dict of {snappshop_id: product_data}
    """
    print("Loading products from Robot - Data Model...")

    # Read columns: A=Normallized Name, B=Brand, C=Category, D=Snappshop Link,
    # E=Snappshop Status, F=Snappshop ID, G=?, H=Snappshop Name
    result = retry_api_call(lambda: service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range='Robot - Data Model!A:H'
    ).execute())

    rows = result.get('values', [])
    print(f"  Total rows in Robot - Data Model: {len(rows)}")

    # Get column mappings for supplier links from link_matcher_result if filtering by supplier
    existing_links = {}
    if supplier_key:
        existing_links = get_existing_supplier_links(service, supplier_key)
        print(f"  Found {len(existing_links)} existing {supplier_key} links")

    products = {}
    filtered_count = 0
    status_ok_count = 0
    has_link_count = 0

    for row in rows[1:]:  # Skip header
        if len(row) < 6:
            continue

        # Parse columns
        normalized_name = row[0].strip() if len(row) > 0 and row[0] else ''
        brand = row[1].strip() if len(row) > 1 and row[1] else ''
        category = row[2].strip() if len(row) > 2 and row[2] else ''
        snappshop_link = row[3].strip() if len(row) > 3 and row[3] else ''
        snappshop_status = row[4].strip().lower() if len(row) > 4 and row[4] else ''
        snappshop_id = row[5].strip() if len(row) > 5 and row[5] else ''
        snappshop_name = row[7].strip() if len(row) > 7 and row[7] else ''

        if not snappshop_id:
            continue

        # Filter 1: Status must be "ok"
        if snappshop_status != 'ok':
            filtered_count += 1
            continue

        status_ok_count += 1

        # Filter 2: Skip if already has supplier link (when running single supplier)
        if supplier_key and snappshop_id in existing_links:
            if existing_links[snappshop_id]:  # Has non-empty link
                has_link_count += 1
                continue

        # Build row dict for tokenizer compatibility
        row_dict = {
            '2-Normallized Name': normalized_name,
            '4-Brand': brand,
            '3-Category': category,
            '6-Snappshop ID': snappshop_id,
            '8-Snappshop Name': snappshop_name,
        }

        products[snappshop_id] = {
            'name': normalized_name,
            'snappshop_name': snappshop_name,
            'brand': brand,
            'category': category,
            'snappshop_link': snappshop_link,
            'row': row_dict
        }

    print(f"  Status='ok': {status_ok_count}")
    if supplier_key:
        print(f"  Already has {supplier_key} link: {has_link_count}")
    print(f"  Products to match: {len(products)}")

    return products


def get_existing_supplier_links(service, supplier_key):
    """Get existing supplier links from link_matcher_result sheet"""
    # Map supplier key to column in link_matcher_result
    supplier_names = ['mobile140', 'farnaa', 'technolife', 'lipak', 'gooshishop',
                     'gooshionline', 'gooshiplaza', 'hamrahseeb', 'kalamik',
                     'kalatik', 'avaneed', 'barsamgd', '19kala', 'zitro']

    if supplier_key not in supplier_names:
        return {}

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

    # Read Snappshop ID (column A) and supplier link column
    result = retry_api_call(lambda: service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!A2:A'
    ).execute())
    ids = [row[0] if row else '' for row in result.get('values', [])]

    result = retry_api_call(lambda: service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!{link_col}2:{link_col}'
    ).execute())
    links = [row[0] if row else '' for row in result.get('values', [])]

    existing = {}
    for i, snappshop_id in enumerate(ids):
        if snappshop_id:
            link = links[i] if i < len(links) else ''
            existing[snappshop_id] = link.strip()

    return existing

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
    """
    Run link matcher for a single supplier and update sheet.

    New flow:
    1. Load products from Robot - Data Model with filters:
       - Snappshop Status = "ok"
       - No existing supplier link in link_matcher_result
    2. Run link matcher for filtered products
    3. Update only the matched rows in link_matcher_result
    """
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

    # Initialize Google Sheets service
    service = get_sheets_service()

    # Load products from Robot - Data Model with filters
    print(f"\nLoading products (status='ok', no existing {supplier_key} link)...")
    products = load_products_from_robot_data_model(service, supplier_key)

    if not products:
        print("No products to match. Either all have status != 'ok' or already have links.")
        return

    # Load Snappshop names for display
    snappshop_names = load_snappshop_names(service)

    # Run matcher
    print(f"\nRunning matcher for {supplier_key}...")
    results = run_matcher_for_supplier(
        supplier_config[0],
        supplier_config[1],
        products
    )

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

    print(f"\nUpdating columns {link_col} (link) and {score_col} (score)...")

    # Read existing Snappshop IDs and their row positions
    result = retry_api_call(lambda: service.spreadsheets().values().get(
        spreadsheetId=SPREADSHEET_ID,
        range=f'{SHEET_NAME}!A2:E'
    ).execute())
    sheet_rows = result.get('values', [])

    # Build a map of snappshop_id -> row_index
    id_to_row = {}
    for i, row in enumerate(sheet_rows):
        snappshop_id = row[0] if row else ''
        if snappshop_id:
            id_to_row[snappshop_id] = i + 2  # +2 for 1-based and header

    # Prepare batch updates
    updates = []
    matched_count = 0
    new_rows = []

    for snappshop_id, match_data in results.items():
        if not match_data.get('url'):
            continue

        product = products.get(snappshop_id, {})

        if snappshop_id not in id_to_row:
            # Product not in link_matcher_result yet - need to add as new row
            # Build full row: A-E base columns + supplier columns
            row = [
                snappshop_id,
                snappshop_names.get(snappshop_id, product.get('snappshop_name', '')),
                product.get('brand', ''),
                product.get('category', ''),
                product.get('snappshop_link', '')
            ]
            # Add empty columns for suppliers before this one
            for _ in range(supplier_idx * 3):
                row.append('')
            # Add this supplier's link and score
            row.extend([match_data['url'], str(round(match_data['score'], 1)), ''])
            new_rows.append(row)
            matched_count += 1
            continue

        row_num = id_to_row[snappshop_id]

        # Update: supplier link and score columns
        updates.append({
            'range': f'{SHEET_NAME}!{link_col}{row_num}:{score_col}{row_num}',
            'values': [[match_data['url'], str(round(match_data['score'], 1))]]
        })
        matched_count += 1

    # Execute batch update for existing rows
    if updates:
        body = {
            'valueInputOption': 'RAW',
            'data': updates
        }
        retry_api_call(lambda: service.spreadsheets().values().batchUpdate(
            spreadsheetId=SPREADSHEET_ID,
            body=body
        ).execute())
        print(f"  Updated {len(updates)} existing rows")

    # Append new rows
    if new_rows:
        body = {'values': new_rows}
        retry_api_call(lambda: service.spreadsheets().values().append(
            spreadsheetId=SPREADSHEET_ID,
            range=f'{SHEET_NAME}!A:A',
            valueInputOption='RAW',
            insertDataOption='INSERT_ROWS',
            body=body
        ).execute())
        print(f"  Added {len(new_rows)} new rows")

    print(f"\nCompleted {supplier_key}: {matched_count}/{len(products)} matched and updated")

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
