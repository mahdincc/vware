# VWare E-Commerce Platform Research Report
## Building a Shopify-Like Multi-Tenant Platform

**Date:** March 2026
**Project:** VWare → Multi-Tenant E-Commerce SaaS Platform
**Author:** Claude Code Analysis

---

## Executive Summary

VWare is a sophisticated e-commerce automation platform with strong foundations for multi-marketplace operations. This document outlines the comprehensive research and architecture plan for transforming VWare from a single-vendor tool into a full-featured, Shopify-like multi-tenant SaaS platform.

### Key Findings

- **VWare Strengths:** Robust product/variant system, dynamic pricing engine, multi-marketplace integration (26+ sources), real-time inventory sync, seller dashboard
- **Critical Gaps:** Order management, payment processing, customer entities, storefront UI, true multi-tenancy
- **Unique Differentiators:** Competitive intelligence, AI-powered pricing, Iranian marketplace integrations

---

## Table of Contents

1. [Current VWare Architecture](#1-current-vware-architecture)
2. [Multi-Tenancy Design](#2-multi-tenancy-design)
3. [Core Entities to Build](#3-core-entities-to-build)
4. [Platform Feature Modules](#4-platform-feature-modules)
5. [VWare's Unique Strengths](#5-vwares-unique-strengths)
6. [Technical Implementation Plan](#6-technical-implementation-plan)
7. [Technology Stack](#7-technology-stack)
8. [Competitive Analysis](#8-competitive-analysis)

---

## 1. Current VWare Architecture

### 1.1 Technology Stack

| Layer | Technology |
|-------|------------|
| **Runtime** | .NET 9 / C# 13 |
| **Backend** | ASP.NET Core Minimal APIs + MVC |
| **Database** | SQL Server + Entity Framework Core 9 |
| **Real-time** | SignalR |
| **Web Scraping** | HtmlAgilityPack, Selenium |
| **AI** | Anthropic Claude SDK |
| **Logging** | Serilog |
| **Excel** | EPPlus |
| **Sheets** | Google Sheets API |

### 1.2 Project Structure

```
VWare/
├── Framework/
│   ├── GiliX/              # Core framework
│   ├── GiliX.Common/       # Shared utilities
│   ├── GiliX.Logging/      # Logging infrastructure
│   └── GiliX.Mediator/     # Mediator pattern
│
├── Domains/
│   ├── Domains/            # Entity models
│   └── Persistence/        # EF Core + Migrations
│
├── Services/
│   ├── Calculator/         # Dynamic pricing engine
│   ├── Crawler/            # Multi-marketplace scraper
│   └── SnappShopAdmin/     # Marketplace integration
│
├── Client/
│   ├── VWare.SnappShop.Service/    # REST API (port 1360)
│   ├── VWare.Calculator.Service/   # Worker service
│   └── VWare.Crawler.Service/      # Crawler worker
│
├── VWare.Dashboard/        # Razor-based admin dashboard
├── Shared/                 # Diagnostics & utilities
└── Tests/                  # Unit & integration tests
```

### 1.3 Existing E-Commerce Components

#### Already Built ✅
- **Product Catalog:** VWareProduct with variants, multi-language support
- **Inventory Tracking:** Real-time stock sync from 26+ suppliers
- **Dynamic Pricing:** Category-aware, competitor-based pricing engine
- **Marketplace Integration:** SnappShop, TapsiShop, Digikala
- **Seller Dashboard:** KPI-rich metrics, real-time SignalR updates
- **User Authentication:** Password hashing, JWT tokens, OTP

#### Missing ❌
- Order management system
- Payment gateway integration
- Customer/buyer entities
- Customer-facing storefront
- Shopping cart
- Checkout flow
- Multi-tenant isolation

### 1.4 Current Data Model

```
VWareProduct
├── VendorKey, Title, TitleEn, Brand, CategoryKey
├── IsActive, InsertDateTime, UpdatedAtUtc
└── Variants (1:N → VWareProductVariant)
    ├── VariantKey, ColorKey, ColorDisplay
    ├── CurrentBestPrice, CurrentBestSupplier
    ├── WarrantyMonths, PriceUpdatedAtUtc
    ├── SupplierOffers (1:N)
    ├── MarketplaceListingVariantMaps (1:N)
    └── Aliases (1:N)

MarketplaceListing
├── VendorKey, Marketplace (enum)
├── ExternalId, Sku, CurrentPrice, Stock
├── IsBuyBox, IsActive, LastSyncedAtUtc
└── PriceDecisions (1:N → ListingPriceDecision)

SupplierOffer
├── VendorKey, VWareProductVariantId
├── Shop (enum), Seller, Link
├── Price, PriceWithDiscount, Stock
└── Status, LastCrawledAtUtc
```

---

## 2. Multi-Tenancy Design

### 2.1 Recommended Architecture: Hybrid Database Strategy

```
┌─────────────────────────────────────────────────────────────┐
│                    Shared Database (Core)                    │
│  ┌─────────┐ ┌─────────┐ ┌─────────┐ ┌─────────────────┐   │
│  │ Tenants │ │  Users  │ │  Plans  │ │ SystemSettings  │   │
│  └─────────┘ └─────────┘ └─────────┘ └─────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                              │
        ┌─────────────────────┼─────────────────────┐
        ▼                     ▼                     ▼
┌───────────────┐    ┌───────────────┐    ┌───────────────┐
│  Tenant DB 1  │    │  Tenant DB 2  │    │  Shared Pool  │
│  (Enterprise) │    │  (Enterprise) │    │ (Basic Plans) │
│  ─────────────│    │  ─────────────│    │  ─────────────│
│  Products     │    │  Products     │    │  TenantId col │
│  Orders       │    │  Orders       │    │  on all rows  │
│  Customers    │    │  Customers    │    │               │
└───────────────┘    └───────────────┘    └───────────────┘
```

### 2.2 Tenant Resolution Strategy

1. **Subdomain:** `store-name.platform.com`
2. **Custom Domain:** `www.merchant-store.com`
3. **API Header:** `X-Tenant-Id`
4. **JWT Claim:** `tenant_id`

### 2.3 Data Isolation

- **EF Core Global Query Filters** for automatic tenant filtering
- **Row-Level Security (RLS)** at database level for enterprise tenants
- **Separate databases** for high-volume tenants
- **Audit trail** with CreatedBy, ModifiedBy, TenantId

---

## 3. Core Entities to Build

### 3.1 Tenant (Store) Entity

```csharp
public class Tenant : Entity
{
    public string StoreName { get; set; }           // "My Electronics Store"
    public string Subdomain { get; set; }           // "my-electronics"
    public string? CustomDomain { get; set; }       // "www.mystore.com"
    public Guid OwnerUserId { get; set; }
    public TenantPlan Plan { get; set; }            // Free, Basic, Pro, Enterprise
    public TenantStatus Status { get; set; }        // Active, Trial, Suspended
    public DateTime TrialEndsAt { get; set; }
    public string Currency { get; set; }            // "IRR", "USD"
    public string Timezone { get; set; }
    public ThemeSettings Theme { get; set; }
    public StoreSettings Settings { get; set; }
}
```

### 3.2 Order System

```csharp
public class Order : Entity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public string OrderNumber { get; set; }         // "ORD-2026-00001"
    public Guid CustomerId { get; set; }
    public OrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public FulfillmentStatus FulfillmentStatus { get; set; }
    public ShippingAddress ShippingAddress { get; set; }
    public BillingAddress BillingAddress { get; set; }
    public ICollection<OrderLine> Lines { get; set; }
    public ICollection<OrderEvent> Events { get; set; }
}

public class OrderLine : Entity
{
    public Guid OrderId { get; set; }
    public Guid ProductVariantId { get; set; }
    public string ProductTitle { get; set; }        // Snapshot
    public string VariantTitle { get; set; }        // Snapshot
    public string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal LineTotal { get; set; }
}
```

### 3.3 Customer Entity

```csharp
public class Customer : Entity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public bool AcceptsMarketing { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalSpent { get; set; }
    public ICollection<CustomerAddress> Addresses { get; set; }
    public ICollection<Order> Orders { get; set; }
}
```

### 3.4 Shopping Cart

```csharp
public class Cart : Entity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid? CustomerId { get; set; }           // Null for guest
    public string SessionId { get; set; }           // For guest carts
    public decimal Subtotal { get; set; }
    public DateTime ExpiresAt { get; set; }
    public ICollection<CartItem> Items { get; set; }
}

public class CartItem : Entity
{
    public Guid CartId { get; set; }
    public Guid ProductVariantId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
```

### 3.5 Payment Transaction

```csharp
public class PaymentTransaction : Entity, ITenantScoped
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public PaymentGateway Gateway { get; set; }     // ZarinPal, IDPay, Stripe
    public string GatewayTransactionId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; }
    public PaymentStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ProcessedAt { get; set; }
}
```

---

## 4. Platform Feature Modules

### 4.1 Storefront Engine

```
Storefront/
├── Themes/
│   ├── ThemeEngine.cs           # Liquid/Razor rendering
│   ├── ThemeAssetManager.cs     # CSS, JS, images
│   └── SectionBuilder.cs        # Drag-drop sections
├── Pages/
│   ├── HomePage
│   ├── ProductPage
│   ├── CollectionPage
│   ├── CartPage
│   └── CheckoutPage
└── Components/
    ├── ProductCard
    ├── CartDrawer
    └── SearchBar
```

### 4.2 Payment Gateway Abstraction

```csharp
public interface IPaymentGateway
{
    Task<PaymentResult> InitiatePayment(PaymentRequest request);
    Task<PaymentResult> VerifyPayment(string transactionId);
    Task<RefundResult> RefundPayment(string transactionId, decimal amount);
}

// Iranian Gateways
public class ZarinPalGateway : IPaymentGateway { }
public class IDPayGateway : IPaymentGateway { }
public class NextPayGateway : IPaymentGateway { }

// International
public class StripeGateway : IPaymentGateway { }
public class PayPalGateway : IPaymentGateway { }
```

### 4.3 Order Lifecycle

```
┌──────────┐    ┌──────────┐    ┌──────────┐    ┌───────────┐
│  Pending │───▶│  Paid    │───▶│ Fulfilled│───▶│ Delivered │
└──────────┘    └──────────┘    └──────────┘    └───────────┘
      │              │               │
      ▼              ▼               ▼
 ┌─────────┐   ┌──────────┐   ┌───────────┐
 │Cancelled│   │ Refunded │   │ Returned  │
 └─────────┘   └──────────┘   └───────────┘
```

---

## 5. VWare's Unique Strengths

### 5.1 Competitive Intelligence Module

VWare's crawler provides a unique premium feature:

- Real-time competitor price monitoring (26+ sources)
- Buy-box optimization recommendations
- Price history analytics
- Stock level alerts from competitors
- Market trend analysis

### 5.2 Integrated Marketplaces

| Marketplace | Integration Level |
|-------------|-------------------|
| SnappShop | Full (API + Admin) |
| TapsiShop | Full (API + Admin) |
| Digikala | Crawling |
| Mobile140 | API |
| Lipak | Selenium |
| TechnoLife | HTML Parsing |
| 20+ Others | Various methods |

### 5.3 Dynamic Pricing Engine

Transform Calculator service into per-tenant engine:

- Competitor analysis
- Margin calculation with min/max bounds
- Buy-box optimization
- Category-specific rules
- AI-powered recommendations

---

## 6. Technical Implementation Plan

### Phase 1: Multi-Tenancy Foundation
- Add Tenant entity and ITenantScoped interface
- Implement EF Core global query filters
- Add tenant resolution middleware
- Modify existing entities with TenantId
- Implement tenant-aware DbContext

### Phase 2: Customer Commerce
- Create Customer, CustomerAddress entities
- Create Order, OrderLine, OrderEvent entities
- Create Cart, CartItem entities
- Implement order lifecycle state machine
- Add inventory reservation system

### Phase 3: Payment & Checkout
- Design payment gateway abstraction
- Integrate ZarinPal, IDPay (Iranian market)
- Implement checkout flow
- Add refund handling
- Create payment webhooks

### Phase 4: Storefront Engine
- Design theme system (Liquid-like templates)
- Create default themes
- Implement product pages, collections
- Build cart and checkout UI
- Add search and filtering

### Phase 5: Merchant Admin
- Extend VWare.Dashboard for multi-tenant
- Add product management UI
- Add order management UI
- Add customer management
- Implement analytics dashboard

### Phase 6: Platform Features
- Subscription/billing for tenants
- App/plugin marketplace
- API for third-party integrations
- Webhook system
- Email/SMS notifications

---

## 7. Technology Stack

### Recommended Additions

| Feature | Technology | Reason |
|---------|------------|--------|
| **Storefront** | Blazor WASM or React | Modern, fast UX |
| **Theming** | Fluid (Liquid for .NET) | Shopify-compatible |
| **Search** | Meilisearch | Fast product search |
| **Caching** | Redis | Session, cart, pricing |
| **Queue** | RabbitMQ | Order processing |
| **Files** | MinIO/Azure Blob | Product images |
| **Identity** | Duende IdentityServer | Multi-tenant auth |
| **Payments** | Custom abstraction | Iranian + international |

---

## 8. Competitive Analysis

### VWare vs. Generic Platforms

| Feature | Generic Platform | VWare-Based |
|---------|------------------|-------------|
| **Price Monitoring** | ❌ Manual | ✅ Auto 26+ sources |
| **Dynamic Pricing** | ❌ Basic | ✅ AI-powered |
| **Buy-Box Optimization** | ❌ None | ✅ Real-time |
| **Iranian Marketplaces** | ❌ Limited | ✅ Full integration |
| **Supplier Integration** | ❌ Manual | ✅ Automated |
| **Price History** | ❌ None | ✅ Full audit |

---

## Conclusion

VWare provides an excellent foundation for building a Shopify-like platform, with unique differentiators in competitive intelligence, dynamic pricing, and Iranian marketplace integration. The main work involves adding multi-tenancy infrastructure, order management, payment processing, and a customer-facing storefront.

The resulting platform would offer capabilities that no generic e-commerce platform currently provides, making it a strong competitor in the Iranian market and potentially beyond.

---

*Document generated by Claude Code Analysis - March 2026*
