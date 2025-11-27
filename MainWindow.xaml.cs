using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WarehouseSystem.Data;

namespace WarehouseSystem
{
    public partial class MainWindow : Window
    {
        private DatabaseHelper dbHelper;
        private DispatcherTimer timer;
        private bool isLoading = false; // منع التحديث المتعدد

        public MainWindow()
        {
            FixAllRemainingQuantitiesOnStartup();
            InitializeComponent();
            dbHelper = new DatabaseHelper();

            // تفعيل سحب النافذة
            this.MouseLeftButtonDown += (sender, e) => this.DragMove();
            var dbInit = new DatabaseInitializer();
            LoadDashboardDataAsync();
            dbInit.InitializeDatabase();

            // تهيئة البرنامج بشكل محسن
            // InitializeApplication();
        }

       

        #region تحميل البيانات المحسن

        private async Task LoadDashboardDataAsync()
        {
            if (isLoading) return; // منع التحديث المتعدد

            isLoading = true;

            try
            {
                // إظهار حالة التحميل
                Dispatcher.Invoke(() =>
                {
                    ShowLoadingAnimation();
                    lblStatus.Text = "جاري تحديث البيانات...";
                });

                // تحميل الإحصائيات بشكل متسلسل ومنتظر
                await LoadStatisticsAsync();

                // تأخير قصير للتأكد من اكتمال العمليات السابقة
                await Task.Delay(200);

                // تحميل الأنشطة الحديثة
                await LoadRecentActivitiesAsync();

                // تحديث وقت آخر تحديث
                Dispatcher.Invoke(() =>
                {
                    lblLastUpdate.Text = $"آخر تحديث: {DateTime.Now:yyyy/MM/dd HH:mm:ss}";
                    HideLoadingAnimation();
                    lblStatus.Text = "تم تحديث البيانات بنجاح";
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show($"خطأ في تحميل بيانات لوحة التحكم:\n{ex.Message}", "خطأ",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    HideLoadingAnimation();
                    lblStatus.Text = "خطأ في تحديث البيانات";
                });
            }
            finally
            {
                isLoading = false;
            }
        }

        private async Task LoadStatisticsAsync()
        {
            // تحميل كل إحصائية بشكل منفصل مع معالجة الأخطاء

            // عدد المنتجات الإجمالي
            try
            {
                await Task.Run(() =>
                {
                    string productsQuery = "SELECT COUNT(*) FROM Products";
                    object productsResult = dbHelper.ExecuteScalar(productsQuery);
                    int totalProducts = Convert.ToInt32(productsResult ?? 0);

                    Dispatcher.Invoke(() => AnimateCounter(lblTotalProducts, totalProducts));
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => lblTotalProducts.Text = "خطأ");
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل عدد المنتجات: {ex.Message}");
            }

            // قيمة المخزون
            try
            {
                await Task.Run(() =>
                {
                    string stockValueQuery = @"
                        SELECT ISNULL(SUM(sm.RemainingQuantity * sm.UnitCost), 0) as StockValue
                        FROM StockMovements sm
                        WHERE sm.RemainingQuantity > 0 AND sm.MovementType = 'IN'";
                    object stockValueResult = dbHelper.ExecuteScalar(stockValueQuery);
                    decimal stockValue = Convert.ToDecimal(stockValueResult ?? 0);

                    Dispatcher.Invoke(() => AnimateDecimalCounter(lblStockValue, stockValue, " ج.م"));
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => lblStockValue.Text = "خطأ");
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل قيمة المخزون: {ex.Message}");
            }

            // المنتجات المنخفضة
            try
            {
                await Task.Run(() =>
                {
                    string lowStockQuery = @"
                        SELECT COUNT(DISTINCT p.ProductId)
                        FROM Products p
                        LEFT JOIN (
                            SELECT ProductId, SUM(RemainingQuantity) as TotalRemaining
                            FROM StockMovements 
                            WHERE MovementType = 'IN' AND RemainingQuantity > 0
                            GROUP BY ProductId
                        ) sm ON p.ProductId = sm.ProductId
                        WHERE ISNULL(sm.TotalRemaining, 0) < 5";
                    object lowStockResult = dbHelper.ExecuteScalar(lowStockQuery);
                    int lowStockProducts = Convert.ToInt32(lowStockResult ?? 0);

                    Dispatcher.Invoke(() => AnimateCounter(lblLowStockProducts, lowStockProducts));
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => lblLowStockProducts.Text = "خطأ");
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل المنتجات المنخفضة: {ex.Message}");
            }

            // فواتير اليوم
            try
            {
                await Task.Run(() =>
                {
                    string todayInvoicesQuery = @"
                        SELECT COUNT(*) 
                        FROM (
                            SELECT InvoiceId FROM PurchaseInvoices WHERE CAST(InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                            UNION ALL
                            SELECT InvoiceId FROM SalesInvoices WHERE CAST(InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                        ) as TodayInvoices";
                    object todayInvoicesResult = dbHelper.ExecuteScalar(todayInvoicesQuery);
                    int todayInvoices = Convert.ToInt32(todayInvoicesResult ?? 0);

                    Dispatcher.Invoke(() => AnimateCounter(lblTodayInvoices, todayInvoices));
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => lblTodayInvoices.Text = "خطأ");
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل فواتير اليوم: {ex.Message}");
            }
        }

        private async Task LoadRecentActivitiesAsync()
        {
            try
            {
                await Task.Run(() =>
                {
                    string query = @"
                        SELECT TOP 10 * FROM (
                            SELECT 
                                pi.InvoiceDate as Time,
                                N'شراء' as Type,
                                N'فاتورة شراء رقم ' + pi.InvoiceNumber + N' من ' + s.SupplierName as Description,
                                pi.TotalAmount as Amount
                            FROM PurchaseInvoices pi
                            INNER JOIN Suppliers s ON pi.SupplierId = s.SupplierId
                            WHERE CAST(pi.InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                            
                            UNION ALL
                            
                            SELECT 
                                si.InvoiceDate as Time,
                                N'بيع' as Type,
                                N'فاتورة بيع رقم ' + si.InvoiceNumber + N' للعميل ' + c.CustomerName as Description,
                                si.TotalAmount as Amount
                            FROM SalesInvoices si
                            INNER JOIN Customers c ON si.CustomerId = c.CustomerId
                            WHERE CAST(si.InvoiceDate as DATE) = CAST(GETDATE() as DATE)
                        ) as Activities
                        ORDER BY Time DESC";

                    DataTable dt = dbHelper.ExecuteQuery(query);

                    var activities = new List<RecentActivity>();

                    if (dt != null && dt.Rows.Count > 0)
                    {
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
                    }

                    Dispatcher.Invoke(() => dgRecentActivities.ItemsSource = activities);
                });
            }
            catch (Exception ex)
            {
                // في حالة الخطأ، عرض قائمة فارغة
                Dispatcher.Invoke(() =>
                {
                    dgRecentActivities.ItemsSource = new List<RecentActivity>();
                });
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل الأنشطة الحديثة: {ex.Message}");
            }
        }

        // تحديث معالج زر التحديث
        private async void MenuItem_Refresh_Click(object sender, RoutedEventArgs e)
        {
            if (isLoading)
            {
                MessageBox.Show("جاري تحديث البيانات، يرجى الانتظار...", "تحديث",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await LoadDashboardDataAsync();

            // تحديث تاب المنتجات إذا كان مفتوحاً
            if (tabProducts.IsSelected && productsControl != null)
            {
                productsControl.RefreshData();
            }

            // تأثير بصري للإشعار بالتحديث
            var originalBackground = lblStatus.Background;
            lblStatus.Background = new SolidColorBrush(Colors.LightGreen);

            var statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            statusTimer.Tick += (s, args) =>
            {
                lblStatus.Background = originalBackground;
                lblStatus.Text = "جاهز";
                statusTimer.Stop();
            };
            statusTimer.Start();
        }

        #endregion

        #region تحسينات التوقيت

        private void InitializeTimer()
        {
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1); // تحديث الوقت كل ثانية
            timer.Tick += Timer_Tick;
            timer.Start();

            // تحديث فوري للوقت
            UpdateDateTime();
        }

        private async void Timer_Tick(object sender, EventArgs e)
        {
            UpdateDateTime();

            // تحديث دوري للبيانات كل 5 دقائق (فقط إذا لم يكن هناك تحديث جاري)
            if (DateTime.Now.Second == 0 && DateTime.Now.Minute % 5 == 0 && !isLoading)
            {
                await LoadDashboardDataAsync();
            }
        }

        private void UpdateDateTime()
        {
            lblDateTime.Text = DateTime.Now.ToString("yyyy/MM/dd - HH:mm:ss");
        }

        #endregion

        #region تحسينات التأثيرات البصرية

        private void ShowLoadingAnimation()
        {
            // إظهار مؤشر التحميل على البطاقات
            lblTotalProducts.Text = "جاري التحميل...";
            lblStockValue.Text = "جاري التحميل...";
            lblLowStockProducts.Text = "جاري التحميل...";
            lblTodayInvoices.Text = "جاري التحميل...";
        }

        private void HideLoadingAnimation()
        {
            // إخفاء مؤشر التحميل
           
        }

        #endregion

        #region باقي الكود (بدون تغيير)

        private void AnimateCounter(System.Windows.Controls.TextBlock textBlock, int targetValue)
        {
            textBlock.Text = targetValue.ToString("N0");
        
        }

        private void AnimateDecimalCounter(System.Windows.Controls.TextBlock textBlock, decimal targetValue, string suffix = "")
        {
            textBlock.Text = targetValue.ToString("N2") + suffix;
        }

        // تأثيرات البطاقات الإحصائية عند التمرير
        private void StatCard_MouseEnter(object sender, MouseEventArgs e)
        {
            var border = sender as FrameworkElement;
            if (border != null)
            {
                var scaleTransform = new ScaleTransform();
                border.RenderTransform = scaleTransform;
                border.RenderTransformOrigin = new Point(0.5, 0.5);

                var animation = new DoubleAnimation
                {
                    From = 1,
                    To = 1.05,
                    Duration = TimeSpan.FromSeconds(0.2),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };

                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);

                // تأثير الارتفاع
                var translateAnimation = new DoubleAnimation
                {
                    From = 0,
                    To = -5,
                    Duration = TimeSpan.FromSeconds(0.2)
                };

                var translateTransform = new TranslateTransform();
                var group = new TransformGroup();
                group.Children.Add(scaleTransform);
                group.Children.Add(translateTransform);
                border.RenderTransform = group;

                translateTransform.BeginAnimation(TranslateTransform.YProperty, translateAnimation);
            }
        }

        private void StatCard_MouseLeave(object sender, MouseEventArgs e)
        {
            var border = sender as FrameworkElement;
            if (border != null && border.RenderTransform is TransformGroup group)
            {
                var scaleTransform = group.Children[0] as ScaleTransform;
                var translateTransform = group.Children[1] as TranslateTransform;

                var scaleAnimation = new DoubleAnimation
                {
                    To = 1,
                    Duration = TimeSpan.FromSeconds(0.2),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };

                var translateAnimation = new DoubleAnimation
                {
                    To = 0,
                    Duration = TimeSpan.FromSeconds(0.2)
                };

                scaleTransform?.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimation);
                scaleTransform?.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimation);
                translateTransform?.BeginAnimation(TranslateTransform.YProperty, translateAnimation);
            }
        }

        #region أزرار التحكم في النافذة

        private void MinimizeWindow(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void MaximizeWindow(object sender, RoutedEventArgs e)
        {
            if (this.WindowState == WindowState.Maximized)
                this.WindowState = WindowState.Normal;
            else
                this.WindowState = WindowState.Maximized;
        }

        private void CloseWindow(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("هل أنت متأكد من إغلاق البرنامج؟",
                "تأكيد الإغلاق", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                // تأثير الاختفاء التدريجي
                var fadeOut = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromSeconds(0.3)
                };
                fadeOut.Completed += (s, args) => Application.Current.Shutdown();
                this.BeginAnimation(OpacityProperty, fadeOut);
            }
        }

        #endregion

        #region التنقل بين الأقسام

        private void ShowDashboard(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabDashboard);
            UpdateActiveButton(sender as Button);
        }

        private void ShowProducts(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabProducts);
            UpdateActiveButton(sender as Button);
        }

        private void ShowPurchases(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabPurchases);
            UpdateActiveButton(sender as Button);
        }

        private void ShowSales(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabSales);
            UpdateActiveButton(sender as Button);
        }

        private void ShowCustomers(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabCustomers);
            UpdateActiveButton(sender as Button);
        }

        private void ShowSuppliers(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabSuppliers);
            UpdateActiveButton(sender as Button);
        }

