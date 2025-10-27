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

        #region تهيئة محسنة للبرنامج

        //private async void InitializeApplication()
        //{
        //    try
        //    {
        //        lblStatus.Text = "جاري تهيئة البرنامج...";

        //        // تأثير الظهور التدريجي
        //        this.Opacity = 0;
        //        var fadeIn = new DoubleAnimation
        //        {
        //            From = 0,
        //            To = 1,
        //            Duration = TimeSpan.FromSeconds(0.8),
        //            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        //        };
        //        this.BeginAnimation(OpacityProperty, fadeIn);

        //        // تهيئة قاعدة البيانات (إلغاء التعطيل)
        //        await Task.Run(() =>
        //        {
        //            try
        //            {
        //                var dbInit = new DatabaseInitializer();
        //                bool dbInitialized = dbInit.InitializeDatabase();

        //                if (!dbInitialized)
        //                {
        //                    lblStatus.Text = "خطأ في تهيئة قاعدة البيانات";
        //                    return;
        //                }

        //                LoadDashboardDataAsync();
        //                InitializeTimer();
        //                lblStatus.Text = "تم تحميل البرنامج بنجاح";
        //            }
        //            catch (Exception ex)
        //            {
        //                Dispatcher.Invoke(() =>
        //                {
        //                    MessageBox.Show($"خطأ في تهيئة قاعدة البيانات:\n{ex.Message}", "خطأ",
        //                        MessageBoxButton.OK, MessageBoxImage.Warning);
        //                });
        //            }
        //        });

        //        lblStatus.Text = "جاري تحميل البيانات...";

        //        // تحميل البيانات بشكل محسن
        //        await LoadDashboardDataAsync();

        //        // تهيئة التوقيت
        //        InitializeTimer();

        //        lblStatus.Text = "تم تحميل البرنامج بنجاح";

        //        // تأثير البطاقات الإحصائية
        //        AnimateStatsCards();
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"خطأ في تهيئة البرنامج:\n{ex.Message}", "خطأ خطير",
        //            MessageBoxButton.OK, MessageBoxImage.Error);
        //        lblStatus.Text = "خطأ في التهيئة";
        //    }
        //}

        #endregion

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

        //private void AnimateStatsCards()
        //{
        //    var storyboard = new Storyboard();
        //    var cards = new[] { lblTotalProducts, lblStockValue, lblLowStockProducts, lblTodayInvoices };

        //    for (int i = 0; i < cards.Length; i++)
        //    {
        //        var card = cards[i];
        //        var parent = card.Parent as FrameworkElement;
        //        if (parent != null)
        //        {
        //            parent.RenderTransform = new TranslateTransform(0, 30);
        //            parent.Opacity = 0;

        //            var translateAnimation = new DoubleAnimation
        //            {
        //                From = 30,
        //                To = 0,
        //                Duration = TimeSpan.FromSeconds(0.5),
        //                BeginTime = TimeSpan.FromSeconds(i * 0.1),
        //                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut }
        //            };

        //            var opacityAnimation = new DoubleAnimation
        //            {
        //                From = 0,
        //                To = 1,
        //                Duration = TimeSpan.FromSeconds(0.6),
        //                BeginTime = TimeSpan.FromSeconds(i * 0.1)
        //            };

        //            Storyboard.SetTarget(translateAnimation, parent);
        //            Storyboard.SetTargetProperty(translateAnimation, new PropertyPath("RenderTransform.Y"));

        //            Storyboard.SetTarget(opacityAnimation, parent);
        //            Storyboard.SetTargetProperty(opacityAnimation, new PropertyPath("Opacity"));

        //            storyboard.Children.Add(translateAnimation);
        //            storyboard.Children.Add(opacityAnimation);
        //        }
        //    }

        //    storyboard.Begin();
        //}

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

    //// فئة مساعدة لأنيميشن الأرقام الصحيحة
    //public class IntegerAnimationProxy : Animatable
    //{
    //    public static readonly DependencyProperty ValueProperty =
    //        DependencyProperty.Register("Value", typeof(int), typeof(IntegerAnimationProxy),
    //            new PropertyMetadata(0, OnValueChanged));

    //    public int Value
    //    {
    //        get => (int)GetValue(ValueProperty);
    //        set => SetValue(ValueProperty, value);
    //    }

    //    public event Action<int> ValueChanged;

    //    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    //    {
    //        ((IntegerAnimationProxy)d).ValueChanged?.Invoke((int)e.NewValue);
    //    }

    //    protected override Freezable CreateInstanceCore() => new IntegerAnimationProxy();
    //}

    ////// فئة مساعدة لأنيميشن الأرقام العشرية
    //public class DecimalAnimationProxy : Animatable
    //{
    //    public static readonly DependencyProperty ValueProperty =
    //        DependencyProperty.Register("Value", typeof(decimal), typeof(DecimalAnimationProxy),
    //            new PropertyMetadata(0m, OnValueChanged));

    //    public decimal Value
    //    {
    //        get => (decimal)GetValue(ValueProperty);
    //        set => SetValue(ValueProperty, value);
    //    }

    //    public event Action<decimal> ValueChanged;

    //    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    //    {
    //        ((DecimalAnimationProxy)d).ValueChanged?.Invoke((decimal)e.NewValue);
    //    }

    //    protected override Freezable CreateInstanceCore() => new DecimalAnimationProxy();
    //}

    //// أنيميشن محسن للأعداد الصحيحة
    //public class Int32Animation : AnimationTimeline
    //{
    //    public static readonly DependencyProperty EasingFunctionProperty =
    //        DependencyProperty.Register("EasingFunction", typeof(IEasingFunction), typeof(Int32Animation));

    //    public IEasingFunction EasingFunction
    //    {
    //        get => (IEasingFunction)GetValue(EasingFunctionProperty);
    //        set => SetValue(EasingFunctionProperty, value);
    //    }

    //    public static readonly DependencyProperty FromProperty =
    //        DependencyProperty.Register("From", typeof(int?), typeof(Int32Animation));

    //    public static readonly DependencyProperty ToProperty =
    //        DependencyProperty.Register("To", typeof(int?), typeof(Int32Animation));

    //    public int? From
    //    {
    //        get => (int?)GetValue(FromProperty);
    //        set => SetValue(FromProperty, value);
    //    }

    //    public int? To
    //    {
    //        get => (int?)GetValue(ToProperty);
    //        set => SetValue(ToProperty, value);
    //    }

    //    public override Type TargetPropertyType => typeof(int);

    //    protected override Freezable CreateInstanceCore() => new Int32Animation();

    //    public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
    //    {
    //        if (animationClock.CurrentProgress == null)
    //            return 0;

    //        var from = From ?? (int)defaultOriginValue;
    //        var to = To ?? (int)defaultDestinationValue;

    //        var progress = animationClock.CurrentProgress.Value;

    //        if (EasingFunction != null)
    //            progress = EasingFunction.Ease(progress);

    //        return (int)(from + (to - from) * progress);
    //    }
    //}

    //// أنيميشن محسن للأعداد العشرية
    //public class DecimalAnimation : AnimationTimeline
    //{
    //    public static readonly DependencyProperty EasingFunctionProperty =
    //        DependencyProperty.Register("EasingFunction", typeof(IEasingFunction), typeof(DecimalAnimation));

    //    public IEasingFunction EasingFunction
    //    {
    //        get => (IEasingFunction)GetValue(EasingFunctionProperty);
    //        set => SetValue(EasingFunctionProperty, value);
    //    }

    //    public static readonly DependencyProperty FromProperty =
    //        DependencyProperty.Register("From", typeof(decimal?), typeof(DecimalAnimation));

    //    public static readonly DependencyProperty ToProperty =
    //        DependencyProperty.Register("To", typeof(decimal?), typeof(DecimalAnimation));

    //    public decimal? From
    //    {
    //        get => (decimal?)GetValue(FromProperty);
    //        set => SetValue(FromProperty, value);
    //    }

    //    public decimal? To
    //    {
    //        get => (decimal?)GetValue(ToProperty);
    //        set => SetValue(ToProperty, value);
    //    }

    //    public override Type TargetPropertyType => typeof(decimal);

    //    protected override Freezable CreateInstanceCore() => new DecimalAnimation();

    //    public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
    //    {
    //        if (animationClock.CurrentProgress == null)
    //            return 0m;

    //        var from = From ?? (decimal)defaultOriginValue;
    //        var to = To ?? (decimal)defaultDestinationValue;

    //        var progress = (decimal)animationClock.CurrentProgress.Value;

    //        if (EasingFunction != null)
    //            progress = (decimal)EasingFunction.Ease((double)progress);

    //        return from + (to - from) * progress;
    //    }
    //}

    //#endregion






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