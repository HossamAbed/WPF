using Microsoft.Win32;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WarehouseSystem.Models;
using WarehouseSystem.Services;
using static WarehouseSystem.Services.PurchaseInvoiceService;
using static WarehouseSystem.Services.SalesInvoiceService;

namespace WarehouseSystem.Windows
{
    public partial class PurchaseInvoiceFormWindow : Window
    {
        // الخصائص الموجودة عندك خلاص
        private readonly PurchaseInvoiceService _purchaseService;
        private readonly ObservableCollection<PurchaseInvoiceDetail> _invoiceDetails;
        private List<Supplier> _suppliers;
        private List<Product> _products;
        private int? _invoiceId;
        private bool _isEditMode;

        // === الخصائص الجديدة المُحسَّنة ===
        private List<ProductViewModelInPurchase> _allProducts;
        private List<ProductViewModelInPurchase> _filteredProducts;
        private ProductViewModelInPurchase _selectedProduct;
        private System.Timers.Timer _searchTimer;
        private string _selectedProductImagePath;
        public PurchaseInvoiceFormWindow(int? invoiceId = null)
        {
            InitializeComponent();

            _purchaseService = new PurchaseInvoiceService();
            _invoiceDetails = new ObservableCollection<PurchaseInvoiceDetail>();
            _invoiceId = invoiceId;
            _isEditMode = invoiceId.HasValue;


            InitializeWindow();
            LoadData();

            if (_isEditMode)
                LoadInvoiceForEdit();

            // === تهيئة النظام الجديد ===
            SetupSearchTimer();
            LoadQuickProducts();
        }

        #region التهيئة

        private void InitializeWindow()
        {
            // تعيين العنوان
            lblTitle.Text = _isEditMode ? "تعديل فاتورة الشراء" : "إضافة فاتورة شراء جديدة";

            // ربط البيانات
            dgInvoiceItems.ItemsSource = _invoiceDetails;

            // تعيين التاريخ الافتراضي
            dpInvoiceDate.SelectedDate = DateTime.Today;

            // تعيين رقم الفاتورة التلقائي (للإضافة فقط)
            if (!_isEditMode)
            {
                txtInvoiceNumber.Text = _purchaseService.GenerateInvoiceNumber();
            }

            // ربط أحداث التغيير لحساب الإجماليات
            _invoiceDetails.CollectionChanged += (s, e) => UpdateTotals();

            // التحقق من صحة البيانات عند التغيير
            txtQuantity.TextChanged += ValidateNumericInput;
            txtUnitPrice.TextChanged += ValidateNumericInput;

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

                // تحميل الموردين (مؤقت - سيتم استبداله بـ SupplierService)
                await System.Threading.Tasks.Task.Run(() =>
                {
                    _suppliers = LoadSuppliersTemporary();
                    _products = LoadProductsTemporary();
                    _allProducts = _purchaseService.LoadProducts();
                });

                // ربط البيانات
                cmbSupplier.ItemsSource = _suppliers;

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
                var invoice = _purchaseService.GetPurchaseInvoiceById(_invoiceId.Value);
                if (invoice == null)
                {
                    MessageBox.Show("لم يتم العثور على الفاتورة", "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                    return;
                }

                // ملء البيانات الأساسية
                txtInvoiceNumber.Text = invoice.InvoiceNumber;
                cmbSupplier.SelectedValue = invoice.SupplierId;
                dpInvoiceDate.SelectedDate = invoice.InvoiceDate;
                txtNotes.Text = invoice.Notes;

                // تحميل تفاصيل الفاتورة مع الصور 🖼️
                var details = _purchaseService.GetPurchaseInvoiceDetailsWithImages(_invoiceId.Value); // ✅
                _invoiceDetails.Clear();
                foreach (var detail in details)
                {
                    _invoiceDetails.Add(detail);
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
            _searchTimer = new System.Timers.Timer(300); // 300ms للاستجابة السريعة
            _searchTimer.Elapsed += SearchTimer_Elapsed;
            _searchTimer.AutoReset = false;
        }

        // البحث في النص - Event Handler المفقود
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

        // البحث في المنتجات - محسن ومطور
        private void SearchProducts(string searchText)
        {
            if (string.IsNullOrEmpty(searchText) || searchText.Length < 2)
            {
                if (borderSearchResults != null)
                    borderSearchResults.Visibility = Visibility.Collapsed;
                return;
            }

            searchText = searchText.ToLower().Trim();

            // بحث متقدم في الاسم، الكود، والباركود
            _filteredProducts = _allProducts?.Where(p =>
                (p.ProductName != null && p.ProductName.ToLower().Contains(searchText)) ||
                (p.Barcode != null && p.Barcode.ToLower().Contains(searchText))
            ).Take(15).ToList() ; // أول 15 نتيجة للسرعة

            if (lstSearchResults != null)
            {
                lstSearchResults.ItemsSource = _filteredProducts;
            }

            if (borderSearchResults != null)
            {
                borderSearchResults.Visibility = _filteredProducts.Any() ? Visibility.Visible : Visibility.Collapsed;
            }

            // اختيار أول عنصر تلقائياً للتنقل السريع بالكيبورد
            if (_filteredProducts.Any() && lstSearchResults != null)
            {
                lstSearchResults.SelectedIndex = 0;
            }
        }

        // البحث بالباركود - Event Handler المفقود
        private void TxtBarcode_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtBarcode == null) return;

            string barcode = txtBarcode.Text.Trim();

            if (string.IsNullOrEmpty(barcode) || barcode.Length < 3)
                return;

            // البحث في الباركود
            var product = _allProducts?.FirstOrDefault(p =>
                p.Barcode != null && p.Barcode.Equals(barcode, StringComparison.OrdinalIgnoreCase));

            if (product != null)
            {
                SelectProduct(product);
                txtBarcode.Clear(); // مسح الباركود بعد الاختيار
            }
        }

