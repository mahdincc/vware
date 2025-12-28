# VWare Platform Overview

## Omnichannel Pricing, Crawling & Automation System

**Status:** Source of Truth
**Audience:** Engineering · Product · QA · Automation Agents

---

## 1. Purpose & Non-Negotiable Principles

VWare is an **automation-first omnichannel pricing platform** designed to:

1. Convert **raw supplier data** into **explainable selling prices**
2. Enforce **minimum profit, commission, and delivery constraints**
3. Compete for **BuyBox positions** without violating margin rules
4. Remain **auditable, reproducible, and agent-safe**

### Core Principles

- No silent pricing logic
- No magic numbers
- No price update without trace
- Every decision must be explainable via DB or Google Sheets

---

## 2. Source of Truth: Google Sheets

### 2.1 Robot – Data Model Sheet (RDM)

**Role:** Canonical definition of product variants and crawl targets.

Each row represents **one real sellable variant**.

#### Column Groups

- **SnapShop**
  - Link
  - SnapShopID
  - Color
  - Brand
- **TapsiShop**
  - TapsiShopID
  - HSIN
  - SKU
- **Suppliers**
  - For each supplier:
    - Link
    - Color
- **Variant Metadata**
  - Warranty
  - PartNumber
  - Region (Global, CN, VN, ZAA, CHA, …)

#### Rules

- Color must be normalized
- PartNumber has priority over color match
- A row is valid only if at least one marketplace target exists

---

### 2.2 SnapShop Data Model Sheet (Pricing Control)

**Role:** Business-level pricing constraints & PUA (Price Understanding Audit).

Each row corresponds to **one SnapShop product variant**.

#### Mandatory Columns

- Category
- CommissionPercent
- FixedCost
- MinimumMarginPercent
- PricingMethod (BuyBox / MaxMargin / ManualLock)
- Notes (human explanation)

This sheet is **read by Calculator and written by QA flows**.

---

## 3. Crawler Service

### 3.1 Responsibilities

- Read all supplier links from RDM
- Normalize:
  - Color
  - Warranty
  - VariantKey
- Crawl price & availability
- Persist results
- Emit QA artifacts

### 3.2 Payment & Eligibility Logic

A row is **eligible** if:

- `SnapShopEStatus == OK` OR
- `TapsiShopEStatus == OK`

If eligible:

- All supplier links in that row are marked **Paid**

---

### 3.3 Mandatory QA Outputs (Crawler)

| QA Artifact          | Location              |
| -------------------- | --------------------- |
| Raw HTML / JSON      | DB (`CrawlerPages`)   |
| Normalized VariantKey| `Crawlers_QA` Sheet   |
| Match Strategy Used  | Sheet + DB            |
| Crawl Timestamp      | Sheet                 |

---

## 4. Calculator Service (Pricing Brain)

### 4.1 Activation Rule

Calculator runs **only** when:

- All links in a row are paid
- Supplier prices exist in DB

---

### 4.2 Canonical Pricing Formula

```
FinalPrice = (PurchasePrice × (1 + MarkupPercent) + FixedCost) / (1 - CommissionPercent)
```

#### Rules

- Markup is relative to purchase price
- Commission is relative to final price
- Result must satisfy:
  - `FinalMargin >= MinimumMarginPercent`

---

### 4.3 Supplier Selection Logic

Order of preference:

1. Exact PartNumber match
2. Exact Color + Warranty
3. Color only
4. Lowest price fallback (logged)

---

### 4.4 BuyBox & Delivery Strategy

Calculator evaluates prices per delivery type:

| Delivery Type | Strategy                          |
| ------------- | --------------------------------- |
| Economy       | Lowest price to win BuyBox        |
| Regular       | Maximize margin within BuyBox     |
| Express       | Highest acceptable price          |

If BuyBox cannot be won **without margin violation**, update is skipped.

---

### 4.5 Mandatory QA Outputs (Calculator)

| QA                      | Output                    |
| ----------------------- | ------------------------- |
| Selected Supplier       | DB (`PurchasePriceSnapshot`) |
| Margin Check Result     | Sheet                     |
| BuyBox Decision Trace   | DB JSON                   |
| Competitor Snapshot     | `SnappShopOfferSnapshot`  |

---

## 5. Marketplace Update (SnapShop)

### 5.1 Integration Rules

- Calculator calls SnapShop API directly
- Stock is currently **fixed (default = 2)** via config
- Every API request must be logged

### 5.2 Required Logs

- Request payload
- Response payload
- Retry count
- Drift detection (DB vs Marketplace)

---

## 6. Scheduling Model

| Service            | Interval                    |
| ------------------ | --------------------------- |
| Crawler            | ~20 minutes                 |
| Calculator         | ~5 minutes                  |
| Marketplace Update | Triggered by Calculator     |

---

## 7. Deprecated Components

### Weaver Snapshot Service

- Deprecated
- Logic fully absorbed into Calculator
- May be used only for manual recovery

---

## 8. Agent / Codex CLI Contract

Any automation tool **must**:

1. Load this document
2. Identify impacted sections
3. Preserve:
   - Pricing formula
   - QA outputs
   - Business constraints

### Forbidden Changes

- Pricing logic outside Calculator
- Removing QA writes
- Silent overrides

### Required Task Footer

```
PRD Compliance: YES
Sections Affected: [...]
QA Impacted: YES / NO
```

---

## 9. System Goal (One Sentence)

> VWare ensures that **every price placed on a marketplace is profitable, explainable, auditable, and intentional**.
