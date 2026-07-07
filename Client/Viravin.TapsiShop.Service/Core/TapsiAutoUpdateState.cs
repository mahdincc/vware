using System;
using System.Collections.Generic;

namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiAutoUpdateState
    {
        public int Version { get; set; } = 1;

        public bool InitialResetDone { get; set; }

        public Dictionary<string, TapsiSkuState> Skus { get; set; } =
            new Dictionary<string, TapsiSkuState>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class TapsiSkuState
    {
        public long Stock { get; set; }

        public long Price { get; set; }

        public long SpecialPrice { get; set; }

        public DateTimeOffset LastAppliedAt { get; set; }
    }
}
