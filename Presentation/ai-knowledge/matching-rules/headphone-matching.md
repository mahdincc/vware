# Headphone / Earphone Matching Rules

## Overview

This document defines product matching rules for headphones, earphones, and TWS earbuds used by GapGPT.
Goal: Determine whether two audio product listings refer to **exactly the same product variant**.

A headphone/earphone is uniquely identified by: Brand + Model Series + Generation + Variant + Connector Type.
Any mismatch in these fields means the products are **different**.

---

## Product Types

| Type | Persian Terms | Examples |
|------|---------------|----------|
| TWS (True Wireless Stereo) | ایرفون بی‌سیم، هندزفری بلوتوثی، ایرباد | AirPods, Galaxy Buds, Buds Air |
| Over-ear Wireless | هدفون بلوتوثی روگوشی | Sony WH-1000XM5, Bose QC Ultra |
| Over-ear Wired | هدفون سیمی | Audio-Technica ATH-M50x |
| On-ear | هدفون آن‌ایر | Beats Solo 4 |
| In-ear Wired | هندزفری سیمی، ایرفون سیمی | EarPods, Samsung IG935 |
| Neckband | هندزفری گردنی، نک‌بند | Sony WI-C100, Realme Buds Wireless |
| Gaming Headset | هدست گیمینگ | HyperX Cloud, SteelSeries Arctis |
| Sports / Bone Conduction | هدفون ورزشی، هدفون استخوانی | Shokz OpenRun |

---

## Hard Reject Fields

If **any** of these fields differ, the products are **definitely different**.

### 1. Brand

Must match exactly. Persian-English equivalents allowed.

| Persian | English | Notes |
|---------|---------|-------|
| اپل | Apple | AirPods line |
| سامسونگ | Samsung | Galaxy Buds line |
| سونی | Sony | WH/WF series |
| جی‌بی‌ال | JBL | Tune, Live, Tour series |
| شیائومی | Xiaomi | Buds, Redmi Buds |
| هواوی | Huawei | FreeBuds, FreeClip |
| بیتس | Beats | Solo, Studio, Fit |
| انکر | Anker | Soundcore line |
| ریلمی | Realme | Buds Air, Buds T |
| نات‌تینگ | Nothing | Ear series |
| کیو‌سی‌وای | QCY | Budget TWS |
| هایلو | Haylou | Budget TWS |
| لنوو | Lenovo | LP/XT series |
| بیسوس | Baseus | Bowie series |
| ساندکور | Soundcore | Sub-brand of Anker |
| بوز | Bose | QC, Ultra series |
| مارشال | Marshall | Major, Monitor |

### 2. Model Series

Must match exactly. The series name identifies fundamentally different products.

| Product A | Product B | Match? | Reason |
|-----------|-----------|--------|--------|
| AirPods | AirPods Pro | NO | Different series |
| AirPods Max | AirPods Pro | NO | Over-ear vs in-ear |
| Galaxy Buds 3 | Galaxy Buds 3 Pro | NO | Different tier |
| Galaxy Buds FE | Galaxy Buds 2 | NO | Different series |
| Galaxy Buds Live | Galaxy Buds Pro | NO | Different form factor |
| Sony WH-1000XM5 | Sony WF-1000XM5 | NO | WH=over-ear, WF=in-ear |
| JBL Tune 230NC | JBL Tune 130NC | NO | Different model number |
| Nothing Ear | Nothing Ear (a) | NO | Different tier |
| Beats Solo 4 | Beats Studio Pro | NO | Different series |

### 3. Generation / Version

Must match exactly.

| Product A | Product B | Match? | Reason |
|-----------|-----------|--------|--------|
| AirPods Pro 1st Gen | AirPods Pro 2nd Gen | NO | Different generation |
| AirPods 3rd Gen | AirPods 4 | NO | Different generation |
| Galaxy Buds 2 | Galaxy Buds 3 | NO | Different generation |
| Sony WH-1000XM4 | Sony WH-1000XM5 | NO | Different generation |
| JBL Tune 230NC | JBL Tune 235NC | NO | Different generation |
| Nothing Ear (1) | Nothing Ear (2) | NO | Different generation |
| Huawei FreeBuds 5i | Huawei FreeBuds 6i | NO | Different generation |

