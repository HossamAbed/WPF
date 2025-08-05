using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Threading;
using WarehouseSystem.Data;

namespace WarehouseSystem
{
    public partial class MainWindow : Window
    {
        private DatabaseHelper dbHelper;
        private DispatcherTimer timer;

        public MainWindow()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();

            // تهيئة قاعدة البيانات
            try
            {
               // DatabaseInitializer.Initialize();
                LoadDashboardData();
                InitializeTimer();
                lblStatus.Text = "تم تحميل البرنامج بنجاح";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تهيئة البرنامج:\n{ex.Message}", "خطأ خطير",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "خطأ في التهيئة";
            }
        }

        private void InitializeTimer()
        {
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(30); // تحديث كل 30 ثانية
            timer.Tick += Timer_Tick;
            timer.Start();

            // تحديث فوري للوقت
            UpdateDateTime();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            UpdateDateTime();
            // يمكن إضافة تحديثات دورية أخرى هنا
        }

        private void UpdateDateTime()
        {
            lblDateTime.Text = DateTime.Now.ToString("yyyy/MM/dd - HH:mm:ss");
        }

        private void LoadDashboardData()
        {
            try
            {
                LoadStatistics();
                LoadRecentActivities();
                lblLastUpdate.Text = $"آخر تحديث: {DateTime.Now:yyyy/MM/dd HH:mm}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل بيانات لوحة التحكم:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void LoadStatistics()
        {
            // عدد المنتجات الإجمالي
            string productsQuery = "SELECT COUNT(*) FROM Products";
            object productsResult = dbHelper.ExecuteScalar(productsQuery);
            lblTotalProducts.Text = productsResult?.ToString() ?? "0";

            // قيمة المخزون
            string stockValueQuery = @"
                SELECT ISNULL(SUM(sm.RemainingQuantity * sm.UnitCost), 0) as StockValue
                FROM StockMovements sm
                WHERE sm.RemainingQuantity > 0";
            object stockValueResult = dbHelper.ExecuteScalar(stockValueQuery);
            decimal stockValue = Convert.ToDecimal(stockValueResult ?? 0);
            lblStockValue.Text = stockValue.ToString("F2") + " ج.م";

            // المنتجات المنخفضة
            string lowStockQuery = @"
                SELECT COUNT(DISTINCT p.ProductId)
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId AND sm.RemainingQuantity > 0
                GROUP BY p.ProductId
                HAVING ISNULL(SUM(sm.RemainingQuantity), 0) < 5";
            object lowStockResult = dbHelper.ExecuteScalar(lowStockQuery);
            lblLowStockProducts.Text = lowStockResult?.ToString() ?? "0";

            // فواتير اليوم
            string todayInvoicesQuery = @"
                SELECT COUNT(*) 
                FROM (
                    SELECT InvoiceId FROM PurchaseInvoices WHERE CAST(InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                    UNION ALL
                    SELECT InvoiceId FROM SalesInvoices WHERE CAST(InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                ) as TodayInvoices";
            object todayInvoicesResult = dbHelper.ExecuteScalar(todayInvoicesQuery);
            lblTodayInvoices.Text = todayInvoicesResult?.ToString() ?? "0";
        }

        private void LoadRecentActivities()
        {
            try
            {
                string query = @"
                    SELECT TOP 10 * FROM (
                        SELECT 
                            pi.InvoiceDate as Time,
                            'شراء' as Type,
                            'فاتورة شراء رقم ' + pi.InvoiceNumber + ' من ' + s.SupplierName as Description,
                            pi.TotalAmount as Amount
                        FROM PurchaseInvoices pi
                        INNER JOIN Suppliers s ON pi.SupplierId = s.SupplierId
                        WHERE CAST(pi.InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                        
                        UNION ALL
                        
                        SELECT 
                            si.InvoiceDate as Time,
                            'بيع' as Type,
                            'فاتورة بيع رقم ' + si.InvoiceNumber + ' للعميل ' + c.CustomerName as Description,
                            si.TotalAmount as Amount
                        FROM SalesInvoices si
                        INNER JOIN Customers c ON si.CustomerId = c.CustomerId
                        WHERE CAST(si.InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                    ) as Activities
                    ORDER BY Time DESC";

                DataTable dt = dbHelper.ExecuteQuery(query);

                var activities = new List<RecentActivity>();

                foreach (DataRow row in dt.Rows)
                {
                    activities.Add(new RecentActivity
                    {
                        Time = Convert.ToDateTime(row["Time"]),
                        Type = row["Type"].ToString(),
                        Description = row["Description"].ToString(),
                        Amount = Convert.ToDecimal(row["Amount"])
                    });
                }

                dgRecentActivities.ItemsSource = activities;
            }
            catch (Exception ex)
            {
                // في حالة عدم وجود بيانات، عرض قائمة فارغة
                dgRecentActivities.ItemsSource = new List<RecentActivity>();
            }
        }

        // معالجات القوائم
        //private void MenuItem_Backup_Click(object sender, RoutedEventArgs e)
        //{
        //    try
        //    {
        //        //string backupPath = DatabaseHelper.CreateBackup();
        //        MessageBox.Show($"تم إنشاء نسخة احتياطية بنجاح في:\n{backupPath}", "نجحت العملية",
        //            MessageBoxButton.OK, MessageBoxImage.Information);
        //        lblStatus.Text = "تم إنشاء نسخة احتياطية";
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"خطأ في إنشاء النسخة الاحتياطية:\n{ex.Message}", "خطأ",
        //            MessageBoxButton.OK, MessageBoxImage.Error);
        //        lblStatus.Text = "فشل في إنشاء النسخة الاحتياطية";
        //    }
        //}

        private void MenuItem_Import_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("وظيفة الاستيراد ستتوفر قريباً", "قريباً",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuItem_Exit_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("هل أنت متأكد من الخروج من البرنامج؟", "تأكيد الخروج",
                MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                Application.Current.Shutdown();
            }
        }

        private void MenuItem_Refresh_Click(object sender, RoutedEventArgs e)
        {
            LoadDashboardData();

            // تحديث تاب المنتجات إذا كان مفتوحاً
            if (tabProducts.IsSelected && productsControl != null)
            {
                productsControl.RefreshData();
            }

            lblStatus.Text = "تم تحديث البيانات";
        }

        private void MenuItem_Dashboard_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabDashboard;
        }

        private void MenuItem_StockReport_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabReports;
            MessageBox.Show("تقرير المخزون سيتوفر قريباً", "قريباً",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuItem_SalesReport_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabReports;
            MessageBox.Show("تقرير المبيعات سيتوفر قريباً", "قريباً",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuItem_ProfitReport_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabReports;
            MessageBox.Show("تقرير الأرباح سيتوفر قريباً", "قريباً",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuItem_About_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                "نظام إدارة المخازن\n" +
                "الإصدار 1.0\n\n" +
                "نظام شامل لإدارة المخازن والمواد الغذائية\n" +
                "يتضمن إدارة المنتجات، الفواتير، والتقارير\n\n" +
                "تم تطويره باستخدام C# و WPF",
                "حول البرنامج",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        protected override void OnClosed(EventArgs e)
        {
            timer?.Stop();
            base.OnClosed(e);
        }
    }

    // فئة مساعدة للأنشطة الحديثة
    public class RecentActivity
    {
        public DateTime Time { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
    }
}