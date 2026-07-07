# Mobile Phone Matching Rules

## Overview

This document defines product matching rules for mobile phones used by GapGPT.
Goal: Determine whether two mobile phone listings refer to **exactly the same product variant**.

A mobile phone is uniquely identified by: Brand + Model + Variant + Storage + RAM + Network + Region.
Any mismatch in these fields means the products are **different**.

---

## Product Types

| Type | Persian | Examples |
|------|---------|----------|
| Smartphone | گوشی موبایل، گوشی هوشمند | iPhone 15, Galaxy S24 |
| Feature Phone | گوشی ساده، گوشی دکمه‌ای | Nokia 105, Nokia 150 |
| Foldable | گوشی تاشو | Galaxy Z Fold, Z Flip |
| Gaming Phone | گوشی گیمینگ | ROG Phone, RedMagic |

---

## Hard Reject Fields

If **any** of these fields differ, the products are **definitely different** and must be rejected.

### 1. Brand

Must match exactly. Persian-English equivalents are allowed.

| Persian | English | Notes |
|---------|---------|-------|
| شیائومی | Xiaomi | Includes Redmi, Poco sub-brands |
| سامسونگ | Samsung | |
| اپل | Apple | |
| هواوی | Huawei | |
| آنر | Honor | Separated from Huawei |
| ریلمی | Realme | |
| وان‌پلاس | OnePlus | Sometimes وان پلاس (with space) |
| اوپو | Oppo | |
| ویوو | Vivo | |
| نوکیا | Nokia | |
| موتورولا | Motorola | |
| نات‌تینگ | Nothing | |
| پوکو | Poco | Sub-brand of Xiaomi |
| تکنو | Tecno | |
| اینفینیکس | Infinix | |
| ایسوس | Asus | ROG Phone series |
| گوگل | Google | Pixel series |
| زد‌تی‌ای | ZTE | Includes Nubia |
| لنوو | Lenovo | |

**Sub-brand rules:**
- Redmi and Poco are Xiaomi sub-brands but treated as **separate brands** for matching
- Redmi Note 13 Pro is NOT the same as Xiaomi 13 Pro
- Poco X6 Pro is NOT the same as Redmi Note 13 Pro (even if similar hardware)

### 2. Model (with suffix rules)

Must match exactly. Model suffixes are **critical** differentiators.

**Suffixes that create different products:**

| Suffix | Example | Meaning |
|--------|---------|---------|
| C | Redmi 13**C** | Budget/cost-effective variant |
| T | Poco X6 Pro vs Poco F6 (T-rebrand) | Turbo/different chipset |
| S | Galaxy S24 FE vs S24 | Different series |
| E | Moto G54 vs Moto E14 | Entry-level |
| i | Redmi 12**i** | India-specific variant |
| A | Redmi **A**3 | Entry-level Redmi line |
| R | Redmi K70**R** (Chinese market name) | Racing/special edition |

**Variant suffixes (also hard reject):**

| Variant | Persian | Notes |
|---------|---------|-------|
| Pro | پرو | Premium version |
| Plus / + | پلاس | Enhanced version |
| Ultra | اولترا | Top-tier |
| Max | مکس | Usually largest screen |
| Lite | لایت | Budget version |
| Mini | مینی | Compact version |
| SE | اس‌ای | Special Edition |
| FE | اف‌ای | Fan Edition |
| Neo | نئو | Mid-range rebrand |
| Edge | اج | Motorola's curved display line |

**Model comparison examples:**

