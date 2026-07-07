#!/usr/bin/env python3
"""
VWare Dashboard Backend Server
Enhanced with Claude AI Integration & Persian Support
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
import urllib.request
import urllib.error

# Configuration
PORT = 8080
HOST = 'localhost'
VWARE_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
AI_KNOWLEDGE_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ai-knowledge')

# GapGPT API Configuration (Claude API Proxy for Iran)
GAPGPT_API_URL = "https://api.gapgpt.app/v1/chat/completions"
GAPGPT_FALLBACK_URL = "https://api.gapapi.com/v1/chat/completions"
CLAUDE_MODEL = "claude-sonnet-4-5-20250929"  # Fast and capable

# Service definitions with their commands and process tracking
SERVICES = {
    'crawler': {
        'name': 'Crawler Service',
        'nameFa': 'سرویس کراولر',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.Crawler.Service'],
        'process_name': 'VWare.Crawler.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Crawls competitor prices from supplier websites',
        'descriptionFa': 'قیمت رقبا را از وب‌سایت‌های تأمین‌کننده جمع‌آوری می‌کند'
    },
    'calculator': {
        'name': 'Calculator Service',
        'nameFa': 'سرویس ماشین‌حساب',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.Calculator.Service'],
        'process_name': 'VWare.Calculator.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Calculates optimal prices with BuyBox optimization',
        'descriptionFa': 'قیمت‌های بهینه را با بهینه‌سازی BuyBox محاسبه می‌کند'
    },
    'snappshop': {
        'name': 'SnappShop Service',
        'nameFa': 'سرویس اسنپ‌شاپ',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.SnappShop.Service'],
        'process_name': 'VWare.SnappShop.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Updates product prices on SnappShop marketplace',
        'descriptionFa': 'قیمت محصولات را در مارکت‌پلیس اسنپ‌شاپ به‌روز می‌کند'
    },
    'tapsishop': {
        'name': 'TapsiShop Service',
        'nameFa': 'سرویس تپسی‌شاپ',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/Viravin.TapsiShop.Service'],
        'process_name': 'Viravin.TapsiShop.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Syncs products with TapsiShop marketplace',
        'descriptionFa': 'محصولات را با مارکت‌پلیس تپسی‌شاپ همگام‌سازی می‌کند'
    },
    'telegram': {
        'name': 'Telegram Bot',
        'nameFa': 'ربات تلگرام',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.TelegramBot.Sevice'],
        'process_name': 'VWare.TelegramBot.Sevice',
        'working_dir': VWARE_ROOT,
        'description': 'Sends notifications and alerts via Telegram',
        'descriptionFa': 'اعلان‌ها و هشدارها را از طریق تلگرام ارسال می‌کند'
    },
    'automation': {
        'name': 'SnappShop Automation',
        'nameFa': 'اتوماسیون اسنپ‌شاپ',
        'start_cmd': ['dotnet', 'run', '--project', 'Client/VWare.SnappShop.Automation.Service'],
        'process_name': 'VWare.SnappShop.Automation.Service',
        'working_dir': VWARE_ROOT,
        'description': 'Automated product availability management',
        'descriptionFa': 'مدیریت خودکار موجودی محصولات'
    }
}

# Track running processes
running_processes = {}
service_logs = {sid: [] for sid in SERVICES}
service_stats = {sid: {'items_processed': 0, 'success_rate': 100, 'last_run': None, 'errors': 0} for sid in SERVICES}

# Chat history for context
chat_sessions = {}


# ═══════════════════════════════════════════════════════════════════════════════
# AI KNOWLEDGE BASE LOADER
# ═══════════════════════════════════════════════════════════════════════════════

def load_knowledge_base():
    """Load all knowledge base files"""
    knowledge = {
        'faq': [],
        'competitors': [],
        'advantages': {},
        'comparison': {}
    }

    try:
        # Load FAQ
        faq_path = os.path.join(AI_KNOWLEDGE_PATH, 'faq.json')
        if os.path.exists(faq_path):
            with open(faq_path, 'r', encoding='utf-8') as f:
                knowledge['faq'] = json.load(f)

        # Load Competitors
        competitors_path = os.path.join(AI_KNOWLEDGE_PATH, 'competitors.json')
        if os.path.exists(competitors_path):
            with open(competitors_path, 'r', encoding='utf-8') as f:
                knowledge['competitors'] = json.load(f)

        # Load VWare Advantages
        advantages_path = os.path.join(AI_KNOWLEDGE_PATH, 'vware-advantages.json')
        if os.path.exists(advantages_path):
            with open(advantages_path, 'r', encoding='utf-8') as f:
                knowledge['advantages'] = json.load(f)

        # Load Comparison Matrix
        comparison_path = os.path.join(AI_KNOWLEDGE_PATH, 'comparison-matrix.json')
        if os.path.exists(comparison_path):
            with open(comparison_path, 'r', encoding='utf-8') as f:
                knowledge['comparison'] = json.load(f)

    except Exception as e:
        print(f"Warning: Could not load knowledge base: {e}")

    return knowledge

# Load knowledge base at startup
KNOWLEDGE_BASE = load_knowledge_base()


def build_system_prompt(language='en'):
    """Build the system prompt for Claude with all knowledge"""

    # Get current service status
    status_info = get_all_service_status()
    running_services = [s['name'] for s in status_info.values() if s.get('running')]
    stopped_services = [s['name'] for s in status_info.values() if not s.get('running')]

    if language == 'fa':
        system_prompt = """شما دستیار هوشمند VWare هستید - پلتفرم قیمت‌گذاری و مدیریت فروش چندکاناله برای فروشندگان ایرانی.

