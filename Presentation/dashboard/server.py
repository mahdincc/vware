#!/usr/bin/env python3
"""
VWare Dashboard Backend Server
Handles service control (start/stop) and AI Chat for admins.
Run: python server.py
"""

import subprocess
import json
import os
import sys
import threading
import time
from http.server import HTTPServer, SimpleHTTPRequestHandler
from urllib.parse import urlparse, parse_qs
import socket
import re
import webbrowser

# Configuration
PORT = 8080
HOST = 'localhost'
VWARE_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Service definitions with their commands and process tracking
SERVICES = {
    'crawler': {
        'name': 'Crawler Service',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.Crawler.Service'],
        'process_name': 'VWare.Crawler.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Crawls competitor prices from supplier websites'
    },
    'calculator': {
        'name': 'Calculator Service',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.Calculator.Service'],
        'process_name': 'VWare.Calculator.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Calculates optimal prices with BuyBox optimization'
    },
    'snappshop': {
        'name': 'SnappShop Service',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.SnappShop.Service'],
        'process_name': 'VWare.SnappShop.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Updates product prices on SnappShop marketplace'
    },
    'tapsishop': {
        'name': 'TapsiShop Service',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/Viravin.TapsiShop.Service'],
        'process_name': 'Viravin.TapsiShop.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Syncs products with TapsiShop marketplace'
    },
    'telegram': {
        'name': 'Telegram Bot',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.TelegramBot.Sevice'],
        'process_name': 'VWare.TelegramBot.Sevice',
        'working_dir': VWARE_ROOT,
        'description': 'Sends notifications and alerts via Telegram'
    },
    'automation': {
        'name': 'SnappShop Automation',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.SnappShop.Automation.Service'],
        'process_name': 'VWare.SnappShop.Automation.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Automated product availability management'
    }
}

# Track running processes
running_processes = {}
service_logs = {sid: [] for sid in SERVICES}
service_stats = {sid: {'items_processed': 0, 'success_rate': 100, 'last_run': None, 'errors': 0} for sid in SERVICES}

def is_process_running(process_name):
    """Check if a process is running by name"""
    try:
        result = subprocess.run(
            ['powershell', '-Command', f'Get-Process -Name "{process_name}" -ErrorAction SilentlyContinue'],
            capture_output=True, text=True, creationflags=subprocess.CREATE_NO_WINDOW
        )
        return process_name.lower() in result.stdout.lower()
    except:
        return False

def get_all_service_status():
    """Get status of all services"""
    status = {}
    for sid, svc in SERVICES.items():
        is_running = sid in running_processes and running_processes[sid].poll() is None
        if not is_running:
            is_running = is_process_running(svc['process_name'])

        status[sid] = {
            'id': sid,
            'name': svc['name'],
            'running': is_running,
            'description': svc['description'],
            'stats': service_stats[sid],
            'recent_logs': service_logs[sid][-10:] if service_logs[sid] else []
        }
    return status

def _capture_output(service_id, stream, level='info'):
    """Capture process output into service logs in a background thread"""
    try:
        for line in iter(stream.readline, b''):
            text = line.decode('utf-8', errors='replace').strip()
            if text:
                service_logs[service_id].append({
                    'timestamp': time.strftime('%H:%M:%S'),
                    'level': level,
                    'message': text
                })
                # Keep logs bounded to last 500 entries
                if len(service_logs[service_id]) > 500:
                    service_logs[service_id] = service_logs[service_id][-500:]
    except:
        pass

def start_service(service_id):
    """Start a service"""
    if service_id not in SERVICES:
        return {'success': False, 'error': f'Unknown service: {service_id}'}

    svc = SERVICES[service_id]

    if service_id in running_processes and running_processes[service_id].poll() is None:
        return {'success': False, 'error': 'Service is already running'}

    try:
        working_dir = svc['working_dir']
        if not os.path.exists(working_dir):
            return {'success': False, 'error': f'Working directory not found: {working_dir}'}

        process = subprocess.Popen(
            svc['start_cmd'],
            cwd=working_dir,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            creationflags=subprocess.CREATE_NO_WINDOW
        )

        running_processes[service_id] = process

        # Capture stdout/stderr into dashboard logs in background threads
        threading.Thread(target=_capture_output, args=(service_id, process.stdout, 'info'), daemon=True).start()
        threading.Thread(target=_capture_output, args=(service_id, process.stderr, 'error'), daemon=True).start()

        service_stats[service_id]['last_run'] = time.strftime('%Y-%m-%d %H:%M:%S')

        log_entry = {
            'timestamp': time.strftime('%H:%M:%S'),
            'level': 'info',
            'message': f'{svc["name"]} started successfully'
        }
        service_logs[service_id].append(log_entry)

        return {'success': True, 'message': f'{svc["name"]} started successfully', 'pid': process.pid}

    except FileNotFoundError as e:
        return {'success': False, 'error': f'Executable not found: {str(e)}'}
    except Exception as e:
        return {'success': False, 'error': str(e)}

