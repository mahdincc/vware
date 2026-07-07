using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.ViewModels.TapsiShop
{
    public class TapsiGetProductViewModel
    {
        public Data Data { get; set; }
        public bool Success { get; set; }
        public List<string> Messages { get; set; }
    }

    public class Data
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public List<Item> Items { get; set; }
    }

    public class Item
    {
        public string Id { get; set; }
        public string Hsin { get; set; }
        public string Sku { get; set; }
        public decimal OriginalPrice { get; set; }
        public decimal FinalPrice { get; set; }
        public int MinimalPerOrder { get; set; }
        [AllowNull]
        public int? MaximalPerOrder { get; set; }
        public int OnHandQuantity { get; set; }
        public int AvailableQuantity { get; set; }
    }
}
