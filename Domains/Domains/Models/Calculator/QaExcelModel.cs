using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.Models.Calculator
{
    public class QaExcelModel
    {
        #region SnappShop
        public string SnappShopID { get; set; }
        public string SnappShopLink { get; set; }
        public string SnappShopName { get; set; }
        public string SnappShopColor { get; set; }
        public long SnappShopExpressPrice { get; set; }
        public long SnappShopNormalPrice { get; set; }
        public long SnappShopExNlPrice { get; set; }
        #endregion

        #region Mobile140
        public string Mobile140Link { get; set; }
        public long Mobile140Price { get; set; }
        #endregion

        #region GooshiShop
        public string GooshiShopLink { get; set; }
        public long GooshiShopPrice { get; set; }
        #endregion

        #region Mobile140
        public string LipakLink { get; set; }
        public long LipakPrice { get; set; }
        #endregion

        #region Best Purchase
        public string BestPurchaseLink { get; set; }
        public long BestPurchasePrice { get; set; }
        #endregion

        #region Viravin
        public long ViravinExpressPrice { get; set; }
        public long ViravinExpressMinPrice { get; set; }
        public decimal ViravinExpressBenefit { get; set; }
        

        public long ViravinNormalPrice { get; set; }
        public long ViravinNormalMinPrice { get; set; }
        public decimal ViravinNormalBenefit { get; set; }
        


        public long ViravinExNlPrice { get; set; }
        public long ViravinExNlMinPrice { get; set; }
        public decimal ViravinExNlBenefit { get; set; }
        #endregion
    }
}