def stop_service(service_id):
    """Stop a service"""
    if service_id not in SERVICES:
        return {'success': False, 'error': f'Unknown service: {service_id}'}

    svc = SERVICES[service_id]

    try:
        if service_id in running_processes:
            proc = running_processes[service_id]
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=5)
            del running_processes[service_id]

        subprocess.run(
            ['powershell', '-Command', f'Stop-Process -Name "{svc["process_name"]}" -Force -ErrorAction SilentlyContinue'],
            capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW
        )

        log_entry = {
            'timestamp': time.strftime('%H:%M:%S'),
            'level': 'warning',
            'message': f'{svc["name"]} stopped'
        }
        service_logs[service_id].append(log_entry)

        return {'success': True, 'message': f'{svc["name"]} stopped successfully'}

    except subprocess.TimeoutExpired:
        if service_id in running_processes:
            running_processes[service_id].kill()
            del running_processes[service_id]
        return {'success': True, 'message': f'{svc["name"]} force stopped'}
    except Exception as e:
        return {'success': False, 'error': str(e)}

def restart_service(service_id):
    """Restart a service"""
    stop_result = stop_service(service_id)
    time.sleep(1)
    start_result = start_service(service_id)
    return start_result

def run_health_check(service_id):
    """Run health check for a service"""
    if service_id not in SERVICES:
        return {'success': False, 'error': f'Unknown service: {service_id}'}

    svc = SERVICES[service_id]

    try:
        if svc['start_cmd'][0].endswith('.exe'):
            cmd = [svc['start_cmd'][0], '--health']
            result = subprocess.run(
                cmd,
                cwd=svc['working_dir'],
                capture_output=True,
                text=True,
                timeout=30,
                creationflags=subprocess.CREATE_NO_WINDOW
            )
            return {
                'success': result.returncode == 0,
                'output': result.stdout or result.stderr,
                'service': svc['name']
            }
        else:
            return {'success': True, 'message': 'Health check not available for this service type'}
    except subprocess.TimeoutExpired:
        return {'success': False, 'error': 'Health check timed out'}
    except Exception as e:
        return {'success': False, 'error': str(e)}

def start_all_services():
    """Start all services"""
    results = {}
    for sid in SERVICES:
        results[sid] = start_service(sid)
        time.sleep(0.5)
    return results

def stop_all_services():
    """Stop all services"""
    results = {}
    for sid in SERVICES:
        results[sid] = stop_service(sid)
    return results


# ═══════════════════════════════════════════════════════════════════════════════
# AI CHAT KNOWLEDGE BASE - Full Admin Access
# ═══════════════════════════════════════════════════════════════════════════════

