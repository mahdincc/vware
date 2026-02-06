# Smartwatch / Smart Band Matching Rules

## Overview

This document defines product matching rules for smartwatches and smart bands used by GapGPT.
Goal: Determine whether two smartwatch listings refer to **exactly the same product variant**.

A smartwatch is uniquely identified by: Brand + Model Series + Generation + Size + Connectivity + Variant.
**Size is critical** in this category: 41mm and 45mm are different products with different pricing.

---

## Product Types

| Type | Persian Terms | Examples |
|------|---------------|----------|
| Smartwatch | ساعت هوشمند | Apple Watch, Galaxy Watch |
| Smart Band | مچ‌بند هوشمند، دستبند هوشمند | Xiaomi Band, Huawei Band |
| Hybrid Watch | ساعت هیبریدی | Withings ScanWatch |
| Fitness Tracker | ردیاب تناسب اندام | Fitbit Charge |
| Kids Smartwatch | ساعت هوشمند کودک | Imoo, Xplora |
| Rugged/Outdoor | ساعت هوشمند مقاوم | Garmin, Amazfit T-Rex |

---

## Hard Reject Fields

If **any** of these fields differ, the products are **definitely different**.

### 1. Brand

Must match exactly.

| Persian | English | Watch Lines |
|---------|---------|-------------|
| اپل | Apple | Apple Watch |
| سامسونگ | Samsung | Galaxy Watch |
| شیائومی | Xiaomi | Xiaomi Watch, Band |
| امیزفیت | Amazfit | GTS, GTR, T-Rex, Bip |
| هواوی | Huawei | Watch GT, Watch Fit, Band |
| گارمین | Garmin | Venu, Fenix, Forerunner |
| فیت‌بیت | Fitbit | Versa, Sense, Charge |
| آنر | Honor | Watch, Band |

### 2. Model Series

Must match exactly. Series determines the product line.

| Product A | Product B | Match? | Reason |
|-----------|-----------|--------|--------|
| Apple Watch Series 10 | Apple Watch Ultra 2 | NO | Different series |
| Apple Watch SE | Apple Watch Series 10 | NO | SE vs numbered series |
| Galaxy Watch 7 | Galaxy Watch Ultra | NO | Different product line |
| Galaxy Watch FE | Galaxy Watch 7 | NO | FE is budget |
| Galaxy Watch Classic | Galaxy Watch (base) | NO | Classic has rotating bezel |
| Amazfit GTS 4 | Amazfit GTR 4 | NO | GTS=square, GTR=round |
| Amazfit Bip 5 | Amazfit GTS 4 Mini | NO | Different series |
| Huawei Watch GT 5 | Huawei Watch GT 5 Pro | NO | Pro variant |
| Huawei Watch Fit 3 | Huawei Watch GT 5 | NO | Fit vs GT series |
| Xiaomi Watch S4 | Xiaomi Band 9 | NO | Watch vs Band |

### 3. Size

**CRITICAL FIELD.** Size determines a distinct SKU with different display, battery, and often different sensor configurations.

**Apple Watch sizes:**
| Series | Available Sizes |
|--------|----------------|
| Series 10 | 42mm, 46mm |
| Series 9 | 41mm, 45mm |
| SE (2nd Gen) | 40mm, 44mm |
| Ultra 2 | 49mm (one size) |

**Samsung Galaxy Watch sizes:**
| Series | Available Sizes |
|--------|----------------|
| Galaxy Watch 7 | 40mm, 44mm |
| Galaxy Watch Ultra | 47mm (one size) |
| Galaxy Watch FE | 40mm (one size) |
| Galaxy Watch 6 | 40mm, 44mm |
| Galaxy Watch 6 Classic | 43mm, 47mm |

**Rules:**
- 41mm != 45mm (different product)
- 40mm != 44mm (different product)
- 42mm != 46mm (different product)
- If size is not specified in one listing, it CANNOT be assumed to match

**Persian size notation:**
- ۴۱ میلی‌متر، ۴۱ میلی‌متری، سایز ۴۱
- "نسخه بزرگ" (large version) vs "نسخه کوچک" (small version) - need exact mm

