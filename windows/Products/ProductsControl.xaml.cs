using iTextSharp.text;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.draw;
using OfficeOpenXml;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using WarehouseSystem.Data;
using WarehouseSystem.Models;
using WarehouseSystem.Windows;
using Image = System.Windows.Controls.Image;

namespace WarehouseSystem.Controls
{
    public partial class ProductsControl : UserControl
    {
        private DatabaseHelper dbHelper;
        private List<ProductViewModel> allProducts;

        public ProductsControl()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            LoadProducts();
        }
        public List<ProductViewModel> LoadProducts()
        {
            try
            {
                string query = @"
            SELECT 
                p.ProductId,
                p.ProductName,
                p.Barcode,
                p.ReferencePrice,
                p.MinimumStock,
                p.ProductImage,        
                p.ImageFileName,       
                p.CreatedDate,
                
                -- المخزون الحالي
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                AS CurrentStock,
                
                -- متوسط التكلفة
                CASE 
                    WHEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END) > 0 
                    THEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity * ISNULL(sm.UnitCost, 0) ELSE 0 END) / 
                         SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END)
                    ELSE 0 
                END as AverageCost
                
            FROM Products p
            LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
            
            GROUP BY 
                p.ProductId, 
                p.ProductName, 
                p.Barcode, 
                p.ReferencePrice, 
                p.MinimumStock,
                p.ProductImage, 
                p.ImageFileName, 
                p.CreatedDate
                
            ORDER BY p.ProductName";

                DataTable dt = dbHelper.ExecuteQuery(query);
                allProducts = new List<ProductViewModel>();

                foreach (DataRow row in dt.Rows)
                {
                    var product = new ProductViewModel
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"].ToString(),
                        ProductName = row["ProductName"].ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        MinimumStock = Convert.ToInt32(row["MinimumStock"]),  // ✅ إضافة
                        CurrentStock = Convert.ToInt32(row["CurrentStock"]),
                        AverageCost = Convert.ToDecimal(row["AverageCost"]),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    };

                    // تحميل الصورة
                    if (row["ProductImage"] != DBNull.Value)
                    {
                        product.ProductImage = (byte[])row["ProductImage"];
                    }

                    allProducts.Add(product);
                }

                dgProducts.ItemsSource = allProducts;
                UpdateStatusBar();
                return allProducts;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل المنتجات:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return allProducts = new List<ProductViewModel>();
            }
        }


        // ✅ عند النقر على الصورة
        private void ProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            var image = sender as Image;
            var product = image?.DataContext as ProductViewModel;

            if (product != null && product.HasImage)
            {
                var viewer = new ImageViewerWindow(product.ProductImage, product.ProductName);
                viewer.ShowDialog();
            }
        }
        private void UpdateStatusBar()
        {
            if (allProducts != null)
            {
                lblTotalProducts.Text = $"إجمالي المنتجات: {allProducts.Count}";

                int lowStockCount = allProducts.Count(p => p.CurrentStock < 5);
                lblLowStock.Text = $"منتجات أقل من الحد الأدنى: {lowStockCount}";

                lblLastUpdate.Text = $"آخر تحديث: {DateTime.Now:yyyy/MM/dd HH:mm}";
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            PerformSearch();
        }

        private void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            PerformSearch();
        }

        private void PerformSearch()
        {
            if (allProducts == null) return;

            string searchText = txtSearch.Text.Trim().ToLower();

            if (string.IsNullOrEmpty(searchText))
            {
                dgProducts.ItemsSource = allProducts;
            }
            else
            {
                var filteredProducts = allProducts.Where(p =>
                    p.ProductName.ToLower().Contains(searchText) ||
                    p.Barcode.ToLower().Contains(searchText)
                ).ToList();

                dgProducts.ItemsSource = filteredProducts;
            }
        }

        private void BtnShowAll_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = "";
            dgProducts.ItemsSource = allProducts;
        }

        private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
        {
            var addProductWindow = new AddEditProductWindow();
            if (addProductWindow.ShowDialog() == true)
            {
                LoadProducts(); // إعادة تحميل المنتجات
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var editProductWindow = new AddEditProductWindow(product.ProductId);
                if (editProductWindow.ShowDialog() == true)
                {
                    LoadProducts(); // إعادة تحميل المنتجات
                }
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var result = MessageBox.Show(
                    $"هل أنت متأكد من حذف المنتج '{product.ProductName}'؟\n\n" +
                    "تحذير: سيتم حذف جميع حركات المخزون المرتبطة بهذا المنتج!",
                    "تأكيد الحذف",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        // التحقق من وجود مخزون
                        if (product.CurrentStock > 0)
                        {
                            MessageBox.Show(
                                "لا يمكن حذف منتج يحتوي على مخزون.\n" +
                                "يرجى بيع أو تصريف المخزون أولاً.",
                                "تحذير",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }

                        // حذف المنتج
                        string deleteQuery = @"
                            DELETE FROM StockMovements WHERE ProductId = @ProductId;
                            DELETE FROM PurchaseInvoiceDetails WHERE ProductId = @ProductId;
                            DELETE FROM SalesInvoiceDetails WHERE ProductId = @ProductId;
                            DELETE FROM Products WHERE ProductId = @ProductId;";

                        var parameters = new Dictionary<string, object>
                        {
                            { "@ProductId", product.ProductId }
                        };

                        int rowsAffected = dbHelper.ExecuteNonQuery(deleteQuery, parameters);

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("تم حذف المنتج بنجاح!", "نجحت العملية",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadProducts();
                        }
                        else
                        {
                            MessageBox.Show("فشل في حذف المنتج!", "خطأ",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"خطأ في حذف المنتج:\n{ex.Message}", "خطأ",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void BtnDetails_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var detailsWindow = new ProductDetailsWindow(product.ProductId);
                detailsWindow.ShowDialog();
            }
        }

        private void BtnExportAll_Click(object sender, RoutedEventArgs e)
        {
            ExportProductsToExcel(allProducts, "كل المنتجات");
        }

        private void BtnExportLowStock_Click(object sender, RoutedEventArgs e)
        {
            var lowStockProducts = allProducts
                .Where(p => p.CurrentStock <= 5)
                .ToList();

            ExportProductsToExcel(lowStockProducts, "منتجات قليلة المخزون");
        }

        private void ExportProductsToExcel(List<ProductViewModel> products, string sheetName)
        {
            if (products == null || products.Count == 0)
            {
                MessageBox.Show("لا توجد بيانات للتصدير", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage())
                {
                    var ws = package.Workbook.Worksheets.Add(sheetName);

                    // ===== العناوين =====
                    ws.Cells[1, 1].Value = "الباركود";
                    ws.Cells[1, 2].Value = "اسم المنتج";
                    ws.Cells[1, 3].Value = "السعر";
                    ws.Cells[1, 4].Value = "الكمية المتاحة";
                    ws.Cells[1, 5].Value = "صورة المنتج";

                    int row = 2;

                    foreach (var p in products)
                    {
                        ws.Cells[row, 1].Value = p.Barcode;
                        ws.Cells[row, 2].Value = p.ProductName;
                        ws.Cells[row, 3].Value = p.ReferencePrice;
                        ws.Cells[row, 4].Value = p.CurrentStock;

                        // ✅ إضافة الصورة (إن وجدت)
                        if (p.ProductImage != null && p.ProductImage.Length > 0)
                        {
                            using (var stream = new MemoryStream(p.ProductImage))
                            {
                                var picture = ws.Drawings.AddPicture($"img_{row}", System.Drawing.Image.FromStream(stream));

                                // تحديد مكان الصورة داخل الشيت
                                picture.SetPosition(row - 1, 0, 4, 0); // العمود الخامس (index يبدأ من 0)
                                picture.SetSize(60, 60); // حجم الصورة
                            }
                        }

                        row++;
                    }

                    // ===== تنسيق الأعمدة =====
                    ws.Cells.AutoFitColumns();
                    ws.Row(1).Style.Font.Bold = true;

                    // نخلي عمود الصورة أوسع قليلًا
                    ws.Column(5).Width = 15;
                    ws.Row(1).Height = 20;

                    // ===== حفظ الملف =====
                    var saveDialog = new Microsoft.Win32.SaveFileDialog
                    {
                        Filter = "Excel Files|*.xlsx",
                        FileName = sheetName + ".xlsx"
                    };

                    if (saveDialog.ShowDialog() == true)
                    {
                        File.WriteAllBytes(saveDialog.FileName, package.GetAsByteArray());
                        MessageBox.Show("✅ تم تصدير الملف بنجاح!", "نجاح", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء التصدير:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportAllPdf_Click(object sender, RoutedEventArgs e)
        {
            var allStockProducts = allProducts
          .OrderByDescending(p => p.CurrentStock)
          .ToList();
            ExportProductsToPdf(allStockProducts, "تقرير كل المنتجات");
        }

        private void BtnExportLowStockPdf_Click(object sender, RoutedEventArgs e)
        {
            var lowStockProducts = allProducts
            .Where(p => p.CurrentStock <= 5)
            .OrderByDescending(p => p.CurrentStock)
            .ToList();


            ExportProductsToPdf(lowStockProducts, "تقرير المنتجات قليلة المخزون");
        }

        private void BtnExportInStockُExel_Click(object sender, RoutedEventArgs e)
        {
            var InStockProducts = allProducts
            .Where(p => p.CurrentStock > 0)
            .OrderByDescending(p => p.CurrentStock)
            .ToList();


            ExportProductsToExcel(InStockProducts, "تقرير المنتجات الموجوده");
        }


        private void BtnExportAvailableStockPdf_Click(object sender, RoutedEventArgs e)
        {
            var availableStockProducts = allProducts
                .Where(p => p.CurrentStock > 0)
                .OrderByDescending(p => p.CurrentStock)
                .ToList();

            ExportProductsToPdf(availableStockProducts, "تقرير المنتجات المتوفرة في المخزن");
        }

        private void ExportProductsToPdf(List<ProductViewModel> products, string title)
        {
            if (products == null || products.Count == 0)
            {
                MessageBox.Show("لا توجد بيانات للتصدير", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PDF Files|*.pdf",
                FileName = title.Replace(" ", "_") + ".pdf"
            };

            if (saveDialog.ShowDialog() != true) return;

            try
            {
                Document doc = new Document(PageSize.A4, 40, 40, 80, 50);
                PdfWriter writer = PdfWriter.GetInstance(doc, new FileStream(saveDialog.FileName, FileMode.Create));
                // (اختياري) بعض النسخ تسمح بهذا، لكن التحكم الفعلي في RTL يتم على الخلايا والجداول:
                // writer.RunDirection = PdfWriter.RUN_DIRECTION_RTL;
                doc.Open();

                // تحميل الخط العربي (تأكد وجود أحد هذه الخطوط على الجهاز)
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

                // === ترويسة الشركة (نضع النص داخل PdfPCell ضمن PdfPTable لندعم RunDirection) ===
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

                // === عنوان التقرير + التاريخ (ميلادي) ===
                string reportTitle = $"{title}\nتاريخ التقرير: {DateTime.Now.ToString("dd/MM/yyyy")}";
                PdfPTable reportTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell reportCell = new PdfPCell(new Phrase(FixArabicText(reportTitle), new Font(arabicFont, 14, Font.BOLD)))
                {
                    Border = Rectangle.NO_BORDER,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    PaddingTop = 10,
                    PaddingBottom = 20,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                reportTable.AddCell(reportCell);
                doc.Add(reportTable);

                // === الجدول الرئيسي ===
                PdfPTable table = new PdfPTable(4)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                // باركود، اسم المنتج (أكبر)، السعر، الكمية
                table.SetWidths(new float[] { 0.6f, 0.6f, 2f, 1.25f });

                AddHeaderCell(table, "الباركود", headerFont);
                AddHeaderCell(table, "اسم المنتج", headerFont);
                AddHeaderCell(table, "السعر", headerFont);
                AddHeaderCell(table, "الكمية", headerFont);

                bool alternate = false;
                foreach (var p in products)
                {
                    BaseColor rowColor = alternate ? new BaseColor(248, 248, 248) : BaseColor.WHITE;
                    alternate = !alternate;

                    AddCell(table, p.Barcode ?? "", normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, p.ProductName ?? "", normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, p.ReferencePrice.ToString("0.00"), normalFont, rowColor, Element.ALIGN_CENTER);
                    AddCell(table, p.CurrentStock.ToString(), normalFont, rowColor, Element.ALIGN_CENTER);
                }

                doc.Add(table);

                // مسافة صغيرة
                doc.Add(new Paragraph(" ", normalFont) { SpacingBefore = 15 });

                // === إجمالي المنتجات ===
                PdfPTable footerTable = new PdfPTable(1)
                {
                    WidthPercentage = 100,
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell footerCellcount = new PdfPCell(new Phrase(FixArabicText($"إجمالي عدد المنتجات: {products.Count} منتج"), new Font(arabicFont, 12, Font.BOLD, BaseColor.DARK_GRAY)))
                {
                    Border = Rectangle.TOP_BORDER,
                    BorderColor = BaseColor.GRAY,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    Padding = 10,
                    BackgroundColor = new BaseColor(250, 250, 250),
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                PdfPCell footerCellamount = new PdfPCell(new Phrase(FixArabicText($"إجمالي المبلغ: {products.Sum(p => p.CurrentStock * p.ReferencePrice)} منتج"), new Font(arabicFont, 12, Font.BOLD, BaseColor.DARK_GRAY)))
                {
                    Border = Rectangle.TOP_BORDER,
                    BorderColor = BaseColor.GRAY,
                    HorizontalAlignment = Element.ALIGN_RIGHT,
                    Padding = 10,
                    BackgroundColor = new BaseColor(250, 250, 250),
                    RunDirection = PdfWriter.RUN_DIRECTION_RTL
                };
                footerTable.AddCell(footerCellamount);
                footerTable.AddCell(footerCellcount);

                doc.Add(footerTable);

                // === تاريخ الطباعة (ميلادي) ===
                string printedAt = $"تم إنشاء هذا التقرير في: {DateTime.Now.ToString("dd/MM/yyyy HH:mm")}";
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

                MessageBox.Show("تم إنشاء التقرير بنجاح!", "نجاح", MessageBoxButton.OK, MessageBoxImage.Information);

                if (MessageBox.Show("هل تريد فتح الملف الآن؟", "فتح الملف", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(saveDialog.FileName) { UseShellExecute = true });
                    }
                    catch
                    {
                        // إذا لم يفتح تلقائياً تجاهل الخطأ
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء إنشاء التقرير:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== الدوال المساعدة (مُحسّنة) =====
        private void AddHeaderCell(PdfPTable table, string text, Font font)
        {
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = new BaseColor(41, 128, 185),
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 10,
                Border = Rectangle.BOX,
                BorderColor = BaseColor.WHITE,
                BorderWidth = 1,
                MinimumHeight = 25f,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }

        private void AddCell(PdfPTable table, string text, Font font, BaseColor bgColor, int align)
        {
            // نطبّق FixArabicText هنا للتأكد من أن كل النصوص العربية تعالج
            PdfPCell cell = new PdfPCell(new Phrase(FixArabicText(text), font))
            {
                BackgroundColor = bgColor,
                HorizontalAlignment = align,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 8,
                Border = Rectangle.BOX,
                BorderColor = BaseColor.LIGHT_GRAY,
                BorderWidth = 0.5f,
                MinimumHeight = 30f,
                NoWrap = false,
                RunDirection = PdfWriter.RUN_DIRECTION_RTL
            };
            table.AddCell(cell);
        }



        private string FixArabicText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            text = text.Trim();



            return text;
        }
        private void BtnExportMenu_Click(object sender, RoutedEventArgs e)
        {
            exportPopup.IsOpen = !exportPopup.IsOpen;
        }
        public void RefreshData_click(object sender, RoutedEventArgs e)
        {
            LoadProducts();
        }


        public void RefreshData()
        {
            LoadProducts();
        }


    }

    public class ProductService
    {
        private readonly DatabaseHelper _dbHelper;

        public ProductService()
        {
            _dbHelper = new DatabaseHelper();
        }

        /// <summary>
        /// الحصول على جميع المنتجات
        /// </summary>
        public List<Product> GetAllProducts()
        {
            try
            {
                string query = @"
            SELECT 
                p.ProductId,
                p.ProductName,
                p.Barcode,
                p.ReferencePrice,
                p.MinimumStock,
                p.CreatedDate,
                
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                AS CurrentStock,
                
                CASE 
                    WHEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END) > 0 
                    THEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity * ISNULL(sm.UnitCost, 0) ELSE 0 END) / 
                         SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END)
                    ELSE 0 
                END as AverageCost
                
            FROM Products p
            LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
            
            GROUP BY 
                p.ProductId, 
                p.ProductName, 
                p.Barcode, 
                p.ReferencePrice, 
                p.MinimumStock,
                p.CreatedDate
                
            ORDER BY p.ProductName";

                var dt = _dbHelper.ExecuteQuery(query);
                return ConvertDataTableToProducts(dt);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تحميل المنتجات: {ex.Message}");
            }
        }

        /// <summary>
        /// البحث عن المنتجات بالاسم أو الباركود
        /// </summary>

        public List<Product> SearchProducts(string searchText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(searchText))
                    return new List<Product>();

                string query = @"
            SELECT 
                p.ProductId,
                p.ProductName,
                p.Barcode,
                p.ReferencePrice,
                p.MinimumStock,
                p.CreatedDate,
                
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                AS CurrentStock,
                
                CASE 
                    WHEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END) > 0 
                    THEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity * ISNULL(sm.UnitCost, 0) ELSE 0 END) / 
                         SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END)
                    ELSE 0 
                END as AverageCost
                
            FROM Products p
            LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
            
            WHERE p.ProductName LIKE @SearchText 
               OR p.Barcode LIKE @SearchText
            
            GROUP BY 
                p.ProductId, 
                p.ProductName, 
                p.Barcode, 
                p.ReferencePrice, 
                p.MinimumStock,
                p.CreatedDate
                
            ORDER BY p.ProductName";

                var parameters = new Dictionary<string, object>
        {
            { "@SearchText", $"%{searchText}%" }
        };

                var dt = _dbHelper.ExecuteQuery(query, parameters);
                return ConvertDataTableToProducts(dt);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في البحث عن المنتجات: {ex.Message}");
            }
        }
        /// <summary>
        /// الحصول على منتج بالباركود
        /// </summary>
        public Product GetProductByBarcode(string barcode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(barcode))
                    return null;

                string query = @"
                   SELECT 
                        p.ProductId,
                        p.ProductName,
                        p.Barcode,
                        p.ReferencePrice,
                        p.CreatedDate,
                        ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                        ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                        AS CurrentStock,
                           CASE 
                               WHEN SUM(sm.Quantity) > 0 
                               THEN SUM(sm.Quantity * sm.UnitCost) / SUM(sm.Quantity)
                               ELSE 0 
                           END as AverageCost
                    FROM 
                        Products p
                    LEFT JOIN 
                        StockMovements sm ON p.ProductId = sm.ProductId
                    GROUP BY 
                        p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.CreatedDate
                    ORDER BY 
                        p.ProductName";

                var parameters = new Dictionary<string, object>
                {
                    { "@Barcode", barcode }
                };

                var dt = _dbHelper.ExecuteQuery(query, parameters);
                var products = ConvertDataTableToProducts(dt);
                return products.FirstOrDefault();
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في البحث بالباركود: {ex.Message}");
            }
        }

  
        /// <summary>
        /// إضافة منتج جديد
        /// </summary>
        public int AddProduct(Product product)
        {
            try
            {
                // التحقق من عدم تكرار الباركود
                if (IsBarcodeExists(product.Barcode))
                {
                    throw new Exception("الباركود موجود مسبقاً");
                }

                string query = @"
                    INSERT INTO Products (ProductName, Barcode, ReferencePrice, MinimumStock)
                    OUTPUT INSERTED.ProductId
                    VALUES (@ProductName, @Barcode, @ReferencePrice, @MinimumStock)";

                var parameters = new Dictionary<string, object>
                {
                    { "@ProductName", product.ProductName },
                    { "@Barcode", product.Barcode },
                    { "@ReferencePrice", product.ReferencePrice },
                    { "@MinimumStock", product.MinimumStock }
                };

                return Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في إضافة المنتج: {ex.Message}");
            }
        }

        /// <summary>
        /// تحديث منتج موجود
        /// </summary>
        public void UpdateProduct(Product product)
        {
            try
            {
                string query = @"
                    UPDATE Products 
                    SET ProductName = @ProductName,
                        Barcode = @Barcode,
                        ReferencePrice = @ReferencePrice,
                        MinimumStock = @MinimumStock
                    WHERE ProductId = @ProductId";

                var parameters = new Dictionary<string, object>
                {
                    { "@ProductId", product.ProductId },
                    { "@ProductName", product.ProductName },
                    { "@Barcode", product.Barcode },
                    { "@ReferencePrice", product.ReferencePrice },
                    { "@MinimumStock", product.MinimumStock }
                };

                _dbHelper.ExecuteNonQuery(query, parameters);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تحديث المنتج: {ex.Message}");
            }
        }

        /// <summary>
        /// حذف منتج
        /// </summary>
        public void DeleteProduct(int productId)
        {
            try
            {
                // التحقق من عدم وجود حركات مخزون للمنتج
                if (HasStockMovements(productId))
                {
                    throw new Exception("لا يمكن حذف المنتج لوجود حركات مخزون مرتبطة به");
                }

                string query = "DELETE FROM Products WHERE ProductId = @ProductId";
                var parameters = new Dictionary<string, object>
                {
                    { "@ProductId", productId }
                };

                _dbHelper.ExecuteNonQuery(query, parameters);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في حذف المنتج: {ex.Message}");
            }
        }

        /// <summary>
        /// التحقق من وجود باركود
        /// </summary>
        private bool IsBarcodeExists(string barcode)
        {
            string query = "SELECT COUNT(*) FROM Products WHERE Barcode = @Barcode";
            var parameters = new Dictionary<string, object>
            {
                { "@Barcode", barcode }
            };

            int count = Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
            return count > 0;
        }

        /// <summary>
        /// التحقق من وجود حركات مخزون للمنتج
        /// </summary>
        private bool HasStockMovements(int productId)
        {
            string query = "SELECT COUNT(*) FROM StockMovements WHERE ProductId = @ProductId";
            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            int count = Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
            return count > 0;
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة المنتجات
        /// </summary>
        private List<Product> ConvertDataTableToProducts(DataTable dt)
        {
            var products = new List<Product>();

            foreach (DataRow row in dt.Rows)
            {
                var product = new Product
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                    //MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                };

                // إضافة الكمية الحالية إذا متوفرة
                if (row.Table.Columns.Contains("CurrentStock"))
                {
                    product.CurrentStock = Convert.ToInt32(row["CurrentStock"]);
                }

                products.Add(product);
            }

            return products;
        }


    }


    public class ProductViewModel
    {
        public int ProductId { get; set; }
        public string Barcode { get; set; }
        public string ProductName { get; set; }
        public decimal ReferencePrice { get; set; }
        public int MinimumStock { get; set; }      // ✅ إضافة
        public int CurrentStock { get; set; }
        public decimal AverageCost { get; set; }
        public DateTime CreatedDate { get; set; }

        // خصائص الصورة
        private byte[] _productImage;
        private BitmapImage _imageSource;

        public byte[] ProductImage
        {
            get => _productImage;
            set
            {
                _productImage = value;
                LoadImageSource();
            }
        }

        public BitmapImage ImageSource
        {
            get => _imageSource;
            set => _imageSource = value;
        }

        public bool HasImage => _productImage != null && _productImage.Length > 0;

        private void LoadImageSource()
        {
            if (_productImage == null || _productImage.Length == 0)
            {
                _imageSource = null;
                return;
            }

            try
            {
                using (var ms = new System.IO.MemoryStream(_productImage))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = ms;
                    bitmap.DecodePixelWidth = 60;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    _imageSource = bitmap;
                }
            }
            catch
            {
                _imageSource = null;
            }
        }
    }
}