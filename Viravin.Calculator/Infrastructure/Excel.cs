using OfficeOpenXml.Table;
using OfficeOpenXml;
using Viravin.Calculator.Base;
using Domains.Models.Calculator;
using Serilog;
using OfficeOpenXml.Style;

namespace Viravin.Calculator.Infrastructure
{
    public class Excel : BaseClass
    {
        #region Fields and Variables
        private static readonly ILogger _logger = Log.ForContext<Excel>();
        #endregion

        #region Constructor
        public Excel() { }
        #endregion

        #region Methods
        public async Task<bool> GenerateExcelWithFormatAsync(List<SnappShopExcelModel> items, string title, string filePath)
        {
            bool result = false;
            try
            {
                if (!Directory.Exists(filePath))
                {
                    Directory.CreateDirectory(filePath);
                }
                string mainPath = Path.Combine(filePath, title + ".xlsx");

                // Configure EPPlus license
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (ExcelPackage excelPackage = new ExcelPackage())
                {
                    // Create a worksheet
                    var worksheet = excelPackage.Workbook.Worksheets.Add("فهرست محصولات");

                    // Enable Right-to-Left layout
                    worksheet.View.RightToLeft = true;

                    // Set custom header titles
                    string[] headers = GetHeader();

                    // Write headers to the first row
                    for (int i = 0; i < headers.Length; i++)
                    {
                        worksheet.Cells[1, i + 1].Value = headers[i];
                        worksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        worksheet.Cells[1, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        worksheet.Cells[1, i + 1].Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        worksheet.Cells[1, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        worksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray); 
                    }

                    // Load data starting from the second row
                    //worksheet.Cells[2, 1].LoadFromCollection(items, false, TableStyles.Medium2);
                    worksheet.Cells[2, 1].LoadFromCollection(items, false);
                    
                    for (int i = 1; i <= headers.Length; i++)
                    {
                        //worksheet.Column(8).Style.Numberformat.Format = "#,##0";
                        worksheet.Column(i).Style.Numberformat.Format = "General";
                    }
                    //worksheet.Column(5).Style.Numberformat.Format = "0";

                    // Auto-fit columns for better readability
                    worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();                    

                    // Save the Excel file
                   await excelPackage.SaveAsAsync(new FileInfo(mainPath));
                }
                result = true;
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                result = false;
            }
            return result;
        }

        private string[] GetHeader()
        {
            return
            [
                "ID",
                "دسته بندی",
                "عنوان کالا",
                "کد فروشنده",
                "کد محصول",
                "فعال",
                "بازه ارسال به انبار (روز)",
                "امکان ارسال اکسپرس",
                "قیمت به تومان",
                "کمترین قیمت",
                "موجودی فروشگاه",
                "موجودی انبار",
                "تخفیف دارد",
                "قیمت بعد از تخفیف به تومان",
                "موجود در تخفیف",
                "تاریخ شروع تخفیف",
                "زمان شروع تخفیف",
                "تاریخ پایان تخفیف",
                "زمان پایان تخفیف",
                "checksum"
            ];
        }

        #endregion
    }
}
