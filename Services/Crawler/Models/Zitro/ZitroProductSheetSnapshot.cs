using System.Collections.Generic;

namespace Crawler.Models.Zitro
{
    public sealed record ZitroProductSheetSnapshot(
        IList<IList<object>> Values,
        IReadOnlyList<int> RowIndexes,
        bool Exists);
}