### 4. Connectivity

Must match exactly. GPS-only and Cellular are different products with different pricing.

| Type | Persian | Notes |
|------|---------|-------|
| GPS (WiFi only) | جی‌پی‌اس، وای‌فای | No cellular modem |
| GPS + Cellular | سلولار، سلولاری، LTE | Has cellular modem |
| Bluetooth only | بلوتوثی | Budget watches/bands |

**Rule:** Apple Watch GPS != Apple Watch GPS + Cellular. Cellular models cost more and have different hardware.

**Persian equivalents:**
- "مدل وای‌فای" = GPS only
- "نسخه سلولار" / "نسخه LTE" = GPS + Cellular

### 5. Variant

Must match exactly.

| Variant | Meaning | Examples |
|---------|---------|---------|
| Ultra | Top-tier rugged | Apple Watch Ultra, Galaxy Watch Ultra |
| SE | Budget/Special Edition | Apple Watch SE |
| Classic | Rotating bezel (Samsung) | Galaxy Watch 6 Classic |
| FE | Fan Edition (budget) | Galaxy Watch FE |
| Pro | Premium | Huawei Watch GT 5 Pro, Amazfit GTR 4 Pro |
| Mini | Compact | Amazfit GTS 4 Mini |

### 6. Generation

Must match exactly.

| Product A | Product B | Match? |
|-----------|-----------|--------|
| Apple Watch Series 9 | Apple Watch Series 10 | NO |
| Apple Watch SE 1st Gen | Apple Watch SE 2nd Gen | NO |
| Apple Watch Ultra | Apple Watch Ultra 2 | NO |
| Galaxy Watch 6 | Galaxy Watch 7 | NO |
| Huawei Watch GT 4 | Huawei Watch GT 5 | NO |
| Amazfit GTR 3 | Amazfit GTR 4 | NO |
| Xiaomi Band 8 | Xiaomi Band 9 | NO |

---

## Soft Fields

Differences in these fields do NOT cause rejection.

### 1. Color / Case Color
- Midnight (مشکی), Starlight (استارلایت), Silver (نقره‌ای), Gold (طلایی), Pink (صورتی)
- Case colors: Graphite, Titanium Natural, Phantom Black

### 2. Band Type
- Sport Band (بند اسپرت), Milanese Loop (بند میلانزی), Ocean Band, Solo Loop
- Band type is an accessory choice, not product identity

### 3. Band Color
- Same watch with different band colors = same product

### 4. Case Material (usually)
- Aluminum vs Stainless Steel vs Titanium create different SKUs for Apple Watch
- **Exception:** For Apple Watch, case material IS significant (Aluminum vs Titanium = different price tier)
- For Samsung, case material is generally standard per model
- Treat as soft unless explicit price tier difference

### 5. Warranty
- Duration and provider can differ

---

## Test Cases

### Matches (should return YES)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 1 | ساعت هوشمند اپل واچ سری ۱۰ سایز ۴۶ میلی‌متر GPS مشکی | Apple Watch Series 10 46mm GPS Midnight | MATCH | All hard fields identical |
| 2 | سامسونگ گلکسی واچ ۷ ۴۴ میلی‌متر مشکی | Samsung Galaxy Watch 7 44mm Bluetooth Black | MATCH | Same model and size |
| 3 | ساعت هوشمند شیائومی Xiaomi Watch S4 مشکی | Xiaomi Watch S4 Black AMOLED | MATCH | Same model |
| 4 | هواوی واچ GT 5 پرو ۴۶ میلی‌متر مشکی | Huawei Watch GT 5 Pro 46mm Black | MATCH | All fields match |
| 5 | امیزفیت GTR 4 مشکی | Amazfit GTR 4 Black Leather | MATCH | Band is soft field |
| 6 | مچ‌بند هوشمند شیائومی Smart Band 9 مشکی | Xiaomi Smart Band 9 Black | MATCH | Same product |