## درباره VWare
VWare تنها راه‌حل در ایران است که از API اسنپ‌شاپ پشتیبانی کامل می‌کند. این ابزار روی کامپیوتر شما اجرا می‌شود (بدون وابستگی به سرور) و هزینه ماهانه ندارد.

## قابلیت‌های اصلی:
- کراول قیمت از ۷+ تأمین‌کننده (لیپاک، فرنا، گوشی‌آنلاین، زیترو، ۱۹کالا، کالاتیک، موبایل۱۴۰)
- محاسبه قیمت بهینه با بهینه‌سازی BuyBox
- آپدیت خودکار قیمت در اسنپ‌شاپ و تپسی‌شاپ
- محافظت از حداقل سود
- اعلان‌های تلگرام

## مزایای VWare نسبت به رقبا (استاربات، مارکیتو، موبیشا):
1. تنها ربات با پشتیبانی کامل اسنپ‌شاپ
2. نصب محلی - داده‌های شما پیش خودتان می‌ماند
3. کراول چندین تأمین‌کننده (رقبا فقط دیجی‌کالا دارند)
4. بدون هزینه ماهانه
5. قابلیت سفارشی‌سازی

## وضعیت فعلی سرویس‌ها:
"""
        if running_services:
            system_prompt += f"- در حال اجرا: {', '.join(running_services)}\n"
        if stopped_services:
            system_prompt += f"- متوقف: {', '.join(stopped_services)}\n"

        system_prompt += """
## دستورالعمل‌ها:
- به فارسی پاسخ دهید
- پاسخ‌های مختصر و مفید بدهید
- اگر کاربر سوال فنی دارد، راهنمایی گام به گام ارائه دهید
- همیشه مزایای VWare را نسبت به رقبا برجسته کنید
"""
    else:
        system_prompt = """You are the VWare AI Assistant - the intelligent omnichannel pricing platform for Iranian e-commerce sellers.

## About VWare
VWare is the ONLY solution in Iran with full SnappShop API integration. It runs locally on your computer (no cloud dependency) and has no monthly fees.

## Core Capabilities:
- Price crawling from 7+ suppliers (Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik, Mobile140)
- Optimal price calculation with BuyBox optimization
- Automatic price updates on SnappShop and TapsiShop
- Minimum margin protection
- Telegram notifications

## VWare Advantages over Competitors (StarBot, Markito, Mobisha):
1. ONLY bot with full SnappShop support
2. Local installation - your data stays with you
3. Multi-supplier crawling (competitors only have Digikala)
4. No monthly fees
5. Customizable

## Current Service Status:
"""
        if running_services:
            system_prompt += f"- Running: {', '.join(running_services)}\n"
        if stopped_services:
            system_prompt += f"- Stopped: {', '.join(stopped_services)}\n"

        system_prompt += """
