using System;
using System.Collections.Generic;

namespace Domains
{
    public class VWareProduct
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string? VendorKey { get; set; }

        public string? Title { get; set; }

        public string? TitleEn { get; set; }

        public string? Brand { get; set; }

        public string? CategoryKey { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime InsertDateTime { get; set; }

        public DateTime UpdatedAtUtc { get; set; }

        public virtual ICollection<VWareProductVariant> Variants { get; set; } = new List<VWareProductVariant>();
    }
}
