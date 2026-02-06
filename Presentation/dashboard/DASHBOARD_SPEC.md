# VWare Dashboard Refactor - Claude CLI Implementation Prompt

## Overview

This document provides complete specifications for refactoring the VWare Dashboard. The goal is to create a modern, professional dashboard that allows users to manage all VWare systems from a single interface.

---

## Project Context

**Location:** `D:\Games\V Ware\codex\VWare\Presentation`
**Current State:** Single `index.html` file (2013 lines) with basic functionality
**Target:** Modern multi-page dashboard with service management capabilities

### VWare Services to Manage

1. **VWare Crawler Service** - Price crawling from supplier websites
2. **VWare Calculator Service** - Price calculation with BuyBox optimization
3. **VWare TapsiShop Service** - TapsiShop marketplace integration
4. **VWare SnappShop Service** - SnappShop marketplace integration
5. **VWare Telegram Bot** - Notification and alerts
6. **VWare SnappShop Automation** - Automated product management

---

## Design System Specification

### Brand Colors
```css
--vware-primary: #0f766e;      /* Teal - main brand */
--vware-primary-dark: #0d5d57;
--vware-primary-light: #14b8a6;
--vware-accent: #f59e0b;       /* Amber - highlights */
```

### Semantic Colors
```css
--success: #22c55e;   /* Green - running/healthy */
--warning: #f59e0b;   /* Amber - attention needed */
--danger: #ef4444;    /* Red - stopped/error */
--info: #3b82f6;      /* Blue - informational */
```

### Typography
- Font: Inter (Google Fonts)
- Headings: 600-700 weight
- Body: 400-500 weight
- Monospace: 'Cascadia Code', 'Fira Code', monospace

### Layout
- Sidebar: 260px (collapsed: 72px)
- Header: 64px height
- Content max-width: 1600px
- Border radius: 6px (sm), 10px (md), 16px (lg)

---

## Page Structure

### 1. CONTROL CENTER (Home) - `/dashboard/`

**Purpose:** Main dashboard showing system overview and quick actions

**Sections:**
1. **System Status Bar** - Overall health indicator
2. **Service Cards Grid** (4 columns)
   - Each service shows: Name, Status (Running/Stopped/Error), Last Run, Quick Actions
3. **Activity Timeline** - Recent events from all services
4. **Quick Actions Panel** - Start All, Stop All, Run Diagnostics

**Service Card Structure:**
```
┌─────────────────────────────────────┐
│ [Icon]  Service Name      [Status] │
│         One-line description        │
├─────────────────────────────────────┤
│ Last Run: 5 min ago                 │
│ Processed: 1,234 items              │
├─────────────────────────────────────┤
│ [Start] [Stop] [Logs] [Config]      │
└─────────────────────────────────────┘
```

**Status Indicators:**
- 🟢 Running (green pulse animation)
- 🟡 Idle/Waiting (amber)
- 🔴 Stopped/Error (red)
- ⚪ Unknown (gray)

---

### 2. SERVICES PAGE - `/dashboard/services.html`

**Purpose:** Detailed service management with start/stop controls

**Layout:**
```
┌──────────────────────────────────────────────────────────────┐
│ Services                                    [Refresh] [Help] │
├──────────────────────────────────────────────────────────────┤
│                                                              │
│  ┌─────────────────────┐  ┌─────────────────────┐           │
│  │ CRAWLER SERVICE     │  │ CALCULATOR SERVICE  │           │
│  │ ━━━━━━━━━━━━━━━━━━ │  │ ━━━━━━━━━━━━━━━━━━ │           │
│  │ Status: 🟢 Running  │  │ Status: 🟢 Running  │           │
│  │                     │  │                     │           │
│  │ Current Task:       │  │ Current Task:       │           │
│  │ Crawling Lipak...   │  │ Calculating prices  │           │
│  │                     │  │                     │           │
│  │ Progress: ████░ 80% │  │ Progress: ██░░░ 40% │           │
│  │                     │  │                     │           │
│  │ [Stop] [Restart]    │  │ [Stop] [Restart]    │           │
│  └─────────────────────┘  └─────────────────────┘           │
│                                                              │
│  ┌─────────────────────┐  ┌─────────────────────┐           │
│  │ SNAPPSHOP SERVICE   │  │ TAPSISHOP SERVICE   │           │
│  │ ...                 │  │ ...                 │           │
│  └─────────────────────┘  └─────────────────────┘           │
│                                                              │
└──────────────────────────────────────────────────────────────┘
```

**Service Detail Modal:**
- Full status information
- Configuration editor
- Log viewer (last 100 lines)
- Performance metrics
- Schedule configuration

---

### 3. LEARN PAGE - `/dashboard/learn.html`

