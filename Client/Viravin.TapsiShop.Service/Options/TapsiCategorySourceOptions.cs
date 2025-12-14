namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiCategorySourceOptions
    {
        public string SheetName { get; set; } = string.Empty;

        /// <summary>1-based index of the column that contains the category name.</summary>
        public int CategoryNameColumnIndex { get; set; } = 5;

        /// <summary>Normalization rule applied to category names before mapping.</summary>
        public string Normalization { get; set; } = "Trim";
    }
}
