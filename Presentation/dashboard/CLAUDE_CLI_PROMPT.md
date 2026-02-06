# VWare Dashboard - Complete Implementation Prompt

## PROJECT CONTEXT

You are building a dashboard for VWare, an omnichannel pricing automation platform for Iranian e-commerce. The dashboard allows users to manage all VWare services from a single interface.

**Project Location:** `D:\Games\V Ware\codex\VWare\Presentation\dashboard\`

**Output:** Create a single self-contained `index.html` file with embedded CSS and JavaScript.

---

## WHAT IS VWARE?

VWare is a pricing automation platform that:
- **Crawls** competitor prices from 6+ supplier websites (Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik)
- **Calculates** optimal selling prices with BuyBox optimization and margin protection
- **Updates** product prices on marketplaces (SnappShop, TapsiShop)
- **Notifies** users via Telegram bot

**Key Differentiator:** VWare is the ONLY solution in Iran with full SnappShop API integration. It runs locally (no SaaS dependency) with no monthly fees.

---

## 8 PAGES TO BUILD

### 1. CONTROL CENTER (#home)
Main dashboard showing system overview.

**Layout:**
```
┌─────────────────────────────────────────────────────────────┐
│  Control Center                          [Refresh] [Help]   │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐       │
│  │   4/6    │ │  1,234   │ │  98.5%   │ │  5m ago  │       │
│  │ Services │ │ Crawled  │ │ Success  │ │ Last Run │       │
│  │ Running  │ │  Today   │ │   Rate   │ │          │       │
│  └──────────┘ └──────────┘ └──────────┘ └──────────┘       │
│                                                             │
│  SERVICES                                                   │
│  ┌─────────────────┐ ┌─────────────────┐ ┌────────────────┐│
│  │ 🔍 Crawler     │ │ 🧮 Calculator   │ │ 🛒 SnappShop  ││
│  │ ● Running      │ │ ● Running       │ │ ● Running     ││
│  │ 1,234 items    │ │ 56 prices       │ │ Last: 5m ago  ││
│  │ [Stop] [Logs]  │ │ [Stop] [Logs]   │ │ [Stop] [Logs] ││
│  └─────────────────┘ └─────────────────┘ └────────────────┘│
│  ┌─────────────────┐ ┌─────────────────┐ ┌────────────────┐│
│  │ 🚚 TapsiShop   │ │ 🔔 Telegram    │ │ ⚙️ Automation ││
│  │ ○ Stopped      │ │ ● Running       │ │ ○ Stopped     ││
│  │ [Start] [Logs] │ │ [Stop] [Logs]   │ │ [Start] [Logs]││
│  └─────────────────┘ └─────────────────┘ └────────────────┘│
│                                                             │
│  QUICK ACTIONS                                              │
│  [▶ Start All] [■ Stop All] [🔍 Diagnostics] [📋 Export]   │
│                                                             │
│  RECENT ACTIVITY                                            │
│  ├─ 5m ago   Crawler completed: 1,234 items from 6 shops   │
│  ├─ 10m ago  Calculator updated 56 prices on SnappShop     │
│  └─ 15m ago  Telegram: Daily report sent                   │
└─────────────────────────────────────────────────────────────┘
```

### 2. SERVICES (#services)
Detailed service management with expanded cards.

**Each service card shows:**
- Icon and name
- Status indicator (● Running / ○ Stopped / ⚠ Error)
- Description
- Statistics (items processed, success rate, last run, avg time)
- Progress bar with current task
- Action buttons: Start, Stop, Restart, View Logs, Configure

### 3. LEARN VWARE (#learn)
Educational content about the platform.

**Sections:**
1. **What is VWare?** - Overview with key benefits
2. **Available Services** - Cards for each service explaining what it does
3. **Supported Suppliers** - List: Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik, Mobile140
4. **Why VWare?** - Comparison table vs competitors (StarBot, Markito, Mobisha)
5. **Upcoming Features** - Digikala integration, AI suggestions, Mobile app

**Comparison Table:**
| Feature | VWare | StarBot | Markito | Mobisha |
|---------|-------|---------|---------|---------|
| SnappShop API | ✅ | ❌ | ❌ | ❌ |
| Multi-Supplier Crawl | ✅ | ❌ | ❌ | ❌ |
| Local Installation | ✅ | ❌ | ❌ | ❌ |
| No Monthly Fee | ✅ | ❌ | ❌ | ❌ |
| BuyBox Optimization | ✅ | ✅ | ❌ | ❌ |

### 4. ANALYTICS (#analytics)
Performance metrics and charts.

**Widgets:**
- Price Updates (line chart placeholder)
- Crawl Success Rate (donut chart)
- BuyBox Win Rate (gauge)
- Top Products (table)
- Error Distribution (bar chart)

*Note: Use placeholder/mock data, charts can be simple CSS-based*

### 5. LOGS (#logs)
Centralized log viewer.

**Features:**
- Service filter dropdown (All, Crawler, Calculator, etc.)
- Log level filter (All, Info, Warning, Error)
- Date picker
- Search box
- Auto-refresh toggle
- Log entries in monospace font with timestamps
- Color-coded by level (gray=info, amber=warning, red=error)

### 6. SETTINGS (#settings)
Configuration management.

**Tabs:**
1. **General** - API endpoint, refresh interval, notifications toggle
2. **Services** - Individual service configurations
3. **Appearance** - Theme (Light/Dark/System), Sidebar collapsed default

### 7. HELP (#help)
Documentation and FAQ.

**Sections:**
1. **Quick Start** - 5-step guide to get running
2. **FAQ** - Expandable accordion items
3. **CLI Commands** - Reference table for all commands
4. **Troubleshooting** - Common errors and solutions
5. **Contact** - GitHub issues link

### 8. AI CHAT (#chat)
AI assistant for user support.

**Layout:**
```
┌─────────────────────────────────────────────────────────────┐
│  AI Assistant                                               │
├───────────────────────────────────────┬─────────────────────┤
│                                       │                     │
│  CHAT MESSAGES                        │  QUICK QUESTIONS    │
│                                       │                     │
│  ┌─────────────────────────────────┐ │  [Start crawling?]  │
│  │ 🤖 Welcome! I can help with:   │ │  [Health report?]   │
│  │    • Running VWare tools        │ │  [CLI commands?]    │
│  │    • CLI commands               │ │  [Troubleshoot]     │
│  │    • Troubleshooting            │ │  [Setup products]   │
│  └─────────────────────────────────┘ │  [Supported shops?] │
│                                       │                     │
│  ┌─────────────────────────────────┐ │  ───────────────    │
│  │ How do I start crawling?    👤 │ │                     │
│  └─────────────────────────────────┘ │  STATUS             │
│                                       │  ● Ready            │
│  ┌─────────────────────────────────┐ │                     │
│  │ 🤖 To start crawling:          │ │  Messages: 3/20     │
│  │    1. Open terminal            │ │                     │
│  │    2. Navigate to VWare folder │ │  [Clear Chat]       │
│  │    3. Run:                     │ │                     │
│  │    ```                         │ │                     │
│  │    .\VWare-Crawler-Lite.exe   │ │                     │
│  │    ```              [Copy]     │ │                     │
│  └─────────────────────────────────┘ │                     │
│                                       │                     │
│  ┌─────────────────────────────────┐ │                     │
│  │ 🤖 ● ● ●                       │ │                     │
│  └─────────────────────────────────┘ │                     │
│                                       │                     │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ Ask about VWare...                           [Send] │   │
│  └─────────────────────────────────────────────────────┘   │
└───────────────────────────────────────┴─────────────────────┘
```

**Chat Features:**
- Message bubbles (user right-aligned, assistant left-aligned)
- Typing indicator (3 animated dots)
- Code blocks with copy button
- Rate limiting: 20 messages/hour
- Server status indicator
- Quick question buttons
- Clear history button

**Chat API:**
```javascript
// Send message
POST http://localhost:8080/api/chat/message
{ "message": "user text", "conversationHistory": [...] }