VWARE_KNOWLEDGE = {
    # Platform Overview
    "overview": """**VWare Platform Overview**

VWare is an intelligent omnichannel pricing automation platform designed for Iranian e-commerce sellers. It provides:

**Core Capabilities:**
- **Price Crawling**: Automatically collects competitor prices from 7+ supplier websites
- **Smart Pricing**: Calculates optimal selling prices with BuyBox optimization
- **Marketplace Sync**: Updates prices on SnappShop and TapsiShop automatically
- **Margin Protection**: Ensures minimum profit margins on every sale
- **Real-time Monitoring**: Tracks competitors and market changes

**Architecture:**
- Monorepo structure with shared domain models
- .NET 8 backend services
- SQLite for local storage, PostgreSQL for production
- Google Sheets integration for QA and manual overrides
- REST APIs for marketplace integration

**Key Differentiators:**
- Only solution with full SnappShop API integration
- Runs locally (no SaaS dependency)
- Multi-supplier crawling (competitors only do single source)
- No monthly subscription fees""",

    # Services
    "crawler": """**VWare Crawler Service**

**Purpose:** Automatically crawls competitor prices from supplier websites.

**Supported Suppliers:**
- Lipak (lipak.com)
- Farnaa (farnaa.com)
- GooshiOnline (gooshionline.com)
- Zitro (zitro.ir)
- 19Kala / NineteenKala (19kala.com)
- Kalatik (kalatik.com)
- Mobile140 (mobile140.com)
- Digikala (coming soon)

**How It Works:**
1. Reads product links from Robot Data Model sheet
2. Crawls each supplier website for price & availability
3. Normalizes data (color, warranty, variant)
4. Stores results in database
5. Outputs QA reports to Google Sheets

**CLI Commands:**
```powershell
.\\VWare-Crawler-Lite.exe --init       # Setup workspace
.\\VWare-Crawler-Lite.exe --dry-run    # Preview without changes
.\\VWare-Crawler-Lite.exe              # Run full crawl
.\\VWare-Crawler-Lite.exe --shop Lipak # Crawl single shop
.\\VWare-Crawler-Lite.exe --health     # Run diagnostics
```

**Configuration:**
- Input files in `input/` folder
- Supplier configs in `suppliers.json`
- Product links in Google Sheets (Robot Data Model)

**Best Practices:**
- Run every 2-4 hours for competitive categories
- Always use --dry-run before first real run
- Check QA sheet after each crawl for anomalies""",

    "calculator": """**VWare Calculator Service**

**Purpose:** Calculates optimal selling prices with BuyBox optimization and margin protection.

**Pricing Formula:**
```
FinalPrice = (PurchasePrice × (1 + Markup%) + FixedCost) / (1 - Commission%)
```

**BuyBox Strategy:**
- Analyzes competitor prices per delivery type
- Economy: Lowest price to win BuyBox
- Regular: Balance between margin and BuyBox
- Express: Highest acceptable price

**Key Features:**
- Minimum margin protection (blocks updates if margin violated)
- Commission calculation per marketplace
- Delivery cost analysis
- Competitor snapshot tracking

**CLI Commands:**
```powershell
.\\VWare-Calculator-Lite.exe --dry-run              # Preview calculations
.\\VWare-Calculator-Lite.exe --confirm-live         # Run with live updates
.\\VWare-Calculator-Lite.exe --max-updates 10       # Limit updates
.\\VWare-Calculator-Lite.exe --health               # Diagnostics
```

**Supplier Selection Logic (Priority Order):**
1. Exact PartNumber match
2. Exact Color + Warranty match
3. Color only match
4. Lowest price fallback (logged)

**When MARGIN_BLOCKED occurs:**
- Price would violate minimum margin setting
- Update is blocked and logged
- Review in QA sheet and decide manually""",

    "snappshop": """**SnappShop Integration**

**VWare is the ONLY solution with full SnappShop API integration.**

**Capabilities:**
- Product price updates via API
- Inventory/stock management
- BuyBox position tracking
- Competitor offer monitoring

**API Setup:**
1. Login to SnappShop vendor panel
2. Go to Settings → API Access
3. Generate new token
4. Set environment variable:
```powershell
$env:SNAPPSHOP_TOKEN = "your_token_here"
```

**Service Commands:**
```powershell
dotnet run --project Client/VWare.SnappShop.Service
```

**Data Model:**
- SnappShopProduct: Product listings with SnappShopID
- SnappShopOfferSnapshot: Competitor price snapshots
- MarketplaceListing: Your active listings

**Rate Limits:**
- API has rate limits (respect them)
- VWare automatically handles throttling
- Monitor API calls in logs""",

    "tapsishop": """**TapsiShop Integration**

**Purpose:** Syncs products with TapsiShop marketplace.

**Features:**
- Product sync via API
- Price updates
- QA mode for testing

**Service Commands:**
```powershell
dotnet run --project Client/Viravin.TapsiShop.Service
```

**QA Mode:**
Run in QA mode to test without affecting production:
```powershell
# Set QA mode in appsettings.json or environment
```

**Data Model:**
- TapsiShopID: Product identifier
- HSIN: TapsiShop's internal ID
- SKU: Your stock keeping unit""",

    # Omnichannel Commerce
    "omnichannel": """**Omnichannel Commerce Strategy**

**What is Omnichannel?**
Omnichannel retail provides a seamless customer experience across all channels:
- Online marketplaces (SnappShop, TapsiShop, Digikala)
- Your own website
- Physical stores
- Mobile apps
- Social commerce

**VWare's Role:**
VWare enables omnichannel pricing by:
1. **Unified Pricing**: Same logic across all channels
2. **Competitor Monitoring**: Track prices across platforms
3. **Dynamic Adjustment**: Respond to market changes
4. **Margin Consistency**: Protect profits everywhere

**Key Metrics for Omnichannel:**
- **BuyBox Win Rate**: % of time you're the featured seller
- **Price Competitiveness**: Your price vs market
- **Inventory Turnover**: How fast products sell
- **Cross-channel Conversion**: Customer journey across channels

**Best Practices:**
1. Maintain consistent pricing (avoid channel conflict)
2. Use marketplace-specific promotions strategically
3. Monitor competitor prices in real-time
4. Automate price adjustments with rules
5. Track customer lifetime value across channels""",

    # Pricing Strategy
    "pricing": """**Pricing Strategy & BuyBox Optimization**

**BuyBox Explained:**
The BuyBox is the featured seller position on marketplace product pages. Winning it dramatically increases sales (70-90% of purchases go through BuyBox).

**Factors Affecting BuyBox:**
1. **Price** (most important) - be competitive
2. **Delivery speed** - faster wins
3. **Seller rating** - maintain high scores
4. **Stock availability** - in-stock products win
5. **Return policy** - customer-friendly wins

**VWare's BuyBox Strategy:**

*Economy Delivery:*
- Aggressive pricing to win BuyBox
- Accept lower margins for volume

*Regular Delivery:*
- Balanced approach
- Match or slightly undercut competitors

*Express Delivery:*
- Premium pricing acceptable
- Focus on margin over volume

**Pricing Rules:**
```
Minimum Margin = 5-15% (configurable per category)
Maximum Discount = 20% from base price
Commission Factor = marketplace commission %
```

**Dynamic Pricing Triggers:**
- Competitor price change
- Stock level change
- Time-based promotions
- Demand fluctuations""",

    # Technical Architecture
    "architecture": """**VWare Technical Architecture**

**Project Structure:**
```
VWare/
├── Client/                      # Service implementations
│   ├── VWare.Crawler.Service/   # Price crawler
│   ├── VWare.Calculator.Service/# Price calculator
│   ├── VWare.SnappShop.Service/ # SnappShop integration
│   ├── Viravin.TapsiShop.Service/# TapsiShop integration
│   └── VWare.TelegramBot.Service/# Notifications
├── Domains/                     # Domain models
│   ├── Domains/                 # Entity definitions
│   └── Persistence/             # EF Core DbContext
├── Services/                    # Shared services
│   ├── Calculator/              # Pricing logic
│   ├── Crawler/                 # Crawl providers
│   └── SnappShopAdmin/          # Admin API client
├── Presentation/                # Dashboard
└── docs/                        # Documentation
```

**Key Technologies:**
- .NET 8 / C# 12
- Entity Framework Core
- SQLite (local) / PostgreSQL (production)
- Google Sheets API
- HTTP clients for marketplace APIs

**Database Schema:**
- Product, VWareProduct, VWareProductVariant
- SnappShopProduct, SnappShopOfferSnapshot
- CrawlerPage, CrawlerRun, CrawlerNormalizedItem
- PriceUpdate, PurchasePriceSnapshot
- CalculatorRun, SupplierOffer

**Data Flow:**
1. Crawler → CrawlerPage → CrawlerNormalizedItem
2. Calculator reads CrawlerNormalizedItem + SnappShopOfferSnapshot
3. Calculator writes PriceUpdate
4. SnappShop Service reads PriceUpdate → API call
5. Results written to QA sheets""",

    # Configuration
    "configuration": """**VWare Configuration Guide**

**appsettings.json Structure:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=vware.db"
  },
  "SnappShop": {
    "BaseUrl": "https://api.snappshop.ir",
    "TokenEnvVar": "SNAPPSHOP_TOKEN"
  },
  "GoogleSheets": {
    "SpreadsheetId": "your-sheet-id",
    "CredentialsPath": "client_secrets.json"
  },
  "Calculator": {
    "MinimumMarginPercent": 5,
    "DefaultCommissionPercent": 15,
    "EnableBuyBoxOptimization": true
  },
  "Crawler": {
    "DelayBetweenRequests": 2000,
    "MaxRetries": 3,
    "UserAgent": "Mozilla/5.0..."
  }
}
```

**Environment Variables:**
```powershell
$env:SNAPPSHOP_TOKEN = "your_token"
$env:GOOGLE_APPLICATION_CREDENTIALS = "path/to/credentials.json"
```

**Google Sheets Setup:**
1. Create Google Cloud project
2. Enable Sheets API
3. Create service account
4. Download credentials JSON
5. Share spreadsheet with service account email

**Robot Data Model Sheet Columns:**
- SnapShopID, SnapShopLink, Color, Brand
- TapsiShopID, HSIN, SKU
- Supplier links (Lipak, Farnaa, etc.)
- Warranty, PartNumber, Region""",

    # Competitors
    "competitors": """**VWare vs Competitors**

**Competitor Analysis:**

| Feature | VWare | StarBot | Markito | Mobisha |
|---------|-------|---------|---------|---------|
| SnappShop API | ✅ | ❌ | ❌ | ❌ |
| TapsiShop API | ✅ | ❌ | ❌ | ❌ |
| Multi-Supplier Crawl | ✅ (7+) | ❌ (1) | ❌ (1) | ❌ (1) |
| Local Installation | ✅ | ❌ (SaaS) | ❌ (SaaS) | ❌ (SaaS) |
| No Monthly Fee | ✅ | ❌ | ❌ | ❌ |
| BuyBox Optimization | ✅ | ✅ | ❌ | ❌ |
| Data Privacy | ✅ (local) | ❌ (cloud) | ❌ (cloud) | ❌ (cloud) |
| Customizable | ✅ | ❌ | ❌ | ❌ |

**StarBot (استاربات):**
- Focus: Digikala only
- SaaS model with monthly fees
- Limited to mobile category
- No SnappShop support

**Markito (مارکیتو):**
- Multi-channel management
- 5+ years in market
- Digikala & Torob only
- High monthly costs

**Mobisha (موبیشا):**
- Simple pricing tool
- Digikala focused
- Basic features
- 24/7 support

**VWare Advantages:**
1. **Exclusive SnappShop integration**
2. **No recurring costs**
3. **Full data control**
4. **Multi-supplier intelligence**
5. **Customizable rules**""",

    # Troubleshooting
    "troubleshooting": """**Troubleshooting Guide**

**Common Error Codes:**

| Error | Meaning | Solution |
|-------|---------|----------|
| PARSE_FAILED | HTML structure changed | Update parser selectors |
| TIMEOUT | Request took too long | Check network, increase timeout |
| HTTP_403 | Access forbidden | Rotate user agent, check IP |
| HTTP_429 | Rate limited | Increase delay between requests |
| MARGIN_BLOCKED | Price violates margin | Review margin rules |
| TOKEN_EXPIRED | API token expired | Regenerate token |

**Crawler Issues:**

*No products being crawled:*
1. Check supplier links in Robot Data Model
2. Verify links are accessible
3. Run with --dry-run to see what would happen
4. Check logs for specific errors

*Wrong prices captured:*
1. Supplier changed HTML structure
2. Update CSS selectors in provider
3. Check color/variant matching logic

**Calculator Issues:**

*Prices not updating:*
1. Check MARGIN_BLOCKED entries in QA
2. Verify SnappShop token is valid
3. Check rate limits not exceeded

*Wrong prices calculated:*
1. Review commission settings
2. Check markup rules
3. Verify supplier selection logic

**General Debugging:**
```powershell
# Check service status
Get-Process -Name "VWare*"

# View recent logs
Get-Content logs\\crawler-*.log -Tail 50

# Run health check
.\\VWare-Crawler-Lite.exe --health
```""",

    # Sales Strategy
    "sales": """**Sales & Growth Strategies**

**Maximizing Marketplace Sales:**

**1. BuyBox Dominance**
- Price competitively (use VWare automation)
- Maintain fast shipping
- Keep high seller ratings
- Ensure stock availability

**2. Product Listing Optimization**
- High-quality images
- Detailed descriptions
- Accurate specifications
- Relevant keywords

**3. Pricing Psychology**
- Use charm pricing (299,000 vs 300,000)
- Bundle products for value perception
- Strategic discounts during low periods
- Premium pricing for exclusive items

**4. Inventory Management**
- Track sell-through rates
- Reorder before stockout
- Clear slow-moving inventory
- Seasonal planning

**5. Customer Service Excellence**
- Fast response times
- Easy returns process
- Proactive communication
- Follow-up for reviews

**Key Metrics to Track:**
- Gross Merchandise Value (GMV)
- Average Order Value (AOV)
- Customer Acquisition Cost (CAC)
- Customer Lifetime Value (LTV)
- Return Rate
- BuyBox Win Rate
- Conversion Rate

**Growth Tactics:**
1. Expand product catalog strategically
2. Enter new marketplace channels
3. Build brand recognition
4. Leverage promotions during sales events
5. Develop repeat customer programs""",

    # API Reference
    "api": """**VWare API Reference**

**Dashboard API Endpoints:**

```
GET  /api/status                 - All services status
GET  /api/service/{id}/status    - Single service status
POST /api/service/{id}/start     - Start service
POST /api/service/{id}/stop      - Stop service
POST /api/service/{id}/restart   - Restart service
POST /api/service/{id}/health    - Run health check
POST /api/services/start-all     - Start all services
POST /api/services/stop-all      - Stop all services
GET  /api/logs                   - Get logs
POST /api/chat/message           - AI chat
```

**SnappShop API (via VWare):**
```
GET  /products                   - List products
PUT  /products/{id}/price        - Update price
GET  /offers/{productId}         - Get competitor offers
POST /inventory/update           - Update stock
```

**Internal Service Communication:**
- Services communicate via shared database
- Google Sheets for QA and manual overrides
- Telegram for notifications

**Response Format:**
```json
{
  "success": true,
  "message": "Operation completed",
  "data": { ... }
}
```

**Error Response:**
```json
{
  "success": false,
  "error": "Error description",
  "code": "ERROR_CODE"
}
```"""
}