### 4. Variant

Must match exactly. Pro/Plus/FE/Lite create different products.

| Variant | Meaning |
|---------|---------|
| Pro | Premium with extra features (ANC, better drivers) |
| Plus / + | Enhanced version |
| FE | Fan Edition (budget) |
| Lite | Budget version |
| SE | Special Edition |
| Ultra | Top-tier |

### 5. Connector / Charging Type

Must match exactly when it creates a different SKU.

| Connector | Persian | Notes |
|-----------|---------|-------|
| USB-C / Type-C | تایپ سی، یو‌اس‌بی سی | Modern standard |
| Lightning | لایتنینگ | Apple legacy |
| 3.5mm Jack | جک ۳.۵ | Wired connection |
| Wireless | بی‌سیم | Bluetooth only |

**Critical case:** AirPods Pro 2 Lightning != AirPods Pro 2 USB-C. These are **different products** (different case hardware, different chip revision).

### 6. Model Number (when available)

If model numbers are visible, they must match. Model numbers are definitive identifiers.

Examples:
- SM-R630 (Galaxy Buds 3 Pro) != SM-R530 (Galaxy Buds 3)
- SM-R510 (Galaxy Buds 2 Pro) != SM-R177 (Galaxy Buds 2)
- MQD83 (AirPods Pro 2 USB-C) != MTJV3 (AirPods Pro 2 Lightning)

---

## Soft Fields

Differences in these fields do NOT cause rejection.

### 1. Color
- سفید (White), مشکی (Black), خاکستری (Gray), نقره‌ای (Silver), سبز (Green)
- Different colors = same product

### 2. Warranty
- Duration and provider can differ

### 3. Packaging
- Retail (جعبه اصلی) vs OEM
- Sealed (پلمپ) vs Open-box (جعبه باز)
- Active (اکتیو) vs Not Activated

### 4. Included Accessories
- Extra ear tips, case cover, etc.

---

## Test Cases

### Matches (should return YES)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 1 | ایرفون بلوتوثی اپل AirPods Pro 2 Type-C سفید | Apple AirPods Pro 2nd Gen 2023 USB-C White | MATCH | Type-C = USB-C, 2 = 2nd Gen |
| 2 | هندزفری بلوتوثی سامسونگ Galaxy Buds3 Pro سفید | Samsung Galaxy Buds 3 Pro SM-R630 White | MATCH | Buds3 = Buds 3, model number confirms |
| 3 | هدفون بلوتوثی سونی مدل WH-1000XM5 مشکی | Sony WH-1000XM5 Wireless Headphone Black | MATCH | Identical product |
| 4 | هندزفری بلوتوثی جی بی ال مدل Tune 230NC TWS مشکی | JBL Tune 230NC TWS Black | MATCH | Same model |
| 5 | ایرفون بلوتوثی ناتینگ Nothing Ear (2) سفید | Nothing Ear (2) True Wireless White | MATCH | Same generation |
| 6 | هدفون بلوتوثی بیتس مدل Solo 4 مشکی | Beats Solo 4 Wireless On-Ear Headphone Black | MATCH | Same model |