        private void ShowReports(object sender, RoutedEventArgs e)
        {
            AnimateTabTransition(() => mainTabControl.SelectedItem = tabReports);
            UpdateActiveButton(sender as Button);
        }

        private void ShowSettings(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("صفحة الإعدادات ستتوفر قريباً", "قريباً",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void AnimateTabTransition(Action switchTab)
        {
            var fadeOut = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromSeconds(0.15)
            };

            fadeOut.Completed += (s, e) =>
            {
                switchTab();
                var fadeIn = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromSeconds(0.15)
                };
                mainTabControl.BeginAnimation(OpacityProperty, fadeIn);
            };

            mainTabControl.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void UpdateActiveButton(Button activeButton)
        {
            // إزالة التأثير من جميع الأزرار
            var sidebar = activeButton?.Parent as Panel;
            if (sidebar != null)
            {
                foreach (var child in sidebar.Children)
                {
                    if (child is Button btn)
                    {
                        btn.Background = Brushes.Transparent;
                    }
                }
            }

            // تفعيل الزر الحالي
            if (activeButton != null)
            {
                activeButton.Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255));
            }
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            timer?.Stop();
            base.OnClosed(e);
        }

        #endregion

        // الفانكشن الوحيدة اللي محتاجها - أضفها في كلاس الـ Stock Management بتاعك
        public void FixAllRemainingQuantitiesOnStartup()
        {
          string  _connectionString = ConfigurationManager.ConnectionStrings["WarehouseDB"]?.ConnectionString
               ?? @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\WarehouseDB.mdf;Integrated Security=True;Connect Timeout=30";
            try
            {
                Console.WriteLine("جاري تصحيح بيانات المخزون...");

                // الحصول على كل المنتجات اللي ليها حركات
                string getProductsQuery = "SELECT DISTINCT ProductId FROM StockMovements ORDER BY ProductId";

                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();
                    var productIds = new List<int>();

                    using (var command = new SqlCommand(getProductsQuery, connection))
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            productIds.Add(reader.GetInt32(0));
                        }
                    }