def get_ai_response(message, history=None):
    """Generate AI response for admin chat - Full access to all VWare knowledge"""
    message_lower = message.lower().strip()
    
    # Greeting
    if any(word in message_lower for word in ['hello', 'hi', 'سلام', 'hey', 'help']):
        return """👋 **Welcome to VWare Admin Assistant!**

I have full access to all VWare knowledge and can help you with:

**🔧 Technical:**
- Service management & troubleshooting
- Architecture & configuration
- API documentation
- Code & database queries

**📊 Business:**
- Pricing strategies & BuyBox optimization
- Omnichannel commerce
- Competitor analysis
- Sales growth tactics

**🚀 Operations:**
- Crawler & Calculator setup
- SnappShop/TapsiShop integration
- Health monitoring
- Performance tuning

What would you like to know?"""

    # Match topics
    topics_matched = []
    
    # Check for topic keywords
    topic_keywords = {
        'overview': ['vware', 'what is', 'platform', 'چیست', 'overview', 'about'],
        'crawler': ['crawler', 'crawl', 'کراول', 'supplier', 'scrape', 'fetch price'],
        'calculator': ['calculator', 'calc', 'pricing', 'buybox', 'margin', 'محاسبه', 'قیمت'],
        'snappshop': ['snappshop', 'اسنپ', 'snap shop', 'marketplace'],
        'tapsishop': ['tapsishop', 'tapsi', 'تپسی'],
        'omnichannel': ['omnichannel', 'omni', 'channel', 'کانال', 'multi-channel'],
        'pricing': ['price', 'pricing', 'buybox', 'buy box', 'قیمت', 'strategy'],
        'architecture': ['architecture', 'code', 'structure', 'technical', 'database', 'schema', 'project'],
        'configuration': ['config', 'setting', 'setup', 'appsetting', 'environment', 'تنظیم'],
        'competitors': ['competitor', 'starbot', 'markito', 'mobisha', 'رقیب', 'compare'],
        'troubleshooting': ['error', 'problem', 'issue', 'debug', 'fix', 'مشکل', 'خطا', 'troubleshoot'],
        'sales': ['sales', 'sell', 'growth', 'فروش', 'revenue', 'gmv'],
        'api': ['api', 'endpoint', 'rest', 'request', 'response']
    }
    
    for topic, keywords in topic_keywords.items():
        if any(kw in message_lower for kw in keywords):
            topics_matched.append(topic)
    
    # Return matched knowledge
    if topics_matched:
        responses = []
        for topic in topics_matched[:2]:  # Limit to 2 topics
            if topic in VWARE_KNOWLEDGE:
                responses.append(VWARE_KNOWLEDGE[topic])
        
        if responses:
            return "\n\n---\n\n".join(responses)
    
    # Specific questions
    if 'start' in message_lower and ('all' in message_lower or 'service' in message_lower):
        return """**Starting Services**

**From Dashboard:**
Click "Start All" button in Control Center, or click "Start" on individual service cards.

**From Command Line:**
```powershell
# Start Crawler
.\\VWare-Crawler-Lite.exe

# Start Calculator
.\\VWare-Calculator-Lite.exe

# Start SnappShop Service
dotnet run --project Client/VWare.SnappShop.Service

# Start TapsiShop Service  
dotnet run --project Client/Viravin.TapsiShop.Service
```

**Recommended Order:**
1. Crawler (fetches prices first)
2. Calculator (needs crawler data)
3. Marketplace services (need calculated prices)"""

    if 'stop' in message_lower:
        return """**Stopping Services**

**From Dashboard:**
Click "Stop All" or individual "Stop" buttons.

**From Command Line:**
```powershell
# Stop by process name
Stop-Process -Name "VWare-Crawler-Lite" -Force
Stop-Process -Name "VWare-Calculator-Lite" -Force

# Or find and kill by PID
Get-Process -Name "VWare*" | Stop-Process -Force
```

Services save their state before stopping."""

    if 'log' in message_lower:
        return """**Viewing Logs**

**Dashboard:** Go to Logs page, filter by service and level.

**File Locations:**
```
logs/crawler-*.log      # Crawler logs
logs/calculator-*.log   # Calculator logs
output/health-report.*  # Health check results
```

**PowerShell:**
```powershell
# View recent logs
Get-Content logs\\crawler-live.log -Tail 100

# Search for errors
Select-String -Path logs\\*.log -Pattern "ERROR"
```"""

    if 'health' in message_lower or 'status' in message_lower:
        return """**Health Checks**

**From Dashboard:**
- Status indicators on each service card
- Click "Health Check" for detailed diagnostics

**From CLI:**
```powershell
.\\VWare-Crawler-Lite.exe --health
.\\VWare-Calculator-Lite.exe --health
```

**Output Files:**
- `output/health-report.json` - Machine readable
- `output/health-report.txt` - Human readable

**Key Metrics:**
- Last run timestamp
- Items processed
- Success/failure counts
- Error breakdown"""

    if 'token' in message_lower or 'api key' in message_lower:
        return """**API Token Setup**

**SnappShop Token:**
1. Login to SnappShop vendor panel
2. Go to Settings → API Access
3. Generate new token
4. Set environment variable:
```powershell
$env:SNAPPSHOP_TOKEN = "your_token_here"
```

**Or add to appsettings.json:**
```json
{
  "SnappShop": {
    "Token": "your_token_here"
  }
}
```

**Token Security:**
- Never commit tokens to git
- Use environment variables in production
- Rotate tokens periodically
- Monitor API usage for anomalies"""

    if 'database' in message_lower or 'db' in message_lower or 'schema' in message_lower:
        return """**Database Schema**

**Main Entities:**

```
Product
├── Id, Name, Brand, Category
└── Variants[]

VWareProduct
├── SnappShopID, TapsiShopID
├── Color, Warranty, PartNumber
└── SupplierLinks[]

CrawlerNormalizedItem
├── SupplierName, Price, Stock
├── Color, Warranty
└── CrawledAt

PriceUpdate
├── ProductId, OldPrice, NewPrice
├── Reason, Status
└── CreatedAt

SnappShopOfferSnapshot
├── ProductId, SellerName
├── Price, DeliveryType
└── BuyBoxPosition
```

**Connection String:**
```json
"ConnectionStrings": {
  "DefaultConnection": "Data Source=vware.db"
}
```"""

    if 'google sheet' in message_lower or 'sheet' in message_lower:
        return """**Google Sheets Integration**

**Required Sheets:**

1. **Robot Data Model (RDM)**
   - Product definitions
   - Supplier links
   - Variant mapping

2. **SnapShop Data Model**
   - Pricing rules
   - Commission rates
   - Margin settings

3. **QA Sheets**
   - Crawlers_QA: Crawl results
   - Calculator_QA: Price calculations
   - Errors_QA: Issues to review

**Setup:**
1. Create Google Cloud project
2. Enable Sheets API
3. Create service account
4. Download `client_secrets.json`
5. Share sheets with service account email

**Configuration:**
```json
{
  "GoogleSheets": {
    "SpreadsheetId": "1ABC...xyz",
    "CredentialsPath": "client_secrets.json"
  }
}
```"""

    # Default response with suggestions
    return f"""I can help you with that! Here are some related topics:

**Your question:** "{message}"

**Suggested topics:**
- Type **"overview"** for VWare platform overview
- Type **"crawler"** for crawler service details
- Type **"calculator"** for pricing & BuyBox info
- Type **"snappshop"** for marketplace integration
- Type **"architecture"** for technical details
- Type **"troubleshooting"** for error help
- Type **"pricing"** for pricing strategies
- Type **"competitors"** for comparison
- Type **"sales"** for growth strategies

Or ask me anything specific about VWare, omnichannel commerce, pricing, or e-commerce operations!"""