### Rejections (should return NO)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 7 | AirPods Pro 3 | AirPods Pro 2nd Gen USB-C | REJECT | Generation: Pro 3 vs Pro 2 |
| 8 | ایرفون بلوتوثی اپل AirPods 4 | Apple AirPods Pro 2 USB-C | REJECT | Series: AirPods vs AirPods Pro |
| 9 | Galaxy Buds 3 | Galaxy Buds 3 Pro | REJECT | Variant: base vs Pro |
| 10 | AirPods Pro 2 Lightning | AirPods Pro 2 USB-C | REJECT | Connector: Lightning vs USB-C |
| 11 | Sony WH-1000XM4 | Sony WH-1000XM5 | REJECT | Generation: XM4 vs XM5 |
| 12 | Sony WH-1000XM5 | Sony WF-1000XM5 | REJECT | Type: WH (over-ear) vs WF (in-ear) |
| 13 | Samsung Galaxy Buds FE | Samsung Galaxy Buds 2 | REJECT | Different product line |
| 14 | Nothing Ear (1) | Nothing Ear (2) | REJECT | Generation: (1) vs (2) |
| 15 | JBL Tune 230NC | JBL Tune 130NC | REJECT | Model: 230 vs 130 |
| 16 | Huawei FreeBuds Pro 3 | Huawei FreeBuds 6i | REJECT | Series and generation mismatch |

---

## Product Lineups

### Samsung Galaxy Buds

| Model | Model Number | Year | Form Factor |
|-------|-------------|------|-------------|
| Galaxy Buds | SM-R170 | 2019 | In-ear |
| Galaxy Buds+ | SM-R175 | 2020 | In-ear |
| Galaxy Buds Live | SM-R180 | 2020 | Bean shape |
| Galaxy Buds Pro | SM-R190 | 2021 | In-ear ANC |
| Galaxy Buds 2 | SM-R177 | 2021 | In-ear ANC |
| Galaxy Buds 2 Pro | SM-R510 | 2022 | In-ear ANC |
| Galaxy Buds FE | SM-R400 | 2023 | In-ear (budget) |
| Galaxy Buds 3 | SM-R530 | 2024 | Stem design |
| Galaxy Buds 3 Pro | SM-R630 | 2024 | Stem design ANC |

Each row is a **completely different product**. Never match across rows.

### Apple AirPods

| Model | Year | Connector | Key Feature |
|-------|------|-----------|-------------|
| AirPods 1st Gen | 2016 | Lightning | Original |
| AirPods 2nd Gen | 2019 | Lightning | Wireless charging case option |
| AirPods 3rd Gen | 2021 | Lightning/MagSafe | Spatial Audio |
| AirPods 4 | 2024 | USB-C | Open-ear design |
| AirPods 4 ANC | 2024 | USB-C | Open-ear + ANC |
| AirPods Pro 1st Gen | 2019 | Lightning | ANC |
| AirPods Pro 2 (Lightning) | 2022 | Lightning | H2 chip, Adaptive Transparency |
| AirPods Pro 2 (USB-C) | 2023 | USB-C | Same H2, Vision Pro support |
| AirPods Pro 3 | 2025 | USB-C | H3 chip |
| AirPods Max (Lightning) | 2020 | Lightning | Over-ear |
| AirPods Max (USB-C) | 2024 | USB-C | Over-ear refresh |

**Critical:** AirPods 4 and AirPods 4 ANC are **different products** (different pricing, ANC hardware).
**Critical:** AirPods Pro 2 Lightning and AirPods Pro 2 USB-C are **different products**.

### Sony Headphones

| Series | Type | Example Models |
|--------|------|----------------|
| WH-1000XM | Over-ear ANC | XM3, XM4, XM5 |
| WF-1000XM | TWS ANC | XM4, XM5 |
| WH-CH | Over-ear Budget | CH520, CH720N |
| WF-C | TWS Budget | C500, C700N |
| LinkBuds | TWS Open | LinkBuds, LinkBuds S |

**Critical:** WH (over-ear) vs WF (in-ear) are completely different form factors.

### JBL

| Series | Type | Models |
|--------|------|--------|
| Tune | TWS Budget | 130NC, 230NC, 235NC |
| Live | TWS Mid | Live Pro 2, Live Beam 3 |
| Tour | TWS Premium | Tour Pro 2, Tour One M2 |
| Reflect | Sports | Reflect Flow Pro |
| Endurance | Sports | Endurance Peak 3 |

