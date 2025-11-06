using Domains.Enums;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Domain.Models
{
    public class LogInformation
    {
        public DateTime StartDateTime { get; set; }
        public DateTime EndDateTime { get; set; }
        public string Link { get; set; }
        public string ProductName { get; set; }
        public string ProductColor { get; set; }
        public Dictionary<Shop, PriceModel?>? Items { get; set; }
    }
}