### Rejections (should return NO)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 7 | Apple Watch Series 10 42mm GPS | Apple Watch Series 10 46mm GPS | REJECT | Size: 42mm vs 46mm |
| 8 | Apple Watch Series 10 46mm GPS | Apple Watch Series 10 46mm GPS+Cellular | REJECT | Connectivity: GPS vs Cellular |
| 9 | Apple Watch SE 2nd Gen 40mm | Apple Watch Series 10 42mm | REJECT | Series: SE vs Series 10 |
| 10 | Galaxy Watch 7 40mm | Galaxy Watch 7 44mm | REJECT | Size: 40mm vs 44mm |
| 11 | Galaxy Watch 7 44mm | Galaxy Watch Ultra 47mm | REJECT | Series: Watch 7 vs Ultra |
| 12 | Amazfit GTS 4 | Amazfit GTR 4 | REJECT | Series: GTS (square) vs GTR (round) |
| 13 | Amazfit GTS 4 Mini | Amazfit GTS 4 | REJECT | Variant: Mini vs base |
| 14 | Huawei Watch GT 5 46mm | Huawei Watch GT 5 Pro 46mm | REJECT | Variant: base vs Pro |
| 15 | Apple Watch Ultra | Apple Watch Ultra 2 | REJECT | Generation: Ultra 1 vs Ultra 2 |
| 16 | Xiaomi Band 8 | Xiaomi Band 9 | REJECT | Generation: 8 vs 9 |

---

## Product Lineups

### Apple Watch

| Model | Year | Sizes | Connectivity Options |
|-------|------|-------|---------------------|
| Series 10 | 2024 | 42mm, 46mm | GPS / GPS+Cellular |
| Series 9 | 2023 | 41mm, 45mm | GPS / GPS+Cellular |
| Series 8 | 2022 | 41mm, 45mm | GPS / GPS+Cellular |
| SE (2nd Gen) | 2022 | 40mm, 44mm | GPS / GPS+Cellular |
| Ultra 2 | 2023 | 49mm | GPS+Cellular only |
| Ultra | 2022 | 49mm | GPS+Cellular only |

**Note:** Each size + connectivity combination is a separate SKU.
**Note:** Ultra only comes in GPS+Cellular, never GPS-only.

### Samsung Galaxy Watch

| Model | Year | Sizes | Notes |
|-------|------|-------|-------|
| Galaxy Watch 7 | 2024 | 40mm, 44mm | Bluetooth/LTE |
| Galaxy Watch Ultra | 2024 | 47mm | One size |
| Galaxy Watch FE | 2024 | 40mm | Budget |
| Galaxy Watch 6 | 2023 | 40mm, 44mm | |
| Galaxy Watch 6 Classic | 2023 | 43mm, 47mm | Rotating bezel |
| Galaxy Watch 5 | 2022 | 40mm, 44mm | |
| Galaxy Watch 5 Pro | 2022 | 45mm | Outdoor focus |
| Galaxy Watch 4 | 2021 | 40mm, 44mm | |
| Galaxy Watch 4 Classic | 2021 | 42mm, 46mm | |

### Huawei

| Model | Year | Sizes | Notes |
|-------|------|-------|-------|
| Watch GT 5 | 2024 | 41mm, 46mm | |
| Watch GT 5 Pro | 2024 | 42mm, 46mm | Titanium |
| Watch GT 4 | 2023 | 41mm, 46mm | |
| Watch Fit 3 | 2024 | One size | Square display |
| Watch Fit 2 | 2022 | One size | |
| Watch D2 | 2024 | One size | Blood pressure |
| Band 9 | 2024 | One size | Fitness band |

### Amazfit

| Model | Year | Shape | Sizes |
|-------|------|-------|-------|
| GTR 4 | 2022 | Round | 46mm |
| GTS 4 | 2022 | Square | Standard |
| GTS 4 Mini | 2022 | Square | Compact |
| GTR Mini | 2023 | Round | Compact |
| T-Rex Ultra | 2023 | Round | 47mm rugged |
| T-Rex 3 | 2024 | Round | 48.5mm |
| Bip 5 | 2023 | Square | Budget |
| Bip 5 Unity | 2023 | Square | Budget |
| Balance | 2024 | Round | AI fitness |
| Active 2 | 2024 | Round | Budget fitness |

### Xiaomi

