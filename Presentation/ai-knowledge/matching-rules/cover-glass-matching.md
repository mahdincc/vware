# Phone Case & Screen Protector Matching Rules

## Overview

This document defines product matching rules for phone cases (covers) and screen protectors (glass) used by GapGPT.
Goal: Determine whether two accessory listings refer to **exactly the same product**.

This is the **most complex** category because:
1. The **compatible device model** must match exactly (a case for iPhone 15 does NOT fit iPhone 15 Pro)
2. **Product type** matters (case vs glass vs camera protector are different products)
3. **Material/technology** creates different products for screen protectors
4. **Accessory brand** is usually a soft field (generic brands are common)

---

## Product Types - Cases

| Type | Persian Terms | Description |
|------|---------------|-------------|
| Back Cover | کاور، قاب، بک کاور | Standard back protection |
| Bumper | بامپر | Edge-only protection |
| Flip Cover / Book | کیف، فلیپ کاور، کیف کلاسوری | Book-style with front flap |
| Wallet Case | کیف پولکی، کیف کارت‌دار | Has card slots |
| Clear/Transparent Case | قاب شفاف، کاور ژله‌ای شفاف | See-through |
| Silicone Case | قاب سیلیکونی | Soft silicone material |
| Leather Case | کاور چرمی، قاب چرم | Leather material |
| Rugged/Armor Case | قاب ضد ضربه، آرمور | Heavy duty protection |
| Ring Holder Case | قاب انگشتی، قاب هولدردار | Has ring/stand |
| Magsafe Case | قاب مگ‌سیف | MagSafe compatible (Apple) |

## Product Types - Screen Protectors

| Type | Persian Terms | Description |
|------|---------------|-------------|
| Tempered Glass | گلس، محافظ صفحه نمایش شیشه‌ای | Standard glass protector |
| Hydrogel Film | هیدروژل، محافظ هیدروژلی | Flexible film |
| Nano Glass | نانو گلس، محافظ نانو | Thin nano coating |
| Ceramic Glass | گلس سرامیکی، محافظ سرامیکی | Ceramic film (flexible) |
| Privacy Glass | گلس پرایوسی، محافظ حریم خصوصی | Limits viewing angle |
| Matte Glass | گلس مات | Anti-glare surface |
| Camera Glass | محافظ لنز دوربین، گلس دوربین | Camera lens protector |
| Full Cover Glass | گلس تمام صفحه، فول کاور | Edge-to-edge coverage |
| UV Glass | گلس یووی، گلس UV | UV-cure adhesive |
| Back Glass | محافظ پشت گوشی، گلس پشت | Rear panel protector |

---

## Hard Reject Fields

### 1. Compatible Device Model

**THE MOST CRITICAL FIELD.** Must match exactly. Phone case/glass compatibility is determined by exact dimensions, camera cutouts, and button placement.

**Devices that look similar but are DIFFERENT:**

| Device A | Device B | Compatible? | Reason |
|----------|----------|-------------|--------|
| iPhone 15 | iPhone 15 Pro | NO | Different dimensions, camera module |
| iPhone 15 Pro | iPhone 15 Pro Max | NO | Different size |
| iPhone 14 | iPhone 15 | NO | Different camera cutout, USB-C vs Lightning |
| iPhone 14 Pro | iPhone 15 Pro | Depends | Similar dimensions, check case-by-case |
| Galaxy S24 | Galaxy S24+ | NO | Different size |
| Galaxy S24 | Galaxy S24 Ultra | NO | Completely different form factor |
| Galaxy S24 | Galaxy S23 | NO | Different dimensions |
| Galaxy A54 | Galaxy A55 | NO | Different camera layout |
| Redmi Note 13 | Redmi Note 13 Pro | NO | Different camera module |
| Redmi Note 13 Pro | Redmi Note 13 Pro+ | NO | Can differ in dimensions |
| Redmi 13 | Redmi 13C | NO | Different dimensions |