### Beats

| Model | Type | Year |
|-------|------|------|
| Beats Solo 4 | On-ear Wireless | 2024 |
| Beats Studio Pro | Over-ear ANC | 2023 |
| Beats Fit Pro | TWS Sports | 2021 |
| Beats Solo Buds | TWS Budget | 2024 |
| Powerbeats Pro 2 | TWS Sports | 2025 |

---

## GapGPT Prompt Template

```
You are a headphone/earphone product matching expert.

SOURCE PRODUCT: {source_title}
  Brand: {source_brand}
  Model Series: {source_series}
  Generation: {source_generation}
  Variant: {source_variant}
  Connector: {source_connector}
  Model Number: {source_model_number}
  Color: {source_color}

TARGET PRODUCT: {target_title}
  Brand: {target_brand}
  Model Series: {target_series}
  Generation: {target_generation}
  Variant: {target_variant}
  Connector: {target_connector}
  Model Number: {target_model_number}
  Color: {target_color}

HARD REJECT RULES (any mismatch = reject):
1. Brand must match (Persian/English equivalents OK)
2. Model Series must match (AirPods != AirPods Pro, WH != WF)
3. Generation must match (Pro 2 != Pro 3, XM4 != XM5)
4. Variant must match (base != Pro != Plus)
5. Connector must match when it creates different SKU (Lightning != USB-C)
6. Model Number must match if available (SM-R630 != SM-R530)

SOFT FIELDS (can differ): Color, Warranty, Packaging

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
| `AirPods\s*(Pro)?\s*(\d+)?\s*(st\|nd\|rd\|th)?\s*(Gen)?` | Apple Model + Gen | "AirPods Pro 2nd Gen" | AirPods Pro, Gen 2 |
| `Galaxy\s*Buds\s*(\d+)?\s*(Pro\|Live\|FE\|\+)?` | Samsung Model | "Galaxy Buds 3 Pro" | Buds 3 Pro |
| `SM-R\d{3}` | Samsung Model Number | "SM-R630" | SM-R630 |
| `W[HF]-\d{3,4}XM\d` | Sony Model | "WH-1000XM5" | WH-1000XM5 |
| `(Type-C\|USB-C\|Lightning\|لایتنینگ\|تایپ سی)` | Connector | "Type-C" | USB-C |
| `(بلوتوث\|بی‌سیم\|سیمی\|وایرلس)` | Connectivity | "بلوتوثی" | Wireless |
| `(هندزفری\|ایرفون\|هدفون\|ایرباد\|هدست)` | Product Category | "هندزفری بلوتوثی" | Headphone |
| `Tune\s*(\d{3})(NC)?` | JBL Model | "Tune 230NC" | Tune 230NC |
| `(Solo\|Studio\|Fit)\s*(Pro\|Buds)?` | Beats Model | "Solo 4" | Solo 4 |

---

## Common Aliases

| Term 1 | Term 2 | Same? |
|--------|--------|-------|
| Type-C | USB-C | YES |
| تایپ سی | USB-C | YES |
| 2nd Gen | Gen 2 / نسل ۲ | YES |
| Buds3 | Buds 3 | YES (space variant) |
| Pro 2 | Pro 2nd Generation | YES |
| ایرپاد | AirPods | YES |
| ایرپادز | AirPods | YES |
| گلکسی بادز | Galaxy Buds | YES |
| هندزفری | Headphone/Earphone | YES (generic) |
| ایرفون | Earphone | YES |
| هدفون | Headphone | YES |
| بلوتوثی | Bluetooth / Wireless | YES |
| بی‌سیم | Wireless | YES |
| TWS | True Wireless Stereo / ایرفون بی‌سیم | YES |
| ANC | Active Noise Cancellation / نویزکنسلینگ | YES |
| NC | Noise Cancelling | YES (in JBL model names) |
| فری‌بادز | FreeBuds | YES (Huawei) |