// Check status  
GET http://localhost:8080/api/chat/status

// If API unavailable, show "Offline - Start server with --chat-server"
```

**Security - Block these keywords:**
```
appsettings, connection string, api key, token, password,
source code, database, schema, endpoint, authentication,
jwt, bearer, secret, private key, credentials
```

If blocked keyword detected, respond: "I can help with using VWare tools, but I can't discuss internal code or configurations. For developer questions, please contact support."

---

## 6 VWARE SERVICES

```javascript
const SERVICES = [
  {
    id: 'crawler',
    name: 'Crawler Service',
    icon: '🔍',
    color: '#3b82f6',
    description: 'Crawls competitor prices from 6+ supplier websites',
    suppliers: ['Lipak', 'Farnaa', 'GooshiOnline', 'Zitro', '19Kala', 'Kalatik', 'Mobile140'],
    commands: {
      start: '.\\VWare-Crawler-Lite.exe',
      stop: 'Stop-Process -Name "VWare-Crawler-Lite" -ErrorAction SilentlyContinue',
      health: '.\\VWare-Crawler-Lite.exe --health',
      dryRun: '.\\VWare-Crawler-Lite.exe --dry-run'
    }
  },
  {
    id: 'calculator',
    name: 'Calculator Service',
    icon: '🧮',
    color: '#22c55e',
    description: 'Calculates optimal prices with BuyBox optimization',
    features: ['BuyBox optimization', 'Margin protection', 'Commission calculation'],
    commands: {
      start: '.\\VWare-Calculator-Lite.exe',
      stop: 'Stop-Process -Name "VWare-Calculator-Lite" -ErrorAction SilentlyContinue',
      health: '.\\VWare-Calculator-Lite.exe --health',
      dryRun: '.\\VWare-Calculator-Lite.exe --dry-run',
      live: '.\\VWare-Calculator-Lite.exe --confirm-live --max-updates 10'
    }
  },
  {
    id: 'snappshop',
    name: 'SnappShop Service',
    icon: '🛒',
    color: '#f59e0b',
    description: 'Updates product prices on SnappShop marketplace',
    commands: {
      start: 'dotnet run --project Client/VWare.SnappShop.Service',
      stop: 'Stop-Process -Name "VWare.SnappShop.Service" -ErrorAction SilentlyContinue'
    }
  },
  {
    id: 'tapsishop',
    name: 'TapsiShop Service',
    icon: '🚚',
    color: '#8b5cf6',
    description: 'Syncs products with TapsiShop marketplace',
    commands: {
      start: 'dotnet run --project Client/Viravin.TapsiShop.Service',
      stop: 'Stop-Process -Name "Viravin.TapsiShop.Service" -ErrorAction SilentlyContinue'
    }
  },
  {
    id: 'telegram',
    name: 'Telegram Bot',
    icon: '🔔',
    color: '#0ea5e9',
    description: 'Sends notifications and alerts via Telegram',
    commands: {
      start: 'dotnet run --project Client/VWare.TelegramBot.Sevice',
      stop: 'Stop-Process -Name "VWare.TelegramBot.Service" -ErrorAction SilentlyContinue'
    }
  },
  {
    id: 'automation',
    name: 'SnappShop Automation',
    icon: '⚙️',
    color: '#ef4444',
    description: 'Automated product availability management',
    commands: {
      start: 'dotnet run --project Client/VWare.SnappShop.Automation.Service',
      stop: 'Stop-Process -Name "VWare.SnappShop.Automation.Service" -ErrorAction SilentlyContinue'
    }
  }
];
```

---

## DESIGN SYSTEM

### Colors
```css
:root {
  /* Primary */
  --primary: #0f766e;
  --primary-hover: #0d5d57;
  --primary-light: #14b8a6;
  
  /* Status */
  --success: #22c55e;
  --warning: #f59e0b;
  --danger: #ef4444;
  --info: #3b82f6;
  
  /* Grays */
  --gray-50: #f8fafc;
  --gray-100: #f1f5f9;
  --gray-200: #e2e8f0;
  --gray-300: #cbd5e1;
  --gray-400: #94a3b8;
  --gray-500: #64748b;
  --gray-600: #475569;
  --gray-700: #334155;
  --gray-800: #1e293b;
  --gray-900: #0f172a;
}
```

### Typography
```css
font-family: 'Inter', -apple-system, BlinkMacSystemFont, sans-serif;

