using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using WarehouseSystem.Controls;
using WarehouseSystem.Models;
using WarehouseSystem.Services;
using WpfApp1.Service;
using static WarehouseSystem.Services.SalesInvoiceService;

namespace WarehouseSystem.Windows
{
    public partial class SalesInvoiceFormWindow : Window
    {
        // الخصائص الموجودة
        private readonly ProductService _productService;
        private readonly CustomerService _customerService;
        private readonly SalesInvoiceService _salesInvoiceService;
        private byte[] _selectedProductImage; // لتخزين الصورة المختارة مؤقتاً

        public ObservableCollection<SalesInvoiceDetail> _invoiceItems { get; set; }
        private List<Customer> _customers;
        private int? _invoiceId;
        private bool _isEditMode;

        // === الخصائص الجديدة المُحسَّنة ===
        private List<ProductViewModelInSales> _allProducts;
        private List<ProductViewModelInSales> _filteredProducts;
        private ProductViewModelInSales _selectedProduct;
        private System.Timers.Timer _searchTimer;

        public SalesInvoiceFormWindow(int? invoiceId = null)
        {
            InitializeComponent();

            _productService = new ProductService();
            _customerService = new CustomerService();
            _salesInvoiceService = new SalesInvoiceService();
            _invoiceId = invoiceId;
            _isEditMode = invoiceId.HasValue;

            _invoiceItems = new ObservableCollection<SalesInvoiceDetail>();
            _filteredProducts = new List<ProductViewModelInSales>();

            InitializeWindow();
            LoadData();

            if (_isEditMode)
                LoadInvoiceForEdit();

            // === تهيئة النظام الجديد ===
            SetupSearchTimer();
          //  LoadQuickProducts();
        }

        #region التهيئة

        private void InitializeWindow()
        {
            // تعيين العنوان
            lblTitle.Text = _isEditMode ? "تعديل فاتورة البيع" : "إضافة فاتورة بيع جديدة";

            // ربط البيانات
            dgInvoiceItems.ItemsSource = _invoiceItems;

            // تعيين التاريخ الافتراضي
            dpInvoiceDate.SelectedDate = DateTime.Today;

            // تعيين رقم الفاتورة التلقائي (للإضافة فقط)
            if (!_isEditMode)
            {
                txtInvoiceNumber.Text = GenerateInvoiceNumber();
            }

            // ربط أحداث التغيير لحساب الإجماليات
            _invoiceItems.CollectionChanged += (s, e) => UpdateTotals();

            // إخفاء قسم المنتج المختار في البداية
            if (gridSelectedProduct != null)
                gridSelectedProduct.Visibility = Visibility.Collapsed;

            // التركيز على البحث
            if (txtProductSearch != null)
            {
                txtProductSearch.Focus();
            }
        }