        // معالجة الضغط على المفاتيح في البحث - Event Handler المفقود
        private void TxtProductSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && _filteredProducts?.Any() == true)
            {
                SelectProduct(_filteredProducts.First());
                e.Handled = true;
            }
            else if (e.Key == Key.Down && lstSearchResults?.Items.Count > 0)
            {
                lstSearchResults.Focus();
                lstSearchResults.SelectedIndex = 0;
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ClearSelection();
                e.Handled = true;
            }
        }

        // معالجة الضغط على المفاتيح في الباركود - Event Handler المفقود
        private void TxtBarcode_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                TxtBarcode_TextChanged(sender, null);
                e.Handled = true;
            }
        }

        #endregion

        #region اختيار المنتجات

        // اختيار منتج من نتائج البحث - Event Handler المفقود
        private void LstSearchResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // فقط نعرض المعاينة، الاختيار الفعلي يتم بـ Enter أو النقر المزدوج
            if (lstSearchResults?.SelectedItem is Product product)
            {
                // يمكن إضافة معاينة سريعة هنا لاحقاً
            }
        }

        // معالجة الضغط على المفاتيح في قائمة النتائج - Event Handler المفقود
        private void LstSearchResults_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && lstSearchResults?.SelectedItem is ProductViewModelInPurchase product)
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

        // اختيار منتج - محسن
        private void SelectProduct(ProductViewModelInPurchase product)
        {
            if (product == null) return;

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

        // عرض تفاصيل المنتج المختار - محسن
        private void ShowSelectedProductDetails(ProductViewModelInPurchase product)
        {
            if (product == null) return;

            // تحديث التسميات
            if (lblSelectedProductName != null)
                lblSelectedProductName.Text = product.ProductName ?? "غير محدد";

            if (lblSelectedProductCode != null)
                lblSelectedProductCode.Text = $"الباركود: {product.Barcode ?? "غير محدد"}";

            if (lblSelectedProductStock != null)
                lblSelectedProductStock.Text = $"السعر المرجعي: {product.ReferencePrice:F2} جنيه";

            // 🖼️ عرض صورة المنتج من المسار
            if (imgSelectedProduct != null)
            {
                if (!string.IsNullOrEmpty(product.ImagePath))
                {
                    try
                    {
                        string imagesFolder = Path.Combine(
                            AppDomain.CurrentDomain.BaseDirectory,
                            "ProductImages"
                        );
                        string fullPath = Path.Combine(imagesFolder, product.ImagePath);

                        if (File.Exists(fullPath))
                        {
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                            bitmap.EndInit();
                            bitmap.Freeze();

                            imgSelectedProduct.Source = bitmap;
                            _selectedProductImagePath = product.ImagePath;
                        }
                        else
                        {
                            imgSelectedProduct.Source = GetNoImageBitmap();
                            _selectedProductImagePath = null;
                        }
                    }
                    catch
                    {
                        imgSelectedProduct.Source = GetNoImageBitmap();
                        _selectedProductImagePath = null;
                    }
                }
                else
                {
                    imgSelectedProduct.Source = GetNoImageBitmap();
                    _selectedProductImagePath = null;
                }
            }

            // تعيين السعر الافتراضي
            if (txtUnitPrice != null)
                txtUnitPrice.Text = product.ReferencePrice.ToString("F2");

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

        // إلغاء الاختيار - Event Handler المفقود
        private void BtnClearSelection_Click(object sender, RoutedEventArgs e)
        {
            ClearSelection();
        }

        private void ClearSelection()
        {
            _selectedProduct = null;
            _selectedProductImagePath = null; // ✅ مسح المسار

            if (gridSelectedProduct != null)
                gridSelectedProduct.Visibility = Visibility.Collapsed;

            if (txtProductSearch != null)
                txtProductSearch.Clear();

            if (txtBarcode != null)
                txtBarcode.Clear();

            if (txtQuantity != null)
                txtQuantity.Text = "1";

            if (txtUnitPrice != null)
                txtUnitPrice.Clear();

            if (borderSearchResults != null)
                borderSearchResults.Visibility = Visibility.Collapsed;

            if (imgSelectedProduct != null)
                imgSelectedProduct.Source = null;

            if (txtProductSearch != null)
                txtProductSearch.Focus();
        }

        #endregion

        #region التحقق من المدخلات

        // التحقق من صحة إدخال الأرقام - Event Handler المفقود
        private void TxtQuantity_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            // السماح بالأرقام فقط
            e.Handled = !IsTextNumeric(e.Text, false);
        }

        private void TxtUnitPrice_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            // السماح بالأرقام والعلامة العشرية
            e.Handled = !IsTextNumeric(e.Text, true);
        }

        // التحقق من كون النص رقمي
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

        // معالجة الضغط على المفاتيح في الكمية - Event Handler المفقود
        private void TxtQuantity_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (txtUnitPrice != null)
                {
                    txtUnitPrice.Focus();
                    txtUnitPrice.SelectAll();
                }
                e.Handled = true;
            }
        }

        // معالجة الضغط على المفاتيح في السعر - Event Handler المفقود
        private void TxtUnitPrice_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnAddProduct_Click(btnAddProduct, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        #endregion

        #region أحداث المنتجات

        // تحديث دالة BtnAddProduct_Click
        private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
        {
            ProductViewModelInPurchase selectedProduct = _selectedProduct;

            if (selectedProduct == null)
            {
                MessageBox.Show("يرجى اختيار منتج أولاً", "تنبيه",
                               MessageBoxButton.OK, MessageBoxImage.Warning);

                if (txtProductSearch != null)
                    txtProductSearch.Focus();
                return;
            }

            if (!ValidateProductInput()) return;

            try
            {
                int quantity = int.Parse(txtQuantity.Text);
                decimal unitPrice = decimal.Parse(txtUnitPrice.Text);

                var existingDetail = _invoiceDetails.FirstOrDefault(d => d.ProductId == selectedProduct.ProductId);

                if (existingDetail != null)
                {
                    var result = MessageBox.Show(
                        $"المنتج موجود في الفاتورة بكمية {existingDetail.Quantity}\nهل تريد زيادة الكمية؟",
                        "منتج موجود",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        existingDetail.Quantity += quantity;
                        existingDetail.TotalPrice = existingDetail.Quantity * existingDetail.UnitPrice;
                        existingDetail.UnitPrice = unitPrice;

                        // ✅ تحديث المسار
                        if (!string.IsNullOrEmpty(_selectedProductImagePath))
                            existingDetail.ImagePath = _selectedProductImagePath;

                        dgInvoiceItems.ItemsSource = null;
                        dgInvoiceItems.ItemsSource = _invoiceDetails;
                        UpdateTotals();
                    }
                }
                else
                {
                    // ✅ إنشاء تفصيلة جديدة مع المسار
                    var detail = new PurchaseInvoiceDetail
                    {
                        ProductId = selectedProduct.ProductId,
                        ProductName = selectedProduct.ProductName,
                        Barcode = selectedProduct.Barcode,
                        Quantity = quantity,
                        UnitPrice = unitPrice,
                        ImagePath = _selectedProductImagePath ?? selectedProduct.ImagePath // ✅
                    };

                    _invoiceDetails.Add(detail);
                }

                AddToQuickProducts(selectedProduct);
                ClearSelection();

                if (txtProductSearch != null)
                    txtProductSearch.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في إضافة المنتج: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        // عرض صورة من نتائج البحث
        private void ProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (sender is Border border && border.Tag is ProductViewModelInPurchase product)
                {
                    if (!string.IsNullOrEmpty(product.ImagePath))
                    {
                        var viewer = new ImageViewerWindow(product.ImagePath, product.ProductName);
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
                if (!string.IsNullOrEmpty(_selectedProductImagePath))
                {
                    var viewer = new ImageViewerWindow(_selectedProductImagePath,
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
        // عرض صورة من الجدول
        // ✅ عرض صورة من الجدول
        // ✅ معالج محسن للنقر على الصور في DataGrid
        // ✅ عرض صورة من الجدول
        private void DataGridProductImage_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                PurchaseInvoiceDetail detail = null;

                if (sender is FrameworkElement element)
                {
                    detail = element.Tag as PurchaseInvoiceDetail;

                    if (detail == null)
                        detail = element.DataContext as PurchaseInvoiceDetail;

                    if (detail == null && element.Parent is FrameworkElement parent)
                        detail = parent.Tag as PurchaseInvoiceDetail ?? parent.DataContext as PurchaseInvoiceDetail;
                }

                if (detail != null && !string.IsNullOrEmpty(detail.ImagePath))
                {
                    var viewer = new ImageViewerWindow(detail.ImagePath, detail.ProductName);
                    viewer.ShowDialog();
                }
                else
                {
                    MessageBox.Show("لا توجد صورة لهذا المنتج", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }

                e.Handled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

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
                  
                    // ✅ قراءة البيانات بالنظام الجديد الذكي
                    var productsFromExcel = _purchaseService.ReadPurchaseInvoiceDetailsFromExcel(openFileDialog.FileName);

                    if (productsFromExcel.Count == 0)
                    {
                        MessageBox.Show("لم يتم العثور على أي منتجات في الملف", "تنبيه",
                                       MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    int addedCount = 0;
                    int skippedCount = 0;
                    var errors = new System.Text.StringBuilder();

                    foreach (var item in productsFromExcel)
                    {
                        // البحث عن المنتج
                        var product = _allProducts?.FirstOrDefault(p => p.Barcode == item.Barcode);

                        if (product == null)
                        {
                            errors.AppendLine($"• المنتج بالباركود {item.Barcode} غير موجود");
                            skippedCount++;
                            continue;
                        }

                        // التحقق من المخزون
                        if (product.CurrentStock < item.Quantity)
                        {
                            errors.AppendLine($"• {product.ProductName}: كمية غير كافية (المطلوب: {item.Quantity}, المتوفر: {product.CurrentStock})");
                            skippedCount++;
                            continue;
                        }

                        // إضافة أو تحديث المنتج في الفاتورة
                        var existingDetail = _invoiceDetails.FirstOrDefault(d => d.ProductId == product.ProductId);

                        if (existingDetail != null)
                        {
                            existingDetail.Quantity += item.Quantity;
                            if (item.UnitPrice > 0)
                                existingDetail.UnitPrice = item.UnitPrice;
                        }
                        else
                        {
                            var detail = new PurchaseInvoiceDetail
                            {
                                ProductId = product.ProductId,
                                ProductName = product.ProductName,
                                Barcode = product.Barcode,
                                Quantity = item.Quantity,
                                UnitPrice = item.UnitPrice > 0 ? item.UnitPrice : product.ReferencePrice
                            };
                            _invoiceDetails.Add(detail);
                        }

                        addedCount++;
                    }

                    // ✅ تحديث الواجهة
                    dgInvoiceItems.ItemsSource = null;
                    dgInvoiceItems.ItemsSource = _invoiceDetails;
                    UpdateTotals();

                    // ✅ عرض النتيجة
                    string message = $"✅ تمت إضافة {addedCount} منتج بنجاح";

                    if (skippedCount > 0)
                    {
                        message += $"\n⚠️ تم تخطي {skippedCount} منتج\n\nالأخطاء:\n{errors}";
                    }

                    MessageBox.Show(message, "نتيجة الاستيراد",
                                   MessageBoxButton.OK,
                                   skippedCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"حدث خطأ أثناء استيراد الملف:\n\n{ex.Message}", "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnDeleteDetail_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is PurchaseInvoiceDetail detail)
            {
                var result = MessageBox.Show($"هل تريد حذف منتج: {detail.ProductName}؟",
                                           "تأكيد الحذف",
                                           MessageBoxButton.YesNo,
                                           MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _invoiceDetails.Remove(detail);
                }
            }
        }

        #endregion

        #region المنتجات السريعة

        // تحميل المنتجات السريعة - محسن
        private void LoadQuickProducts()
        {
            if (pnlQuickProducts == null || _allProducts == null) return;

            // تحميل أول 12 منتج كأمثلة (يمكن تحسينها لاحقاً لتكون الأكثر استخداماً)
            var quickProducts = _allProducts.Take(12).ToList();

            pnlQuickProducts.Children.Clear();

            foreach (var product in quickProducts)
            {
                var btn = new Button
                {
                    Content = product.ProductName?.Length > 12 ?
                             product.ProductName.Substring(0, 12) + "..." :
                             product.ProductName ?? "غير محدد",
                    Tag = product,
                    Height = 30,
                    MinWidth = 90,
                    MaxWidth = 120,
                    Margin = new Thickness(3, 2, 3, 2),
                    Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 150, 243)),
                    Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White),
                    FontWeight = FontWeights.Bold,
                    FontSize = 10,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = product.ProductName
                };

                btn.Click += QuickProductBtn_Click;
                pnlQuickProducts.Children.Add(btn);
            }
        }

        // النقر على منتج سريع
        private void QuickProductBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ProductViewModelInPurchase product)
            {
                SelectProduct(product);
            }
        }

        // إضافة منتج للمنتجات السريعة - محسن
        private void AddToQuickProducts(ProductViewModelInPurchase product)
        {
            if (pnlQuickProducts == null || product == null) return;

            // البحث عن الزر الموجود
            var existingBtn = pnlQuickProducts.Children.OfType<Button>()
                .FirstOrDefault(b => b.Tag is Product p && p.ProductId == product.ProductId);

            if (existingBtn == null && pnlQuickProducts.Children.Count < 16)
            {
                // إضافة زر جديد في البداية
                var btn = new Button
                {
                    Content = product.ProductName?.Length > 12 ?
                             product.ProductName.Substring(0, 12) + "..." :
                             product.ProductName ?? "غير محدد",
                    Tag = product,
                    Height = 30,
                    MinWidth = 90,
                    MaxWidth = 120,
                    Margin = new Thickness(3, 2, 3, 2),
                    Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)),
                    Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White),
                    FontWeight = FontWeights.Bold,
                    FontSize = 10,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = $"تم إضافته مؤخراً: {product.ProductName}"
                };

                btn.Click += QuickProductBtn_Click;
                pnlQuickProducts.Children.Insert(0, btn);

                // حذف الزر الأخير إذا تجاوزنا الحد الأقصى
                if (pnlQuickProducts.Children.Count > 16)
                {
                    pnlQuickProducts.Children.RemoveAt(pnlQuickProducts.Children.Count - 1);
                }
            }
        }

        #endregion

        #region البحث المتقدم

        // نافذة البحث المتقدم - Event Handler المفقود
        private void BtnAdvancedSearch_Click(object sender, RoutedEventArgs e)
        {
            // يمكن تطوير نافذة بحث متقدمة لاحقاً
            MessageBox.Show("البحث المتقدم - سيتم تطبيقه في التحديث القادم\n\n" +
                           "المميزات القادمة:\n" +
                           "• البحث بالتصنيف\n" +
                           "• البحث بالمورد\n" +
                           "• فلترة بالسعر\n" +
                           "• ترتيب النتائج",
                           "قريباً",
                           MessageBoxButton.OK, MessageBoxImage.Information);
        }

        #endregion

        #region أحداث الأزرار الرئيسية

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateInvoiceData()) return;

            try
            {
                Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

                // إنشاء كائن الفاتورة
                var invoice = new PurchaseInvoice
                {
                    InvoiceId = _invoiceId ?? 0,
                    InvoiceNumber = txtInvoiceNumber.Text.Trim(),
                    SupplierId = (int)cmbSupplier.SelectedValue,
                    InvoiceDate = dpInvoiceDate.SelectedDate.Value,
                    Notes = txtNotes.Text.Trim()
                };

                var details = _invoiceDetails.ToList();

                if (_isEditMode)
                {
                    // تعديل فاتورة موجودة
                    _purchaseService.UpdatePurchaseInvoice(invoice, details);
                    MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    // إضافة فاتورة جديدة
                    int newInvoiceId = _purchaseService.AddPurchaseInvoice(invoice, details);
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
            if (_invoiceDetails.Count > 0)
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
            // التحقق من البيانات الأساسية
            if (string.IsNullOrWhiteSpace(txtInvoiceNumber.Text))
            {
                MessageBox.Show("يجب إدخال رقم الفاتورة", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtInvoiceNumber.Focus();
                return false;
            }

            if (cmbSupplier.SelectedValue == null)
            {
                MessageBox.Show("يجب اختيار المورد", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                cmbSupplier.Focus();
                return false;
            }

            if (!dpInvoiceDate.SelectedDate.HasValue)
            {
                MessageBox.Show("يجب اختيار تاريخ الفاتورة", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                dpInvoiceDate.Focus();
                return false;
            }

            // التحقق من وجود تفاصيل
            if (_invoiceDetails.Count == 0)
            {
                MessageBox.Show("يجب إضافة منتج واحد على الأقل", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);

                if (txtProductSearch != null)
                    txtProductSearch.Focus();
                return false;
            }

            // التحقق من صحة التفاصيل
            foreach (var detail in _invoiceDetails)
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

                if (txtProductSearch != null)
                    txtProductSearch.Focus();
                return false;
            }

            if (!int.TryParse(txtQuantity?.Text, out int quantity) || quantity <= 0)
            {
                MessageBox.Show("يجب إدخال كمية صحيحة أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                if (txtQuantity != null)
                {
                    txtQuantity.Focus();
                    txtQuantity.SelectAll();
                }
                return false;
            }

            if (!decimal.TryParse(txtUnitPrice?.Text, out decimal unitPrice) || unitPrice <= 0)
            {
                MessageBox.Show("يجب إدخال سعر صحيح أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                if (txtUnitPrice != null)
                {
                    txtUnitPrice.Focus();
                    txtUnitPrice.SelectAll();
                }
                return false;
            }

            return true;
        }

        private void ValidateNumericInput(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                string text = textBox.Text;
                if (!string.IsNullOrEmpty(text))
                {
                    if (textBox == txtQuantity)
                    {
                        if (!int.TryParse(text, out _))
                        {
                            textBox.Background = System.Windows.Media.Brushes.LightPink;
                            return;
                        }
                    }
                    else if (textBox == txtUnitPrice)
                    {
                        if (!decimal.TryParse(text, out _))
                        {
                            textBox.Background = System.Windows.Media.Brushes.LightPink;
                            return;
                        }
                    }
                }
                textBox.Background = System.Windows.Media.Brushes.White;
            }
        }

        #endregion

        #region الدوال المساعدة

        private void UpdateTotals()
        {
            if (lblTotalItems != null)
                lblTotalItems.Text = _invoiceDetails.Count.ToString();

            if (lblTotalAmount != null)
                lblTotalAmount.Text = _invoiceDetails.Sum(d => d.TotalPrice).ToString("N2");
        }

        private void ClearAllData()
        {
            txtInvoiceNumber.Text = _isEditMode ? txtInvoiceNumber.Text : _purchaseService.GenerateInvoiceNumber();
            cmbSupplier.SelectedIndex = -1;
            dpInvoiceDate.SelectedDate = DateTime.Today;
            if (txtNotes != null)
                txtNotes.Text = "";
            _invoiceDetails.Clear();
            ClearSelection();
        }

        #endregion

        #region البيانات المؤقتة (سيتم استبدالها بالـ Services)

        /// <summary>
        /// تحميل الموردين مؤقتاً - سيتم استبداله بـ SupplierService
        /// </summary>
        private List<Supplier> LoadSuppliersTemporary()
        {
            try
            {
                var dbHelper = new WarehouseSystem.Data.DatabaseHelper();
                var dt = dbHelper.ExecuteQuery("SELECT * FROM Suppliers ORDER BY SupplierName");

                var suppliers = new List<Supplier>();
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    suppliers.Add(new Supplier
                    {
                        SupplierId = Convert.ToInt32(row["SupplierId"]),
                        SupplierName = row["SupplierName"].ToString(),
                        Phone = row["Phone"]?.ToString(),
                        Address = row["Address"]?.ToString(),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }
                return suppliers;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل الموردين: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return new List<Supplier>();
            }
        }

        /// <summary>
        /// تحميل المنتجات مؤقتاً - سيتم استبداله بـ ProductService
        /// </summary>
        private List<Product> LoadProductsTemporary()
        {
            try
            {
                

                var dbHelper = new WarehouseSystem.Data.DatabaseHelper();
                var dt = dbHelper.ExecuteQuery(@"
                    SELECT ProductId, Barcode, ProductName, ReferencePrice, 
                           MinimumStock, CreatedDate
                    FROM Products 
                    ORDER BY ProductName");

                var products = new List<Product>();
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    products.Add(new Product
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"]?.ToString(),
                        ProductName = row["ProductName"]?.ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }
                return products;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل المنتجات: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return new List<Product>();
            }
        }

        #endregion

        #region تنظيف الموارد

        // تنظيف الموارد عند إغلاق النافذة
        protected override void OnClosed(EventArgs e)
        {
            _searchTimer?.Stop();
            _searchTimer?.Dispose();
            base.OnClosed(e);
        }

        #endregion

        #region التحقق من المدخلات في الجدول

        /// <summary>
        /// التحقق من إدخال أرقام صحيحة فقط (للكمية)
        /// </summary>
        private void DataGrid_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            // السماح بالأرقام فقط
            e.Handled = !IsTextNumeric(e.Text, false);
        }

        /// <summary>
        /// التحقق من إدخال أرقام عشرية (للسعر)
        /// </summary>
        private void DataGrid_PreviewTextInput_Decimal(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            // السماح بالأرقام والنقطة العشرية
            e.Handled = !IsTextNumeric(e.Text, true);
        }

        #endregion

    }
}