**Purpose:** Educational content about VWare platform

**Sections:**

#### 3.1 What is VWare?
- Platform overview
- Key benefits vs competitors
- Architecture diagram (simplified)

#### 3.2 Available Services
```
┌─────────────────────────────────────────────────────────────┐
│ 🔍 CRAWLER                                                  │
│ Automatically collects competitor prices from 6+ suppliers  │
│ Supported: Lipak, Farnaa, GooshiOnline, Zitro, 19Kala...   │
│ [Learn More →]                                              │
├─────────────────────────────────────────────────────────────┤
│ 🧮 CALCULATOR                                               │
│ Calculates optimal selling prices with margin protection    │
│ Features: BuyBox optimization, Commission calculation       │
│ [Learn More →]                                              │
├─────────────────────────────────────────────────────────────┤
│ 🛒 MARKETPLACE SYNC                                         │
│ Updates prices on SnappShop and TapsiShop automatically     │
│ Real-time sync, Inventory management                        │
│ [Learn More →]                                              │
└─────────────────────────────────────────────────────────────┘
```

#### 3.3 Upcoming Features
- Digikala integration (planned)
- AI-powered price suggestions
- Multi-vendor support
- Mobile app

#### 3.4 Comparison with Competitors
Show table comparing VWare vs StarBot, Markito, Mobisha:
- ✅ SnappShop Support (VWare only)
- ✅ Local installation (no SaaS dependency)
- ✅ Multi-supplier crawling
- ✅ No monthly fees

---

### 4. ANALYTICS PAGE - `/dashboard/analytics.html`

**Purpose:** Performance metrics and insights

**Widgets:**
1. **Price Updates Chart** - Line chart of updates over time
2. **Crawl Success Rate** - Pie chart
3. **BuyBox Win Rate** - Gauge chart
4. **Top Performing Products** - Table
5. **Error Distribution** - Bar chart by error type

---

### 5. SETTINGS PAGE - `/dashboard/settings.html`

**Purpose:** Configuration management

**Tabs:**
1. **General** - API endpoints, refresh intervals
2. **Services** - Individual service configurations
3. **Notifications** - Telegram bot settings
4. **Security** - Token management (masked display)
5. **Appearance** - Theme, language

---

### 6. LOGS PAGE - `/dashboard/logs.html`

**Purpose:** Centralized log viewer

**Features:**
- Service filter dropdown
- Log level filter (Info, Warning, Error)
- Date range picker
- Search functionality
- Auto-refresh toggle
- Export to file

---

### 7. HELP/DOCS PAGE - `/dashboard/help.html`

**Purpose:** Documentation and support

**Sections:**
1. Getting Started Guide
2. FAQ (from ai-knowledge/faq.json)
3. Troubleshooting
4. CLI Commands Reference
5. Contact Support

---

## Component Specifications

### Navigation Sidebar

```html
<aside class="sidebar">
  <div class="sidebar-brand">
    <img src="../../v.png" alt="VWare">
    <span>VWare</span>
  </div>
  
  <nav class="sidebar-nav">
    <div class="nav-section">
      <span class="nav-section-title">MAIN</span>
      <a class="nav-item active" data-page="home">
        <svg><!-- home icon --></svg>
        <span>Control Center</span>
      </a>
      <a class="nav-item" data-page="services">
        <svg><!-- server icon --></svg>
        <span>Services</span>
        <span class="badge success">4</span>
      </a>
    </div>
    
    <div class="nav-section">
      <span class="nav-section-title">INSIGHTS</span>
      <a class="nav-item" data-page="analytics">
        <svg><!-- chart icon --></svg>
        <span>Analytics</span>
      </a>
      <a class="nav-item" data-page="logs">
        <svg><!-- terminal icon --></svg>
        <span>Logs</span>
      </a>
    </div>
    
    <div class="nav-section">
      <span class="nav-section-title">RESOURCES</span>
      <a class="nav-item" data-page="learn">
        <svg><!-- book icon --></svg>
        <span>Learn VWare</span>
        <span class="badge new">NEW</span>
      </a>
      <a class="nav-item" data-page="help">
        <svg><!-- help icon --></svg>
        <span>Help & Docs</span>
      </a>
    </div>
    
    <div class="nav-section">
      <span class="nav-section-title">SYSTEM</span>
      <a class="nav-item" data-page="settings">
        <svg><!-- settings icon --></svg>
        <span>Settings</span>
      </a>
    </div>
  </nav>
  
  <div class="sidebar-footer">
    <div class="env-indicator">
      <span class="dot success"></span>
      <span>Production</span>
    </div>
  </div>
</aside>
```

### Service Status Card Component