                    // تصحيح كل منتج
                    foreach (int productId in productIds)
                    {
                        FixRemainingQuantityForProduct(productId, connection);
                    }
                }

                
            }
            catch (Exception ex)
            {
                Console.WriteLine($"تحذير: لم يتم تصحيح بيانات المخزون: {ex.Message}");
                // التطبيق يستمر حتى لو فشل التصحيح
            }
        }

        // فانكشن مساعدة - ضروري لتشتغل الفانكشن الرئيسية
        private void FixRemainingQuantityForProduct(int productId, SqlConnection connection)
        {
            // الحصول على حركات المنتج مرتبة بالتاريخ
            string query = @"
        SELECT MovementId, MovementType, Quantity
        FROM StockMovements 
        WHERE ProductId = @ProductId 
        ORDER BY MovementDate, MovementId";

            var movements = new List<dynamic>();

            using (var command = new SqlCommand(query, connection))
            {
                command.Parameters.AddWithValue("@ProductId", productId);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        movements.Add(new
                        {
                            MovementId = reader.GetInt32("MovementId"),
                            MovementType = reader.GetString("MovementType"),
                            Quantity = reader.GetInt32("Quantity")
                        });
                    }
                }
            }

            int runningTotal = 0;

            // تحديث كل حركة
            foreach (var movement in movements)
            {
                // حساب الإجمالي التراكمي
                if (movement.MovementType == "IN")
                {
                    runningTotal += movement.Quantity;
                }
                else if (movement.MovementType == "OUT")
                {
                    runningTotal -= movement.Quantity;
                }

                // تحديث RemainingQuantity
                string updateQuery = @"
            UPDATE StockMovements 
            SET RemainingQuantity = @RemainingQuantity 
            WHERE MovementId = @MovementId";

                using (var updateCommand = new SqlCommand(updateQuery, connection))
                {
                    updateCommand.Parameters.AddWithValue("@RemainingQuantity", runningTotal);
                    updateCommand.Parameters.AddWithValue("@MovementId", movement.MovementId);
                    updateCommand.ExecuteNonQuery();
                }
            }
        }
    }

    #region فئات مساعدة للأنيميشن المحسنة

  
    // فئة مساعدة للأنشطة الحديثة
    public class RecentActivity
    {
        public DateTime Time { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
    }
}
#endregion