**Exception patterns (cases that DO fit multiple devices):**
- Some cases list compatibility: "iPhone 15 / iPhone 14" - only if **explicitly stated**
- Never assume cross-model compatibility

**Persian device name parsing:**
| Persian | English |
|---------|---------|
| آیفون ۱۵ پرو | iPhone 15 Pro |
| آیفون ۱۵ پرو مکس | iPhone 15 Pro Max |
| گلکسی اس ۲۴ اولترا | Galaxy S24 Ultra |
| ردمی نوت ۱۳ پرو پلاس | Redmi Note 13 Pro+ |
| گلکسی ای ۵۵ | Galaxy A55 |

### 2. Product Type

Cases and screen protectors are fundamentally different products. Never match across types.

| Product A | Product B | Match? |
|-----------|-----------|--------|
| Case for iPhone 15 | Glass for iPhone 15 | NO |
| Camera glass for S24 | Screen glass for S24 | NO |
| Back cover for S24 | Back glass for S24 | NO |
| Flip cover for S24 | Back cover for S24 | NO |

**Sub-type matching within cases:**
- Different case types (silicone vs leather vs bumper) for the same phone are **different products**
- قاب سیلیکونی != کیف کلاسوری even for the same phone
- However, generic "case" vs "silicone case" may refer to the same product - check images/description

**Sub-type matching within glass:**
- Tempered glass != Hydrogel (different material, different application)
- Privacy glass != Regular glass (different function)
- Camera glass != Screen glass (different location)
- Full cover != Standard (different coverage area, usually different product)
- Matte glass != Clear glass (different surface finish)

### 3. Glass Material / Technology

For screen protectors, the technology defines a different product.

| Material A | Material B | Same? | Reason |
|------------|------------|-------|--------|
| Tempered Glass | Tempered Glass | YES | Same material |
| Tempered Glass | Hydrogel | NO | Different material |
| Tempered Glass | Nano | NO | Different technology |
| Ceramic | Tempered Glass | NO | Different flexibility |
| Privacy | Regular | NO | Different function |
| Matte | Glossy | NO | Different surface |
| UV Glass | Regular Glass | NO | Different adhesion method |

### 4. Coverage Area (for glass)

| Area A | Area B | Same? |
|--------|--------|-------|
| Full Cover (تمام صفحه) | Standard | NO |
| Screen Glass | Camera Glass | NO |
| Front Glass | Back Glass | NO |
| Screen + Camera Set | Screen only | NO |

### 5. Case Material / Type

When specified, material creates different products.

| Type A | Type B | Same? |
|--------|--------|-------|
| Silicone (سیلیکونی) | Hard/Plastic (پلاستیکی) | NO |
| Leather (چرمی) | Silicone | NO |
| Flip Cover (کیف) | Back Cover (قاب) | NO |
| Clear Case (شفاف) | Matte Case (مات) | NO |
| MagSafe Case | Regular Case | NO |

---

## Soft Fields

### 1. Accessory Brand (usually soft)
- Generic case brands (Green, Nillkin, Spigen, etc.) are often interchangeable
- Brand matters less for accessories than for the phone itself
- **Exception:** Original/Official cases (Apple Silicone Case, Samsung Clear Cover) are premium and brand-specific
- اورجینال (Original), اصلی (Genuine), فابریک (Factory) indicate brand-specific products

### 2. Color
- Different colors of the same case = same product type
- مشکی (Black), آبی (Blue), قرمز (Red), شفاف (Clear), صورتی (Pink)

### 3. Brand of Glass
- Glass manufacturer brand (Green, Blueo, محافظ صفحه نشکن) is soft
- What matters is the material type and compatible device

### 4. Pack Count
- Some listings sell in packs (2-pack, 3-pack)
- The glass itself is the same product

### 5. Warranty
- Duration/provider can differ

---

## Test Cases