```html
<div class="service-card" data-service="crawler">
  <div class="service-card-header">
    <div class="service-icon crawler">
      <svg><!-- spider/crawl icon --></svg>
    </div>
    <div class="service-status running">
      <span class="status-dot"></span>
      <span class="status-text">Running</span>
    </div>
  </div>
  
  <div class="service-card-body">
    <h3 class="service-name">Crawler Service</h3>
    <p class="service-desc">Collecting prices from 6 suppliers</p>
    
    <div class="service-stats">
      <div class="stat">
        <span class="stat-value">1,234</span>
        <span class="stat-label">Items Crawled</span>
      </div>
      <div class="stat">
        <span class="stat-value">5m ago</span>
        <span class="stat-label">Last Run</span>
      </div>
    </div>
    
    <div class="service-progress" data-progress="80">
      <div class="progress-bar"></div>
      <span class="progress-text">Crawling Lipak... 80%</span>
    </div>
  </div>
  
  <div class="service-card-footer">
    <button class="btn btn-sm btn-success" data-action="start" disabled>
      <svg><!-- play icon --></svg> Start
    </button>
    <button class="btn btn-sm btn-danger" data-action="stop">
      <svg><!-- stop icon --></svg> Stop
    </button>
    <button class="btn btn-sm btn-ghost" data-action="logs">
      <svg><!-- terminal icon --></svg>
    </button>
    <button class="btn btn-sm btn-ghost" data-action="config">
      <svg><!-- settings icon --></svg>
    </button>
  </div>
</div>
```

### Toast Notification Component

```html
<div class="toast success">
  <div class="toast-icon">
    <svg><!-- check icon --></svg>
  </div>
  <div class="toast-content">
    <div class="toast-title">Service Started</div>
    <div class="toast-message">Crawler service is now running</div>
  </div>
  <button class="toast-close">
    <svg><!-- x icon --></svg>
  </button>
</div>
```

---

## JavaScript Architecture

### State Management

```javascript
const VWareState = {
  services: {
    crawler: { status: 'unknown', lastRun: null, stats: {} },
    calculator: { status: 'unknown', lastRun: null, stats: {} },
    snappshop: { status: 'unknown', lastRun: null, stats: {} },
    tapsishop: { status: 'unknown', lastRun: null, stats: {} },
    telegram: { status: 'unknown', lastRun: null, stats: {} },
    automation: { status: 'unknown', lastRun: null, stats: {} }
  },
  settings: {
    theme: 'light',
    refreshInterval: 30000,
    apiBase: 'http://localhost:5000/api'
  },
  ui: {
    sidebarCollapsed: false,
    currentPage: 'home'
  }
};
```

### API Integration

```javascript
const VWareAPI = {
  baseUrl: 'http://localhost:5000/api',
  
  async getServiceStatus(serviceName) {
    // GET /api/services/{serviceName}/status
  },
  
  async getAllServicesStatus() {
    // GET /api/services/status
  },
  
  async startService(serviceName) {
    // POST /api/services/{serviceName}/start
  },
  
  async stopService(serviceName) {
    // POST /api/services/{serviceName}/stop
  },
  
  async getServiceLogs(serviceName, lines = 100) {
    // GET /api/services/{serviceName}/logs?lines=100
  },
  
  async runDiagnostics() {
    // POST /api/diagnostics/run
  }
};
```

### Event System

```javascript
const VWareEvents = {
  on(event, callback) { /* ... */ },
  emit(event, data) { /* ... */ },
  
  // Events:
  // 'service:statusChanged'
  // 'service:started'
  // 'service:stopped'
  // 'service:error'
  // 'ui:themeChanged'
  // 'ui:pageChanged'
};
```

---

## AI Knowledge Integration

### Files to Load
- `ai-knowledge/competitors.json` - Competitor comparison data
- `ai-knowledge/vware-advantages.json` - USP and benefits
- `ai-knowledge/faq.json` - Frequently asked questions
- `ai-knowledge/comparison-matrix.json` - Feature comparison

### Usage
1. **Learn Page:** Display competitor comparison table
2. **Help Page:** Show FAQ items
3. **AI Chat:** Use as context for chatbot responses

---

## File Structure to Create

