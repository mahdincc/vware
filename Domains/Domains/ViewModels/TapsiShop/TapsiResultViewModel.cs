using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.ViewModels.TapsiShop
{
    public class TapsiResultViewModel
    {
        public DataResult Data { get; set; }
        public bool Success { get; set; }
        public List<string> Messages { get; set; }
    }

    public class DataResult
    {
        public bool Status { get; set; }
        public List<ItemResult> Data { get; set; }
    }

    public class ItemResult
    {
        public string Id { get; set; }
        public string Sku { get; set; }
        public bool Status { get; set; }
        public List<object> Messages { get; set; }
        public decimal? CurrentOriginalPrice { get; set; }
        public decimal? CurrentFinalPrice { get; set; }
        public int CurrentOnHandQuantity { get; set; }
        public object ReferenceCode { get; set; }
    }

}
