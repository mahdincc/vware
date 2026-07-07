using SnappshopLinkFiller.Models;

namespace SnappshopLinkFiller.Services
{
    public interface IGoogleSheetService
    {
        /// <summary>
        /// Returns rows from the "Robot - Data Model" sheet
        /// where:
        /// - Column I (Snappshop Edit Link) is NOT empty
        /// - Column J (Snappshop Link) IS empty
        /// </summary>
        Task<List<RowModel>> GetRowsNeedingSnappshopLinkAsync();

        /// <summary>
        /// Updates the Snappshop public link (column J) for the given row.
        /// </summary>
        Task UpdateSnappshopLinkAsync(string rowId, string productLink);

        /// <summary>
        /// Returns the set of Snappshop product ids currently in column F.
        /// </summary>
        Task<HashSet<string>> GetExistingSnappshopIdsAsync();

        /// <summary>
        /// Appends rows to the Robot - Data Model sheet.
        /// </summary>
        Task<int> AppendRowsAsync(IReadOnlyList<NewSnappshopRow> rows);

        /// <summary>
        /// Appends rows to a specific sheet name.
        /// </summary>
        Task AppendRowsToSheetAsync(string sheetName, IList<IList<object>> rows);
    }
}
