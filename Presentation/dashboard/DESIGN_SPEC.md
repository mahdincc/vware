# VWare Dashboard - Complete Design & Implementation Spec

## FOR CLAUDE CLI - READ THIS ENTIRE FILE FIRST

---

## 1. PROJECT OVERVIEW

**Goal:** Refactor VWare Dashboard so users can manage ALL VWare systems from a single interface.

**Location:** `D:\Games\V Ware\codex\VWare\Presentation\dashboard\`

**Output:** Single `index.html` file (self-contained with CSS + JS)

---

## 2. PAGES TO IMPLEMENT

### Page 1: CONTROL CENTER (Home)
Main dashboard with service status overview and quick actions.

### Page 2: SERVICES 
Detailed service management with start/stop controls.

### Page 3: LEARN VWARE
Educational content about VWare platform and services.

### Page 4: ANALYTICS
Performance metrics and charts (placeholder/mock).

### Page 5: LOGS
Centralized log viewer with filtering.

### Page 6: SETTINGS
Configuration management.

### Page 7: HELP
Documentation and FAQ.

---

## 3. DESIGN SYSTEM

### 3.1 Colors

```css
/* Primary */
--primary: #0f766e;
--primary-hover: #0d5d57;
--primary-light: #14b8a6;

/* Status */
--success: #22c55e;
--warning: #f59e0b;
--danger: #ef4444;
--info: #3b82f6;

/* Neutrals */
--gray-900: #0f172a;
--gray-800: #1e293b;
--gray-700: #334155;
--gray-600: #475569;
--gray-500: #64748b;
--gray-400: #94a3b8;
--gray-300: #cbd5e1;
--gray-200: #e2e8f0;
--gray-100: #f1f5f9;
--gray-50: #f8fafc;
--white: #ffffff;
```

### 3.2 Typography

```css
font-family: 'Inter', -apple-system, BlinkMacSystemFont, sans-serif;

/* Sizes */
--text-xs: 0.75rem;    /* 12px */
--text-sm: 0.875rem;   /* 14px */
--text-base: 1rem;     /* 16px */
--text-lg: 1.125rem;   /* 18px */
--text-xl: 1.25rem;    /* 20px */
--text-2xl: 1.5rem;    /* 24px */
--text-3xl: 1.875rem;  /* 30px */
```

### 3.3 Spacing & Radius

```css
--radius-sm: 6px;
--radius-md: 8px;
--radius-lg: 12px;
--radius-xl: 16px;

--space-1: 4px;
--space-2: 8px;
--space-3: 12px;
--space-4: 16px;
--space-5: 20px;
--space-6: 24px;
--space-8: 32px;
```

### 3.4 Shadows

```css
--shadow-sm: 0 1px 2px rgba(0,0,0,0.05);
--shadow-md: 0 4px 6px -1px rgba(0,0,0,0.1);
--shadow-lg: 0 10px 15px -3px rgba(0,0,0,0.1);
```

---

## 4. LAYOUT STRUCTURE

```
┌─────────────────────────────────────────────────────────────────┐
│                         HEADER (64px)                           │
│  [☰] VWare Dashboard          [Search...]  [🔔] [⚙] [👤]       │
├────────────┬────────────────────────────────────────────────────┤
│            │                                                    │
│  SIDEBAR   │                    MAIN CONTENT                    │
│  (240px)   │                                                    │
│            │                                                    │
│  • Home    │    ┌─────────────────────────────────────────┐    │
│  • Services│    │         PAGE CONTENT HERE               │    │
│  • Learn   │    │                                         │    │
│  • Analytics    │                                         │    │
│  • Logs    │    │                                         │    │
│  • Settings│    │                                         │    │
│  • Help    │    └─────────────────────────────────────────┘    │
│            │                                                    │
│ ─────────  │                                                    │
│ [Status]   │                                                    │
│ ● Online   │                                                    │
└────────────┴────────────────────────────────────────────────────┘
```

---

## 5. COMPONENT DESIGNS

### 5.1 Service Status Card

```
┌────────────────────────────────────────┐
│  [🔍]                         ● Running │
│                                         │
│  Crawler Service                        │
│  Collecting prices from 6 suppliers     │
│                                         │
│  ┌─────────────┐  ┌─────────────┐      │
│  │    1,234    │  │   5m ago    │      │
│  │ Items Today │  │  Last Run   │      │
│  └─────────────┘  └─────────────┘      │
│                                         │
│  Progress: ████████░░ 80%               │
│  Currently: Crawling Lipak...           │
│                                         │
├─────────────────────────────────────────┤
│  [▶ Start] [■ Stop] [📋 Logs] [⚙]      │
└─────────────────────────────────────────┘
```

**Status Indicators:**
- 🟢 Running - Green dot with pulse animation
- 🟡 Idle - Amber dot, static
- 🔴 Stopped - Red dot, static  
- ⚪ Unknown - Gray dot, static

### 5.2 Navigation Item

```
┌────────────────────────────────┐
│  [icon]  Label           [3]  │  ← Badge (optional)
└────────────────────────────────┘