| Model | Year | Type |
|-------|------|------|
| Watch S4 | 2024 | Smartwatch |
| Watch S3 | 2023 | Smartwatch |
| Watch 2 Pro | 2023 | Smartwatch |
| Watch 2 | 2023 | Smartwatch |
| Smart Band 9 | 2024 | Fitness band |
| Smart Band 9 Pro | 2024 | Fitness band (larger display) |
| Smart Band 8 | 2023 | Fitness band |
| Smart Band 8 Pro | 2023 | Fitness band |

---

## GapGPT Prompt Template

```
You are a smartwatch product matching expert.

SOURCE PRODUCT: {source_title}
  Brand: {source_brand}
  Model Series: {source_series}
  Generation: {source_generation}
  Size: {source_size}
  Connectivity: {source_connectivity}
  Variant: {source_variant}
  Color: {source_color}

TARGET PRODUCT: {target_title}
  Brand: {target_brand}
  Model Series: {target_series}
  Generation: {target_generation}
  Size: {target_size}
  Connectivity: {target_connectivity}
  Variant: {target_variant}
  Color: {target_color}

HARD REJECT RULES (any mismatch = reject):
1. Brand must match (Persian/English equivalents OK)
2. Model Series must match (Watch vs Ultra vs SE vs Classic vs FE)
3. Generation must match (Series 9 != Series 10, GT 4 != GT 5)
4. Size must match (41mm != 45mm, 40mm != 44mm)
5. Connectivity must match (GPS != GPS+Cellular)
6. Variant must match (base != Pro != Mini != Classic)

SOFT FIELDS (can differ): Color, Band Type, Band Color, Warranty

CRITICAL: Size is the most commonly missed mismatch. Always verify sizes.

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
| `(Series\|سری)\s*(\d+)` | Apple Generation | "Series 10" | Series 10 |
| `(SE\|Ultra)\s*(\d+)?` | Apple Variant | "Ultra 2" | Ultra, Gen 2 |
| `Galaxy\s*Watch\s*(\d+)?\s*(Classic\|Ultra\|FE)?` | Samsung Model | "Galaxy Watch 7" | Watch 7 |
| `Watch\s*GT\s*(\d+)\s*(Pro)?` | Huawei Model | "Watch GT 5 Pro" | GT 5 Pro |
| `Watch\s*Fit\s*(\d+)` | Huawei Fit | "Watch Fit 3" | Fit 3 |
| `(GT[RS])\s*(\d+)\s*(Mini\|Pro)?` | Amazfit Model | "GTS 4 Mini" | GTS 4 Mini |
| `T-Rex\s*(Ultra\|\d+)?` | Amazfit T-Rex | "T-Rex Ultra" | T-Rex Ultra |
| `Band\s*(\d+)\s*(Pro)?` | Smart Band | "Band 9 Pro" | Band 9 Pro |
| `(\d{2})\s*(mm\|میلی‌متر\|میلیمتر)` | Size | "46 میلی‌متر" | 46mm |
| `(GPS\|Cellular\|LTE\|سلولار\|سلولاری)` | Connectivity | "GPS+Cellular" | Cellular |
| `(Bip\s*\d+)\s*(Unity)?` | Amazfit Bip | "Bip 5 Unity" | Bip 5 Unity |

---

## Common Aliases

| Term 1 | Term 2 | Same? |
|--------|--------|-------|
| اپل واچ | Apple Watch | YES |
| گلکسی واچ | Galaxy Watch | YES |
| ساعت هوشمند | Smartwatch | YES |
| مچ‌بند هوشمند | Smart Band | YES |
| دستبند هوشمند | Smart Band | YES |
| میلی‌متر | mm | YES |
| سلولار | Cellular / LTE | YES |
| وای‌فای | WiFi / GPS-only | YES |
| بند اسپرت | Sport Band | YES |
| بند میلانزی | Milanese Loop | YES |
| بند سیلیکونی | Silicone Band | YES |
| امیزفیت | Amazfit | YES |
| واچ جی‌تی | Watch GT | YES (Huawei) |
| Series | سری | YES |
| Ultra | اولترا | YES |
| Classic | کلاسیک | YES |