| Product A | Product B | Match? | Reason |
|-----------|-----------|--------|--------|
| Redmi 13 | Redmi 13C | NO | C suffix = different model |
| Redmi 13 | Redmi 13 | YES | Same model |
| Galaxy A54 | Galaxy A55 | NO | Different model number |
| Galaxy S24 | Galaxy S24+ | NO | + is a variant |
| Galaxy S24 | Galaxy S24 Ultra | NO | Ultra is a variant |
| iPhone 15 | iPhone 15 Pro | NO | Pro is a variant |
| iPhone 15 Pro | iPhone 15 Pro Max | NO | Pro Max is a different variant |
| Poco X6 | Poco X6 Pro | NO | Pro variant |
| Redmi Note 13 | Redmi Note 13 Pro | NO | Pro variant |
| Redmi Note 13 Pro | Redmi Note 13 Pro+ | NO | + variant |
| Xiaomi 14 | Xiaomi 14 Ultra | NO | Ultra variant |
| Xiaomi 14T | Xiaomi 14T Pro | NO | T vs T Pro |
| Xiaomi 14T | Xiaomi 14 | NO | T suffix = different model |
| Galaxy Z Fold 5 | Galaxy Z Fold 6 | NO | Different generation |
| Galaxy Z Flip 5 | Galaxy Z Fold 5 | NO | Flip vs Fold |

### 3. Storage (Internal Memory)

Must match exactly.

| Common Values | Persian Forms |
|---------------|---------------|
| 32GB | ۳۲ گیگابایت، 32 گیگ |
| 64GB | ۶۴ گیگابایت، 64 گیگ |
| 128GB | ۱۲۸ گیگابایت، 128 گیگ |
| 256GB | ۲۵۶ گیگابایت، 256 گیگ |
| 512GB | ۵۱۲ گیگابایت، 512 گیگ |
| 1TB | ۱ ترابایت، 1024 گیگ |

**Rule:** 128GB != 256GB even if all other specs match.

### 4. RAM

Must match exactly.

| Common Values | Persian Forms |
|---------------|---------------|
| 3GB | رم ۳ گیگ |
| 4GB | رم ۴ گیگابایت |
| 6GB | رم ۶ گیگ |
| 8GB | رم ۸ گیگابایت |
| 12GB | رم ۱۲ گیگ |
| 16GB | رم ۱۶ گیگابایت |

**Gotcha:** Some listings write "8/256" meaning 8GB RAM / 256GB Storage. Parse carefully.
**Gotcha:** Persian numerals (۰۱۲۳۴۵۶۷۸۹) must be converted to Arabic numerals (0123456789).

### 5. Network Generation

Must match exactly.

| Value | Persian |
|-------|---------|
| 4G / LTE | ۴جی، فورجی |
| 5G | ۵جی، فایوجی |

**Rule:** Redmi Note 13 Pro 4G != Redmi Note 13 Pro 5G. These have different chipsets and are entirely different products.

### 6. Region / Pack

Must match exactly. Region determines software, bands, and warranty.

| Canonical | Persian Terms | English Terms |
|-----------|---------------|---------------|
| Global | گلوبال، جهانی، نسخه جهانی، بین‌المللی | Global, International |
| China | چین، پک چین، نسخه چین، چینی | China, China Pack, CN, China Version |
| Vietnam | ویتنام، پک ویتنام | Vietnam, VN |
| India | هند، پک هند، نسخه هند | India, IN, India Version |
| Korea | کره، کره‌ای | Korea, KR |
| Europe | اروپا، اروپایی | EU, Europe |

**Rule:** Global pack != China pack. They have different firmware, Google services availability, and cellular bands.

---

## Soft Fields

Differences in these fields do NOT cause rejection, but reduce confidence.

### 1. Color
- Different colors = same product
- سبز (Green), مشکی (Black), آبی (Blue), سفید (White), بنفش (Purple), طلایی (Gold)

### 2. Warranty
- 18-month vs 12-month warranty = same product
- شرکتی (Official), گارانتی دار (With warranty)

### 3. Charger Included
- "بدون شارژر" (without charger) vs "با شارژر" (with charger) = same product
- Only packaging difference

### 4. SIM Count
- Single SIM vs Dual SIM of the same model = different SKU but usually same product page
- Treat as soft unless explicitly specified

---

## Test Cases