States:
- Default: bg-transparent, text-gray-600
- Hover: bg-gray-100, text-gray-800
- Active: bg-primary, text-white
```

### 5.3 Button Variants

```
Primary:   [████████████]  bg-primary, text-white
Secondary: [────────────]  bg-white, border, text-gray-700
Success:   [████████████]  bg-success, text-white
Danger:    [████████████]  bg-danger, text-white
Ghost:     [            ]  bg-transparent, text-gray-600
```

### 5.4 Stat Card (Small)

```
┌──────────────────┐
│  [icon]    +12%  │
│                  │
│     1,234        │
│  Items Crawled   │
└──────────────────┘
```

### 5.5 Toast Notification

```
┌─────────────────────────────────────┐
│  [✓]  Service Started         [×]  │
│       Crawler is now running        │
└─────────────────────────────────────┘
```

---

## 6. PAGE DESIGNS

### 6.1 CONTROL CENTER (Home)

```
┌─────────────────────────────────────────────────────────────┐
│  Control Center                                             │
│  Monitor and manage all VWare services                      │
│                                           [Refresh] [Help]  │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  SYSTEM STATUS                                              │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐       │
│  │ 4/6      │ │ 1,234    │ │ 98.5%    │ │ 5m       │       │
│  │ Services │ │ Crawled  │ │ Success  │ │ Last Run │       │
│  │ Running  │ │ Today    │ │ Rate     │ │          │       │
│  └──────────┘ └──────────┘ └──────────┘ └──────────┘       │
│                                                             │
│  SERVICES                                                   │
│  ┌─────────────────┐ ┌─────────────────┐                   │
│  │ Crawler Service │ │ Calculator Svc  │                   │
│  │ ● Running       │ │ ● Running       │                   │
│  │ [Stop] [Logs]   │ │ [Stop] [Logs]   │                   │
│  └─────────────────┘ └─────────────────┘                   │
│  ┌─────────────────┐ ┌─────────────────┐                   │
│  │ SnappShop Svc   │ │ TapsiShop Svc   │                   │
│  │ ● Running       │ │ ○ Stopped       │                   │
│  │ [Stop] [Logs]   │ │ [Start] [Logs]  │                   │
│  └─────────────────┘ └─────────────────┘                   │
│                                                             │
│  QUICK ACTIONS                                              │
│  [▶ Start All] [■ Stop All] [🔍 Run Diagnostics]           │
│                                                             │
│  RECENT ACTIVITY                                            │
│  • 5m ago - Crawler completed: 1,234 items                  │
│  • 10m ago - Calculator updated 56 prices                   │
│  • 15m ago - SnappShop sync completed                       │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 6.2 SERVICES PAGE