        private async void LoadData()
        {
            try
            {
                Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

                await System.Threading.Tasks.Task.Run(() =>
                {
                    _customers = _customerService.GetAllCustomers();
                    _allProducts = _salesInvoiceService.LoadProducts();
                });

                // ربط البيانات
                cmbCustomers.ItemsSource = _customers;

            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل البيانات: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void LoadInvoiceForEdit()
        {
            if (!_invoiceId.HasValue) return;

            try
            {
                // تحميل بيانات الفاتورة
                var invoice = _salesInvoiceService.GetSalesInvoiceById(_invoiceId.Value);
                if (invoice == null)
                {
                    MessageBox.Show("لم يتم العثور على الفاتورة", "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                    return;
                }

                // ملء البيانات الأساسية
                txtInvoiceNumber.Text = invoice.InvoiceNumber;
                cmbCustomers.SelectedValue = invoice.CustomerId;
                dpInvoiceDate.SelectedDate = invoice.InvoiceDate;
                //txtNotes.Text = invoice.Notes;

                // تحميل تفاصيل الفاتورة مع الصور 🖼️
                var details = _salesInvoiceService.GetSalesInvoiceDetailsWithImages(_invoiceId.Value); // ✅ مع الصور
                _invoiceItems.Clear();
                foreach (var detail in details)
                {
                    _invoiceItems.Add(detail);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل بيانات الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        #endregion

        #region البحث السريع والباركود

        // إعداد Timer للبحث المؤجل
        private void SetupSearchTimer()
        {
            _searchTimer = new System.Timers.Timer(300);
            _searchTimer.Elapsed += SearchTimer_Elapsed;
            _searchTimer.AutoReset = false;
        }

        // البحث في النص
        private void TxtProductSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchTimer?.Stop();
            _searchTimer?.Start();
        }

        // البحث المؤجل (لتجنب البحث مع كل حرف)
        private void SearchTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                if (txtProductSearch != null)
                    SearchProducts(txtProductSearch.Text);
            });
        }

        // البحث في المنتجات
        private void SearchProducts(string searchText)
        {
            if (string.IsNullOrEmpty(searchText) || searchText.Length < 2)
            {
                if (borderSearchResults != null)
                    borderSearchResults.Visibility = Visibility.Collapsed;
                return;
            }

            searchText = searchText.ToLower().Trim();

            _filteredProducts = _allProducts?.Where(p =>
                (p.ProductName != null && p.ProductName.ToLower().Contains(searchText)) ||
                (p.Barcode != null && p.Barcode.ToLower().Contains(searchText))
            ).Take(15).ToList();

            if (lstProductSearch != null)
            {
                lstProductSearch.ItemsSource = _filteredProducts;
            }

            if (borderSearchResults != null)
            {
                borderSearchResults.Visibility = _filteredProducts.Any() ? Visibility.Visible : Visibility.Collapsed;
            }

            if (_filteredProducts.Any() && lstProductSearch != null)
            {
                lstProductSearch.SelectedIndex = 0;
            }
        }

        // البحث بالباركود
        private void TxtBarcodeScan_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtBarcodeScan == null) return;

            string barcode = txtBarcodeScan.Text.Trim();

            if (string.IsNullOrEmpty(barcode) || barcode.Length < 3)
                return;

            var product = _allProducts?.FirstOrDefault(p =>
                p.Barcode != null && p.Barcode.Equals(barcode, StringComparison.OrdinalIgnoreCase));

            if (product != null)
            {
                SelectProduct(product);
                txtBarcodeScan.Clear();
            }
        }