### Matches (should return YES)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 1 | گلس تمام صفحه آیفون ۱۵ پرو مکس | iPhone 15 Pro Max Full Cover Tempered Glass | MATCH | Same device, same type (full cover tempered) |
| 2 | قاب سیلیکونی شیائومی ردمی نوت ۱۳ پرو مشکی | Silicone Case for Redmi Note 13 Pro Black | MATCH | Same device, same case type |
| 3 | محافظ صفحه نمایش سامسونگ Galaxy S24 Ultra | Samsung Galaxy S24 Ultra Screen Protector Tempered Glass | MATCH | Same device, both screen tempered glass |
| 4 | کاور ژله‌ای شفاف اپل iPhone 16 Pro | Apple iPhone 16 Pro Clear Jelly Case | MATCH | Same device, same case type |
| 5 | محافظ لنز دوربین آیفون ۱۵ پرو | iPhone 15 Pro Camera Lens Protector | MATCH | Same device, same protection area |

### Rejections (should return NO)

| # | Source | Target | Result | Reason |
|---|--------|--------|--------|--------|
| 6 | قاب آیفون ۱۵ | قاب آیفون ۱۵ پرو | REJECT | Device: iPhone 15 vs iPhone 15 Pro |
| 7 | گلس آیفون ۱۵ پرو | قاب آیفون ۱۵ پرو | REJECT | Type: glass vs case |
| 8 | گلس پرایوسی آیفون ۱۶ | گلس معمولی آیفون ۱۶ | REJECT | Glass type: privacy vs regular |
| 9 | محافظ لنز دوربین Galaxy S24 | گلس صفحه Galaxy S24 | REJECT | Area: camera vs screen |
| 10 | گلس هیدروژل Galaxy S24 Ultra | گلس شیشه‌ای Galaxy S24 Ultra | REJECT | Material: hydrogel vs tempered |
| 11 | کاور سیلیکونی Redmi 13 | کاور سیلیکونی Redmi 13C | REJECT | Device: Redmi 13 vs 13C |
| 12 | کیف کلاسوری Galaxy A55 | قاب ژله‌ای Galaxy A55 | REJECT | Type: flip cover vs jelly case |
| 13 | گلس مات آیفون ۱۶ پرو | گلس شفاف آیفون ۱۶ پرو | REJECT | Surface: matte vs clear |
| 14 | قاب مگ‌سیف آیفون ۱۵ | قاب معمولی آیفون ۱۵ | REJECT | Type: MagSafe vs regular |
| 15 | گلس فول کاور آیفون ۱۶ | گلس دوربین آیفون ۱۶ | REJECT | Area: full screen vs camera |

---

## Product Lineup - Device Compatibility Reference

### iPhone Case/Glass Compatibility Groups

Each row is a separate compatibility group. Cases DO NOT cross groups.

| Device | Screen Size | Year | Notes |
|--------|------------|------|-------|
| iPhone 16 Pro Max | 6.9" | 2024 | New size |
| iPhone 16 Pro | 6.3" | 2024 | New size |
| iPhone 16 Plus | 6.7" | 2024 | |
| iPhone 16 | 6.1" | 2024 | |
| iPhone 15 Pro Max | 6.7" | 2023 | |
| iPhone 15 Pro | 6.1" | 2023 | Different from 15 (titanium frame, camera) |
| iPhone 15 Plus | 6.7" | 2023 | |
| iPhone 15 | 6.1" | 2023 | |
| iPhone 14 Pro Max | 6.7" | 2022 | |
| iPhone 14 Pro | 6.1" | 2022 | Dynamic Island |
| iPhone 14 Plus | 6.7" | 2022 | |
| iPhone 14 | 6.1" | 2022 | |
| iPhone SE 4 | 6.1" | 2025 | Different from iPhone 15 |

### Samsung Galaxy Compatibility Groups