/* Sizes */
--text-xs: 0.75rem;   /* 12px */
--text-sm: 0.875rem;  /* 14px */
--text-base: 1rem;    /* 16px */
--text-lg: 1.125rem;  /* 18px */
--text-xl: 1.25rem;   /* 20px */
--text-2xl: 1.5rem;   /* 24px */
```

### Layout
```css
--sidebar-width: 240px;
--sidebar-collapsed: 64px;
--header-height: 56px;
--radius-sm: 6px;
--radius-md: 8px;
--radius-lg: 12px;
```

### Status Indicators
```css
/* Running - green with pulse */
.status-running {
  background: #22c55e;
  animation: pulse 2s infinite;
}

/* Stopped - gray */
.status-stopped {
  background: #94a3b8;
}

/* Error - red */
.status-error {
  background: #ef4444;
}

@keyframes pulse {
  0%, 100% { opacity: 1; }
  50% { opacity: 0.5; }
}
```

---

## LAYOUT STRUCTURE

```html
<body>
  <aside class="sidebar">
    <!-- Brand -->
    <!-- Navigation -->
    <!-- Status indicator -->
  </aside>
  
  <main class="main-wrapper">
    <header class="header">
      <!-- Menu toggle -->
      <!-- Page title -->
      <!-- Search -->
      <!-- Theme toggle -->
      <!-- Notifications -->
    </header>
    
    <div class="content">
      <section data-page="home" class="page active">...</section>
      <section data-page="services" class="page">...</section>
      <section data-page="learn" class="page">...</section>
      <section data-page="analytics" class="page">...</section>
      <section data-page="logs" class="page">...</section>
      <section data-page="settings" class="page">...</section>
      <section data-page="help" class="page">...</section>
      <section data-page="chat" class="page">...</section>
    </div>
  </main>
  
  <div id="toast-container"></div>