### Matches (should return YES)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 1 | گوشی شیائومی Redmi Note 13 Pro 5G 256GB رم 8 گیگ سبز | Xiaomi Redmi Note 13 Pro 5G 256GB 8GB RAM Green | MATCH | Persian brand = English brand, all hard fields identical |
| 2 | گوشی سامسونگ Galaxy A55 5G 128/8 مشکی | Samsung Galaxy A55 5G 128GB 8GB Black | MATCH | 128/8 parsed as 128GB Storage, 8GB RAM |
| 3 | Apple iPhone 15 Pro Max 256GB Natural Titanium | اپل آیفون ۱۵ پرو مکس ۲۵۶ گیگابایت | MATCH | Persian numerals and terms map correctly |
| 4 | Xiaomi 14T Pro 512GB 12GB Global | شیائومی ۱۴تی پرو ۵۱۲ گیگ رم ۱۲ گلوبال | MATCH | T Pro variant and region both match |
| 5 | Samsung Galaxy Z Flip 6 256GB 12GB Cream | سامسونگ گلکسی زد فلیپ ۶ - ۲۵۶/۱۲ کرم | MATCH | Z Flip 6 matches, slash notation parsed |
| 6 | Nothing Phone (2a) Plus 256GB 12GB Black | ناتینگ فون 2a پلاس ۲۵۶ گیگ ۱۲ گیگ رم مشکی | MATCH | Brand alias, variant matches |

### Rejections (should return NO)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 7 | Redmi Note 13 Pro+ 5G 256GB 8GB Global | Redmi Note 13 Pro+ 5G 256GB 12GB Global | REJECT | RAM mismatch: 8GB vs 12GB |
| 8 | Xiaomi Redmi 13C 256GB 8GB | Xiaomi Redmi 13 256GB 8GB | REJECT | Model suffix: 13C != 13 |
| 9 | Redmi Note 14 Pro+ 512GB 12GB Global | Redmi Note 14 Pro+ 512GB 12GB China | REJECT | Region: Global vs China |
| 10 | Samsung Galaxy S24 256GB 8GB | Samsung Galaxy S24 Ultra 256GB 12GB | REJECT | Variant: base vs Ultra (also RAM differs) |
| 11 | Redmi Note 13 Pro 4G 128GB 8GB | Redmi Note 13 Pro 5G 256GB 8GB | REJECT | Network: 4G vs 5G (also storage differs) |
| 12 | iPhone 15 256GB | iPhone 15 Pro 256GB | REJECT | Variant: base vs Pro |
| 13 | Xiaomi 14T 256GB 12GB | Xiaomi 14 256GB 12GB | REJECT | Model: 14T vs 14 (T suffix) |
| 14 | Poco X6 Pro 256GB 8GB | Poco X6 256GB 8GB | REJECT | Variant: Pro vs base |

---

## Popular Product Lineups (2024-2025)

### Samsung Galaxy S Series
| Model | Variants | Storage Options | RAM |
|-------|----------|-----------------|-----|
| Galaxy S24 | Base, +, Ultra | 128/256/512GB/1TB | 8/12GB |
| Galaxy S25 | Base, +, Ultra | 128/256/512GB/1TB | 12GB |

### Samsung Galaxy A Series
| Model | Storage | RAM | Network |
|-------|---------|-----|---------|
| Galaxy A16 | 128/256GB | 4/6GB | 4G/5G |
| Galaxy A36 | 128/256GB | 6/8GB | 5G |
| Galaxy A56 | 128/256GB | 8/12GB | 5G |

### Xiaomi / Redmi / Poco
| Model | Storage | RAM | Network |
|-------|---------|-----|---------|
| Redmi Note 14 | 128/256GB | 6/8GB | 4G |
| Redmi Note 14 Pro | 256/512GB | 8/12GB | 4G/5G |
| Redmi Note 14 Pro+ | 256/512GB | 8/12GB | 5G |
| Redmi 14C | 128/256GB | 4/6/8GB | 4G |
| Poco X7 | 256GB | 8GB | 5G |
| Poco X7 Pro | 256/512GB | 8/12GB | 5G |
| Xiaomi 15 | 256/512GB | 12/16GB | 5G |
| Xiaomi 15 Pro | 256/512GB/1TB | 12/16GB | 5G |