## Instructions:
- Provide concise, helpful responses
- If user asks technical questions, provide step-by-step guidance
- Always highlight VWare advantages over competitors
- Support both English and Persian (Farsi)
"""

    # Add FAQ knowledge
    if KNOWLEDGE_BASE.get('faq', {}).get('categories'):
        system_prompt += "\n\n## Frequently Asked Questions:\n"
        for category in KNOWLEDGE_BASE['faq']['categories'][:3]:  # Limit to avoid token overflow
            for q in category.get('questions', [])[:2]:
                if language == 'fa':
                    system_prompt += f"Q: {q.get('questionFa', q.get('question', ''))}\nA: {q.get('answerFa', q.get('answer', ''))}\n\n"
                else:
                    system_prompt += f"Q: {q.get('question', '')}\nA: {q.get('answer', '')}\n\n"

    return system_prompt


def detect_language(text):
    """Detect if text is Persian/Farsi"""
    # Persian Unicode range
    persian_pattern = re.compile(r'[\u0600-\u06FF\u0750-\u077F\u08A0-\u08FF\uFB50-\uFDFF\uFE70-\uFEFF]')
    persian_chars = len(persian_pattern.findall(text))
    total_chars = len(text.replace(' ', ''))

    if total_chars == 0:
        return 'en'

    # If more than 30% Persian characters, consider it Persian
    return 'fa' if persian_chars / total_chars > 0.3 else 'en'


# ═══════════════════════════════════════════════════════════════════════════════
# CLAUDE API INTEGRATION
# ═══════════════════════════════════════════════════════════════════════════════

def call_claude_api(messages, api_key, language='en'):
    """Call Claude API via GapGPT proxy"""

    system_prompt = build_system_prompt(language)

    payload = {
        "model": CLAUDE_MODEL,
        "max_tokens": 2048,
        "system": system_prompt,
        "messages": messages
    }

    headers = {
        "Content-Type": "application/json",
        "Authorization": f"Bearer {api_key}"
    }

    # Try primary API
    for api_url in [GAPGPT_API_URL, GAPGPT_FALLBACK_URL]:
        try:
            data = json.dumps(payload).encode('utf-8')
            req = urllib.request.Request(api_url, data=data, headers=headers, method='POST')

            with urllib.request.urlopen(req, timeout=30) as response:
                result = json.loads(response.read().decode('utf-8'))

                if 'choices' in result and len(result['choices']) > 0:
                    return {
                        'success': True,
                        'message': result['choices'][0]['message']['content'],
                        'model': CLAUDE_MODEL,
                        'api': 'claude'
                    }

        except urllib.error.HTTPError as e:
            print(f"API Error ({api_url}): {e.code} - {e.reason}")
            continue
        except urllib.error.URLError as e:
            print(f"URL Error ({api_url}): {e.reason}")
            continue
        except Exception as e:
            print(f"Error calling Claude API ({api_url}): {e}")
            continue

    return None


def get_ai_response(message, history=None, session_id=None):
    """Generate AI response - tries Claude API first, falls back to local knowledge"""

    # Detect language
    language = detect_language(message)

    # Get API key from environment
    api_key = os.environ.get('GAPGPT_API_KEY') or os.environ.get('CLAUDE_API_KEY')

    # Build messages for Claude
    messages = []
    if history:
        for h in history[-10:]:  # Last 10 messages for context
            role = 'user' if h.get('role') == 'user' else 'assistant'
            messages.append({"role": role, "content": h.get('content', '')})

    messages.append({"role": "user", "content": message})

    # Try Claude API if key is available
    if api_key:
        claude_response = call_claude_api(messages, api_key, language)
        if claude_response:
            return claude_response

    # Fallback to local knowledge base
    return get_local_ai_response(message, language)


def get_local_ai_response(message, language='en'):
    """Fallback to local knowledge base when API is unavailable"""

    message_lower = message.lower().strip()

    # Greeting responses
    greetings_en = ['hello', 'hi', 'hey', 'help', 'start']
    greetings_fa = ['سلام', 'درود', 'کمک', 'شروع', 'راهنما']

    if any(g in message_lower for g in greetings_en + greetings_fa):
        if language == 'fa':
            return {
                'success': True,
                'message': """👋 **به دستیار هوشمند VWare خوش آمدید!**

من می‌توانم در موارد زیر به شما کمک کنم:

**🔧 فنی:**
- مدیریت و عیب‌یابی سرویس‌ها
- معماری و پیکربندی
- مستندات API

**📊 کسب‌وکار:**
- استراتژی‌های قیمت‌گذاری و بهینه‌سازی BuyBox
- تجارت چندکاناله
- تحلیل رقبا

**🚀 عملیات:**
- راه‌اندازی کراولر و ماشین‌حساب
- یکپارچه‌سازی اسنپ‌شاپ/تپسی‌شاپ
- نظارت بر سلامت سیستم

💡 **نکته:** برای فعال‌سازی هوش مصنوعی Claude، متغیر محیطی `GAPGPT_API_KEY` را تنظیم کنید.

