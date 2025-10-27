using iTextSharp.text;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.draw;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.IO;
using System.Windows;
using WarehouseSystem.Models;
namespace WpfApp1.windows

{
    public static class Exportinvoice
    {// تصدير الفاتورة لملف Excel
        public static void ExportSalesInvoiceToExcel(SalesInvoiceDTO invoice, string filePath)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage())
            {
                var ws = package.Workbook.Worksheets.Add("فاتورة بيع");

                ws.Cells["A1"].Value = "فاتورة بيع";
                ws.Cells["A1"].Style.Font.Size = 16;
                ws.Cells["A1"].Style.Font.Bold = true;

                ws.Cells["A3"].Value = "رقم الفاتورة:";
                ws.Cells["B3"].Value = invoice.InvoiceNumber;

                ws.Cells["A4"].Value = "التاريخ:";
                ws.Cells["B4"].Value = invoice.InvoiceDate.ToString("yyyy-MM-dd");

                ws.Cells["A5"].Value = "العميل:";
                ws.Cells["B5"].Value = invoice.CustomerName;

                ws.Cells["A7"].Value = "الباركود";
                ws.Cells["B7"].Value = "المنتج";
                ws.Cells["C7"].Value = "الكمية";
                ws.Cells["D7"].Value = "السعر";
                ws.Cells["E7"].Value = "الإجمالي";
              


                int row = 8;
                foreach (var item in invoice.Items)
                {
                    ws.Cells[row, 1].Value = item.ProductCode;
                    ws.Cells[row, 2].Value = item.ProductName;
                    ws.Cells[row, 3].Value = item.Quantity;
                    ws.Cells[row, 4].Value = item.UnitPrice;
                    ws.Cells[row, 5].Value = item.Total;
                    row++;
                }

                ws.Cells[row, 3].Value = "الإجمالي الكلي:";
                ws.Cells[row, 4].Value = invoice.TotalAmount;

                package.SaveAs(new FileInfo(filePath));
            }
        }

        public static void ExportSalesInvoiceToPdf(SalesInvoiceDTO invoice, string filePath)
        {
            try
            {
                Document doc = new Document(PageSize.A4, 40, 40, 80, 50);
                PdfWriter writer = PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
                doc.Open();

                // تحميل خط عربي
                BaseFont arabicFont;
                try
                {
                    string fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "tahoma.ttf");
                    if (!File.Exists(fontPath))
                        fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "ARIALUNI.TTF");
                    if (!File.Exists(fontPath))
                        fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");

                    arabicFont = BaseFont.CreateFont(fontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                }
                catch
                {
                    arabicFont = BaseFont.CreateFont(BaseFont.HELVETICA, "Cp1256", BaseFont.EMBEDDED);
                }

                Font normalFont = new Font(arabicFont, 12, Font.NORMAL, BaseColor.BLACK);
                Font headerFont = new Font(arabicFont, 12, Font.BOLD, BaseColor.WHITE);
                Font titleFont = new Font(arabicFont, 16, Font.BOLD, BaseColor.DARK_GRAY);

                // === ترويسة الشركة ===
                PdfPTable companyTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell companyCell = new PdfPCell(new Phrase(FixArabicText("شركة الجديد شديد"), titleFont))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    PaddingBottom = 10,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                companyTable.AddCell(companyCell);
                doc.Add(companyTable);

                // خط فاصل
                LineSeparator line = new LineSeparator(1f, 100f, BaseColor.DARK_GRAY, Element.ALIGN_CENTER, -2);
                doc.Add(line);

                // === بيانات الفاتورة ===
                string headerText =
                    $"فاتورة بيع رقم: {invoice.SalesInvoiceId}\n" +
                    $"التاريخ: {invoice.InvoiceDate:dd/MM/yyyy}\n" +
                    $"العميل: {invoice.CustomerName}";
                PdfPTable infoTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell infoCell = new PdfPCell(new Phrase(FixArabicText(headerText), new Font(arabicFont, 14, Font.BOLD)))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    PaddingTop = 15,
                    PaddingBottom = 15,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                infoTable.AddCell(infoCell);
                doc.Add(infoTable);

                // === جدول تفاصيل الفاتورة ===
                PdfPTable table = new PdfPTable(4)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                table.SetWidths(new float[] { 2f, 1f, 1f, 1.2f }); // المنتج - الكمية - السعر - الإجمالي

                AddHeaderCell(table, "المنتج", headerFont);
                AddHeaderCell(table, "الكمية", headerFont);
                AddHeaderCell(table, "السعر", headerFont);
                AddHeaderCell(table, "الإجمالي", headerFont);

                bool alternate = false;
                foreach (var item in invoice.Items)
                {
                    BaseColor rowColor = alternate ? new BaseColor(248, 248, 248) : BaseColor.WHITE;
                    alternate = !alternate;

                    AddCell(table, item.ProductName, normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.Quantity.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.UnitPrice.ToString("0.00"), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.Total.ToString("0.00"), normalFont, rowColor, Element.ALIGN_CENTER);
                }

                // صف الإجمالي الكلي
                PdfPCell empty1 = new PdfPCell(new Phrase("")) { Border = Rectangle.NO_BORDER };
                PdfPCell empty2 = new PdfPCell(new Phrase("")) { Border = Rectangle.NO_BORDER };
                table.AddCell(empty1);
                table.AddCell(empty2);

                PdfPCell totalLabelCell = new PdfPCell(new Phrase(FixArabicText("الإجمالي الكلي"), new Font(arabicFont, 12, Font.BOLD)))
                {
                    BackgroundColor = new BaseColor(240, 240, 240),
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                table.AddCell(totalLabelCell);

                PdfPCell totalValueCell = new PdfPCell(new Phrase(invoice.TotalAmount.ToString("0.00"), new Font(arabicFont, 12, Font.BOLD)))
                {
                    BackgroundColor = new BaseColor(240, 240, 240),
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                table.AddCell(totalValueCell);

                doc.Add(table);

                // === تاريخ الطباعة ===
                string printedAt = $"تم إنشاء الفاتورة في: {DateTime.Now:dd/MM/yyyy HH:mm}";
                PdfPTable printTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell printCell = new PdfPCell(new Phrase(FixArabicText(printedAt), new Font(arabicFont, 10, Font.ITALIC, BaseColor.GRAY)))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    PaddingTop = 20,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                printTable.AddCell(printCell);
                doc.Add(printTable);

                doc.Close();
                writer.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء إنشاء الفاتورة:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // === دوال مساعدة لإضافة خلايا ===
        private static void AddHeaderCell(PdfPTable table, string text, Font font)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = BaseColor.DARK_GRAY,
                HorizontalAlignment = Element.ALIGN_CENTER,
                Padding = 5,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }

        private static void AddCell(PdfPTable table, string text, Font font, BaseColor bg, int align)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = bg,
                HorizontalAlignment = align,
                Padding = 5,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }

        // حل مشكلة انعكاس الأحرف العربية
        private static string FixArabicText(string text)
        {
            return text; // لو عايز تضيف مكتبة ArabicSupport ممكن تركبها هنا
        }


        // تصدير الفاتورة لملف PDF
        //public static void ExportInvoiceToPdf(SalesInvoiceDTO invoice, string filePath)
        //{
        //    using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
        //    {
        //        Document doc = new Document(PageSize.A4, 25, 25, 30, 30);
        //        PdfWriter writer = PdfWriter.GetInstance(doc, fs);
        //        doc.Open();

        //        var titleFont = FontFactory.GetFont("Arial", 16, Font.BOLD);
        //        var normalFont = FontFactory.GetFont("Arial", 12, Font.NORMAL);

        //        doc.Add(new Paragraph("فاتورة بيع", titleFont));
        //        doc.Add(new Paragraph($"رقم الفاتورة: {invoice.SalesInvoiceId}", normalFont));
        //        doc.Add(new Paragraph($"التاريخ: {invoice.InvoiceDate:yyyy-MM-dd}", normalFont));
        //        doc.Add(new Paragraph($"العميل: {invoice.CustomerName}", normalFont));
        //        doc.Add(new Paragraph(" "));

        //        PdfPTable table = new PdfPTable(4);
        //        table.AddCell("المنتج");
        //        table.AddCell("الكمية");
        //        table.AddCell("السعر");
        //        table.AddCell("الإجمالي");

        //        foreach (var item in invoice.Items)
        //        {
        //            table.AddCell(item.ProductName);
        //            table.AddCell(item.Quantity.ToString());
        //            table.AddCell(item.UnitPrice.ToString("F2"));
        //            table.AddCell(item.Total.ToString("F2"));
        //        }

        //        table.AddCell("");
        //        table.AddCell("");
        //        table.AddCell("الإجمالي الكلي");
        //        table.AddCell(invoice.TotalAmount.ToString("F2"));

        //        doc.Add(table);
        //        doc.Close();
        //    }
        //}



        public static void ExportPurchesInvoiceToExcel(PurchasInvoiceDTO invoice, string filePath)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage())
            {
                var ws = package.Workbook.Worksheets.Add("فاتورة بيع");

                ws.Cells["A1"].Value = "فاتورة بيع";
                ws.Cells["A1"].Style.Font.Size = 16;
                ws.Cells["A1"].Style.Font.Bold = true;


                ws.Cells["A3"].Value = "رقم الفاتورة:";
                ws.Cells["B3"].Value = invoice.InvoiceNumber;

                ws.Cells["A4"].Value = "التاريخ:";
                ws.Cells["B4"].Value = invoice.InvoiceDate.ToString("yyyy-MM-dd");

                ws.Cells["A5"].Value = "العميل:";
                ws.Cells["B5"].Value = invoice.SupplierName;

                ws.Cells["A7"].Value = "الباركود";
                ws.Cells["B7"].Value = "المنتج";
                ws.Cells["C7"].Value = "الكمية";
                ws.Cells["D7"].Value = "السعر";
                ws.Cells["E7"].Value = "الإجمالي";


                int row = 8;
                foreach (var item in invoice.Items)
                {
                    ws.Cells[row, 1].Value = item.ProductCode;
                    ws.Cells[row, 2].Value = item.ProductName;
                    ws.Cells[row, 3].Value = item.Quantity;
                    ws.Cells[row, 4].Value = item.UnitPrice;
                    ws.Cells[row, 5].Value = item.Total;
                    row++;
                }

                ws.Cells[row, 3].Value = "الإجمالي الكلي:";
                ws.Cells[row, 4].Value = invoice.TotalAmount;

                package.SaveAs(new FileInfo(filePath));
            }
        }

        public static void ExportPurcheInvoiceToPdf(PurchasInvoiceDTO invoice, string filePath)
        {
            try
            {
                Document doc = new Document(PageSize.A4, 40, 40, 80, 50);
                PdfWriter writer = PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
                doc.Open();

                // تحميل خط عربي
                BaseFont arabicFont;
                try
                {
                    string fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "tahoma.ttf");
                    if (!File.Exists(fontPath))
                        fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "ARIALUNI.TTF");
                    if (!File.Exists(fontPath))
                        fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");

                    arabicFont = BaseFont.CreateFont(fontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                }
                catch
                {
                    arabicFont = BaseFont.CreateFont(BaseFont.HELVETICA, "Cp1256", BaseFont.EMBEDDED);
                }

                Font normalFont = new Font(arabicFont, 12, Font.NORMAL, BaseColor.BLACK);
                Font headerFont = new Font(arabicFont, 12, Font.BOLD, BaseColor.WHITE);
                Font titleFont = new Font(arabicFont, 16, Font.BOLD, BaseColor.DARK_GRAY);

                // === ترويسة الشركة ===
                PdfPTable companyTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell companyCell = new PdfPCell(new Phrase(FixArabicText("شركة الجديد شديد"), titleFont))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    PaddingBottom = 10,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                companyTable.AddCell(companyCell);
                doc.Add(companyTable);

                // خط فاصل
                LineSeparator line = new LineSeparator(1f, 100f, BaseColor.DARK_GRAY, Element.ALIGN_CENTER, -2);
                doc.Add(line);

                // === بيانات الفاتورة ===
                string headerText =
                    $"فاتورة بيع رقم: {invoice.purchesInvoiceId}\n" +
                    $"التاريخ: {invoice.InvoiceDate:dd/MM/yyyy}\n" +
                    $"العميل: {invoice.SupplierName}";
                PdfPTable infoTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell infoCell = new PdfPCell(new Phrase(FixArabicText(headerText), new Font(arabicFont, 14, Font.BOLD)))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    PaddingTop = 15,
                    PaddingBottom = 15,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                infoTable.AddCell(infoCell);
                doc.Add(infoTable);

                // === جدول تفاصيل الفاتورة ===
                PdfPTable table = new PdfPTable(4)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                table.SetWidths(new float[] { 2f, 1f, 1f, 1.2f }); // المنتج - الكمية - السعر - الإجمالي

                AddHeaderCell(table, "المنتج", headerFont);
                AddHeaderCell(table, "الكمية", headerFont);
                AddHeaderCell(table, "السعر", headerFont);
                AddHeaderCell(table, "الإجمالي", headerFont);

                bool alternate = false;
                foreach (var item in invoice.Items)
                {
                    BaseColor rowColor = alternate ? new BaseColor(248, 248, 248) : BaseColor.WHITE;
                    alternate = !alternate;

                    AddCell(table, item.ProductName, normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.Quantity.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.UnitPrice.ToString("0.00"), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, item.Total.ToString("0.00"), normalFont, rowColor, Element.ALIGN_CENTER);
                }

                // صف الإجمالي الكلي
                PdfPCell empty1 = new PdfPCell(new Phrase("")) { Border = Rectangle.NO_BORDER };
                PdfPCell empty2 = new PdfPCell(new Phrase("")) { Border = Rectangle.NO_BORDER };
                table.AddCell(empty1);
                table.AddCell(empty2);

                PdfPCell totalLabelCell = new PdfPCell(new Phrase(FixArabicText("الإجمالي الكلي"), new Font(arabicFont, 12, Font.BOLD)))
                {
                    BackgroundColor = new BaseColor(240, 240, 240),
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                table.AddCell(totalLabelCell);

                PdfPCell totalValueCell = new PdfPCell(new Phrase(invoice.TotalAmount.ToString("0.00"), new Font(arabicFont, 12, Font.BOLD)))
                {
                    BackgroundColor = new BaseColor(240, 240, 240),
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                table.AddCell(totalValueCell);

                doc.Add(table);

                // === تاريخ الطباعة ===
                string printedAt = $"تم إنشاء الفاتورة في: {DateTime.Now:dd/MM/yyyy HH:mm}";
                PdfPTable printTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell printCell = new PdfPCell(new Phrase(FixArabicText(printedAt), new Font(arabicFont, 10, Font.ITALIC, BaseColor.GRAY)))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    PaddingTop = 20,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                printTable.AddCell(printCell);
                doc.Add(printTable);

                doc.Close();
                writer.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء إنشاء الفاتورة:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }






    }


    public class SalesInvoiceItemDTO
    {
        public int ProductId { get; set; }
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Total => Quantity * UnitPrice;
    }

    public class SalesInvoiceDTO
    {
        public int SalesInvoiceId { get; set; }
        public string InvoiceNumber { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public DateTime InvoiceDate { get; set; }
        public decimal TotalAmount { get; set; }

        // 🟢 الإضافة الجديدة
        public List<SalesInvoiceItemDTO> Items { get; set; } = new List<SalesInvoiceItemDTO>();
    }

    public class PurchasInvoiceItemDTO
    {
        public int ProductId { get; set; }
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Total => Quantity * UnitPrice;
    }

    public class PurchasInvoiceDTO
    {
        public int purchesInvoiceId { get; set; }
        public string InvoiceNumber { get; set; }
        public int SupplieId { get; set; }
        public string SupplierName { get; set; }
        public DateTime InvoiceDate { get; set; }
        public decimal TotalAmount { get; set; }

        // 🟢 الإضافة الجديدة
        public List<PurchasInvoiceItemDTO> Items { get; set; } = new List<PurchasInvoiceItemDTO>();
    }


}
