using Microsoft.Win32;
using Org.BouncyCastle.Crypto.Utilities;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using WarehouseSystem.Data;
using WarehouseSystem.Models;
using WarehouseSystem.Services;

namespace WarehouseSystem.Views
{
    public partial class ReportsView : UserControl
    {
        private readonly DatabaseHelper dbHelper;
        private readonly ReportService reportService;
        private DataTable currentReportData;
        private string currentReportType = "";
        private List<ProductDisplayItem> allProducts = new List<ProductDisplayItem>();
        private bool isUpdatingComboBox = false;
        public ReportsView()
        {

            InitializeComponent();
            dbHelper = new DatabaseHelper();
            reportService = new ReportService();

            // إضافة TextChanged event للComboBox
            cbProduct.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(CbProduct_TextChanged));

            LoadInitialData();
        }

        private void CbProduct_Loaded(object sender, RoutedEventArgs e)
        {
            var comboBox = sender as ComboBox;
            var textBox = comboBox.Template.FindName("PART_EditableTextBox", comboBox) as TextBox;
            if (textBox != null)
            {
                textBox.TextChanged += CbProduct_TextChanged;
            }
        }
        private void LoadInitialData()
        {
            try
            {
                // تحميل قائمة المنتجات في ComboBox
                LoadProducts();

                // تعيين التاريخ الافتراضي (آخر 30 يوم)
                dpFromDate.SelectedDate = DateTime.Now.AddDays(-30);
                dpToDate.SelectedDate = DateTime.Now;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل البيانات الأولية: {ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadProducts()
        {
            try
            {
                var products = reportService.GetProducts();
                allProducts.Clear();

                // إضافة خيار "جميع المنتجات"
                allProducts.Add(new ProductDisplayItem());

                // إضافة باقي المنتجات
                foreach (var product in products)
                {
                    allProducts.Add(new ProductDisplayItem(product));
                }

                // تعيين المصدر الأولي
                cbProduct.ItemsSource = allProducts;
                cbProduct.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل المنتجات: {ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        #region معالجات أزرار التقارير

        private void StockMovementReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "StockMovement";
            ShowStockMovementReport();
        }

        private void DailySalesReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "DailySales";
            ShowDailySalesReport();
        }

        private void TopProductsReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "TopProducts";
            ShowTopProductsReport();
        }

        private void CustomersReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "Customers";
            ShowCustomersReport();
        }

        private void SuppliersReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "Suppliers";
            ShowSuppliersReport();
        }

        private void ProfitReport_Click(object sender, RoutedEventArgs e)
        {
            currentReportType = "Profit";
            ShowProfitReport();
        }

        #endregion

        #region وظائف مساعدة

        private void SetReportTitle(string title)
        {
            lblReportTitle.Text = title;
        }

        private void ShowLoadingMessage()
        {
            lblReportStatus.Text = "جاري تحميل البيانات...";
            welcomePanel.Visibility = Visibility.Visible;
            dgReportData.Visibility = Visibility.Collapsed;
            statisticsPanel.Visibility = Visibility.Collapsed;
            btnExportPDF.IsEnabled = false;
            btnExportExcel.IsEnabled = false;
        }

        private void ShowReportData()
        {
            if (currentReportData != null && currentReportData.Rows.Count > 0)
            {
                dgReportData.ItemsSource = currentReportData.DefaultView;
                welcomePanel.Visibility = Visibility.Collapsed;
                dgReportData.Visibility = Visibility.Visible;
                btnExportPDF.IsEnabled = true;
                btnExportExcel.IsEnabled = true;
                lblReportStatus.Text = "تم تحميل البيانات بنجاح";
            }
            else
            {
                ShowNoDataMessage();
            }

            UpdateLastUpdateTime();
        }

        private void ShowNoDataMessage()
        {
            dgReportData.ItemsSource = null;
            dgReportData.Visibility = Visibility.Collapsed;
            welcomePanel.Visibility = Visibility.Visible;
            statisticsPanel.Visibility = Visibility.Collapsed;
            lblReportStatus.Text = "لا توجد بيانات للعرض في الفترة المحددة";
            btnExportPDF.IsEnabled = false;
            btnExportExcel.IsEnabled = false;
        }

        private void ShowErrorMessage(string message)
        {
            MessageBox.Show(message, "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            lblReportStatus.Text = "حدث خطأ في تحميل التقرير";
        }

        private void UpdateReportStatistics(int recordCount, string itemType)
        {
            lblRecordCount.Text = $"عدد السجلات: {recordCount} {itemType}";
        }

        private void ShowStatistics(Dictionary<string, object> stats)
        {
            statisticsGrid.Children.Clear();
            statisticsGrid.Columns = stats.Count;

            foreach (var stat in stats)
            {
                var border = new Border
                {
                    Background = System.Windows.Media.Brushes.White,
                    BorderBrush = System.Windows.Media.Brushes.LightGray,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new System.Windows.CornerRadius(4),
                    Padding = new Thickness(15),
                    Margin = new Thickness(5)
                };

                var stackPanel = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                var titleBlock = new TextBlock
                {
                    Text = stat.Key,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 5)
                };

                var valueBlock = new TextBlock
                {
                    Text = stat.Value.ToString(),
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = System.Windows.Media.Brushes.Green,
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                stackPanel.Children.Add(titleBlock);
                stackPanel.Children.Add(valueBlock);
                border.Child = stackPanel;

                statisticsGrid.Children.Add(border);
            }

            statisticsPanel.Visibility = Visibility.Visible;
        }

        private void UpdateLastUpdateTime()
        {
            lblLastUpdate.Text = $"آخر تحديث: {DateTime.Now:yyyy/MM/dd HH:mm}";
        }

        private int GetSelectedProductId()
        {
            if (cbProduct.SelectedItem is ProductDisplayItem selectedItem)
            {
                return selectedItem.ProductId;
            }

            // إذا لم يتم اختيار شيء، جرب البحث بالنص المكتوب
            var searchText = cbProduct.Text?.Trim();
            if (!string.IsNullOrEmpty(searchText))
            {
                var matchedProduct = allProducts.FirstOrDefault(p =>
                    p.DisplayText.Equals(searchText, StringComparison.OrdinalIgnoreCase) ||
                    p.ProductName.Equals(searchText, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(p.Barcode) && p.Barcode.Equals(searchText, StringComparison.OrdinalIgnoreCase)));

                if (matchedProduct != null)
                {
                    return matchedProduct.ProductId;
                }
            }

            return 0; // افتراضي: جميع المنتجات
        }
        #endregion

        #region معالجات الأحداث

        private void ApplyFilters_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(currentReportType))
            {
                RefreshCurrentReport();
            }
        }