class DashboardHandler(SimpleHTTPRequestHandler):
    """HTTP request handler for the dashboard API"""

    def __init__(self, *args, **kwargs):
        self.directory = os.path.dirname(os.path.abspath(__file__))
        super().__init__(*args, directory=self.directory, **kwargs)

    def log_message(self, format, *args):
        pass

    def send_json_response(self, data, status=200):
        self.send_response(status)
        self.send_header('Content-Type', 'application/json')
        self.send_header('Access-Control-Allow-Origin', '*')
        self.send_header('Access-Control-Allow-Methods', 'GET, POST, OPTIONS')
        self.send_header('Access-Control-Allow-Headers', 'Content-Type')
        self.end_headers()
        self.wfile.write(json.dumps(data, ensure_ascii=False).encode('utf-8'))

    def do_OPTIONS(self):
        self.send_response(200)
        self.send_header('Access-Control-Allow-Origin', '*')
        self.send_header('Access-Control-Allow-Methods', 'GET, POST, OPTIONS')
        self.send_header('Access-Control-Allow-Headers', 'Content-Type')
        self.end_headers()

    def do_GET(self):
        parsed = urlparse(self.path)
        path = parsed.path

        if path == '/api/status':
            self.send_json_response({'services': get_all_service_status()})
        elif path == '/api/health':
            self.send_json_response({'status': 'ok', 'timestamp': time.strftime('%Y-%m-%d %H:%M:%S')})
        elif path.startswith('/api/service/') and path.endswith('/status'):
            service_id = path.split('/')[3]
            status = get_all_service_status()
            if service_id in status:
                self.send_json_response(status[service_id])
            else:
                self.send_json_response({'error': 'Service not found'}, 404)
        elif path == '/api/logs':
            query = parse_qs(parsed.query)
            service_filter = query.get('service', ['all'])[0]
            level_filter = query.get('level', ['all'])[0]
            all_logs = []
            for sid, logs in service_logs.items():
                if service_filter == 'all' or service_filter == sid:
                    for log in logs:
                        if level_filter == 'all' or level_filter == log.get('level'):
                            all_logs.append({**log, 'service': sid})
            all_logs.sort(key=lambda x: x.get('timestamp', ''), reverse=True)
            self.send_json_response({'logs': all_logs[:100]})
        elif path == '/api/chat/status':
            self.send_json_response({'status': 'ready', 'available': True})
        else:
            super().do_GET()

    def do_POST(self):
        parsed = urlparse(self.path)
        path = parsed.path

        content_length = int(self.headers.get('Content-Length', 0))
        body = self.rfile.read(content_length).decode('utf-8') if content_length > 0 else '{}'

        try:
            data = json.loads(body) if body else {}
        except json.JSONDecodeError:
            data = {}

        if path.startswith('/api/service/'):
            parts = path.split('/')
            if len(parts) >= 4:
                service_id = parts[3]
                action = parts[4] if len(parts) > 4 else None

                if action == 'start':
                    result = start_service(service_id)
                    self.send_json_response(result)
                elif action == 'stop':
                    result = stop_service(service_id)
                    self.send_json_response(result)
                elif action == 'restart':
                    result = restart_service(service_id)
                    self.send_json_response(result)
                elif action == 'health':
                    result = run_health_check(service_id)
                    self.send_json_response(result)
                else:
                    self.send_json_response({'error': 'Unknown action'}, 400)
            else:
                self.send_json_response({'error': 'Invalid path'}, 400)

        elif path == '/api/services/start-all':
            result = start_all_services()
            self.send_json_response(result)

        elif path == '/api/services/stop-all':
            result = stop_all_services()
            self.send_json_response(result)

        elif path == '/api/chat/message':
            message = data.get('message', '')
            history = data.get('conversationHistory', [])
            
            # Full admin access - no restrictions
            response = get_ai_response(message, history)
            
            self.send_json_response({
                'success': True, 
                'message': response
            })

        else:
            self.send_json_response({'error': 'Not found'}, 404)


def main():
    print(f"""
================================================================
          VWare Dashboard Server
          (Admin Mode - Full Access)
================================================================
  Server:     http://{HOST}:{PORT}
  Dashboard:  http://{HOST}:{PORT}/index.html

  AI Chat: Full access to all VWare knowledge enabled

  Press Ctrl+C to stop
================================================================
""")

    try:
        server = HTTPServer((HOST, PORT), DashboardHandler)
        # Auto-open browser after server is ready
        url = f'http://{HOST}:{PORT}/index.html'
        print(f"  Opening browser: {url}")
        threading.Timer(0.5, webbrowser.open, args=[url]).start()
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nShutting down server...")
        stop_all_services()
        server.shutdown()
    except socket.error as e:
        if e.errno == 10048:
            print(f"Error: Port {PORT} is already in use.")
            print("Stop the existing server or change the PORT.")
        else:
            raise


if __name__ == '__main__':
    main()