```
┌─────────────────────────────────────────────────────────────┐
│  Services                                                   │
│  Manage individual VWare services                           │
│                                    [Start All] [Stop All]   │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  [🔍] CRAWLER SERVICE                    ● Running  │   │
│  │                                                      │   │
│  │  Crawls competitor prices from supplier websites     │   │
│  │                                                      │   │
│  │  Suppliers: Lipak, Farnaa, GooshiOnline, Zitro,     │   │
│  │             19Kala, Kalatik, Mobile140               │   │
│  │                                                      │   │
│  │  ┌────────┐ ┌────────┐ ┌────────┐ ┌────────┐       │   │
│  │  │ 1,234  │ │ 98.5%  │ │ 5m ago │ │ 2.3s   │       │   │
│  │  │ Items  │ │Success │ │Last Run│ │Avg Time│       │   │
│  │  └────────┘ └────────┘ └────────┘ └────────┘       │   │
│  │                                                      │   │
│  │  Current: Crawling Lipak... ████████░░ 80%          │   │
│  │                                                      │   │
│  │  [■ Stop] [🔄 Restart] [📋 View Logs] [⚙ Config]   │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  [🧮] CALCULATOR SERVICE                 ● Running  │   │
│  │  ... (similar structure)                             │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  (Continue for all 6 services)                              │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 6.3 LEARN VWARE PAGE

```
┌─────────────────────────────────────────────────────────────┐
│  Learn VWare                                                │
│  Everything you need to know about the platform             │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  WHAT IS VWARE?                                             │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  VWare is an intelligent omnichannel pricing        │   │
│  │  platform that automatically:                        │   │
│  │                                                      │   │
│  │  ✓ Crawls competitor prices from 6+ suppliers       │   │
│  │  ✓ Calculates optimal selling prices                │   │
│  │  ✓ Updates listings on SnappShop & TapsiShop        │   │
│  │  ✓ Protects your profit margins                     │   │
│  │  ✓ Competes for BuyBox positions                    │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  AVAILABLE SERVICES                                         │
│  ┌───────────────┐ ┌───────────────┐ ┌───────────────┐    │
│  │ 🔍 Crawler    │ │ 🧮 Calculator │ │ 🛒 Marketplace│    │
│  │               │ │               │ │               │    │
│  │ Collects      │ │ Calculates    │ │ Updates your  │    │
│  │ competitor    │ │ optimal       │ │ prices on     │    │
│  │ prices        │ │ prices        │ │ marketplaces  │    │
│  └───────────────┘ └───────────────┘ └───────────────┘    │
│                                                             │
│  WHY VWARE? (vs Competitors)                                │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ Feature          │ VWare │StarBot│Markito│Mobisha  │   │
│  │──────────────────│───────│───────│───────│─────────│   │
│  │ SnappShop API    │  ✓    │  ✗    │  ✗    │  ✗      │   │
│  │ Multi-Supplier   │  ✓    │  ✗    │  ✗    │  ✗      │   │
│  │ Local Install    │  ✓    │  ✗    │  ✗    │  ✗      │   │
│  │ No Monthly Fee   │  ✓    │  ✗    │  ✗    │  ✗      │   │
│  │ BuyBox Optimize  │  ✓    │  ✓    │  ✗    │  ✗      │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  UPCOMING FEATURES                                          │
│  • Digikala Integration (Q2 2026)                          │
│  • AI-Powered Price Suggestions                            │
│  • Mobile App                                               │
│  • Multi-vendor Support                                     │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 6.4 SETTINGS PAGE

```
┌─────────────────────────────────────────────────────────────┐
│  Settings                                                   │
│  Configure VWare dashboard and services                     │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  [General] [Services] [Notifications] [Appearance]          │
│  ─────────────────────────────────────────────────────────  │
│                                                             │
│  GENERAL                                                    │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  API Endpoint                                        │   │
│  │  [http://localhost:5000/api________________]         │   │
│  │                                                      │   │
│  │  Auto-refresh Interval                               │   │
│  │  [30 seconds ▼]                                      │   │
│  │                                                      │   │
│  │  [ ] Enable notifications                            │   │
│  │  [✓] Show offline mode warning                       │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  APPEARANCE                                                 │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  Theme                                               │   │
│  │  (●) Light  ( ) Dark  ( ) System                    │   │
│  │                                                      │   │
│  │  Sidebar                                             │   │
│  │  [✓] Show labels                                     │   │
│  │  [ ] Collapsed by default                            │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  [Save Changes]                                             │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 6.5 HELP PAGE

```
┌─────────────────────────────────────────────────────────────┐
│  Help & Documentation                                       │
│  Find answers and learn how to use VWare                    │
│                                              [Search...]    │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  QUICK START                                                │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  1. Download VWare from GitHub releases              │   │
│  │  2. Extract to a folder                              │   │
│  │  3. Run: .\VWare-Crawler-Lite.exe --init            │   │
│  │  4. Configure suppliers in input/ folder             │   │
│  │  5. Run: .\VWare-Crawler-Lite.exe --dry-run         │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  FREQUENTLY ASKED QUESTIONS                                 │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ ▼ How do I install VWare?                           │   │
│  │   Download, extract, run with --init                 │   │
│  ├─────────────────────────────────────────────────────┤   │
│  │ ▶ Which suppliers are supported?                    │   │
│  ├─────────────────────────────────────────────────────┤   │
│  │ ▶ How often should I run crawls?                    │   │
│  ├─────────────────────────────────────────────────────┤   │
│  │ ▶ What is dry-run mode?                             │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  CLI COMMANDS                                               │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  Crawler:                                            │   │
│  │  --init      Setup workspace                         │   │
│  │  --dry-run   Preview without changes                 │   │
│  │  --health    Run diagnostics                         │   │
│  │                                                      │   │
│  │  Calculator:                                         │   │
│  │  --dry-run        Preview calculations               │   │
│  │  --confirm-live   Run with live updates              │   │
│  │  --max-updates N  Limit updates                      │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

