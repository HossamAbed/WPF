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

                ws.Cells["A6"].Value = "الملاحظات:";
                ws.Cells["B6"].Value = invoice.Note;

                ws.Cells["A8"].Value = "الباركود";
                ws.Cells["B8"].Value = "المنتج";
                ws.Cells["C8"].Value = "الكمية";
                ws.Cells["D8"].Value = "السعر";
                ws.Cells["E8"].Value = "الإجمالي";
              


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
                Document doc = new Document(PageSize.A4, 30, 30, 40, 40);
                PdfWriter writer = PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
                doc.Open();

                BaseFont arabicFont = LoadArabicFont();
                Font normalFont = new Font(arabicFont, 11, Font.NORMAL, BaseColor.BLACK);
                Font headerFont = new Font(arabicFont, 12, Font.BOLD, BaseColor.WHITE);
                Font titleFont = new Font(arabicFont, 22, Font.BOLD, BaseColor.WHITE);
                Font subtitleFont = new Font(arabicFont, 14, Font.BOLD, new BaseColor(60, 60, 60));
                Font labelFont = new Font(arabicFont, 10, Font.BOLD, new BaseColor(100, 100, 100));

                // ============ هيدر الفاتورة مع تدرج لوني ============
                PdfPTable headerBox = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string companyName = "شركة الجديد شديد";
                PdfPCell headerCell = new PdfPCell(new Phrase(FixArabicText(companyName), titleFont))
                {
                    BackgroundColor = new BaseColor(33, 150, 243), // أزرق أنيق
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 20,
                    PaddingBottom = 15,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                headerBox.AddCell(headerCell);

                // شريط فرعي بلون داكن
                PdfPCell subHeaderCell = new PdfPCell(new Phrase(FixArabicText("فاتورة مبيعات"),
                    new Font(arabicFont, 14, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(25, 118, 210), // أزرق داكن
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 10,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                headerBox.AddCell(subHeaderCell);
                doc.Add(headerBox);

                doc.Add(new Paragraph(" ") { SpacingBefore = 15 });

                // ============ معلومات الفاتورة في بطاقتين جنباً إلى جنب ============
                PdfPTable infoRow = new PdfPTable(2)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingAfter = 20
                };
                infoRow.SetWidths(new float[] { 1f, 1f });

                // البطاقة اليمنى - معلومات الفاتورة
                PdfPTable invoiceInfoBox = new PdfPTable(1)
                {
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string invoiceInfo = $"التاريخ: {invoice.InvoiceDate:dd/MM/yyyy}\n";
                                    

                PdfPCell invoiceCell = new PdfPCell(new Phrase(FixArabicText(invoiceInfo), normalFont))
                {
                    BackgroundColor = new BaseColor(240, 248, 255), // أزرق فاتح جداً
                    Border = Rectangle.BOX,
                    BorderColor = new BaseColor(33, 150, 243),
                    BorderWidth = 1.5f,
                    Padding = 12,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                invoiceInfoBox.AddCell(invoiceCell);
                infoRow.AddCell(invoiceInfoBox);

                // البطاقة اليسرى - معلومات العميل
                PdfPTable customerInfoBox = new PdfPTable(1)
                {
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string customerInfo = $"اسم العميل : {invoice.CustomerName}\n"  ;

                PdfPCell customerCell = new PdfPCell(new Phrase(FixArabicText(customerInfo), normalFont))
                {
                    BackgroundColor = new BaseColor(245, 245, 245),
                    Border = Rectangle.BOX,
                    BorderColor = BaseColor.LIGHT_GRAY,
                    BorderWidth = 1.5f,
                    Padding = 12,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                customerInfoBox.AddCell(customerCell);
                infoRow.AddCell(customerInfoBox);

                doc.Add(infoRow);

                // ============ عنوان جدول المنتجات ============
                PdfPTable titleSection = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 10,
                    SpacingAfter = 10
                };

                PdfPCell titleCell = new PdfPCell(new Phrase(FixArabicText("تفاصيل المنتجات"), subtitleFont))
                {
                    Border = Rectangle.NO_BORDER,
                    BorderWidthBottom = 2,
                    BorderColorBottom = new BaseColor(33, 150, 243),
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    PaddingBottom = 8,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                titleSection.AddCell(titleCell);
                doc.Add(titleSection);

                // ============ جدول المنتجات المحسّن ============
                PdfPTable table = new PdfPTable(5)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 5
                };
                table.SetWidths(new float[] { 1.2f, 1f, 0.6f, 2f, 0.5f }); // # - المنتج - الكمية - السعر - الإجمالي

                // رؤوس الأعمدة
                AddEnhancedHeaderCell(table, "#", headerFont);
                AddEnhancedHeaderCell(table, "اسم المنتج", headerFont);
                AddEnhancedHeaderCell(table, "الكمية", headerFont);
                AddEnhancedHeaderCell(table, "سعر الوحدة", headerFont);
                AddEnhancedHeaderCell(table, "الإجمالي", headerFont);

                // صفوف البيانات
                int rowNumber = 1;
                bool alternate = false;
                foreach (var item in invoice.Items)
                {
                    BaseColor rowColor = alternate ? new BaseColor(250, 250, 250) : BaseColor.WHITE;
                    alternate = !alternate;

                    AddEnhancedDataCell(table, rowNumber.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, item.ProductName, normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, item.Quantity.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, $"{item.UnitPrice:0.00}", normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, $"{item.Total:0.00}",
                        new Font(arabicFont, 11, Font.BOLD, BaseColor.BLACK), rowColor, Element.ALIGN_CENTER);

                    rowNumber++;
                }

                doc.Add(table);

                // ============ ملخص الفاتورة ============
                doc.Add(new Paragraph(" ") { SpacingBefore = 15 });

                PdfPTable summaryTable = new PdfPTable(2)
                {
                    WidthPercentage = 45,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                summaryTable.SetWidths(new float[] { 1.5f, 1f });

                // الإجمالي الفرعي
                AddSummaryRow(summaryTable, "الإجمالي الفرعي:", $"{invoice.TotalAmount:0.00}",
                    normalFont, new BaseColor(245, 245, 245));

               
              
                doc.Add(summaryTable);

                // ============ الإجمالي النهائي (بتصميم بارز) ============
                PdfPTable totalBox = new PdfPTable(2)
                {
                    WidthPercentage = 45,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 5
                };
                totalBox.SetWidths(new float[] { 1.5f, 1f });

                PdfPCell totalLabelCell = new PdfPCell(new Phrase(FixArabicText("الإجمالي النهائي"),
                    new Font(arabicFont, 14, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(76, 175, 80), // أخضر
                    Border = Rectangle.NO_BORDER,
                    Padding = 12,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                decimal finalAmount = invoice.TotalAmount;
                PdfPCell totalValueCell = new PdfPCell(new Phrase(FixArabicText($"{finalAmount:0.00} ج.م"),
                    new Font(arabicFont, 16, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(56, 142, 60), // أخضر داكن
                    Border = Rectangle.NO_BORDER,
                    Padding = 12,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                totalBox.AddCell(totalLabelCell);
                totalBox.AddCell(totalValueCell);
                doc.Add(totalBox);

                // ============ ملاحظات إضافية (إن وجدت) ============
              
                    doc.Add(new Paragraph(" ") { SpacingBefore = 20 });

                    PdfPTable notesBox = new PdfPTable(1)
                    {
                        WidthPercentage = 100,
                        RunDirection = PdfWriter.RUN_DIRECTION_RTL
                    };

                    PdfPCell notesCell = new PdfPCell(new Phrase(FixArabicText($"ملاحظات: {invoice.Note}"),
                        new Font(arabicFont, 10, Font.ITALIC, new BaseColor(100, 100, 100))))
                    {
                        BackgroundColor = new BaseColor(255, 252, 230), // أصفر فاتح
                        Border = Rectangle.BOX,
                        BorderColor = new BaseColor(255, 235, 59),
                        BorderWidth = 1,
                        Padding = 10,
                        RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                        HorizontalAlignment = Element.ALIGN_CENTER
                    };
                    notesBox.AddCell(notesCell);
                    doc.Add(notesBox);
             

                // ============ التذييل الاحترافي ============
                doc.Add(new Paragraph(" ") { SpacingBefore = 30 });

                // خط فاصل أنيق
                PdfPTable separatorTable = new PdfPTable(1) { WidthPercentage = 100 };
                PdfPCell separatorCell = new PdfPCell()
                {
                    Border = Rectangle.NO_BORDER,
                    BorderWidthTop = 2,
                    BorderColorTop = new BaseColor(33, 150, 243),
                    FixedHeight = 2
                };
                separatorTable.AddCell(separatorCell);
                doc.Add(separatorTable);

                doc.Add(new Paragraph(" ") { SpacingBefore = 10 });

                // معلومات الشركة
                PdfPTable footerTable = new PdfPTable(3)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                footerTable.SetWidths(new float[] { 1f, 1f, 1f });

               
                string addressInfo = "📍 العنوان:\nالقاهرة، مصر";
                string thanksMsg = "شكراً لتعاملكم معنا\nنتطلع لخدمتكم مرة أخرى";
                string Ptime = $"تاريخ الطباعة: {DateTime.Now:dd/MM/yyyy - hh:mm tt}";
                AddFooterCell(footerTable, Ptime, new Font(arabicFont, 9, Font.NORMAL, new BaseColor(100, 100, 100)));
                AddFooterCell(footerTable, addressInfo, new Font(arabicFont, 9, Font.NORMAL, new BaseColor(100, 100, 100)));
                AddFooterCell(footerTable, thanksMsg, new Font(arabicFont, 10, Font.BOLD, new BaseColor(33, 150, 243)));

                doc.Add(footerTable);

        

                doc.Close();
                writer.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء إنشاء الفاتورة:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AddEnhancedHeaderCell(PdfPTable table, string text, Font font)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = new BaseColor(33, 150, 243),
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 12,
                Border = Rectangle.BOX,
                BorderColor = BaseColor.WHITE,
                BorderWidth = 1.5f,
                MinimumHeight = 35f,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }
        private static void AddEnhancedDataCell(PdfPTable table, string text, Font font,
                                       BaseColor bgColor, int alignment)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = bgColor,
                HorizontalAlignment = alignment,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 10,
                Border = Rectangle.BOX,
                BorderColor = new BaseColor(230, 230, 230),
                BorderWidth = 0.5f,
                MinimumHeight = 28f,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }

        private static void AddSummaryRow(PdfPTable table, string label, string value,
                                          Font font, BaseColor bgColor)
        {
            PdfPCell labelCell = new PdfPCell(new Phrase(FixArabicText(label), font))
            {
                BackgroundColor = bgColor,
                Border = Rectangle.NO_BORDER,
                Padding = 8,
                HorizontalAlignment = Element.ALIGN_CENTER,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(labelCell);

            PdfPCell valueCell = new PdfPCell(new Phrase(FixArabicText(value), font))
            {
                BackgroundColor = bgColor,
                Border = Rectangle.NO_BORDER,
                Padding = 8,
                HorizontalAlignment = Element.ALIGN_CENTER,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(valueCell);
        }

        private static void AddFooterCell(PdfPTable table, string text, Font font)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                Border = Rectangle.NO_BORDER,
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_TOP,
                Padding = 5,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }

        private static BaseFont LoadArabicFont()
        {
            try
            {
                string fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "tahoma.ttf");
                if (!File.Exists(fontPath))
                    fontPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");

                return BaseFont.CreateFont(fontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
            }
            catch
            {
                return BaseFont.CreateFont(BaseFont.HELVETICA, "Cp1256", BaseFont.EMBEDDED);
            }
        }




        private static string FixArabicText(string text)
        {
            return text; // لو عايز تضيف مكتبة ArabicSupport ممكن تركبها هنا
        }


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

                ws.Cells["A6"].Value = "الملاحظات:";
                ws.Cells["B6"].Value = invoice.Note;

                ws.Cells["A8"].Value = "الباركود";
                ws.Cells["B8"].Value = "المنتج";
                ws.Cells["C8"].Value = "الكمية";
                ws.Cells["D8"].Value = "السعر";
                ws.Cells["E8"].Value = "الإجمالي";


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
                Document doc = new Document(PageSize.A4, 30, 30, 40, 40);
                PdfWriter writer = PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
                doc.Open();

                BaseFont arabicFont = LoadArabicFont();
                Font normalFont = new Font(arabicFont, 11, Font.NORMAL, BaseColor.BLACK);
                Font headerFont = new Font(arabicFont, 12, Font.BOLD, BaseColor.WHITE);
                Font titleFont = new Font(arabicFont, 22, Font.BOLD, BaseColor.WHITE);
                Font subtitleFont = new Font(arabicFont, 14, Font.BOLD, new BaseColor(60, 60, 60));
                Font labelFont = new Font(arabicFont, 10, Font.BOLD, new BaseColor(100, 100, 100));

                // ============ هيدر الفاتورة مع تدرج لوني ============
                PdfPTable headerBox = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string companyName = "شركة الجديد شديد";
                PdfPCell headerCell = new PdfPCell(new Phrase(FixArabicText(companyName), titleFont))
                {
                    BackgroundColor = new BaseColor(33, 150, 243), // أزرق أنيق
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 20,
                    PaddingBottom = 15,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                headerBox.AddCell(headerCell);

                // شريط فرعي بلون داكن
                PdfPCell subHeaderCell = new PdfPCell(new Phrase(FixArabicText("فاتورة شراء"),
                    new Font(arabicFont, 14, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(25, 118, 210), // أزرق داكن
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 10,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                headerBox.AddCell(subHeaderCell);
                doc.Add(headerBox);

                doc.Add(new Paragraph(" ") { SpacingBefore = 15 });

                // ============ معلومات الفاتورة في بطاقتين جنباً إلى جنب ============
                PdfPTable infoRow = new PdfPTable(2)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingAfter = 20
                };
                infoRow.SetWidths(new float[] { 1f, 1f });

                // البطاقة اليمنى - معلومات الفاتورة
                PdfPTable invoiceInfoBox = new PdfPTable(1)
                {
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string invoiceInfo = $"التاريخ: {invoice.InvoiceDate:dd/MM/yyyy}\n";
                                     

                PdfPCell invoiceCell = new PdfPCell(new Phrase(FixArabicText(invoiceInfo), normalFont))
                {
                    BackgroundColor = new BaseColor(240, 248, 255), // أزرق فاتح جداً
                    Border = Rectangle.BOX,
                    BorderColor = new BaseColor(33, 150, 243),
                    BorderWidth = 1.5f,
                    Padding = 12,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                invoiceInfoBox.AddCell(invoiceCell);
                infoRow.AddCell(invoiceInfoBox);

                // البطاقة اليسرى - معلومات العميل
                PdfPTable customerInfoBox = new PdfPTable(1)
                {
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                string customerInfo =  $"اسم المورد : {invoice.SupplierName}\n";

                PdfPCell customerCell = new PdfPCell(new Phrase(FixArabicText(customerInfo), normalFont))
                {
                    BackgroundColor = new BaseColor(245, 245, 245),
                    Border = Rectangle.BOX,
                    BorderColor = BaseColor.LIGHT_GRAY,
                    BorderWidth = 1.5f,
                    Padding = 12,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                customerInfoBox.AddCell(customerCell);
                infoRow.AddCell(customerInfoBox);

                doc.Add(infoRow);

                // ============ عنوان جدول المنتجات ============
                PdfPTable titleSection = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 10,
                    SpacingAfter = 10
                };

                PdfPCell titleCell = new PdfPCell(new Phrase(FixArabicText("تفاصيل المنتجات"), subtitleFont))
                {
                    Border = Rectangle.NO_BORDER,
                    BorderWidthBottom = 2,
                    BorderColorBottom = new BaseColor(33, 150, 243),
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    PaddingBottom = 8,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                titleSection.AddCell(titleCell);
                doc.Add(titleSection);

                // ============ جدول المنتجات المحسّن ============
                PdfPTable table = new PdfPTable(5)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 5
                };
                table.SetWidths(new float[] { 1.2f, 1f, 0.6f, 2f, 0.5f }); // # - المنتج - الكمية - السعر - الإجمالي

                // رؤوس الأعمدة
                AddEnhancedHeaderCell(table, "#", headerFont);
                AddEnhancedHeaderCell(table, "اسم المنتج", headerFont);
                AddEnhancedHeaderCell(table, "الكمية", headerFont);
                AddEnhancedHeaderCell(table, "سعر الوحدة", headerFont);
                AddEnhancedHeaderCell(table, "الإجمالي", headerFont);

                // صفوف البيانات
                int rowNumber = 1;
                bool alternate = false;
                foreach (var item in invoice.Items)
                {
                    BaseColor rowColor = alternate ? new BaseColor(250, 250, 250) : BaseColor.WHITE;
                    alternate = !alternate;

                    AddEnhancedDataCell(table, rowNumber.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, item.ProductName, normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, item.Quantity.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, $"{item.UnitPrice:0.00}", normalFont, rowColor, Element.ALIGN_CENTER);
                    AddEnhancedDataCell(table, $"{item.Total:0.00}",
                        new Font(arabicFont, 11, Font.BOLD, BaseColor.BLACK), rowColor, Element.ALIGN_CENTER);

                    rowNumber++;
                }

                doc.Add(table);

                // ============ ملخص الفاتورة ============
                doc.Add(new Paragraph(" ") { SpacingBefore = 15 });

                PdfPTable summaryTable = new PdfPTable(2)
                {
                    WidthPercentage = 45,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                summaryTable.SetWidths(new float[] { 1.5f, 1f });

                // الإجمالي الفرعي
                AddSummaryRow(summaryTable, "الإجمالي الفرعي:", $"{invoice.TotalAmount:0.00}",
                    normalFont, new BaseColor(245, 245, 245));



                doc.Add(summaryTable);

                // ============ الإجمالي النهائي (بتصميم بارز) ============
                PdfPTable totalBox = new PdfPTable(2)
                {
                    WidthPercentage = 45,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    SpacingBefore = 5
                };
                totalBox.SetWidths(new float[] { 1.5f, 1f });

                PdfPCell totalLabelCell = new PdfPCell(new Phrase(FixArabicText("الإجمالي النهائي"),
                    new Font(arabicFont, 14, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(76, 175, 80), // أخضر
                    Border = Rectangle.NO_BORDER,
                    Padding = 12,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                decimal finalAmount = invoice.TotalAmount;
                PdfPCell totalValueCell = new PdfPCell(new Phrase(FixArabicText($"{finalAmount:0.00} ج.م"),
                    new Font(arabicFont, 16, Font.BOLD, BaseColor.WHITE)))
                {
                    BackgroundColor = new BaseColor(56, 142, 60), // أخضر داكن
                    Border = Rectangle.NO_BORDER,
                    Padding = 12,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                totalBox.AddCell(totalLabelCell);
                totalBox.AddCell(totalValueCell);
                doc.Add(totalBox);

                // ============ ملاحظات إضافية (إن وجدت) ============
            
                doc.Add(new Paragraph(" ") { SpacingBefore = 20 });

                PdfPTable notesBox = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };

                 PdfPCell notesCell = new PdfPCell(new Phrase(FixArabicText($"ملاحظات: {invoice.Note}"),
                    new Font(arabicFont, 10, Font.ITALIC, new BaseColor(100, 100, 100))))
                {
                    BackgroundColor = new BaseColor(255, 252, 230), // أصفر فاتح
                    Border = Rectangle.BOX,
                    BorderColor = new BaseColor(255, 235, 59),
                    BorderWidth = 1,
                    Padding = 10,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL,
                    HorizontalAlignment = Element.ALIGN_CENTER
                };
                notesBox.AddCell(notesCell);
                doc.Add(notesBox);

            
                // ============ التذييل الاحترافي ============
                doc.Add(new Paragraph(" ") { SpacingBefore = 30 });

                // خط فاصل أنيق
                PdfPTable separatorTable = new PdfPTable(1) { WidthPercentage = 100 };
                PdfPCell separatorCell = new PdfPCell()
                {
                    Border = Rectangle.NO_BORDER,
                    BorderWidthTop = 2,
                    BorderColorTop = new BaseColor(33, 150, 243),
                    FixedHeight = 2
                };
                separatorTable.AddCell(separatorCell);
                doc.Add(separatorTable);

                doc.Add(new Paragraph(" ") { SpacingBefore = 10 });

                // معلومات الشركة
                PdfPTable footerTable = new PdfPTable(3)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                footerTable.SetWidths(new float[] { 1f, 1f, 1f });
                string ptime = $"تاريخ الطباعة: {DateTime.Now:dd/MM/yyyy - hh:mm tt}";
                string addressInfo = "📍 العنوان:\nالقاهرة، مصر";
                string thanksMsg = "شكراً لتعاملكم معنا\nنتطلع لخدمتكم مرة أخرى";

                AddFooterCell(footerTable, ptime, new Font(arabicFont, 9, Font.NORMAL, new BaseColor(100, 100, 100)));
                AddFooterCell(footerTable, addressInfo, new Font(arabicFont, 9, Font.NORMAL, new BaseColor(100, 100, 100)));
                AddFooterCell(footerTable, thanksMsg, new Font(arabicFont, 10, Font.BOLD, new BaseColor(33, 150, 243)));

                doc.Add(footerTable);

                // تاريخ الطباعة
               

                doc.Close();
                writer.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء إنشاء الفاتورة:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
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
        public string Note { get; set; }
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
        public string Note { get; set; }


    }


}