</body>
```

---

## NAVIGATION

```html
<nav class="sidebar-nav">
  <div class="nav-section">
    <div class="nav-section-title">MAIN</div>
    <a class="nav-item active" data-page="home">
      <svg><!-- home icon --></svg>
      <span>Control Center</span>
    </a>
    <a class="nav-item" data-page="services">
      <svg><!-- server icon --></svg>
      <span>Services</span>
      <span class="badge">6</span>
    </a>
  </div>
  
  <div class="nav-section">
    <div class="nav-section-title">INSIGHTS</div>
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
    <div class="nav-section-title">RESOURCES</div>
    <a class="nav-item" data-page="learn">
      <svg><!-- book icon --></svg>
      <span>Learn VWare</span>
      <span class="badge new">NEW</span>
    </a>
    <a class="nav-item" data-page="help">
      <svg><!-- help icon --></svg>
      <span>Help</span>
    </a>
    <a class="nav-item" data-page="chat">
      <svg><!-- message icon --></svg>
      <span>AI Chat</span>
    </a>
  </div>
  
  <div class="nav-section">
    <div class="nav-section-title">SYSTEM</div>
    <a class="nav-item" data-page="settings">
      <svg><!-- settings icon --></svg>
      <span>Settings</span>
    </a>
  </div>
