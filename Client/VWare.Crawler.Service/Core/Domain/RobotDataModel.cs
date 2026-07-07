using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    public sealed class RobotDataModel
    {
        public RobotDataModel(RobotDataModelSchema schema, IReadOnlyList<RobotDataModelRow> rows)
        {
            Schema = schema;
            Rows = rows;
            EligibleRows = rows.Where(row => row.IsEligible).ToList();
        }

        public RobotDataModelSchema Schema { get; }

        public IReadOnlyList<RobotDataModelRow> Rows { get; }

        public IReadOnlyList<RobotDataModelRow> EligibleRows { get; }
    }

    public sealed class RobotDataModelRow
    {
        private readonly IReadOnlyList<string?> _values;

        public RobotDataModelRow(RobotDataModelSchema schema, IReadOnlyList<string?> values, int rowNumber)
        {
            Schema = schema;
            _values = values;
            RowNumber = rowNumber;
        }

        public RobotDataModelSchema Schema { get; }

        public int RowNumber { get; }

        public string? SnappShopStatus => GetValue(Schema.SnappShopStatusColumn);

        public string? TapsiShopStatus => GetValue(Schema.TapsiShopStatusColumn);

        public string? SnappShopId => GetValue(Schema.SnappShopIdColumn);

        public string? SnappShopLink => GetValue(Schema.SnappShopLinkColumn);

        public string? SnappShopColor => GetValue(Schema.SnappShopColorColumn);

        public string? SnappShopGuarantee => GetValue(Schema.SnappShopGuaranteeColumn);

        public string? SnappShopName => GetValue(Schema.SnappShopNameColumn);

        public string? TapsiShopHsin => GetValue(Schema.TapsiShopHsinColumn);

        public string? TapsiShopId => GetValue(Schema.TapsiShopIdColumn);

        public string? TapsiShopSku => GetValue(Schema.TapsiShopSkuColumn);

        public string? PurchasedPrice => GetValue(Schema.PurchasedPriceColumn);

        public string? OfflineInput1 => GetValue(Schema.OfflineInput1Column);

        public string? OfflineInput2 => GetValue(Schema.OfflineInput2Column);

        public string? ChargerPrice => GetValue(Schema.ChargerPriceColumn);

        public bool IsEligible =>
            Schema.IsEligibleStatus(SnappShopStatus) ||
            Schema.IsEligibleStatus(TapsiShopStatus);

        public string? GetSupplierLink(SupplierColumnDefinition supplier)
        {
            return GetValue(supplier.LinkColumn);
        }

        public string? GetSupplierColor(SupplierColumnDefinition supplier)
        {
            return GetValue(supplier.ColorColumn);
        }

        public string? GetSupplierPartNumber(SupplierColumnDefinition supplier)
        {
            return GetValue(supplier.PartNumberColumn);
        }

        public string? GetValue(RobotSheetColumn? column)
        {
            if (column == null)
            {
                return null;
            }

            if (column.Index < 0 || column.Index >= _values.Count)
            {
                return null;
            }

            return _values[column.Index];
        }
    }

    public sealed record RobotSheetColumn(int Index, string Header, string NormalizedHeader);

    public enum SupplierFieldType
    {
        Unknown,
        Status,
        Link,
        Color,
        Name,
        Warranty,
        PartNumber,
        Id,
        Sku,
        Hsin,
        Price
    }

    public sealed class SupplierColumnDefinition
    {
        public SupplierColumnDefinition(
            string supplierName,
            string supplierKey,
            Shop? shop,
            RobotSheetColumn linkColumn,
            RobotSheetColumn? colorColumn,
            RobotSheetColumn? statusColumn,
            RobotSheetColumn? partNumberColumn)
        {
            SupplierName = supplierName;
            SupplierKey = supplierKey;
            Shop = shop;
            LinkColumn = linkColumn;
            ColorColumn = colorColumn;
            StatusColumn = statusColumn;
            PartNumberColumn = partNumberColumn;
        }

        public string SupplierName { get; }

        public string SupplierKey { get; }

        public Shop? Shop { get; }

        public RobotSheetColumn LinkColumn { get; }

        public RobotSheetColumn? ColorColumn { get; }

        public RobotSheetColumn? StatusColumn { get; }

        public RobotSheetColumn? PartNumberColumn { get; }
    }

    public sealed class RobotDataModelSchema
    {
        private readonly HashSet<string> _eligibleStatusTokens =
            new HashSet<string>(new[] { "ok" }, System.StringComparer.OrdinalIgnoreCase);

        public RobotDataModelSchema(
            IReadOnlyList<RobotSheetColumn> columns,
            RobotSheetColumn? snappShopStatusColumn,
            RobotSheetColumn? tapsiShopStatusColumn,
            RobotSheetColumn? snappShopIdColumn,
            RobotSheetColumn? snappShopLinkColumn,
            RobotSheetColumn? snappShopColorColumn,
            RobotSheetColumn? snappShopGuaranteeColumn,
            RobotSheetColumn? snappShopNameColumn,
            RobotSheetColumn? tapsiShopHsinColumn,
            RobotSheetColumn? tapsiShopIdColumn,
            RobotSheetColumn? tapsiShopSkuColumn,
            RobotSheetColumn? purchasedPriceColumn,
            RobotSheetColumn? offlineInput1Column,
            RobotSheetColumn? offlineInput2Column,
            RobotSheetColumn? chargerPriceColumn,
            IReadOnlyList<SupplierColumnDefinition> supplierColumns)
        {
            var columnList = columns.ToList();
            var supplierList = supplierColumns.ToList();

            Columns = new ReadOnlyCollection<RobotSheetColumn>(columnList);
            SupplierColumns = new ReadOnlyCollection<SupplierColumnDefinition>(supplierList);
            SuppliersByShop = supplierList
                .Where(s => s.Shop.HasValue)
                .ToDictionary(s => s.Shop!.Value, s => s, EqualityComparer<Shop>.Default);

            SnappShopStatusColumn = snappShopStatusColumn;
            TapsiShopStatusColumn = tapsiShopStatusColumn;
            SnappShopIdColumn = snappShopIdColumn;
            SnappShopLinkColumn = snappShopLinkColumn;
            SnappShopColorColumn = snappShopColorColumn;
            SnappShopGuaranteeColumn = snappShopGuaranteeColumn;
            SnappShopNameColumn = snappShopNameColumn;
            TapsiShopHsinColumn = tapsiShopHsinColumn;
            TapsiShopIdColumn = tapsiShopIdColumn;
            TapsiShopSkuColumn = tapsiShopSkuColumn;
            PurchasedPriceColumn = purchasedPriceColumn;
            OfflineInput1Column = offlineInput1Column;
            OfflineInput2Column = offlineInput2Column;
            ChargerPriceColumn = chargerPriceColumn;
        }

        public IReadOnlyList<RobotSheetColumn> Columns { get; }

        public IReadOnlyList<SupplierColumnDefinition> SupplierColumns { get; }

        public IReadOnlyDictionary<Shop, SupplierColumnDefinition> SuppliersByShop { get; }

        public RobotSheetColumn? SnappShopStatusColumn { get; }

        public RobotSheetColumn? TapsiShopStatusColumn { get; }

        public RobotSheetColumn? SnappShopIdColumn { get; }

        public RobotSheetColumn? SnappShopLinkColumn { get; }

        public RobotSheetColumn? SnappShopColorColumn { get; }

        public RobotSheetColumn? SnappShopGuaranteeColumn { get; }

        public RobotSheetColumn? SnappShopNameColumn { get; }

        public RobotSheetColumn? TapsiShopHsinColumn { get; }

        public RobotSheetColumn? TapsiShopIdColumn { get; }

        public RobotSheetColumn? TapsiShopSkuColumn { get; }

        public RobotSheetColumn? PurchasedPriceColumn { get; }

        public RobotSheetColumn? OfflineInput1Column { get; }

        public RobotSheetColumn? OfflineInput2Column { get; }

        public RobotSheetColumn? ChargerPriceColumn { get; }

        public bool TryGetSupplier(Shop shop, out SupplierColumnDefinition? definition)
        {
            return SuppliersByShop.TryGetValue(shop, out definition);
        }

        public bool IsEligibleStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return false;
            }

            return _eligibleStatusTokens.Contains(status.Trim());
        }
    }
}
