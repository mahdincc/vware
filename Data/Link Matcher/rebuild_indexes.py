"""
Rebuild product indexes from fresh sitemaps
"""
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path
from datetime import datetime

# Add project to path
import sys
sys.path.insert(0, str(Path(__file__).parent))

from link_matcher.core.indexer import ProductIndex

SITEMAPS_DIR = Path(__file__).parent / "sitemaps"
OUTPUT_DIR = Path(__file__).parent

# Map of supplier to their latest sitemap pattern
SUPPLIERS = [
    'mobile140', 'farnaa', 'technolife', 'lipak', 'gooshishop',
    'gooshionline', 'gooshiplaza', 'hamrahseeb', 'kalamik', 'kalatik',
    'avaneed', 'barsamgd', '19kala', 'zitro', 'digikala'
]


def extract_urls_from_xml(xml_path: Path) -> list:
    """Extract URLs from sitemap XML file."""
    urls = []
    try:
        tree = ET.parse(xml_path)
        root = tree.getroot()

        # Handle namespace
        ns = {'sm': 'http://www.sitemaps.org/schemas/sitemap/0.9'}

        # Try with namespace
        for url in root.findall('.//sm:url/sm:loc', ns):
            if url.text:
                urls.append(url.text.strip())

        # Try without namespace if no results
        if not urls:
            for url in root.findall('.//url/loc'):
                if url.text:
                    urls.append(url.text.strip())

            # Also try direct loc tags
            for url in root.findall('.//loc'):
                if url.text:
                    urls.append(url.text.strip())

    except ET.ParseError as e:
        print(f"    XML parse error: {e}")
    except Exception as e:
        print(f"    Error: {e}")

    return list(set(urls))  # Remove duplicates


def find_latest_sitemap(supplier: str) -> Path:
    """Find the latest sitemap file for a supplier."""
    pattern = f"{supplier}_sitemap_*.xml"
    files = list(SITEMAPS_DIR.glob(pattern))

    if not files:
        return None

    # Sort by modification time, newest first
    files.sort(key=lambda f: f.stat().st_mtime, reverse=True)
    return files[0]


def rebuild_index(supplier: str) -> dict:
    """Rebuild index for a supplier from latest sitemap."""
    sitemap_path = find_latest_sitemap(supplier)

    if not sitemap_path:
        return {'supplier': supplier, 'status': 'NO_SITEMAP', 'urls': 0}

    # Extract URLs
    urls = extract_urls_from_xml(sitemap_path)

    if not urls:
        return {'supplier': supplier, 'status': 'EMPTY', 'urls': 0, 'file': sitemap_path.name}

    # Build index
    index = ProductIndex(supplier_key=supplier)
    index.build_from_urls(urls)

    # Save index as JSON
    output_data = {
        'supplier': supplier,
        'built_at': datetime.now().isoformat(),
        'source_file': sitemap_path.name,
        'Products': []
    }

    for product in index.products:
        output_data['Products'].append({
            'Url': product.url,
            'Slug': product.slug,
            'Brand': product.brand,
            'Model': product.model,
            'StorageGb': product.storage_gb,
            'RamGb': product.ram_gb,
            'Category': product.category or product.detected_category,
            'IsPersian': product.is_persian,
            'IsSecondhand': product.is_secondhand,
            'DistinctiveTokens': list(product.distinctive_tokens) if product.distinctive_tokens else [],
            'NetworkType': product.network_type,
        })

    output_path = OUTPUT_DIR / f"{supplier}_index.json"
    with open(output_path, 'w', encoding='utf-8') as f:
        json.dump(output_data, f, ensure_ascii=False, indent=2)

    return {
        'supplier': supplier,
        'status': 'OK',
        'urls': len(urls),
        'products': len(index.products),
        'file': sitemap_path.name
    }


def main():
    print("=" * 60)
    print("Rebuilding Product Indexes from Sitemaps")
    print("=" * 60)
    print()

    results = []

    for supplier in SUPPLIERS:
        print(f"  {supplier}...", end=" ", flush=True)
        result = rebuild_index(supplier)
        results.append(result)

        if result['status'] == 'OK':
            print(f"OK ({result['products']} products from {result['urls']} URLs)")
        elif result['status'] == 'EMPTY':
            print(f"EMPTY (no URLs in {result.get('file', 'sitemap')})")
        else:
            print(f"{result['status']}")

    print()
    print("=" * 60)
    print("Summary")
    print("=" * 60)

    ok_count = sum(1 for r in results if r['status'] == 'OK')
    total_products = sum(r.get('products', 0) for r in results)

    print(f"  Rebuilt: {ok_count}/{len(SUPPLIERS)} suppliers")
    print(f"  Total products indexed: {total_products}")


if __name__ == '__main__':
    main()