        private void RefreshReport_Click(object sender, RoutedEventArgs e)
        {
            RefreshCurrentReport();
        }

        private void RefreshCurrentReport()
        {
            switch (currentReportType)
            {
                case "StockMovement":
                    ShowStockMovementReport();
                    break;
                case "DailySales":
                    ShowDailySalesReport();
                    break;
                case "TopProducts":
                    ShowTopProductsReport();
                    break;
                case "Customers":
                    ShowCustomersReport();
                    break;
                case "Suppliers":
                    ShowSuppliersReport();
                    break;
                case "Profit":
                    ShowProfitReport();
                    break;
            }
        }

        private void ExportToPDF_Click(object sender, RoutedEventArgs e)
        {
            if (currentReportData == null || currentReportData.Rows.Count == 0)
            {
                MessageBox.Show("لا توجد بيانات لتصديرها", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog saveDialog = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                DefaultExt = "pdf",
                FileName = $"{GetReportFileName()}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
            };

            if (saveDialog.ShowDialog() == true)
            {
                try
                {
                    var exporter = new ReportExporter();
                    exporter.ExportToPDF(currentReportData, lblReportTitle.Text, saveDialog.FileName);
                    MessageBox.Show("تم تصدير التقرير بنجاح", "نجحت العملية", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في تصدير PDF: {ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportToExcel_Click(object sender, RoutedEventArgs e)
        {
            if (currentReportData == null || currentReportData.Rows.Count == 0)
            {
                MessageBox.Show("لا توجد بيانات لتصديرها", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog saveDialog = new SaveFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                DefaultExt = "xlsx",
                FileName = $"{GetReportFileName()}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (saveDialog.ShowDialog() == true)
            {
                try
                {
                    var exporter = new ReportExporter();
                    exporter.ExportToExcel(currentReportData, lblReportTitle.Text, saveDialog.FileName);
                    MessageBox.Show("تم تصدير التقرير بنجاح", "نجحت العملية", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في تصدير Excel: {ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private string GetReportFileName()
        {
            return currentReportType switch
            {
                "StockMovement" => "تقرير_حركة_المخزون",
                "DailySales" => "تقرير_المبيعات_اليومية",
                "TopProducts" => "تقرير_أفضل_المنتجات",
                "Customers" => "تقرير_العملاء",
                "Suppliers" => "تقرير_الموردين",
                "Profit" => "تقرير_الأرباح",
                _ => "تقرير"
            };
        }

        #endregion

        public void RefreshData()
        {
            LoadProducts();
            if (!string.IsNullOrEmpty(currentReportType))
            {
                RefreshCurrentReport();
            }
        }



        private void ShowStockMovementReport()
        {
            try
            {
                SetReportTitle("📈 تقرير حركة المخزون");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;
                var productId = GetSelectedProductId();

                currentReportData = reportService.GetStockMovementReport(fromDate, toDate, productId);

                ConfigureStockMovementGrid();
                ShowReportData();

                UpdateReportStatistics(currentReportData.Rows.Count, "حركة مخزون");
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير حركة المخزون: {ex.Message}");
            }
        }

        private void ShowDailySalesReport()
        {
            try
            {
                SetReportTitle("💰 تقرير المبيعات اليومية");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;

                currentReportData = reportService.GetDailySalesReport(fromDate, toDate);

                ConfigureDailySalesGrid();
                ShowReportData();

                // حساب إجمالي المبيعات
                var totalSales = currentReportData.AsEnumerable()
                    .Sum(row => Convert.ToDecimal(row["TotalAmount"]));

                ShowStatistics(new Dictionary<string, object>
                {
                    { "عدد الأيام", currentReportData.Rows.Count },
                    { "إجمالي المبيعات", totalSales.ToString("F2") + " ج.م" },
                    { "متوسط المبيعات اليومية", (currentReportData.Rows.Count > 0 ? totalSales / currentReportData.Rows.Count : 0).ToString("F2") + " ج.م" }
                });
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير المبيعات اليومية: {ex.Message}");
            }
        }

        private void ShowTopProductsReport()
        {
            try
            {
                SetReportTitle("🏆 تقرير أفضل المنتجات مبيعاً");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;

                currentReportData = reportService.GetTopProductsReport(fromDate, toDate);

                ConfigureTopProductsGrid();
                ShowReportData();

                UpdateReportStatistics(currentReportData.Rows.Count, "منتج");
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير أفضل المنتجات: {ex.Message}");
            }
        }

        private void ShowCustomersReport()
        {
            try
            {
                SetReportTitle("👥 تقرير مبيعات العملاء");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;

                currentReportData = reportService.GetCustomersReport(fromDate, toDate);

                ConfigureCustomersGrid();
                ShowReportData();

                var totalAmount = currentReportData.AsEnumerable()
                    .Sum(row => Convert.ToDecimal(row["TotalAmount"]));

                ShowStatistics(new Dictionary<string, object>
                {
                    { "عدد العملاء", currentReportData.Rows.Count },
                    { "إجمالي المبيعات", totalAmount.ToString("F2") + " ج.م" }
                });
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير العملاء: {ex.Message}");
            }
        }

        private void ShowSuppliersReport()
        {
            try
            {
                SetReportTitle("🏪 تقرير تحليل الموردين");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;

                currentReportData = reportService.GetSuppliersReport(fromDate, toDate);

                ConfigureSuppliersGrid();
                ShowReportData();

                var totalAmount = currentReportData.AsEnumerable()
                    .Sum(row => Convert.ToDecimal(row["TotalAmount"]));

                ShowStatistics(new Dictionary<string, object>
                {
                    { "عدد الموردين", currentReportData.Rows.Count },
                    { "إجمالي المشتريات", totalAmount.ToString("F2") + " ج.م" }
                });
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير الموردين: {ex.Message}");
            }
        }

        private void ShowProfitReport()
        {
            try
            {
                SetReportTitle("📊 تقرير الأرباح");
                ShowLoadingMessage();

                var fromDate = dpFromDate.SelectedDate ?? DateTime.Now.AddDays(-30);
                var toDate = dpToDate.SelectedDate ?? DateTime.Now;

                currentReportData = reportService.GetProfitReport(fromDate, toDate);

                ConfigureProfitGrid();
                ShowReportData();

                var totalProfit = currentReportData.AsEnumerable()
                    .Sum(row => Convert.ToDecimal(row["Profit"]));

                var totalSales = currentReportData.AsEnumerable()
                    .Sum(row => Convert.ToDecimal(row["SalesAmount"]));

                ShowStatistics(new Dictionary<string, object>
                {
                    { "عدد المنتجات", currentReportData.Rows.Count },
                    { "إجمالي المبيعات", totalSales.ToString("F2") + " ج.م" },
                    { "إجمالي الأرباح", totalProfit.ToString("F2") + " ج.م" },
                    { "نسبة الربح", (totalSales > 0 ? (totalProfit / totalSales * 100) : 0).ToString("F1") + "%" }
                });
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"خطأ في تقرير الأرباح: {ex.Message}");
            }
        }




        #region إعداد أعمدة الـ DataGrid

        private void ConfigureStockMovementGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "اسم المنتج", Binding = new System.Windows.Data.Binding("ProductName"), Width = new DataGridLength(200) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "نوع الحركة", Binding = new System.Windows.Data.Binding("MovementType"), Width = new DataGridLength(80) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الكمية", Binding = new System.Windows.Data.Binding("Quantity"), Width = new DataGridLength(80) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "سعر الوحدة", Binding = new System.Windows.Data.Binding("UnitCost") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الكمية المتبقية", Binding = new System.Windows.Data.Binding("RemainingQuantity"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "التاريخ", Binding = new System.Windows.Data.Binding("MovementDate") { StringFormat = "{0:yyyy/MM/dd HH:mm}" }, Width = new DataGridLength(130) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "المرجع", Binding = new System.Windows.Data.Binding("ReferenceInfo"), Width = new DataGridLength(150) });
        }

        private void ConfigureDailySalesGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "التاريخ", Binding = new System.Windows.Data.Binding("SaleDate") { StringFormat = "{0:yyyy/MM/dd}" }, Width = new DataGridLength(120) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "عدد الفواتير", Binding = new System.Windows.Data.Binding("InvoicesCount"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "إجمالي المبيعات", Binding = new System.Windows.Data.Binding("TotalAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(120) });
        }

        private void ConfigureTopProductsGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "#", Binding = new System.Windows.Data.Binding("Rank"), Width = new DataGridLength(50) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "اسم المنتج", Binding = new System.Windows.Data.Binding("ProductName"), Width = new DataGridLength(250) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الكمية المباعة", Binding = new System.Windows.Data.Binding("TotalQuantity"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "إجمالي المبيعات", Binding = new System.Windows.Data.Binding("TotalAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(120) });
        }

        private void ConfigureCustomersGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "اسم العميل", Binding = new System.Windows.Data.Binding("CustomerName"), Width = new DataGridLength(200) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الهاتف", Binding = new System.Windows.Data.Binding("Phone"), Width = new DataGridLength(120) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "عدد الفواتير", Binding = new System.Windows.Data.Binding("InvoicesCount"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "إجمالي المبيعات", Binding = new System.Windows.Data.Binding("TotalAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(120) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "آخر شراء", Binding = new System.Windows.Data.Binding("LastPurchaseDate") { StringFormat = "{0:yyyy/MM/dd}" }, Width = new DataGridLength(100) });
        }

        private void ConfigureSuppliersGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "اسم المورد", Binding = new System.Windows.Data.Binding("SupplierName"), Width = new DataGridLength(200) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الهاتف", Binding = new System.Windows.Data.Binding("Phone"), Width = new DataGridLength(120) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "عدد الفواتير", Binding = new System.Windows.Data.Binding("InvoicesCount"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "إجمالي المشتريات", Binding = new System.Windows.Data.Binding("TotalAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(120) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "آخر فاتورة", Binding = new System.Windows.Data.Binding("LastInvoiceDate") { StringFormat = "{0:yyyy/MM/dd}" }, Width = new DataGridLength(100) });
        }

        private void ConfigureProfitGrid()
        {
            dgReportData.Columns.Clear();
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "اسم المنتج", Binding = new System.Windows.Data.Binding("ProductName"), Width = new DataGridLength(200) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "كمية المبيعات", Binding = new System.Windows.Data.Binding("SoldQuantity"), Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "مبيعات", Binding = new System.Windows.Data.Binding("SalesAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "تكلفة", Binding = new System.Windows.Data.Binding("CostAmount") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "الربح", Binding = new System.Windows.Data.Binding("Profit") { StringFormat = "{0:F2} ج.م" }, Width = new DataGridLength(100) });
            dgReportData.Columns.Add(new DataGridTextColumn { Header = "نسبة الربح %", Binding = new System.Windows.Data.Binding("ProfitPercentage") { StringFormat = "{0:F1}%" }, Width = new DataGridLength(100) });
        }


        // تعديل دالة LoadProducts
        //private void LoadProducts()
        //{
        //    try
        //    {
        //        var products = reportService.GetProducts();
        //        allProducts.Clear();

        //        // إضافة خيار "جميع المنتجات"
        //        allProducts.Add(new ProductDisplayItem());

        //        // إضافة باقي المنتجات
        //        foreach (var product in products)
        //        {
        //            allProducts.Add(new ProductDisplayItem(product));
        //        }

        //        // تعيين المصدر الأولي
        //        cbProduct.ItemsSource = allProducts;
        //        cbProduct.SelectedIndex = 0;
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"خطأ في تحميل المنتجات: {ex.Message}", "خطأ",
        //            MessageBoxButton.OK, MessageBoxImage.Warning);
        //    }
        //}

        // معالج تغيير النص في الـ ComboBox
        private void CbProduct_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (isUpdatingComboBox) return;

            // الحصول على ComboBox من TextBox
            var textBox = sender as TextBox;
            var comboBox = textBox?.TemplatedParent as ComboBox ?? sender as ComboBox;

            if (comboBox == null) return;

            var searchText = comboBox.Text.Trim();

            if (string.IsNullOrEmpty(searchText))
            {
                // إذا كان النص فارغ، أظهر جميع المنتجات
                isUpdatingComboBox = true;
                comboBox.ItemsSource = allProducts;
                comboBox.IsDropDownOpen = false;
                isUpdatingComboBox = false;
                return;
            }

            // البحث في المنتجات
            var filteredProducts = FilterProducts(searchText);

            if (filteredProducts.Any())
            {
                isUpdatingComboBox = true;
                comboBox.ItemsSource = filteredProducts;
                comboBox.IsDropDownOpen = true;
                isUpdatingComboBox = false;
            }
            else
            {
                // لا توجد نتائج
                isUpdatingComboBox = true;
                comboBox.IsDropDownOpen = false;
                isUpdatingComboBox = false;
            }
        }


        // دالة البحث والفلترة
        private List<ProductDisplayItem> FilterProducts(string searchText)
        {
            var results = new List<ProductDisplayItem>();

            // البحث بالاسم
            var nameMatches = allProducts.Where(p =>
                p.ProductName.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();

            // البحث بالباركود
            var barcodeMatches = allProducts.Where(p =>
                !string.IsNullOrEmpty(p.Barcode) &&
                p.Barcode.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();

            // دمج النتائج (الباركود أولاً، ثم الاسم)
            results.AddRange(barcodeMatches);
            results.AddRange(nameMatches.Where(n => !barcodeMatches.Contains(n)));

            // إضافة خيار "جميع المنتجات" إذا كان البحث يحتويه
            var allProductsItem = allProducts.FirstOrDefault(p => p.ProductId == 0);
            if (allProductsItem != null &&
                allProductsItem.ProductName.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            {
                results.Insert(0, allProductsItem);
            }

            return results.Take(10).ToList(); // أقصى 10 نتائج
        }


        // معالج الضغط على المفاتيح
        private void CbProduct_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var comboBox = sender as ComboBox;

            switch (e.Key)
            {
                case Key.Enter:
                    // عند الضغط على Enter، اختر أول عنصر إذا كان موجود
                    if (comboBox.Items.Count > 0 && comboBox.SelectedIndex == -1)
                    {
                        comboBox.SelectedIndex = 0;
                    }
                    // تطبيق الفلتر تلقائياً
                    if (!string.IsNullOrEmpty(currentReportType))
                    {
                        RefreshCurrentReport();
                    }
                    e.Handled = true;
                    break;

                case Key.Escape:
                    // عند الضغط على Escape، امسح النص واعرض جميع المنتجات
                    comboBox.Text = "";
                    comboBox.SelectedIndex = 0;
                    e.Handled = true;
                    break;
            }
        }

        // معالج تغيير الاختيار
        private void CbProduct_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isUpdatingComboBox) return;

            var comboBox = sender as ComboBox;
            if (comboBox.SelectedItem is ProductDisplayItem selectedItem)
            {
                isUpdatingComboBox = true;

                // تعيين العنصر المحدد والنص معًا
                comboBox.SelectedItem = selectedItem;
                comboBox.Text = selectedItem.DisplayText;

                isUpdatingComboBox = false;

                // لو عايز تطبق الفلتر على طول
                if (!string.IsNullOrEmpty(currentReportType))
                {
                    RefreshCurrentReport();
                }
            }
        }

        // تحديث دالة GetSelectedProductId
        //private int GetSelectedProductId()
        //{
        //    if (cbProduct.SelectedItem is ProductDisplayItem selectedItem)
        //    {
        //        return selectedItem.ProductId;
        //    }

        //    // إذا لم يتم اختيار شيء، جرب البحث بالنص المكتوب
        //    var searchText = cbProduct.Text?.Trim();
        //    if (!string.IsNullOrEmpty(searchText))
        //    {
        //        var matchedProduct = allProducts.FirstOrDefault(p =>
        //            p.DisplayText.Equals(searchText, StringComparison.OrdinalIgnoreCase) ||
        //            p.ProductName.Equals(searchText, StringComparison.OrdinalIgnoreCase) ||
        //            (!string.IsNullOrEmpty(p.Barcode) && p.Barcode.Equals(searchText, StringComparison.OrdinalIgnoreCase)));

        //        if (matchedProduct != null)
        //        {
        //            return matchedProduct.ProductId;
        //        }
        //    }

        //    return 0; // افتراضي: جميع المنتجات
        //}



    }

    // إضافة هذه الخصائص في أول الكلاس ReportsView

    // كلاس مساعد لعرض المنتجات
    public class ProductDisplayItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public string Barcode { get; set; }
        public string DisplayText { get; set; }
        public Visibility BarcodeVisibility => !string.IsNullOrEmpty(Barcode) ? Visibility.Visible : Visibility.Collapsed;

        public ProductDisplayItem(Product product)
        {
            ProductId = product.ProductId;
            ProductName = product.ProductName;
            Barcode = product.Barcode;

            // تكوين النص المعروض
            if (!string.IsNullOrEmpty(Barcode))
                DisplayText = $"{ProductName} - {Barcode}";
            else
                DisplayText = ProductName;
        }

        // كونستركتور للعنصر "جميع المنتجات"
        public ProductDisplayItem()
        {
            ProductId = 0;
            ProductName = "جميع المنتجات";
            Barcode = "";
            DisplayText = "جميع المنتجات";
        }


// تعديل دالة LoadProducts



    }


}
#endregion




