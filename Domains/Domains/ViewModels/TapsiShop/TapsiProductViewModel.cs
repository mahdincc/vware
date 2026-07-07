using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.ViewModels.TapsiShop
{
    public class TapsiProductViewModel
    {
        public List<product> products { get; set; }
    }

    public class product
    {
        public string id { get; set; }
        public int stock { get; set; }
        public long price { get; set; }
        public long specialprice { get; set; }
        public string? referenceCode { get; set; }
    }
}