چه سوالی دارید؟""",
                'model': 'local-knowledge',
                'api': 'fallback'
            }
        else:
            return {
                'success': True,
                'message': """👋 **Welcome to VWare AI Assistant!**

I can help you with:

**🔧 Technical:**
- Service management & troubleshooting
- Architecture & configuration
- API documentation

**📊 Business:**
- Pricing strategies & BuyBox optimization
- Omnichannel commerce
- Competitor analysis

**🚀 Operations:**
- Crawler & Calculator setup
- SnappShop/TapsiShop integration
- Health monitoring

💡 **Tip:** Set `GAPGPT_API_KEY` environment variable to enable Claude AI.

What would you like to know?""",
                'model': 'local-knowledge',
                'api': 'fallback'
            }

    # Search FAQ for matching questions
    if KNOWLEDGE_BASE.get('faq', {}).get('categories'):
        for category in KNOWLEDGE_BASE['faq']['categories']:
            for q in category.get('questions', []):
                q_text = q.get('questionFa', '') + ' ' + q.get('question', '')
                if any(keyword in message_lower for keyword in q_text.lower().split()[:5]):
                    if language == 'fa':
                        return {
                            'success': True,
                            'message': f"**{q.get('questionFa', q.get('question'))}**\n\n{q.get('answerFa', q.get('answer'))}",
                            'model': 'local-faq',
                            'api': 'fallback'
                        }
                    else:
                        return {
                            'success': True,
                            'message': f"**{q.get('question')}**\n\n{q.get('answer')}",
                            'model': 'local-faq',
                            'api': 'fallback'
                        }

    # Competitor comparison
    competitor_keywords = ['استاربات', 'starbot', 'مارکیتو', 'markito', 'موبیشا', 'mobisha', 'رقیب', 'competitor', 'compare', 'مقایسه']
    if any(kw in message_lower for kw in competitor_keywords):
        if language == 'fa':
            return {
                'success': True,
                'message': """**مقایسه VWare با رقبا**

| ویژگی | VWare | استاربات | مارکیتو | موبیشا |
|-------|-------|----------|---------|--------|
| پشتیبانی اسنپ‌شاپ | ✅ | ❌ | ❌ | ❌ |
| پشتیبانی تپسی‌شاپ | ✅ | ❌ | ❌ | ❌ |
| کراول چند تأمین‌کننده | ✅ (۷+) | ❌ | ❌ | ❌ |
| نصب محلی | ✅ | ❌ (SaaS) | ❌ (SaaS) | ❌ (SaaS) |
| بدون هزینه ماهانه | ✅ | ❌ | ❌ | ❌ |
| بهینه‌سازی BuyBox | ✅ | ✅ | ❌ | ❌ |
| حفظ حریم خصوصی داده | ✅ | ❌ | ❌ | ❌ |

🎯 **VWare تنها ربات قیمت‌گذاری در ایران با پشتیبانی کامل اسنپ‌شاپ است!**""",
                'model': 'local-comparison',
                'api': 'fallback'
            }
        else:
            return {
                'success': True,
                'message': """**VWare vs Competitors**

| Feature | VWare | StarBot | Markito | Mobisha |
|---------|-------|---------|---------|---------|
| SnappShop API | ✅ | ❌ | ❌ | ❌ |
| TapsiShop API | ✅ | ❌ | ❌ | ❌ |
| Multi-Supplier Crawl | ✅ (7+) | ❌ | ❌ | ❌ |
| Local Installation | ✅ | ❌ (SaaS) | ❌ (SaaS) | ❌ (SaaS) |
| No Monthly Fee | ✅ | ❌ | ❌ | ❌ |
| BuyBox Optimization | ✅ | ✅ | ❌ | ❌ |
| Data Privacy | ✅ | ❌ | ❌ | ❌ |

🎯 **VWare is the ONLY pricing bot in Iran with full SnappShop support!**""",
                'model': 'local-comparison',
                'api': 'fallback'
            }

    # Service-related queries
    service_keywords = ['سرویس', 'service', 'کراولر', 'crawler', 'ماشین‌حساب', 'calculator', 'start', 'stop', 'شروع', 'متوقف']
    if any(kw in message_lower for kw in service_keywords):
        status = get_all_service_status()
        running = [s['name'] for s in status.values() if s.get('running')]
        stopped = [s['name'] for s in status.values() if not s.get('running')]

        if language == 'fa':
            msg = "**وضعیت سرویس‌ها:**\n\n"
            if running:
                msg += f"🟢 **در حال اجرا:** {', '.join(running)}\n"
            if stopped:
                msg += f"🔴 **متوقف:** {', '.join(stopped)}\n"
            msg += "\nاز دکمه‌های داشبورد برای کنترل سرویس‌ها استفاده کنید."
        else:
            msg = "**Service Status:**\n\n"
            if running:
                msg += f"🟢 **Running:** {', '.join(running)}\n"
            if stopped:
                msg += f"🔴 **Stopped:** {', '.join(stopped)}\n"
            msg += "\nUse the dashboard buttons to control services."

        return {'success': True, 'message': msg, 'model': 'local-status', 'api': 'fallback'}

    # Default response
    if language == 'fa':
        return {
            'success': True,
            'message': f"""متوجه سوال شما شدم: "{message}"