---

## 7. VWARE SERVICES DATA

```javascript
const SERVICES = [
  {
    id: 'crawler',
    name: 'Crawler Service',
    icon: '🔍', // or SVG
    description: 'Crawls competitor prices from 6+ suppliers',
    suppliers: ['Lipak', 'Farnaa', 'GooshiOnline', 'Zitro', '19Kala', 'Kalatik'],
    commands: {
      start: '.\\VWare-Crawler-Lite.exe',
      stop: 'Stop-Process -Name "VWare-Crawler-Lite"',
      health: '.\\VWare-Crawler-Lite.exe --health'
    }
  },
  {
    id: 'calculator',
    name: 'Calculator Service',
    icon: '🧮',
    description: 'Calculates optimal prices with BuyBox optimization',
    commands: {
      start: '.\\VWare-Calculator-Lite.exe',
      stop: 'Stop-Process -Name "VWare-Calculator-Lite"',
      health: '.\\VWare-Calculator-Lite.exe --health'
    }
  },
  {
    id: 'snappshop',
    name: 'SnappShop Service',
    icon: '🛒',
    description: 'Updates product prices on SnappShop marketplace',
    commands: {
      start: 'dotnet run --project Client/VWare.SnappShop.Service',
      stop: 'Stop-Process -Name "VWare.SnappShop.Service"'
    }
  },
  {
    id: 'tapsishop',
    name: 'TapsiShop Service',
    icon: '🚚',
    description: 'Syncs products with TapsiShop marketplace',
    commands: {
      start: 'dotnet run --project Client/Viravin.TapsiShop.Service',
      stop: 'Stop-Process -Name "Viravin.TapsiShop.Service"'
    }
  },
  {
    id: 'telegram',
    name: 'Telegram Bot',
    icon: '🔔',
    description: 'Sends notifications and alerts via Telegram',
    commands: {
      start: 'dotnet run --project Client/VWare.TelegramBot.Sevice',
      stop: 'Stop-Process -Name "VWare.TelegramBot.Service"'
    }
  },
  {
    id: 'automation',
    name: 'SnappShop Automation',
    icon: '⚙️',
    description: 'Automated product availability management',
    commands: {
      start: 'dotnet run --project Client/VWare.SnappShop.Automation.Service',
      stop: 'Stop-Process -Name "VWare.SnappShop.Automation.Service"'
    }
  }
];
```

---

## 8. JAVASCRIPT FUNCTIONALITY

### 8.1 Navigation (SPA-style)

```javascript
// Hash-based routing
function navigateTo(page) {
  location.hash = page;
  document.querySelectorAll('.page').forEach(p => p.classList.remove('active'));
  document.querySelector(`[data-page="${page}"]`).classList.add('active');
  document.querySelectorAll('.nav-item').forEach(n => n.classList.remove('active'));
  document.querySelector(`.nav-item[data-page="${page}"]`).classList.add('active');
}
```

### 8.2 Service Control

```javascript
// Generate command and copy to clipboard
function startService(serviceId) {
  const service = SERVICES.find(s => s.id === serviceId);
  const command = service.commands.start;
  
  copyToClipboard(command);
  showToast(`Command copied: ${command}`, 'success');
}

function stopService(serviceId) {
  const service = SERVICES.find(s => s.id === serviceId);
  const command = service.commands.stop;
  
  copyToClipboard(command);
  showToast(`Command copied: ${command}`, 'info');
}
```

### 8.3 API Integration (with fallback)

```javascript
async function fetchServiceStatus() {
  try {
    const response = await fetch('http://localhost:5000/api/services/status');
    if (response.ok) {
      return await response.json();
    }
  } catch (e) {
    console.log('API unavailable, using offline mode');
  }
  
  // Fallback: show offline mode
  showOfflineMode();
  return null;
}
```

### 8.4 Toast Notifications