| Device | Year | Notes |
|--------|------|-------|
| Galaxy S25 Ultra | 2025 | Different from S24 Ultra |
| Galaxy S25+ | 2025 | |
| Galaxy S25 | 2025 | |
| Galaxy S24 Ultra | 2024 | Different from S23 Ultra |
| Galaxy S24+ | 2024 | |
| Galaxy S24 | 2024 | |
| Galaxy A56 | 2025 | |
| Galaxy A55 | 2024 | |
| Galaxy A54 | 2023 | |
| Galaxy A36 | 2025 | |
| Galaxy A35 | 2024 | |
| Galaxy A16 | 2024 | |
| Galaxy A15 | 2023 | |

### Xiaomi / Redmi Compatibility Groups

| Device | Year | Notes |
|--------|------|-------|
| Xiaomi 15 Pro | 2025 | |
| Xiaomi 15 | 2025 | |
| Xiaomi 14T Pro | 2024 | Different from 14 Pro |
| Xiaomi 14T | 2024 | Different from 14 |
| Redmi Note 14 Pro+ 5G | 2025 | |
| Redmi Note 14 Pro 5G | 2025 | |
| Redmi Note 14 5G | 2025 | |
| Redmi Note 13 Pro+ 5G | 2024 | |
| Redmi Note 13 Pro 5G/4G | 2024 | 4G and 5G may have different dimensions |
| Redmi Note 13 | 2024 | |
| Redmi 14C | 2024 | |
| Redmi 13C | 2023 | Different from Redmi 13 |
| Redmi 13 | 2024 | |
| Poco X7 Pro | 2025 | |
| Poco X7 | 2025 | |
| Poco X6 Pro | 2024 | |

---

## GapGPT Prompt Template

