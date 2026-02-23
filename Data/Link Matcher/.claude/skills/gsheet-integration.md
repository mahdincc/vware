---
name: gsheet-integration
description: Manage Google Sheets integration for VWare Link Matcher results. Use when updating sheets, configuring credentials, troubleshooting API errors, or automating exports.
allowed-tools: Read, Edit, Grep, Glob, Bash, Write
---

# Google Sheets Integration

Expert assistance for integrating VWare Link Matcher with Google Sheets for result storage and collaboration.

## Overview

The Link Matcher exports results to a Google Sheet that serves as the central data repository for:
- Product catalog links across all suppliers
- Match scores and confidence levels
- QC notes and review status
- Historical tracking of changes

## Sheet Configuration

### Target Sheet
- **Sheet ID**: `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
- **Sheet Name**: `link_matcher_result`
- **URL**: https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0/

### Credentials Location
```
D:\Games\V Ware\codex\VWare\Client\VWare.Crawler.Service\credentials\client_secrets.json
```

## Quick Commands

### Run All Suppliers and Export
```bash
cd "D:\Games\V Ware\codex\VWare\Data\Link Matcher"
python run_and_export_to_gsheet.py
```

### Export Existing Results
```python
from link_matcher.gsheet import GoogleSheetExporter

exporter = GoogleSheetExporter()
exporter.export_results('Result_Template_filled.csv')
```

## Sheet Structure

### Column Layout
| Column | Description | Example |
|--------|-------------|---------|
| A | Row ID | 1, 2, 3... |
| B | Product Name | Samsung Galaxy S24 Ultra 256GB |
| C-D | Category Info | Mobile, Samsung |
| ... | ... | ... |
| 21-22 | Mobile140 Link/Color | https://..., byBot:42 |
| 25-26 | Gooshi Shop Link/Color | https://..., byBot:38 |
| 30-31 | Lipak Link/Color | https://..., byBot:45 |
| 34-35 | Farnaa Link/Color | https://..., byBot:40 |
| 37-38 | Technolife Link/Color | https://..., byBot:48 |
| ... | Other suppliers... | ... |
| QC Notes | QC reviewer notes | wrong model |

### Color Column Values
- `byBot:{score}` - Matched by Link Matcher with confidence score
- `byHuman` - Manually added link
- Empty - No match found

## Google Sheets API Setup

### 1. Enable Google Sheets API
1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Create or select project
3. Enable Google Sheets API
4. Enable Google Drive API

### 2. Create Service Account
1. Go to APIs & Services > Credentials
2. Create Service Account
3. Download JSON key file
4. Save as `client_secrets.json`

### 3. Share Sheet Access
1. Open the Google Sheet
2. Click Share
3. Add service account email (from JSON)
4. Grant Editor access

## Export Script

### `run_and_export_to_gsheet.py`
```python
import gspread
from oauth2client.service_account import ServiceAccountCredentials
import pandas as pd
from pathlib import Path

# Configuration
SHEET_ID = '1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0'
SHEET_NAME = 'link_matcher_result'
CREDENTIALS_PATH = Path(r'D:\Games\V Ware\codex\VWare\Client\VWare.Crawler.Service\credentials\client_secrets.json')

def get_gsheet_client():
    """Initialize Google Sheets client."""
    scope = [
        'https://spreadsheets.google.com/feeds',
        'https://www.googleapis.com/auth/drive'
    ]
    creds = ServiceAccountCredentials.from_json_keyfile_name(
        str(CREDENTIALS_PATH), scope
    )
    return gspread.authorize(creds)

def export_to_gsheet(df, batch_size=500):
    """Export DataFrame to Google Sheet in batches."""
    client = get_gsheet_client()
    sheet = client.open_by_key(SHEET_ID).worksheet(SHEET_NAME)

    # Get existing data to find column mappings
    existing = sheet.get_all_values()
    headers = existing[0] if existing else []

    # Update in batches to avoid API limits
    total_rows = len(df)
    for start in range(0, total_rows, batch_size):
        end = min(start + batch_size, total_rows)
        batch = df.iloc[start:end]

        # Convert to values list
        values = batch.values.tolist()

        # Update range
        range_start = f'A{start + 2}'  # +2 for header and 1-indexing
        range_end = f'{chr(65 + len(df.columns) - 1)}{end + 1}'

        sheet.update(f'{range_start}:{range_end}', values)
        print(f"  Updated rows {start + 2} to {end + 1}")

    print("Done!")