</nav>
```

---

## JAVASCRIPT FUNCTIONALITY

### 1. Navigation (Hash Routing)
```javascript
function navigateTo(page) {
  location.hash = page;
  
  // Update pages
  document.querySelectorAll('.page').forEach(p => {
    p.classList.toggle('active', p.dataset.page === page);
  });
  
  // Update nav
  document.querySelectorAll('.nav-item').forEach(n => {
    n.classList.toggle('active', n.dataset.page === page);
  });
}

// Handle hash changes
window.addEventListener('hashchange', () => {
  const page = location.hash.slice(1) || 'home';
  navigateTo(page);
});

// Initial load
document.addEventListener('DOMContentLoaded', () => {
  const page = location.hash.slice(1) || 'home';
  navigateTo(page);
});
```

### 2. Service Control (Copy Commands)
```javascript
function controlService(serviceId, action) {
  const service = SERVICES.find(s => s.id === serviceId);
  const command = service.commands[action];
  
  copyToClipboard(command);
  showToast(`Command copied: ${command}`, 'success');
}

function copyToClipboard(text) {
  navigator.clipboard.writeText(text).then(() => {
    // Success handled by caller
  }).catch(() => {
    // Fallback
    const textarea = document.createElement('textarea');
    textarea.value = text;
    document.body.appendChild(textarea);
    textarea.select();
    document.execCommand('copy');
    document.body.removeChild(textarea);
  });
}
```

### 3. Toast Notifications
```javascript
function showToast(message, type = 'info', duration = 4000) {
  const container = document.getElementById('toast-container');
  const toast = document.createElement('div');
  toast.className = `toast toast-${type}`;
  toast.innerHTML = `
    <span class="toast-icon">${getToastIcon(type)}</span>
    <span class="toast-message">${message}</span>
    <button class="toast-close" onclick="this.parentElement.remove()">×</button>
  `;
  container.appendChild(toast);
  
  setTimeout(() => {
    toast.classList.add('toast-exit');
    setTimeout(() => toast.remove(), 300);
  }, duration);
}

function getToastIcon(type) {
  const icons = { success: '✓', error: '✕', warning: '⚠', info: 'ℹ' };
  return icons[type] || icons.info;
}
```

### 4. Theme Toggle
```javascript
function toggleTheme() {
  const html = document.documentElement;
  const current = html.getAttribute('data-theme');
  const next = current === 'dark' ? 'light' : 'dark';
  html.setAttribute('data-theme', next);
  localStorage.setItem('theme', next);
}

// Load saved theme
document.addEventListener('DOMContentLoaded', () => {
  const saved = localStorage.getItem('theme') || 'light';
  document.documentElement.setAttribute('data-theme', saved);
});
```

### 5. AI Chat
```javascript
const Chat = {
  history: [],
  rateLimitCount: 0,
  maxMessages: 20,
  
  async sendMessage(text) {
    if (this.isBlocked(text)) {
      this.addMessage('assistant', "I can help with using VWare tools, but I can't discuss internal code or configurations.");
      return;
    }
    
    if (this.rateLimitCount >= this.maxMessages) {
      showToast('Rate limit reached. Please wait.', 'warning');
      return;
    }
    
    this.addMessage('user', text);
    this.showTyping();
    this.rateLimitCount++;
    
    try {
      const response = await fetch('http://localhost:8080/api/chat/message', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ message: text, conversationHistory: this.history })
      });
      
      const data = await response.json();
      this.hideTyping();
      
      if (data.success) {
        this.addMessage('assistant', data.message);
        this.history.push({ role: 'user', content: text });
        this.history.push({ role: 'assistant', content: data.message });
      } else {
        this.addMessage('assistant', 'Sorry, I encountered an error. Please try again.');
      }
    } catch (e) {
      this.hideTyping();
      this.addMessage('assistant', 'Chat server is offline. Start it with: --chat-server');
    }
  },
  
  isBlocked(text) {
    const blocked = ['appsettings', 'connection string', 'api key', 'token', 'password', 
                     'source code', 'database', 'schema', 'endpoint', 'authentication',
                     'jwt', 'bearer', 'secret', 'private key', 'credentials'];
    const lower = text.toLowerCase();
    return blocked.some(word => lower.includes(word));
  },
  
  addMessage(role, content) {
    // Add to DOM
  },
  
  showTyping() {
    // Show typing indicator
  },
  
  hideTyping() {
    // Hide typing indicator
  },
  
  clear() {
    this.history = [];
    // Clear DOM
  }
};
```

### 6. Keyboard Shortcuts
```javascript
document.addEventListener('keydown', (e) => {
  // ? - Show help modal
  if (e.key === '?' && !e.target.matches('input, textarea')) {
    showShortcutsModal();
  }
  
  // Ctrl+K - Focus search
  if (e.ctrlKey && e.key === 'k') {
    e.preventDefault();
    document.getElementById('search-input').focus();
  }
  
  // Escape - Close modals
  if (e.key === 'Escape') {
    closeAllModals();
  }
});
```

---

## SVG ICONS

Include these as inline SVGs:

```html
<!-- Home -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><polyline points="9 22 9 12 15 12 15 22"/>
</svg>