        // معالجة الضغط على المفاتيح في البحث
        private void TxtProductSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && _filteredProducts?.Any() == true)
            {
                SelectProduct(_filteredProducts.First());
                e.Handled = true;
            }
            else if (e.Key == Key.Down && lstProductSearch?.Items.Count > 0)
            {
                lstProductSearch.Focus();
                lstProductSearch.SelectedIndex = 0;
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ClearSelection();
                e.Handled = true;
            }
        }

        // معالجة الضغط على المفاتيح في الباركود
        private void TxtBarcodeScan_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                TxtBarcodeScan_TextChanged(sender, null);
                e.Handled = true;
            }
        }

        #endregion

        #region اختيار المنتجات

        // اختيار منتج من نتائج البحث
        private void LstProductSearch_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // فقط معاينة
        }

        // معالجة الضغط على المفاتيح في قائمة النتائج
        private void LstProductSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && lstProductSearch?.SelectedItem is ProductViewModelInSales product)
            {
                SelectProduct(product);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (txtProductSearch != null)
                {
                    txtProductSearch.Focus();
                }
                e.Handled = true;
            }
        }

        // اختيار منتج
        private void SelectProduct(ProductViewModelInSales product)
        {
            if (product == null) return;

            // التحقق من توفر الكمية
            if (product.CurrentStock <= 0)
            {
                MessageBox.Show($"المنتج '{product.ProductName}' غير متوفر في المخزون",
                               "نفاد المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _selectedProduct = product;

            // إخفاء نتائج البحث
            if (borderSearchResults != null)
                borderSearchResults.Visibility = Visibility.Collapsed;

            // مسح نص البحث
            if (txtProductSearch != null)
                txtProductSearch.Clear();

            // عرض تفاصيل المنتج
            ShowSelectedProductDetails(product);

            // التركيز على الكمية
            if (txtQuantity != null)
            {
                txtQuantity.Focus();
                txtQuantity.SelectAll();
            }
        }

        // عرض تفاصيل المنتج المختار
        private void ShowSelectedProductDetails(ProductViewModelInSales product)
        {
            if (product == null) return;

            // تحديث التسميات
            if (lblSelectedProductName != null)
                lblSelectedProductName.Text = product.ProductName ?? "غير محدد";

            if (lblSelectedProductCode != null)
                lblSelectedProductCode.Text = $"الباركود: {product.Barcode ?? "غير محدد"}";

            if (lblSelectedProductStock != null)
            {
                lblSelectedProductStock.Text = $"المتوفر: {product.CurrentStock} - السعر: {product.ReferencePrice:F2} جنيه";

                // تغيير اللون حسب حالة المخزون
                if (product.CurrentStock <= 5)
                    lblSelectedProductStock.Foreground = System.Windows.Media.Brushes.Red;
                else if (product.CurrentStock <= 20)
                    lblSelectedProductStock.Foreground = System.Windows.Media.Brushes.Orange;
                else
                    lblSelectedProductStock.Foreground = System.Windows.Media.Brushes.Green;
            }

            // 🖼️ عرض صورة المنتج
            if (imgSelectedProduct != null)
            {
                if (product.ProductImage != null && product.ProductImage.Length > 0)
                {
                    try
                    {
                        using (var ms = new MemoryStream(product.ProductImage))
                        {
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.StreamSource = ms;
                            bitmap.EndInit();
                            bitmap.Freeze(); // مهم للـ Performance

                            imgSelectedProduct.Source = bitmap;
                        }
                        _selectedProductImage = product.ProductImage; // حفظ الصورة
                    }
                    catch
                    {
                        imgSelectedProduct.Source = GetNoImageBitmap();
                        _selectedProductImage = null;
                    }
                }
                else
                {
                    imgSelectedProduct.Source = GetNoImageBitmap();
                    _selectedProductImage = null;
                }
            }

            // تعيين السعر الافتراضي
            if (txtPrice != null)
                txtPrice.Text = product.ReferencePrice.ToString("F2");

            // إعادة تعيين الكمية للافتراضي
            if (txtQuantity != null)
                txtQuantity.Text = "1";

            // إظهار قسم المنتج المختار
            if (gridSelectedProduct != null)
                gridSelectedProduct.Visibility = Visibility.Visible;
        }

        private BitmapImage GetNoImageBitmap()
        {
            try
            {
                var uri = new Uri("pack://application:,,,/Resources/no-image.png");
                return new BitmapImage(uri);
            }
            catch
            {
                return null;
            }
        }

        // تعديل دالة AddCurrentItem لحفظ الصورة مع العنصر
        private void AddCurrentItem()
        {
            try
            {
                if (_selectedProduct == null)
                {
                    MessageBox.Show("يرجى اختيار منتج أولاً", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtProductSearch.Focus();
                    return;
                }

                if (!ValidateProductInput()) return;

                int quantity = int.Parse(txtQuantity.Text);
                decimal price = decimal.Parse(txtPrice.Text);

                // التحقق من توفر الكمية في المخزون
                if (_selectedProduct.CurrentStock < quantity)
                {
                    MessageBox.Show($"الكمية المطلوبة غير متوفرة!\nالمتوفر: {_selectedProduct.CurrentStock}, المطلوب: {quantity}",
                                  "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtQuantity.Focus();
                    txtQuantity.SelectAll();
                    return;
                }

                // التحقق من وجود المنتج مسبقاً
                var existingItem = _invoiceItems.FirstOrDefault(item => item.ProductId == _selectedProduct.ProductId);

                if (existingItem != null)
                {
                    var result = MessageBox.Show("هذا المنتج موجود بالفعل في الفاتورة. هل تريد زيادة الكمية؟",
                                               "منتج موجود", MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        decimal totalNeeded = existingItem.Quantity + quantity;
                        if (_selectedProduct.CurrentStock < totalNeeded)
                        {
                            MessageBox.Show($"الكمية الإجمالية غير متوفرة!\nالمتوفر: {_selectedProduct.CurrentStock}, الإجمالي المطلوب: {totalNeeded}",
                                          "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        existingItem.Quantity = (int)totalNeeded;
                        existingItem.UnitPrice = price;
                    }
                }
                else
                {
                    // إضافة عنصر جديد مع الصورة 🖼️
                    var newItem = new SalesInvoiceDetail
                    {
                        ProductId = _selectedProduct.ProductId,
                        ProductName = _selectedProduct.ProductName,
                        Barcode = _selectedProduct.Barcode,
                        Quantity = quantity,
                        UnitPrice = price,
                        ProductImage = _selectedProductImage // ✅ حفظ الصورة
                    };

                    _invoiceItems.Add(newItem);
                }

                // مسح البيانات المدخلة
                ClearSelection();

                // التركيز على البحث
                if (txtProductSearch != null)
                    txtProductSearch.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في إضافة العنصر: {ex.Message}", "خطأ",
                              MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // إلغاء الاختيار
        private void BtnClearSelection_Click(object sender, RoutedEventArgs e)
        {
            ClearSelection();
        }

        private void ClearSelection()
        {
            _selectedProduct = null;
            _selectedProductImage = null; // ✅ مسح الصورة

            if (gridSelectedProduct != null)
                gridSelectedProduct.Visibility = Visibility.Collapsed;

            if (txtProductSearch != null)
                txtProductSearch.Clear();

            if (txtBarcodeScan != null)
                txtBarcodeScan.Clear();

            if (txtQuantity != null)
                txtQuantity.Text = "1";

            if (txtPrice != null)
                txtPrice.Clear();

            if (borderSearchResults != null)
                borderSearchResults.Visibility = Visibility.Collapsed;

            // مسح الصورة المعروضة
            if (imgSelectedProduct != null)
                imgSelectedProduct.Source = null;

            if (txtProductSearch != null)
                txtProductSearch.Focus();
        }

        #endregion

        #region التحقق من المدخلات

        // التحقق من صحة إدخال الأرقام
        private void TxtQuantity_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            e.Handled = !IsTextNumeric(e.Text, false);
        }

        private void TxtPrice_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            e.Handled = !IsTextNumeric(e.Text, true);
        }

        private bool IsTextNumeric(string text, bool allowDecimal = false)
        {
            if (string.IsNullOrEmpty(text)) return false;

            foreach (char c in text)
            {
                if (!char.IsDigit(c))
                {
                    if (allowDecimal && (c == '.' || c == ','))
                        continue;
                    return false;
                }
            }
            return true;
        }

        // معالجة الضغط على المفاتيح في الكمية
        private void TxtQuantity_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (txtPrice != null)
                {
                    txtPrice.Focus();
                    txtPrice.SelectAll();
                }
                e.Handled = true;
            }
        }

        // معالجة الضغط على المفاتيح في السعر
        private void TxtPrice_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnAddItem_Click(btnAddItem, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        #endregion

        #region إدارة العناصر

        private void BtnAddItem_Click(object sender, RoutedEventArgs e)
        {
            AddCurrentItem();
        }

        //private void AddCurrentItem()
        //{
        //    try
        //    {
        //        if (_selectedProduct == null)
        //        {
        //            MessageBox.Show("يرجى اختيار منتج أولاً", "تنبيه",
        //                          MessageBoxButton.OK, MessageBoxImage.Warning);
        //            txtProductSearch.Focus();
        //            return;
        //        }

        //        if (!ValidateProductInput()) return;

        //        int quantity = int.Parse(txtQuantity.Text);
        //        decimal price = decimal.Parse(txtPrice.Text);

        //        // التحقق من توفر الكمية في المخزون
        //        if (_selectedProduct.CurrentStock < quantity)
        //        {
        //            MessageBox.Show($"الكمية المطلوبة غير متوفرة!\nالمتوفر: {_selectedProduct.CurrentStock}, المطلوب: {quantity}",
        //                          "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
        //            txtQuantity.Focus();
        //            txtQuantity.SelectAll();
        //            return;
        //        }

        //        // التحقق من وجود المنتج مسبقاً في الفاتورة
        //        var existingItem = _invoiceItems.FirstOrDefault(item => item.ProductId == _selectedProduct.ProductId);

        //        if (existingItem != null)
        //        {
        //            var result = MessageBox.Show("هذا المنتج موجود بالفعل في الفاتورة. هل تريد زيادة الكمية؟",
        //                                       "منتج موجود", MessageBoxButton.YesNo, MessageBoxImage.Question);

        //            if (result == MessageBoxResult.Yes)
        //            {
        //                // التحقق من إجمالي الكمية المطلوبة
        //                decimal totalNeeded = existingItem.Quantity + quantity;
        //                if (_selectedProduct.CurrentStock < totalNeeded)
        //                {
        //                    MessageBox.Show($"الكمية الإجمالية غير متوفرة!\nالمتوفر: {_selectedProduct.CurrentStock}, الإجمالي المطلوب: {totalNeeded}",
        //                                  "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
        //                    return;
        //                }

        //                existingItem.Quantity = (int)totalNeeded;
        //                existingItem.UnitPrice = price;
        //            }
        //        }
        //        else
        //        {
        //            // إضافة عنصر جديد
        //            var newItem = new SalesInvoiceDetail
        //            {
        //                ProductId = _selectedProduct.ProductId,
        //                ProductName = _selectedProduct.ProductName,
        //                Barcode = _selectedProduct.Barcode,
        //                Quantity = quantity,
        //                UnitPrice = price
        //            };

        //            _invoiceItems.Add(newItem);
        //        }

        //        // إضافة المنتج للمنتجات السريعة
        //     //   AddToQuickProducts(_selectedProduct);

        //        // مسح البيانات المدخلة
        //        ClearSelection();

        //        // التركيز على البحث
        //        if (txtProductSearch != null)
        //            txtProductSearch.Focus();
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"خطأ في إضافة العنصر: {ex.Message}", "خطأ",
        //                      MessageBoxButton.OK, MessageBoxImage.Error);
        //    }
        //}

        private void BtnImportFromExcel_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Excel Files|*.xlsx;*.xls",
                Title = "اختر ملف الإكسل"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var productsFromExcel = _salesInvoiceService.ReadSalesInvoiceDetailsFromExcel(openFileDialog.FileName);

                    int addedCount = 0;
                    foreach (var item in productsFromExcel)
                    {
                        var product = _allProducts?.FirstOrDefault(p => p.Barcode == item.Barcode);
                        if (product == null)
                        {
                            MessageBox.Show($"المنتج بالباركود {item.Barcode} غير موجود.", "تحذير",
                                           MessageBoxButton.OK, MessageBoxImage.Warning);
                            continue;
                        }

                        // التحقق من المخزون
                        if (product.CurrentStock < item.Quantity)
                        {
                            MessageBox.Show($"كمية غير كافية للمنتج {product.ProductName}\nالمطلوب: {item.Quantity}, المتوفر: {product.CurrentStock}",
                                           "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
                            continue;
                        }

                        var existingDetail = _invoiceItems.FirstOrDefault(d => d.ProductId == product.ProductId);
                        if (existingDetail != null)
                        {
                            existingDetail.Quantity += item.Quantity;
                            existingDetail.UnitPrice = item.UnitPrice;
                        }
                        else
                        {
                            var detail = new SalesInvoiceDetail
                            {
                                ProductId = product.ProductId,
                                ProductName = product.ProductName,
                                Barcode = product.Barcode,
                                Quantity = item.Quantity,
                                UnitPrice = item.UnitPrice
                            };
                            _invoiceItems.Add(detail);
                        }

                       // AddToQuickProducts(product);
                        addedCount++;
                    }

                    MessageBox.Show($"{addedCount} منتج تمت إضافته من الإكسل.", "تمت العملية",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("حدث خطأ أثناء استيراد الملف: " + ex.Message, "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnDeleteItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is SalesInvoiceDetail detail)
            {
                var result = MessageBox.Show($"هل تريد حذف منتج: {detail.ProductName}؟",
                                           "تأكيد الحذف",
                                           MessageBoxButton.YesNo,
                                           MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _invoiceItems.Remove(detail);
                }
            }
        }

        #endregion

        #region المنتجات السريعة

        //private void LoadQuickProducts()
        //{
        //    if (pnlQuickProducts == null || _allProducts == null) return;

        //    var quickProducts = _allProducts.Take(12).ToList();
        //    pnlQuickProducts.Children.Clear();

        //    foreach (var product in quickProducts)
        //    {
        //        var btn = new Button
        //        {
        //            Content = product.ProductName?.Length > 12 ?
        //                     product.ProductName.Substring(0, 12) + "..." :
        //                     product.ProductName ?? "غير محدد",
        //            Tag = product,
        //            Height = 30,
        //            MinWidth = 90,
        //            MaxWidth = 120,
        //            Margin = new Thickness(3, 2, 3, 2),
        //            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)),
        //            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White),
        //            FontWeight = FontWeights.Bold,
        //            FontSize = 10,
        //            Cursor = System.Windows.Input.Cursors.Hand,
        //            ToolTip = product.ProductName
        //        };

        //        btn.Click += QuickProductBtn_Click;
        //        pnlQuickProducts.Children.Add(btn);
        //    }
        //}

        //private void QuickProductBtn_Click(object sender, RoutedEventArgs e)
        //{
        //    if (sender is Button btn && btn.Tag is ProductViewModelInSales product)
        //    {
        //        SelectProduct(product);
        //    }
        //}

        //private void AddToQuickProducts(ProductViewModelInSales product)
        //{
        //    if (pnlQuickProducts == null || product == null) return;

        //    var existingBtn = pnlQuickProducts.Children.OfType<Button>()
        //        .FirstOrDefault(b => b.Tag is ProductViewModelInSales p && p.ProductId == product.ProductId);

        //    if (existingBtn == null && pnlQuickProducts.Children.Count < 16)
        //    {
        //        var btn = new Button
        //        {
        //            Content = product.ProductName?.Length > 12 ?
        //                     product.ProductName.Substring(0, 12) + "..." :
        //                     product.ProductName ?? "غير محدد",
        //            Tag = product,
        //            Height = 30,
        //            MinWidth = 90,
        //            MaxWidth = 120,
        //            Margin = new Thickness(3, 2, 3, 2),
        //            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 150, 243)),
        //            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White),
        //            FontWeight = FontWeights.Bold,
        //            FontSize = 10,
        //            Cursor = System.Windows.Input.Cursors.Hand,
        //            ToolTip = $"تم إضافته مؤخراً: {product.ProductName}"
        //        };

        //        btn.Click += QuickProductBtn_Click;
        //        pnlQuickProducts.Children.Insert(0, btn);

        //        if (pnlQuickProducts.Children.Count > 16)
        //        {
        //            pnlQuickProducts.Children.RemoveAt(pnlQuickProducts.Children.Count - 1);
        //        }
        //    }
        //}

        #endregion

        #region أزرار التحكم

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveInvoice();
        }

        private void SaveInvoice()
        {
            try
            {
                if (!ValidateInvoiceData()) return;

                Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

                var invoice = new SalesInvoice
                {
                    InvoiceId = _invoiceId ?? 0,
                    InvoiceNumber = txtInvoiceNumber.Text,
                    CustomerId = (int)cmbCustomers.SelectedValue,
                    InvoiceDate = dpInvoiceDate.SelectedDate ?? DateTime.Today,
                    TotalAmount = _invoiceItems.Sum(item => item.TotalPrice),
                    //Notes = txtNotes.Text ?? ""
                };

                var details = _invoiceItems.ToList();

                if (_isEditMode)
                {
                    _salesInvoiceService.UpdateSalesInvoice(invoice, details);
                    MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    int invoiceId = _salesInvoiceService.AddSalesInvoice(invoice, details);
                    MessageBox.Show($"تم إضافة الفاتورة بنجاح\nرقم الفاتورة: {invoice.InvoiceNumber}", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في حفظ الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceItems.Count > 0)
            {
                var result = MessageBox.Show("هل تريد إغلاق النافذة وفقدان البيانات المدخلة؟",
                                           "تأكيد الإغلاق",
                                           MessageBoxButton.YesNo,
                                           MessageBoxImage.Warning);

                if (result == MessageBoxResult.No) return;
            }

            DialogResult = false;
            Close();
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("هل تريد مسح جميع البيانات المدخلة؟",
                                       "تأكيد المسح",
                                       MessageBoxButton.YesNo,
                                       MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                ClearAllData();
            }
        }

        #endregion

        #region التحقق من صحة البيانات

        private bool ValidateInvoiceData()
        {
            if (string.IsNullOrWhiteSpace(txtInvoiceNumber.Text))
            {
                MessageBox.Show("يجب إدخال رقم الفاتورة", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtInvoiceNumber.Focus();
                return false;
            }

            if (cmbCustomers.SelectedValue == null)
            {
                MessageBox.Show("يجب اختيار العميل", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                cmbCustomers.Focus();
                return false;
            }

            if (!dpInvoiceDate.SelectedDate.HasValue)
            {
                MessageBox.Show("يجب اختيار تاريخ الفاتورة", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                dpInvoiceDate.Focus();
                return false;
            }

            if (_invoiceItems.Count == 0)
            {
                MessageBox.Show("يجب إضافة منتج واحد على الأقل", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtProductSearch?.Focus();
                return false;
            }

            foreach (var detail in _invoiceItems)
            {
                if (detail.Quantity <= 0 || detail.UnitPrice <= 0)
                {
                    MessageBox.Show($"بيانات غير صحيحة للمنتج: {detail.ProductName}", "بيانات غير صحيحة",
                                   MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }

            return true;
        }

        private bool ValidateProductInput()
        {
            if (_selectedProduct == null)
            {
                MessageBox.Show("يجب اختيار المنتج", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtProductSearch?.Focus();
                return false;
            }

            if (!int.TryParse(txtQuantity?.Text, out int quantity) || quantity <= 0)
            {
                MessageBox.Show("يجب إدخال كمية صحيحة أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtQuantity?.Focus();
                txtQuantity?.SelectAll();
                return false;
            }

            if (!decimal.TryParse(txtPrice?.Text, out decimal price) || price <= 0)
            {
                MessageBox.Show("يجب إدخال سعر صحيح أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtPrice?.Focus();
                txtPrice?.SelectAll();
                return false;
            }

            return true;
        }

        #endregion

        #region الدوال المساعدة

        private void UpdateTotals()
        {
            try
            {
                decimal total = _invoiceItems.Sum(item => item.TotalPrice);
                int itemsCount = _invoiceItems.Count;

                if (txtTotalAmount != null)
                    txtTotalAmount.Text = $"{total:F2}";
                if (txtItemsCount != null)
                    txtItemsCount.Text = itemsCount.ToString();
            }
            catch
            {
                if (txtTotalAmount != null)
                    txtTotalAmount.Text = "0.00";
                if (txtItemsCount != null)
                    txtItemsCount.Text = "0";
            }
        }

        private void ClearAllData()
        {
            txtInvoiceNumber.Text = _isEditMode ? txtInvoiceNumber.Text : GenerateInvoiceNumber();
            cmbCustomers.SelectedIndex = -1;
            dpInvoiceDate.SelectedDate = DateTime.Today;
            //txtNotes.Text = "";
            _invoiceItems.Clear();
            ClearSelection();
        }

        private string GenerateInvoiceNumber()
        {
            return $"S{DateTime.Now:yyyyMMddHHmmss}";
        }

        #endregion
        // عرض صورة من نتائج البحث
        private void ProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (sender is Border border && border.Tag is ProductViewModelInSales product)
                {
                    if (product.ProductImage != null && product.ProductImage.Length > 0)
                    {
                        var viewer = new ImageViewerWindow(product.ProductImage, product.ProductName);
                        viewer.ShowDialog();
                    }
                    else
                    {
                        MessageBox.Show("لا توجد صورة لهذا المنتج", "تنبيه",
                                       MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // عرض صورة المنتج المختار
        private void SelectedProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (_selectedProductImage != null && _selectedProductImage.Length > 0)
                {
                    var viewer = new ImageViewerWindow(_selectedProductImage,
                                                      lblSelectedProductName?.Text ?? "المنتج");
                    viewer.ShowDialog();
                }
                else
                {
                    MessageBox.Show("لا توجد صورة لهذا المنتج", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        // ✅ عرض صورة من الجدول
        private void DataGridProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                // محاولة الحصول على البيانات من مصادر متعددة
                SalesInvoiceDetail detail = null;

                if (sender is Border border)
                {
                    detail = border.Tag as SalesInvoiceDetail;

                    // إذا Tag مش موجود، جرب DataContext
                    if (detail == null)
                        detail = border.DataContext as SalesInvoiceDetail;
                }
                else if (sender is Image image)
                {
                    detail = image.Tag as SalesInvoiceDetail;

                    if (detail == null)
                        detail = image.DataContext as SalesInvoiceDetail;
                }
                else if (sender is FrameworkElement element)
                {
                    detail = element.DataContext as SalesInvoiceDetail;
                }

                // إذا لقينا المنتج
                if (detail != null)
                {
                    if (detail.ProductImage != null && detail.ProductImage.Length > 0)
                    {
                        var viewer = new ImageViewerWindow(detail.ProductImage, detail.ProductName);
                        viewer.ShowDialog();
                    }
                    else
                    {
                        MessageBox.Show("لا توجد صورة لهذا المنتج", "تنبيه",
                                       MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    // Debug: طباعة نوع الـ sender
                    MessageBox.Show($"لم يتم العثور على بيانات المنتج\nSender Type: {sender?.GetType().Name}",
                                  "Debug", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                e.Handled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}",
                               "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        #region تنظيف الموارد

        protected override void OnClosed(EventArgs e)
        {
            _searchTimer?.Stop();
            _searchTimer?.Dispose();
            base.OnClosed(e);
        }

        #endregion
    }
}