موضوعات پیشنهادی:
- **"ویوِیر چیست"** - معرفی پلتفرم
- **"کراولر"** - جزئیات سرویس کراولر
- **"قیمت‌گذاری"** - استراتژی‌های BuyBox
- **"رقبا"** - مقایسه با استاربات و مارکیتو
- **"عیب‌یابی"** - راهنمای رفع مشکلات

💡 برای پاسخ‌های هوشمندتر، `GAPGPT_API_KEY` را تنظیم کنید.""",
            'model': 'local-default',
            'api': 'fallback'
        }
    else:
        return {
            'success': True,
            'message': f"""I understand you're asking about: "{message}"

Suggested topics:
- **"what is vware"** - Platform overview
- **"crawler"** - Crawler service details
- **"pricing"** - BuyBox strategies
- **"competitors"** - Compare with StarBot, Markito
- **"troubleshooting"** - Error help

💡 For smarter responses, set `GAPGPT_API_KEY` environment variable.""",
            'model': 'local-default',
            'api': 'fallback'
        }


# ═══════════════════════════════════════════════════════════════════════════════
# SERVICE MANAGEMENT
# ═══════════════════════════════════════════════════════════════════════════════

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
            'nameFa': svc.get('nameFa', svc['name']),
            'running': is_running,
            'description': svc['description'],
            'descriptionFa': svc.get('descriptionFa', svc['description']),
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
# HTTP SERVER
# ═══════════════════════════════════════════════════════════════════════════════

class DashboardHandler(SimpleHTTPRequestHandler):
    """HTTP request handler for the dashboard API"""

    def __init__(self, *args, **kwargs):
        self.directory = os.path.dirname(os.path.abspath(__file__))
        super().__init__(*args, directory=self.directory, **kwargs)

    def log_message(self, format, *args):
        pass

    def send_json_response(self, data, status=200):
        self.send_response(status)
        self.send_header('Content-Type', 'application/json; charset=utf-8')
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
            api_key = os.environ.get('GAPGPT_API_KEY') or os.environ.get('CLAUDE_API_KEY')
            self.send_json_response({
                'status': 'ready',
                'available': True,
                'claude_enabled': bool(api_key),
                'model': CLAUDE_MODEL if api_key else 'local-knowledge'
            })
        elif path == '/api/knowledge':
            # Return knowledge base summary
            self.send_json_response({
                'faq_categories': len(KNOWLEDGE_BASE.get('faq', {}).get('categories', [])),
                'competitors': len(KNOWLEDGE_BASE.get('competitors', {}).get('competitors', [])),
                'advantages': len(KNOWLEDGE_BASE.get('advantages', {}).get('uniqueSellingPoints', []))
            })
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
            session_id = data.get('sessionId', 'default')

            # Get AI response with Claude or fallback
            response = get_ai_response(message, history, session_id)

            self.send_json_response({
                'success': response.get('success', True),
                'message': response.get('message', ''),
                'model': response.get('model', 'unknown'),
                'api': response.get('api', 'unknown')
            })

        else:
            self.send_json_response({'error': 'Not found'}, 404)


def main():
    api_key = os.environ.get('GAPGPT_API_KEY') or os.environ.get('CLAUDE_API_KEY')
    claude_status = "Enabled" if api_key else "Disabled (set GAPGPT_API_KEY)"

    print(f"""
================================================================
          VWare Command Center
          (AI-Powered Dashboard)
================================================================
  Server:      http://{HOST}:{PORT}
  Dashboard:   http://{HOST}:{PORT}/index.html

  Claude AI:   {claude_status}
  Model:       {CLAUDE_MODEL}
  Languages:   English + Persian (Farsi)

  Knowledge Base: {len(KNOWLEDGE_BASE.get('faq', {}).get('categories', []))} FAQ categories loaded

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
