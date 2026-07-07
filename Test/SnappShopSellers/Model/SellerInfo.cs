using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SnappShopSellers.Model
{
    public class SellerInfo
    {
        public string Id { get; set; }
        public string Link { get; set; }
        public string Name { get; set; }
        public int Rating { get; set; }
        public string Performance { get; set; }
        public int ProductsCount { get; set; }
        public string Categories { get; set; }
    }
}