```

## Batch Operations

### Read Sheet Data
```python
def read_sheet_data():
    """Read all data from Google Sheet."""
    client = get_gsheet_client()
    sheet = client.open_by_key(SHEET_ID).worksheet(SHEET_NAME)

    # Get all values
    data = sheet.get_all_records()
    return pd.DataFrame(data)
```

### Update Specific Columns
```python
def update_supplier_columns(supplier_name, matches):
    """Update only specific supplier columns."""
    client = get_gsheet_client()
    sheet = client.open_by_key(SHEET_ID).worksheet(SHEET_NAME)

    # Find column indices
    headers = sheet.row_values(1)
    link_col = headers.index(f'{supplier_name} Link') + 1
    color_col = headers.index(f'{supplier_name} Color') + 1

    # Batch update cells
    cells_to_update = []
    for row_idx, (url, score) in matches.items():
        cells_to_update.append(gspread.Cell(row_idx + 2, link_col, url))
        cells_to_update.append(gspread.Cell(row_idx + 2, color_col, f'byBot:{score}'))

    sheet.update_cells(cells_to_update)
```

## API Rate Limits

Google Sheets API has quotas:
- **Read requests**: 60 per minute per user
- **Write requests**: 60 per minute per user
- **Cells per request**: 50,000

### Handle Rate Limits
```python
import time
from gspread.exceptions import APIError

def safe_update(sheet, range_name, values, max_retries=3):
    """Update with retry on rate limit."""
    for attempt in range(max_retries):
        try:
            sheet.update(range_name, values)
            return
        except APIError as e:
            if 'RATE_LIMIT_EXCEEDED' in str(e):
                wait_time = 2 ** attempt * 10  # Exponential backoff
                print(f"Rate limited, waiting {wait_time}s...")
                time.sleep(wait_time)
            else:
                raise
    raise Exception("Max retries exceeded")
```

## Troubleshooting

### Error: Permission Denied
**Cause**: Service account not shared on sheet
**Fix**: Share sheet with service account email

### Error: Spreadsheet Not Found
**Cause**: Wrong sheet ID or no access
**Fix**: Verify sheet ID, check sharing settings

### Error: Invalid Credentials
**Cause**: Missing or invalid JSON key file
**Fix**: Re-download credentials from Google Cloud Console

### Error: Rate Limit Exceeded
**Cause**: Too many API requests
**Fix**: Add delays between batches, reduce batch size

### Error: Cell Limit Exceeded
**Cause**: Trying to update too many cells at once
**Fix**: Reduce batch size to under 50,000 cells

## Automation

### Scheduled Export
```python
import schedule
import time

def scheduled_export():
    """Run link matcher and export daily."""
    print(f"Starting scheduled run at {datetime.now()}")

    # Run link matcher for all suppliers
    from link_matcher.automation import BatchRunner
    runner = BatchRunner()
    results = runner.run(parallel=True)

    # Export to Google Sheets
    export_to_gsheet(results)

    print(f"Completed at {datetime.now()}")

# Schedule daily at 6 AM
schedule.every().day.at("06:00").do(scheduled_export)

while True:
    schedule.run_pending()
    time.sleep(60)
```

## Best Practices

1. **Batch Updates**: Always batch updates to minimize API calls
2. **Error Handling**: Implement retry logic for API errors
3. **Logging**: Log all sheet operations for debugging
4. **Backup**: Export sheet backup before large updates
5. **Validation**: Validate data before writing to sheet
6. **Concurrent Access**: Avoid simultaneous writes from multiple sources
7. **Column Mapping**: Use column names not indices for robustness