```javascript
function showToast(message, type = 'info') {
  const toast = document.createElement('div');
  toast.className = `toast toast-${type}`;
  toast.innerHTML = `
    <span class="toast-icon">${type === 'success' ? '✓' : 'ℹ'}</span>
    <span class="toast-message">${message}</span>
    <button class="toast-close" onclick="this.parentElement.remove()">×</button>
  `;
  document.getElementById('toast-container').appendChild(toast);
  setTimeout(() => toast.remove(), 5000);
}
```

---

## 9. ICONS (SVG)

Use these inline SVG icons:

```html
<!-- Home -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>
  <polyline points="9 22 9 12 15 12 15 22"/>
</svg>

<!-- Server/Services -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <rect x="2" y="2" width="20" height="8" rx="2" ry="2"/>
  <rect x="2" y="14" width="20" height="8" rx="2" ry="2"/>
  <line x1="6" y1="6" x2="6.01" y2="6"/>
  <line x1="6" y1="18" x2="6.01" y2="18"/>
</svg>

<!-- Book/Learn -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20"/>
  <path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z"/>
</svg>

<!-- Chart/Analytics -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <line x1="18" y1="20" x2="18" y2="10"/>
  <line x1="12" y1="20" x2="12" y2="4"/>
  <line x1="6" y1="20" x2="6" y2="14"/>
</svg>

<!-- Terminal/Logs -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <polyline points="4 17 10 11 4 5"/>
  <line x1="12" y1="19" x2="20" y2="19"/>
</svg>

<!-- Settings -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <circle cx="12" cy="12" r="3"/>
  <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z"/>
</svg>

<!-- Help -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <circle cx="12" cy="12" r="10"/>
  <path d="M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3"/>
  <line x1="12" y1="17" x2="12.01" y2="17"/>
</svg>

<!-- Play -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <polygon points="5 3 19 12 5 21 5 3"/>
</svg>

<!-- Stop -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <rect x="6" y="6" width="12" height="12" rx="2"/>
</svg>

<!-- Refresh -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <polyline points="23 4 23 10 17 10"/>
  <polyline points="1 20 1 14 7 14"/>
  <path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10M1 14l4.64 4.36A9 9 0 0 0 20.49 15"/>
</svg>

<!-- Copy -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <rect x="9" y="9" width="13" height="13" rx="2" ry="2"/>
  <path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"/>
</svg>

<!-- Check -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <polyline points="20 6 9 17 4 12"/>
</svg>

<!-- X/Close -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <line x1="18" y1="6" x2="6" y2="18"/>
  <line x1="6" y1="6" x2="18" y2="18"/>
</svg>

<!-- Menu -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <line x1="3" y1="12" x2="21" y2="12"/>
  <line x1="3" y1="6" x2="21" y2="6"/>
  <line x1="3" y1="18" x2="21" y2="18"/>
</svg>

<!-- Search -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
  <circle cx="11" cy="11" r="8"/>
  <line x1="21" y1="21" x2="16.65" y2="16.65"/>
</svg>
```

---

## 10. RESPONSIVE BREAKPOINTS

```css
/* Desktop: > 1024px - Full sidebar */
/* Tablet: 768px - 1024px - Collapsed sidebar */
/* Mobile: < 768px - Hidden sidebar with hamburger */

@media (max-width: 1024px) {
  .sidebar { width: 72px; }
  .sidebar .nav-label { display: none; }
  .main-wrapper { margin-left: 72px; }
}

@media (max-width: 768px) {
  .sidebar { 
    transform: translateX(-100%);
    position: fixed;
    z-index: 1000;
  }
  .sidebar.open { transform: translateX(0); }
  .main-wrapper { margin-left: 0; }
}
```

---

## 11. IMPLEMENTATION CHECKLIST

- [ ] Create HTML structure with sidebar + main content
- [ ] Implement all 7 pages as sections
- [ ] Add navigation with hash routing
- [ ] Style all components per design system
- [ ] Add service cards with status indicators
- [ ] Implement start/stop buttons (copy commands)
- [ ] Add toast notifications
- [ ] Load FAQ data from ai-knowledge/faq.json
- [ ] Load competitor data from ai-knowledge/comparison-matrix.json
- [ ] Add responsive styles
- [ ] Add keyboard shortcuts (? for help)
- [ ] Test offline mode

---

## 12. FILES TO REFERENCE

