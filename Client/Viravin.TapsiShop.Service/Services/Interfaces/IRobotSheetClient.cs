using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;

namespace Viravin.TapsiShop.Service.Services.Interfaces
{
    public interface IRobotSheetClient
    {
        Task<IList<IList<object>>> GetRowsAsync(string range, CancellationToken cancellationToken = default);

        Task UpdateCellsAsync(string spreadsheetId, IEnumerable<ValueRange> ranges, string valueInputOption = "RAW", CancellationToken cancellationToken = default);
    }
}
