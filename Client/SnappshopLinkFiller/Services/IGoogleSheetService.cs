using SnappshopLinkFiller.Models;

namespace SnappshopLinkFiller.Services
{
    public interface IGoogleSheetService
    {
        /// <summary>
        /// Returns rows from the "robot - data model" sheet
        /// where:
        /// - Column L (Snappshop Edit Link) is NOT empty
        /// - Column M (Snappshop Link) IS empty
        /// </summary>
        Task<List<RowModel>> GetRowsNeedingSnappshopLinkAsync();

        /// <summary>
        /// Updates the Snappshop public link (column M) for the given row.
        /// </summary>
        Task UpdateSnappshopLinkAsync(string rowId, string productLink);
    }
}