- `Presentation/ai-knowledge/faq.json` - FAQ content
- `Presentation/ai-knowledge/comparison-matrix.json` - Feature comparison
- `Presentation/ai-knowledge/competitors.json` - Competitor info
- `Presentation/ai-knowledge/vware-advantages.json` - VWare USPs
- `Presentation/dashboard/data/services.json` - Service definitions

---

**END OF DESIGN SPECIFICATION**


---

## 6.6 AI CHAT PAGE

```
┌─────────────────────────────────────────────────────────────┐
│  AI Assistant                                               │
│  Get help with VWare tools and troubleshooting              │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  ┌─────────────────────────────────┬───────────────────┐   │
│  │                                 │                   │   │
│  │  CHAT AREA                      │  QUICK QUESTIONS  │   │
│  │                                 │                   │   │
│  │  ┌─────────────────────────┐   │  [How do I start  │   │
│  │  │ 🤖 Welcome to VWare     │   │   crawling?]      │   │
│  │  │    Assistant! I can     │   │                   │   │
│  │  │    help you with:       │   │  [Explain health  │   │
│  │  │    • Running tools      │   │   report]         │   │
│  │  │    • CLI commands       │   │                   │   │
│  │  │    • Troubleshooting    │   │  [What CLI        │   │
│  │  └─────────────────────────┘   │   commands?]      │   │
│  │                                 │                   │   │
│  │  ┌─────────────────────────┐   │  [Troubleshoot    │   │
│  │  │ 👤 How do I set up my   │   │   an error]       │   │
│  │  │    products?            │   │                   │   │
│  │  └─────────────────────────┘   │  [Setup products] │   │
│  │                                 │                   │   │
│  │  ┌─────────────────────────┐   │  [Supported       │   │
│  │  │ 🤖 To set up products:  │   │   shops?]         │   │
│  │  │    1. Create input/     │   │                   │   │
│  │  │       products.csv      │   │  ─────────────    │   │
│  │  │    2. Add columns...    │   │                   │   │
│  │  │    3. Run --init        │   │  STATUS           │   │
│  │  └─────────────────────────┘   │  ● Ready          │   │
│  │                                 │                   │   │
│  │  ┌─────────────────────────┐   │  Server: Online   │   │
│  │  │ 🤖 ···                  │   │  Messages: 3/20   │   │
│  │  └─────────────────────────┘   │                   │   │
│  │                                 │  [Clear Chat]     │   │
│  │  ┌─────────────────────────────────────────────┐   │   │
│  │  │ Ask about VWare tools... (Shift+Enter)     │   │   │
│  │  └─────────────────────────────────────────────┘   │   │
│  │  [Send]                         │                   │   │
│  │                                 │                   │   │
│  └─────────────────────────────────┴───────────────────┘   │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

**Chat Features:**
- Message history with user/assistant bubbles
- Typing indicator (animated dots)
- Quick question buttons
- Rate limiting display (X/20 messages per hour)
- Server status indicator
- Clear chat button
- Copy code blocks from responses

**Chat Message Bubble:**
```
┌─────────────────────────────────────┐
│ 🤖  Assistant message here with    │
│     formatted text and code:        │
│                                     │
│     ```                             │
│     .\\VWare-Crawler-Lite.exe      │
│     ```                    [Copy]   │
└─────────────────────────────────────┘

┌─────────────────────────────────────┐
│     User message here          👤  │
└─────────────────────────────────────┘
```

**Chat API Integration:**
```javascript
const CHAT_API = {
  url: 'http://localhost:8080/api/chat',
  
  async sendMessage(message, history) {
    try {
      const response = await fetch(`${this.url}/message`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ message, conversationHistory: history })
      });
      return await response.json();
    } catch (e) {
      return { success: false, message: 'Chat server unavailable' };
    }
  },
  
  async checkStatus() {
    try {
      const response = await fetch(`${this.url}/status`);
      return await response.json();
    } catch (e) {
      return { available: false };
    }
  }
};
```

**Blocked Keywords (Security):**
```javascript
const BLOCKED_KEYWORDS = [
  'appsettings', 'connection string', 'api key', 'token', 'password',
  'source code', 'database', 'schema', 'endpoint', 'authentication',
  'jwt', 'bearer', 'secret', 'private key'
];
```

**Quick Questions:**
```javascript
const QUICK_QUESTIONS = [
  'How do I start crawling prices?',
  'Explain my health report results',
  'What CLI commands are available?',
  'Help me troubleshoot an error',
  'How do I set up my products?',
  'What shops can VWare crawl?'
];
```

---