<!-- Server -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <rect x="2" y="2" width="20" height="8" rx="2"/><rect x="2" y="14" width="20" height="8" rx="2"/><line x1="6" y1="6" x2="6.01" y2="6"/><line x1="6" y1="18" x2="6.01" y2="18"/>
</svg>

<!-- Chart -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/>
</svg>

<!-- Terminal -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <polyline points="4 17 10 11 4 5"/><line x1="12" y1="19" x2="20" y2="19"/>
</svg>

<!-- Book -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20"/><path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z"/>
</svg>

<!-- Help Circle -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <circle cx="12" cy="12" r="10"/><path d="M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3"/><line x1="12" y1="17" x2="12.01" y2="17"/>
</svg>

<!-- Message Circle -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M21 11.5a8.38 8.38 0 0 1-.9 3.8 8.5 8.5 0 0 1-7.6 4.7 8.38 8.38 0 0 1-3.8-.9L3 21l1.9-5.7a8.38 8.38 0 0 1-.9-3.8 8.5 8.5 0 0 1 4.7-7.6 8.38 8.38 0 0 1 3.8-.9h.5a8.48 8.48 0 0 1 8 8v.5z"/>
</svg>

<!-- Settings -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z"/>
</svg>

<!-- Play -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <polygon points="5 3 19 12 5 21 5 3"/>
</svg>

<!-- Square (Stop) -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <rect x="3" y="3" width="18" height="18" rx="2"/>
</svg>

<!-- Refresh -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <polyline points="23 4 23 10 17 10"/><polyline points="1 20 1 14 7 14"/><path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10M1 14l4.64 4.36A9 9 0 0 0 20.49 15"/>
</svg>

<!-- Copy -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <rect x="9" y="9" width="13" height="13" rx="2"/><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"/>
</svg>

<!-- Check -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <polyline points="20 6 9 17 4 12"/>
</svg>

<!-- X -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>
</svg>

<!-- Menu -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <line x1="3" y1="12" x2="21" y2="12"/><line x1="3" y1="6" x2="21" y2="6"/><line x1="3" y1="18" x2="21" y2="18"/>
</svg>

<!-- Search -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/>
</svg>

<!-- Sun -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <circle cx="12" cy="12" r="5"/><line x1="12" y1="1" x2="12" y2="3"/><line x1="12" y1="21" x2="12" y2="23"/><line x1="4.22" y1="4.22" x2="5.64" y2="5.64"/><line x1="18.36" y1="18.36" x2="19.78" y2="19.78"/><line x1="1" y1="12" x2="3" y2="12"/><line x1="21" y1="12" x2="23" y2="12"/><line x1="4.22" y1="19.78" x2="5.64" y2="18.36"/><line x1="18.36" y1="5.64" x2="19.78" y2="4.22"/>
</svg>