```
Presentation/
├── dashboard/
│   ├── index.html          # Main entry (Control Center)
│   ├── services.html       # Service management
│   ├── analytics.html      # Analytics & metrics
│   ├── learn.html          # Learn about VWare
│   ├── logs.html           # Log viewer
│   ├── settings.html       # Settings
│   ├── help.html           # Help & documentation
│   │
│   ├── assets/
│   │   ├── css/
│   │   │   ├── main.css           # Main styles
│   │   │   ├── components.css     # Component styles
│   │   │   └── utilities.css      # Utility classes
│   │   │
│   │   ├── js/
│   │   │   ├── app.js             # Main application
│   │   │   ├── api.js             # API client
│   │   │   ├── state.js           # State management
│   │   │   ├── router.js          # Client-side routing
│   │   │   ├── components.js      # UI components
│   │   │   └── utils.js           # Utilities
│   │   │
│   │   └── icons/
│   │       └── icons.svg          # SVG sprite
│   │
│   └── data/
│       └── mock-services.json     # Mock data for offline dev
│
├── ai-knowledge/                   # Keep existing
│   ├── competitors.json
│   ├── vware-advantages.json
│   ├── faq.json
│   └── comparison-matrix.json
│
└── index.html                      # Keep existing (legacy)
```

---

## Implementation Instructions for Claude CLI

### Phase 1: Core Structure
1. Create directory structure as specified above
2. Create `main.css` with complete design system
3. Create `index.html` with sidebar, header, and Control Center page
4. Create SVG icon sprite with all needed icons

### Phase 2: Services Page
1. Create `services.html` with service cards
2. Implement status indicators with animations
3. Add start/stop button functionality (generate commands)
4. Create service detail modal

### Phase 3: Learn & Help Pages
1. Create `learn.html` with all educational sections
2. Load and display competitor comparison from JSON
3. Create `help.html` with FAQ and documentation
4. Implement search within help content

### Phase 4: Analytics & Logs
1. Create `analytics.html` with chart placeholders
2. Create `logs.html` with log viewer
3. Implement filtering and search

### Phase 5: Settings & Polish
1. Create `settings.html` with all configuration options
2. Implement theme switching (light/dark)
3. Add keyboard shortcuts
4. Test all pages and fix issues

### Phase 6: JavaScript Integration
1. Create `api.js` for backend communication
2. Create `state.js` for state management
3. Create `router.js` for SPA-like navigation
4. Wire up all interactive elements

---

## API Endpoints (Backend Reference)

The dashboard should communicate with these endpoints:

```
GET  /api/dashboard/status         - Overall system status
GET  /api/services/status          - All services status
GET  /api/services/{name}/status   - Single service status
POST /api/services/{name}/start    - Start service
POST /api/services/{name}/stop     - Stop service
GET  /api/services/{name}/logs     - Get service logs
POST /api/diagnostics/run          - Run diagnostics
GET  /api/simple-status            - Health check
```

If backend is unavailable, dashboard should:
1. Show "Offline Mode" indicator
2. Display mock/cached data
3. Generate PowerShell commands for manual execution

---

## Command Generation (Offline Mode)

When API is unavailable, generate commands:

```javascript
const CommandGenerator = {
  startCrawler: () => '.\\VWare-Crawler-Lite.exe',
  stopCrawler: () => 'Stop-Process -Name "VWare-Crawler-Lite"',
  startCalculator: () => '.\\VWare-Calculator-Lite.exe',
  healthCheck: (service) => `.\\${service}.exe --health`,
  runDiagnostics: () => '.\\Scripts\\diagnose.ps1'
};
```

---

## Responsive Breakpoints

```css
/* Desktop: > 1200px - Full sidebar */
/* Tablet: 768px - 1200px - Collapsed sidebar */
/* Mobile: < 768px - Hidden sidebar with hamburger */

@media (max-width: 1200px) {
  .sidebar { width: var(--sidebar-collapsed); }
}

@media (max-width: 768px) {
  .sidebar { transform: translateX(-100%); }
  .sidebar.open { transform: translateX(0); }
  .main-wrapper { margin-left: 0; }
}
```

---

## Accessibility Requirements

1. All interactive elements must be keyboard accessible
2. ARIA labels on icons and status indicators
3. Color is not the only indicator (use icons + text)
4. Focus visible states
5. Skip to main content link

---

## Testing Checklist

- [ ] All pages render correctly
- [ ] Navigation works (sidebar links)
- [ ] Service cards display status
- [ ] Start/Stop buttons work (or show commands)
- [ ] Theme toggle works
- [ ] Responsive layout on mobile
- [ ] Keyboard navigation
- [ ] No console errors
- [ ] AI knowledge files load correctly
- [ ] Search functionality works

---

## Notes for Implementation

1. **Single-file option:** Can create as single HTML file with embedded CSS/JS like the current `index.html` for simpler deployment

2. **No build tools:** Keep it vanilla HTML/CSS/JS - no npm, webpack, etc.

3. **Offline-first:** Dashboard must work without backend API

4. **Persian support:** Some text may need RTL support (for competitor names)

5. **Copy commands:** All generated commands should be easily copyable

6. **Security:** Never display full tokens - always mask sensitive data

---

END OF SPECIFICATION
