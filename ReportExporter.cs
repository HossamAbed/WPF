using System;
using System.Data;
using System.IO;
using System.Text;
using iTextSharp.text;
using iTextSharp.text.pdf;
using ClosedXML.Excel;

namespace WarehouseSystem.Services
{
    public class ReportExporter
    {
        public void ExportToPDF(DataTable data, string reportTitle, string filePath)
        {
            try
            {
                // إنشاء مستند PDF جديد
                Document document = new Document(PageSize.A4.Rotate(), 25, 25, 30, 30);
                PdfWriter writer = PdfWriter.GetInstance(document, new FileStream(filePath, FileMode.Create));

                document.Open();

                // إعداد الخط العربي
                BaseFont arabicFont = BaseFont.CreateFont("c:\\windows\\fonts\\arial.ttf", BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                Font titleFont = new Font(arabicFont, 16, Font.BOLD);
                Font headerFont = new Font(arabicFont, 10, Font.BOLD);
                Font normalFont = new Font(arabicFont, 9, Font.NORMAL);

                // عنوان التقرير
                Paragraph title = new Paragraph(reportTitle, titleFont);
                title.Alignment = Element.ALIGN_CENTER;
                title.SpacingAfter = 20;
                document.Add(title);

                // معلومات التقرير
                Paragraph info = new Paragraph($"تاريخ التقرير: {DateTime.Now:yyyy/MM/dd HH:mm}", normalFont);
                info.Alignment = Element.ALIGN_LEFT;
                info.SpacingAfter = 15;
                document.Add(info);

                // إنشاء الجدول
                if (data.Rows.Count > 0)
                {
                    PdfPTable table = new PdfPTable(data.Columns.Count);
                    table.WidthPercentage = 100;
                    table.SpacingBefore = 10;
                    table.SpacingAfter = 10;

                    // إضافة رؤوس الأعمدة
                    foreach (DataColumn column in data.Columns)
                    {
                        PdfPCell headerCell = new PdfPCell(new Phrase(column.ColumnName, headerFont));
                        headerCell.BackgroundColor = BaseColor.LIGHT_GRAY;
                        headerCell.HorizontalAlignment = Element.ALIGN_CENTER;
                        headerCell.Padding = 5;
                        headerCell.RunDirection = PdfWriter.RUN_DIRECTION_RTL;
                        table.AddCell(headerCell);
                    }

                    // إضافة بيانات الجدول
                    foreach (DataRow row in data.Rows)
                    {
                        foreach (var item in row.ItemArray)
                        {
                            PdfPCell dataCell = new PdfPCell(new Phrase(item?.ToString() ?? "", normalFont));
                            dataCell.HorizontalAlignment = Element.ALIGN_CENTER;
                            dataCell.Padding = 3;
                            dataCell.RunDirection = PdfWriter.RUN_DIRECTION_RTL;
                            table.AddCell(dataCell);
                        }
                    }

                    document.Add(table);

                    // إضافة معلومات إضافية
                    Paragraph summary = new Paragraph($"إجمالي السجلات: {data.Rows.Count}", normalFont);
                    summary.Alignment = Element.ALIGN_LEFT;
                    summary.SpacingBefore = 15;
                    document.Add(summary);
                }
                else
                {
                    Paragraph noData = new Paragraph("لا توجد بيانات لعرضها", normalFont);
                    noData.Alignment = Element.ALIGN_CENTER;
                    document.Add(noData);
                }

                document.Close();
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تصدير PDF: {ex.Message}");
            }
        }

        public void ExportToExcel(DataTable data, string reportTitle, string filePath)
        {
            try
            {
                using (var workbook = new XLWorkbook())
                {
                    var worksheet = workbook.Worksheets.Add("التقرير");

                    // تعيين اتجاه النص من اليمين لليسار
                    worksheet.RightToLeft = true;

                    // إضافة عنوان التقرير
                    worksheet.Cell(1, 1).Value = reportTitle;
                    worksheet.Cell(1, 1).Style.Font.Bold = true;
                    worksheet.Cell(1, 1).Style.Font.FontSize = 14;
                    worksheet.Range(1, 1, 1, data.Columns.Count).Merge();
                    worksheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                    // إضافة تاريخ التقرير
                    worksheet.Cell(2, 1).Value = $"تاريخ التقرير: {DateTime.Now:yyyy/MM/dd HH:mm}";
                    worksheet.Range(2, 1, 2, data.Columns.Count).Merge();

                    int startRow = 4;

                    if (data.Rows.Count > 0)
                    {
                        // إضافة رؤوس الأعمدة
                        for (int col = 0; col < data.Columns.Count; col++)
                        {
                            worksheet.Cell(startRow, col + 1).Value = data.Columns[col].ColumnName;
                            worksheet.Cell(startRow, col + 1).Style.Font.Bold = true;
                            worksheet.Cell(startRow, col + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
                            worksheet.Cell(startRow, col + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        }

                        // إضافة بيانات الجدول
                        for (int row = 0; row < data.Rows.Count; row++)
                        {
                            for (int col = 0; col < data.Columns.Count; col++)
                            {
                                var cellValue = data.Rows[row][col];
                                worksheet.Cell(startRow + row + 1, col + 1).Value = cellValue?.ToString() ?? "";

                                // تنسيق الأرقام
                                if (IsNumeric(cellValue))
                                {
                                    if (cellValue.ToString().Contains("."))
                                    {
                                        worksheet.Cell(startRow + row + 1, col + 1).Style.NumberFormat.Format = "#,##0.00";
                                    }
                                    else
                                    {
                                        worksheet.Cell(startRow + row + 1, col + 1).Style.NumberFormat.Format = "#,##0";
                                    }
                                    worksheet.Cell(startRow + row + 1, col + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                                }
                                else
                                {
                                    worksheet.Cell(startRow + row + 1, col + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                                }
                            }
                        }

                        // تطبيق borders على الجدول
                        var dataRange = worksheet.Range(startRow, 1, startRow + data.Rows.Count, data.Columns.Count);
                        dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thick;
                        dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

                        // إضافة معلومات إضافية
                        int summaryRow = startRow + data.Rows.Count + 2;
                        worksheet.Cell(summaryRow, 1).Value = $"إجمالي السجلات: {data.Rows.Count}";
                        worksheet.Cell(summaryRow, 1).Style.Font.Bold = true;
                    }
                    else
                    {
                        worksheet.Cell(startRow, 1).Value = "لا توجد بيانات لعرضها";
                        worksheet.Cell(startRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }

                    // تعديل عرض الأعمدة تلقائياً
                    worksheet.Columns().AdjustToContents();

                    workbook.SaveAs(filePath);
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تصدير Excel: {ex.Message}");
            }
        }

        private bool IsNumeric(object value)
        {
            if (value == null) return false;
            return double.TryParse(value.ToString(), out _);
        }

        public void ExportToCSV(DataTable data, string reportTitle, string filePath)
        {
            try
            {
                StringBuilder csv = new StringBuilder();

                // إضافة عنوان التقرير
                csv.AppendLine($"# {reportTitle}");
                csv.AppendLine($"# تاريخ التقرير: {DateTime.Now:yyyy/MM/dd HH:mm}");
                csv.AppendLine();

                if (data.Rows.Count > 0)
                {
                    // إضافة رؤوس الأعمدة
                    var columnNames = new List<string>();
                    foreach (DataColumn column in data.Columns)
                    {
                        columnNames.Add($"\"{column.ColumnName}\"");
                    }
                    csv.AppendLine(string.Join(",", columnNames));

                    // إضافة البيانات
                    foreach (DataRow row in data.Rows)
                    {
                        var values = new List<string>();
                        foreach (var field in row.ItemArray)
                        {
                            values.Add($"\"{field?.ToString().Replace("\"", "\"\"") ?? ""}\"");
                        }
                        csv.AppendLine(string.Join(",", values));
                    }

                    csv.AppendLine();
                    csv.AppendLine($"# إجمالي السجلات: {data.Rows.Count}");
                }
                else
                {
                    csv.AppendLine("# لا توجد بيانات لعرضها");
                }

                File.WriteAllText(filePath, csv.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تصدير CSV: {ex.Message}");
            }
        }
    }
}