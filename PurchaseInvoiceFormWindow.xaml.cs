using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WarehouseSystem.Models;
using WarehouseSystem.Services;

namespace WarehouseSystem.Windows
{
    public partial class PurchaseInvoiceFormWindow : Window
    {
        private readonly PurchaseInvoiceService _purchaseService;
        private readonly ObservableCollection<PurchaseInvoiceDetail> _invoiceDetails;

        // سيتم استبدالها بالـ Services الحقيقية عند إنشائها
        private List<Supplier> _suppliers;
        private List<Product> _products;

        private int? _invoiceId; // للتمييز بين إضافة وتعديل
        private bool _isEditMode;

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
        }

        #region التهيئة

        private void InitializeWindow()
        {
            // تعيين العنوان
            lblTitle.Text = _isEditMode ? "تعديل فاتورة الشراء" : "إضافة فاتورة شراء جديدة";

            // ربط البيانات
            dgDetails.ItemsSource = _invoiceDetails;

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

            cmbProduct.SelectionChanged += CmbProduct_SelectionChanged;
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
                });

                // ربط البيانات
                cmbSupplier.ItemsSource = _suppliers;
                cmbProduct.ItemsSource = _products;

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

                // تحميل تفاصيل الفاتورة
                var details = _purchaseService.GetPurchaseInvoiceDetails(_invoiceId.Value);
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

        #region أحداث المنتجات

        private void CmbProduct_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbProduct.SelectedItem is Product selectedProduct)
            {
                // تعيين السعر المرجعي تلقائياً
                txtUnitPrice.Text = selectedProduct.ReferencePrice.ToString("F2");
            }
        }

        private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateProductInput()) return;

            try
            {
                var selectedProduct = cmbProduct.SelectedItem as Product;
                int quantity = int.Parse(txtQuantity.Text);
                decimal unitPrice = decimal.Parse(txtUnitPrice.Text);

                // التحقق من عدم تكرار المنتج
                if (_invoiceDetails.Any(d => d.ProductId == selectedProduct.ProductId))
                {
                    MessageBox.Show("المنتج موجود مسبقاً في الفاتورة", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // إضافة المنتج
                var detail = new PurchaseInvoiceDetail
                {
                    ProductId = selectedProduct.ProductId,
                    ProductName = selectedProduct.ProductName,
                    Barcode = selectedProduct.Barcode,
                    Quantity = quantity,
                    UnitPrice = unitPrice
                };

                _invoiceDetails.Add(detail);

                // مسح البيانات المدخلة
                ClearProductInput();
                cmbProduct.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في إضافة المنتج: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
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
                cmbProduct.Focus();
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
            if (cmbProduct.SelectedValue == null)
            {
                MessageBox.Show("يجب اختيار المنتج", "بيانات ناقصة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                cmbProduct.Focus();
                return false;
            }

            if (!int.TryParse(txtQuantity.Text, out int quantity) || quantity <= 0)
            {
                MessageBox.Show("يجب إدخال كمية صحيحة أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtQuantity.Focus();
                txtQuantity.SelectAll();
                return false;
            }

            if (!decimal.TryParse(txtUnitPrice.Text, out decimal unitPrice) || unitPrice <= 0)
            {
                MessageBox.Show("يجب إدخال سعر صحيح أكبر من صفر", "بيانات غير صحيحة",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                txtUnitPrice.Focus();
                txtUnitPrice.SelectAll();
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
            lblTotalItems.Text = _invoiceDetails.Count.ToString();
            lblTotalAmount.Text = _invoiceDetails.Sum(d => d.TotalPrice).ToString("N2");
        }

        private void ClearProductInput()
        {
            cmbProduct.SelectedIndex = -1;
            txtQuantity.Text = "1";
            txtUnitPrice.Text = "";
        }

        private void ClearAllData()
        {
            txtInvoiceNumber.Text = _isEditMode ? txtInvoiceNumber.Text : _purchaseService.GenerateInvoiceNumber();
            cmbSupplier.SelectedIndex = -1;
            dpInvoiceDate.SelectedDate = DateTime.Today;
            txtNotes.Text = "";
            _invoiceDetails.Clear();
            ClearProductInput();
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
                        Phone = row["Phone"].ToString(),
                        Address = row["Address"].ToString(),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }
                return suppliers;
            }
            catch
            {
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
                var dt = dbHelper.ExecuteQuery("SELECT * FROM Products ORDER BY ProductName");

                var products = new List<Product>();
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    products.Add(new Product
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"].ToString(),
                        ProductName = row["ProductName"].ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }
                return products;
            }
            catch
            {
                return new List<Product>();
            }
        }

        #endregion
    }
}

//using System;
//using System.Collections.Generic;
//using System.Collections.ObjectModel;
//using System.Linq;
//using System.Threading.Tasks;
//using System.Windows;
//using System.Windows.Controls;
//using System.Windows.Input;
//using WarehouseSystem.Models;
//using WarehouseSystem.Services;

//public partial class PurchaseInvoiceFormWindow : Window
//{
//    // المتغيرات الخاصة بالـ AutoComplete
//    private List<Product> allProducts;
//    private Product selectedProduct;
//    private ObservableCollection<Product> productSuggestions;

//    // متغير للتحكم في إظهار/إخفاء الاقتراحات
//    private bool isNavigatingWithKeyboard = false;

//    private async void LoadProducts()
//    {
//        try
//        {
//            // تحميل جميع المنتجات (يفترض وجود ProductService)
//            var productService = new ProductService(); // أو استخدم الطريقة المناسبة لديك
//            allProducts = await productService.GetAllProductsAsync();

//            // تهيئة قائمة الاقتراحات
//            productSuggestions = new ObservableCollection<Product>();
//            lstSuggestions.ItemsSource = productSuggestions;
//        }
//        catch (Exception ex)
//        {
//            MessageBox.Show($"خطأ في تحميل المنتجات: {ex.Message}", "خطأ", 
//                          MessageBoxButton.OK, MessageBoxImage.Error);
//        }
//    }

//    #region أحداث البحث والـ AutoComplete

//    private void TxtProductSearch_TextChanged(object sender, TextChangedEventArgs e)
//    {
//        if (isNavigatingWithKeyboard) return;

//        var searchText = txtProductSearch.Text.Trim();

//        if (string.IsNullOrEmpty(searchText))
//        {
//            HideSuggestions();
//            ClearSelectedProduct();
//            return;
//        }

//        // البحث في المنتجات
//        var suggestions = FilterProducts(searchText);

//        productSuggestions.Clear();
//        foreach (var product in suggestions.Take(10)) // أقصى 10 اقتراحات
//        {
//            productSuggestions.Add(product);
//        }

//        if (productSuggestions.Count > 0)
//        {
//            ShowSuggestions();
//        }
//        else
//        {
//            HideSuggestions();
//        }
//    }

//    private List<Product> FilterProducts(string searchText)
//    {
//        if (allProducts == null) return new List<Product>();

//        var lowerSearchText = searchText.ToLower();

//        return allProducts.Where(p => 
//            p.ProductName.ToLower().Contains(lowerSearchText) ||
//            p.Barcode.ToLower().Contains(lowerSearchText)
//        ).OrderBy(p => p.ProductName).ToList();
//    }

//    private void TxtProductSearch_KeyDown(object sender, KeyEventArgs e)
//    {
//        switch (e.Key)
//        {
//            case Key.Down:
//                if (popupSuggestions.IsOpen && lstSuggestions.Items.Count > 0)
//                {
//                    isNavigatingWithKeyboard = true;
//                    lstSuggestions.Focus();
//                    lstSuggestions.SelectedIndex = 0;
//                    e.Handled = true;
//                }
//                break;

//            case Key.Enter:
//                if (lstSuggestions.SelectedItem != null)
//                {
//                    SelectProduct(lstSuggestions.SelectedItem as Product);
//                }
//                else if (productSuggestions.Count == 1)
//                {
//                    SelectProduct(productSuggestions[0]);
//                }
//                e.Handled = true;
//                break;

//            case Key.Escape:
//                HideSuggestions();
//                e.Handled = true;
//                break;
//        }
//    }

//    private void TxtProductSearch_GotFocus(object sender, RoutedEventArgs e)
//    {
//        // إظهار placeholder text
//        if (string.IsNullOrEmpty(txtProductSearch.Text))
//        {
//            txtProductSearch.Foreground = System.Windows.Media.Brushes.Gray;
//            txtProductSearch.Text = txtProductSearch.Tag.ToString();
//        }
//    }

//    private void TxtProductSearch_LostFocus(object sender, RoutedEventArgs e)
//    {
//        // إخفاء placeholder text
//        if (txtProductSearch.Text == txtProductSearch.Tag.ToString())
//        {
//            txtProductSearch.Text = "";
//            txtProductSearch.Foreground = System.Windows.Media.Brushes.Black;
//        }

//        // إخفاء الاقتراحات بعد فترة قصيرة
//        Task.Delay(200).ContinueWith(_ =>
//        {
//            Dispatcher.Invoke(() => HideSuggestions());
//        });
//    }

//    #endregion

//    #region أحداث قائمة الاقتراحات

//    private void LstSuggestions_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
//    {
//        if (lstSuggestions.SelectedItem is Product product)
//        {
//            SelectProduct(product);
//        }
//    }

//    private void LstSuggestions_KeyDown(object sender, KeyEventArgs e)
//    {
//        switch (e.Key)
//        {
//            case Key.Enter:
//                if (lstSuggestions.SelectedItem is Product product)
//                {
//                    SelectProduct(product);
//                }
//                e.Handled = true;
//                break;

//            case Key.Escape:
//                HideSuggestions();
//                txtProductSearch.Focus();
//                e.Handled = true;
//                break;

//            case Key.Up:
//                if (lstSuggestions.SelectedIndex == 0)
//                {
//                    txtProductSearch.Focus();
//                    e.Handled = true;
//                }
//                break;
//        }
//    }

//    #endregion

//    #region أحداث حقول الإدخال

//    private void TxtQuantity_KeyDown(object sender, KeyEventArgs e)
//    {
//        if (e.Key == Key.Enter)
//        {
//            txtUnitPrice.Focus();
//        }
//    }

//    private void TxtUnitPrice_KeyDown(object sender, KeyEventArgs e)
//    {
//        if (e.Key == Key.Enter)
//        {
//            BtnAddProduct_Click(sender, null);
//        }
//    }

//    #endregion

//    #region وظائف مساعدة

//    private void ShowSuggestions()
//    {
//        popupSuggestions.IsOpen = true;
//    }

//    private void HideSuggestions()
//    {
//        popupSuggestions.IsOpen = false;
//        isNavigatingWithKeyboard = false;
//    }

//    private void SelectProduct(Product product)
//    {
//        if (product == null) return;

//        selectedProduct = product;
//        txtProductSearch.Text = product.ProductName;
//        txtProductSearch.Foreground = System.Windows.Media.Brushes.Black;

//        // إظهار معلومات المنتج
//        ShowProductInfo(product);

//        // إخفاء الاقتراحات
//        HideSuggestions();

//        // وضع السعر المرجعي إذا كان متوفراً
//        if (product.ReferencePrice > 0)
//        {
//            txtUnitPrice.Text = product.ReferencePrice.ToString("N2");
//        }

//        // التركيز على حقل الكمية
//        txtQuantity.Focus();
//        txtQuantity.SelectAll();
//    }

//    private void ShowProductInfo(Product product)
//    {
//        lblSelectedProduct.Text = product.ProductName;
//        lblSelectedBarcode.Text = product.Barcode;
//        lblReferencePrice.Text = product.ReferencePrice.ToString("N2");
//        gridProductInfo.Visibility = Visibility.Visible;
//    }

//    private void ClearSelectedProduct()
//    {
//        selectedProduct = null;
//        gridProductInfo.Visibility = Visibility.Collapsed;
//        txtUnitPrice.Text = "";
//    }

//    private void BtnFocusSearch_Click(object sender, RoutedEventArgs e)
//    {
//        txtProductSearch.Focus();
//        txtProductSearch.SelectAll();
//    }

//    // تعديل الدالة الأصلية لإضافة المنتج
//    private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
//    {
//        try
//        {
//            // التحقق من اختيار المنتج
//            if (selectedProduct == null)
//            {
//                MessageBox.Show("يرجى اختيار منتج من قائمة البحث", "تنبيه", 
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//                txtProductSearch.Focus();
//                return;
//            }

//            // التحقق من الكمية
//            if (!decimal.TryParse(txtQuantity.Text, out decimal quantity) || quantity <= 0)
//            {
//                MessageBox.Show("يرجى إدخال كمية صحيحة", "تنبيه", 
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//                txtQuantity.Focus();
//                return;
//            }

//            // التحقق من السعر
//            if (!decimal.TryParse(txtUnitPrice.Text, out decimal unitPrice) || unitPrice <= 0)
//            {
//                MessageBox.Show("يرجى إدخال سعر صحيح", "تنبيه", 
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//                txtUnitPrice.Focus();
//                return;
//            }

//            // التحقق من عدم تكرار المنتج
//            var existingDetail = invoiceDetails.FirstOrDefault(d => d.ProductId == selectedProduct.ProductId);
//            if (existingDetail != null)
//            {
//                // تحديث الكمية والسعر للمنتج الموجود
//                existingDetail.Quantity += quantity;
//                existingDetail.UnitPrice = unitPrice; // أو يمكنك حساب متوسط السعر
//                existingDetail.UpdateTotalPrice();
//            }
//            else
//            {
//                // إضافة منتج جديد
//                var detail = new PurchaseInvoiceDetail
//                {
//                    ProductId = selectedProduct.ProductId,
//                    ProductName = selectedProduct.ProductName,
//                    Barcode = selectedProduct.Barcode,
//                    Quantity = quantity,
//                    UnitPrice = unitPrice
//                };
//                detail.UpdateTotalPrice();

//                invoiceDetails.Add(detail);
//            }

//            // تحديث الإجماليات
//            UpdateTotals();

//            // مسح الحقول للإدخال التالي
//            ClearProductInputs();

//            // التركيز على البحث للمنتج التالي
//            txtProductSearch.Focus();
//        }
//        catch (Exception ex)
//        {
//            MessageBox.Show($"خطأ في إضافة المنتج: {ex.Message}", "خطأ", 
//                          MessageBoxButton.OK, MessageBoxImage.Error);
//        }
//    }

//    private void ClearProductInputs()
//    {
//        txtProductSearch.Text = "";
//        txtQuantity.Text = "1";
//        txtUnitPrice.Text = "";
//        ClearSelectedProduct();
//    }

//    #endregion

//    #region اختصارات لوحة المفاتيح

//    protected override void OnKeyDown(KeyEventArgs e)
//    {
//        // F2 للتركيز على البحث
//        if (e.Key == Key.F2)
//        {
//            txtProductSearch.Focus();
//            txtProductSearch.SelectAll();
//            e.Handled = true;
//        }
//        // F3 لإضافة المنتج
//        else if (e.Key == Key.F3)
//        {
//            BtnAddProduct_Click(null, null);
//            e.Handled = true;
//        }
//        // F5 لحفظ الفاتورة
//        else if (e.Key == Key.F5)
//        {
//            BtnSave_Click(null, null);
//            e.Handled = true;
//        }

//        base.OnKeyDown(e);
//    }

//    #endregion
//}