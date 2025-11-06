using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Domain
{
    public class CommandLineArgs
    {
        public Type Type { get; set; }
        public int Count { get; set; }
    }

    public enum Type : int
    {
        UpdateCount = 0,
        UpdatePrice = 1
    }

    public enum ReturnType : int
    {
        Failure = 0,
        Success = 1
    }
}