<!-- Moon -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>
</svg>

<!-- Bell -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/>
</svg>

<!-- Chevron Down -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <polyline points="6 9 12 15 18 9"/>
</svg>

<!-- External Link -->
<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
  <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/>
</svg>
```

---

## RESPONSIVE BREAKPOINTS

```css
/* Desktop: > 1024px */
/* Tablet: 768px - 1024px */
/* Mobile: < 768px */

@media (max-width: 1024px) {
  .sidebar {
    width: var(--sidebar-collapsed);
  }
  .sidebar .nav-label,
  .sidebar .nav-section-title,
  .sidebar .badge {
    display: none;
  }
  .main-wrapper {
    margin-left: var(--sidebar-collapsed);
  }
}

@media (max-width: 768px) {
  .sidebar {
    position: fixed;
    transform: translateX(-100%);
    width: var(--sidebar-width);
    z-index: 1000;
  }
  .sidebar.open {
    transform: translateX(0);
  }
  .sidebar .nav-label,
  .sidebar .nav-section-title {
    display: block;
  }
  .main-wrapper {
    margin-left: 0;
  }
  .overlay {
    display: block;
  }
}
```

---

## DARK MODE

```css
[data-theme="dark"] {
  --gray-50: #0f172a;
  --gray-100: #1e293b;
  --gray-200: #334155;
  --gray-300: #475569;
  --gray-400: #64748b;
  --gray-500: #94a3b8;
  --gray-600: #cbd5e1;
  --gray-700: #e2e8f0;
  --gray-800: #f1f5f9;
  --gray-900: #f8fafc;
}

[data-theme="dark"] .sidebar,
[data-theme="dark"] .header,
[data-theme="dark"] .card {
  background: var(--gray-100);
  border-color: var(--gray-200);
}
```

---

## QUICK START FAQ CONTENT

```javascript
const FAQ = [
  {
    q: "How do I install VWare?",
    a: "Download from GitHub releases, extract to a folder, run with --init flag."
  },
  {
    q: "Which suppliers are supported?",
    a: "Lipak, Farnaa, GooshiOnline, Zitro, 19Kala, Kalatik, Mobile140, and Digikala (coming soon)."
  },
  {
    q: "How often should I run crawls?",
    a: "For competitive categories: every 2-4 hours. For stable categories: daily."
  },
  {
    q: "What is dry-run mode?",
    a: "Simulates operations without making actual changes. Always use before running live."
  },
  {
    q: "Where are logs stored?",
    a: "In the logs/ folder within each tool's directory. Health reports go to output/."
  },
  {
    q: "How do I get my SnappShop API token?",
    a: "Login to SnappShop vendor panel → Settings → API Access → Generate token."
  }
];
```

---

## FINAL CHECKLIST

Before finishing, ensure:

- [ ] All 8 pages implemented and navigable
- [ ] Service cards show status (mock data is fine)
- [ ] Start/Stop buttons copy commands to clipboard
- [ ] Toast notifications work
- [ ] Theme toggle switches light/dark
- [ ] AI Chat sends messages and shows responses
- [ ] Quick questions populate chat input
- [ ] Responsive on mobile (sidebar collapses)
- [ ] No external dependencies (except Google Fonts)
- [ ] Works when opened as file:// in browser
- [ ] Code is clean and commented
- [ ] Keyboard shortcut ? shows help

---

## OUTPUT FILE

Create: `D:\Games\V Ware\codex\VWare\Presentation\dashboard\index.html`

This should be a single, self-contained HTML file with all CSS in `<style>` tags and all JavaScript in `<script>` tags at the end of `<body>`.

Start with Google Fonts import, then CSS, then HTML structure, then JavaScript.

---

**NOW CREATE THE COMPLETE DASHBOARD FILE.**