### Apple iPhone
| Model | Storage Options | Note |
|-------|-----------------|------|
| iPhone 16 | 128/256/512GB | Base model |
| iPhone 16 Plus | 128/256/512GB | Larger screen |
| iPhone 16 Pro | 128/256/512GB/1TB | Pro features |
| iPhone 16 Pro Max | 256/512GB/1TB | Largest iPhone |
| iPhone SE 4 | 128/256GB | Budget |

---

## GapGPT Prompt Template

```
You are a mobile phone product matching expert.

SOURCE PRODUCT: {source_title}
  Brand: {source_brand}
  Model: {source_model}
  Storage: {source_storage}
  RAM: {source_ram}
  Network: {source_network}
  Region: {source_region}
  Color: {source_color}

TARGET PRODUCT: {target_title}
  Brand: {target_brand}
  Model: {target_model}
  Storage: {target_storage}
  RAM: {target_ram}
  Network: {target_network}
  Region: {target_region}
  Color: {target_color}

HARD REJECT RULES (any mismatch = reject):
1. Brand must match (Persian/English equivalents OK)
2. Model must match EXACTLY including suffixes (13 != 13C, 14T != 14)
3. Variant must match (Pro != base, Ultra != Pro, Plus != base)
4. Storage must match (128GB != 256GB)
5. RAM must match (8GB != 12GB)
6. Network must match (4G != 5G)
7. Region must match (Global != China)

SOFT FIELDS (can differ): Color, Warranty, Charger

Respond in JSON:
{
  "match": true/false,
  "confidence": 0-100,
  "reason": "brief explanation",
  "mismatched_fields": []
}
```

---

## Feature Extraction Patterns

| Pattern | Field | Example Input | Extracted |
|---------|-------|---------------|-----------|
| `(\d+)\s*(GB\|گیگابایت\|گیگ)` after `حافظه\|storage` context | Storage | "256 گیگابایت حافظه" | 256GB |
| `رم\s*(\d+)\s*(GB\|گیگ\|گیگابایت)` | RAM | "رم 8 گیگابایت" | 8GB |
| `(\d+)\s*/\s*(\d+)` | Storage/RAM | "256/8" | 256GB Storage, 8GB RAM |
| `(4G\|5G\|LTE\|فورجی\|فایوجی)` | Network | "5G" | 5G |
| `(گلوبال\|جهانی\|چین\|پک چین\|ویتنام\|هند)` | Region | "نسخه گلوبال" | Global |
| `(Pro\|Plus\|Ultra\|Max\|Lite\|Mini\|SE\|FE\|Neo)\s*(Max\|Plus)?` | Variant | "Pro Max" | Pro Max |
| `[۰-۹]+` | Persian numeral | "۲۵۶" | 256 |

---

## Common Aliases

| Term 1 | Term 2 | Same? |
|--------|--------|-------|
| GB | گیگابایت / گیگ | YES |
| RAM | رم | YES |
| 5G | فایوجی | YES |
| Plus | + | YES |
| Pro Max | پرو مکس | YES |
| گلوبال | Global / International | YES |
| پک چین | China Pack / CN | YES |
| Type-C | USB-C / تایپ سی | YES (but for charger, not matching field) |
| Dual SIM | دو سیم‌کارت | YES |
| شیائومی | Xiaomi | YES |
| سامسونگ | Samsung | YES |
| آیفون | iPhone | YES |
| گلکسی | Galaxy | YES |
| ردمی | Redmi | YES |
| پوکو | Poco | YES |
| ناتینگ | Nothing | YES |