```
You are a phone case and screen protector matching expert.

SOURCE PRODUCT: {source_title}
  Compatible Device: {source_device}
  Product Type: {source_product_type}
  Sub-type: {source_subtype}
  Material: {source_material}
  Coverage: {source_coverage}
  Accessory Brand: {source_brand}
  Color: {source_color}

TARGET PRODUCT: {target_title}
  Compatible Device: {target_device}
  Product Type: {target_product_type}
  Sub-type: {target_subtype}
  Material: {target_material}
  Coverage: {target_coverage}
  Accessory Brand: {target_brand}
  Color: {target_color}

HARD REJECT RULES (any mismatch = reject):
1. Compatible Device must match EXACTLY (iPhone 15 != iPhone 15 Pro, Redmi 13 != 13C)
2. Product Type must match (case != glass, screen glass != camera glass)
3. For glass: Material must match (tempered != hydrogel != ceramic != nano)
4. For glass: Privacy vs Regular = DIFFERENT product
5. For glass: Matte vs Clear = DIFFERENT product
6. For glass: Full Cover vs Standard = DIFFERENT product
7. For cases: Case type must match (silicone != leather, back cover != flip cover)
8. MagSafe case != Regular case

SOFT FIELDS (can differ): Accessory brand, Color, Pack count, Warranty

CRITICAL: The compatible PHONE MODEL is the most important field. Always verify it first.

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
| `(iPhone\|آیفون)\s*(\d+)\s*(Pro)?\s*(Max\|Plus)?` | Apple Device | "آیفون ۱۵ پرو مکس" | iPhone 15 Pro Max |
| `(Galaxy\|گلکسی)\s*(S\|A\|Z)\s*(\d+)\s*(Ultra\|\+\|Plus\|FE)?` | Samsung Device | "گلکسی اس ۲۴ اولترا" | Galaxy S24 Ultra |
| `(Redmi\|ردمی)\s*(Note)?\s*(\d+)\s*(C)?\s*(Pro)?\s*(\+\|Plus)?` | Redmi Device | "ردمی نوت ۱۳ پرو پلاس" | Redmi Note 13 Pro+ |
| `(گلس\|محافظ صفحه)` | Screen Glass | "گلس آیفون" | Screen Protector |
| `(قاب\|کاور\|کیس)` | Case | "قاب آیفون" | Case |
| `(کیف\|فلیپ)` | Flip Cover | "کیف کلاسوری" | Flip Cover |
| `(محافظ لنز\|گلس دوربین)` | Camera Glass | "محافظ لنز دوربین" | Camera Protector |
| `(پرایوسی\|حریم خصوصی)` | Privacy Glass | "گلس پرایوسی" | Privacy type |
| `(هیدروژل\|هیدروژلی)` | Hydrogel | "محافظ هیدروژلی" | Hydrogel type |
| `(سرامیک\|سرامیکی)` | Ceramic | "گلس سرامیکی" | Ceramic type |
| `(مات\|ضد انعکاس)` | Matte | "گلس مات" | Matte type |
| `(تمام صفحه\|فول کاور\|فول)` | Full Cover | "گلس تمام صفحه" | Full cover |
| `(سیلیکون\|سیلیکونی)` | Silicone | "قاب سیلیکونی" | Silicone case |
| `(چرم\|چرمی)` | Leather | "کاور چرمی" | Leather case |
| `(ضد ضربه\|آرمور\|مقاوم)` | Rugged | "قاب ضد ضربه" | Rugged case |
| `(مگ‌سیف\|مگسیف\|MagSafe)` | MagSafe | "قاب مگ‌سیف" | MagSafe case |
| `(نانو)` | Nano | "نانو گلس" | Nano type |
| `(یووی\|UV)` | UV Glass | "گلس UV" | UV type |

---

## Common Aliases

| Term 1 | Term 2 | Same? |
|--------|--------|-------|
| گلس | محافظ صفحه نمایش شیشه‌ای | YES |
| قاب | کاور / کیس | YES |
| کیف | فلیپ کاور / کیف کلاسوری | YES |
| تمام صفحه | Full Cover / فول کاور | YES |
| پرایوسی | Privacy / حریم خصوصی | YES |
| هیدروژل | Hydrogel / محافظ هیدروژلی | YES |
| سرامیکی | Ceramic | YES |
| مات | Matte / Anti-glare / ضد انعکاس | YES |
| ضد ضربه | Armor / Rugged / Shockproof | YES |
| شفاف | Clear / Transparent | YES |
| ژله‌ای | Jelly / TPU | YES |
| سیلیکونی | Silicone / Silicon | YES |
| نشکن | Unbreakable / شکست‌ناپذیر | YES (marketing term) |
| فابریک | Original / Factory / اورجینال | YES |
| محافظ لنز | Camera Glass / گلس دوربین | YES |
| تایپ سی | USB-C | YES (for cases with port cutout) |
| آیفون | iPhone | YES |
| گلکسی | Galaxy | YES |
| ردمی | Redmi | YES |

---

## Edge Cases and Gotchas

### 1. Multi-device listings
Some listings cover multiple devices: "قاب آیفون 15/14" (Case for iPhone 15/14).
Only match if both source and target list the **same set** of compatible devices.

### 2. "فول کاور" ambiguity
"فول کاور" can mean:
- Full-coverage screen glass (edge-to-edge)
- A case that covers front and back
Context determines meaning. Check product type first.

### 3. Original vs Third-party
"کاور اصلی اپل" (Original Apple Case) != "کاور سیلیکونی آیفون" (generic silicone case).
When "اصلی" or "اورجینال" is specified, the accessory brand becomes a hard reject field.

### 4. Network version affecting dimensions
Redmi Note 13 Pro 4G and Redmi Note 13 Pro 5G **may** have different dimensions.
Cases might not be cross-compatible. Treat as separate devices unless explicitly stated compatible.

### 5. "Plus" vs "Pro Plus"
- Galaxy S24+ means Galaxy S24 Plus
- Redmi Note 13 Pro+ means Redmi Note 13 Pro Plus
- These are different from the base model AND from each other

### 6. Year model ambiguity
"Galaxy A15 2024" vs "Galaxy A15 2023" could indicate different hardware revisions.
Always check if the year creates a different compatibility group.
