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
                txtNotes.Text = invoice.Notes;

                // تحميل تفاصيل الفاتورة
                var details = _salesInvoiceService.GetSalesInvoiceDetails(_invoiceId.Value);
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

        // إلغاء الاختيار
        private void BtnClearSelection_Click(object sender, RoutedEventArgs e)
        {
            ClearSelection();
        }

        private void ClearSelection()
        {
            _selectedProduct = null;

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

                // التحقق من وجود المنتج مسبقاً في الفاتورة
                var existingItem = _invoiceItems.FirstOrDefault(item => item.ProductId == _selectedProduct.ProductId);

                if (existingItem != null)
                {
                    var result = MessageBox.Show("هذا المنتج موجود بالفعل في الفاتورة. هل تريد زيادة الكمية؟",
                                               "منتج موجود", MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        // التحقق من إجمالي الكمية المطلوبة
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
                    // إضافة عنصر جديد
                    var newItem = new SalesInvoiceDetail
                    {
                        ProductId = _selectedProduct.ProductId,
                        ProductName = _selectedProduct.ProductName,
                        Barcode = _selectedProduct.Barcode,
                        Quantity = quantity,
                        UnitPrice = price
                    };

                    _invoiceItems.Add(newItem);
                }

                // إضافة المنتج للمنتجات السريعة
             //   AddToQuickProducts(_selectedProduct);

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
                    Notes = txtNotes.Text ?? ""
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
            txtNotes.Text = "";
            _invoiceItems.Clear();
            ClearSelection();
        }

        private string GenerateInvoiceNumber()
        {
            return $"S{DateTime.Now:yyyyMMddHHmmss}";
        }

        #endregion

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















//using System;
//using System.Collections.Generic;
//using System.Collections.ObjectModel;
//using System.Linq;
//using System.Windows;
//using System.Windows.Controls;
//using System.Windows.Input;
//using System.Windows.Threading;
//using WarehouseSystem.Controls;
//using WarehouseSystem.Models;
//using WarehouseSystem.Services;
//using WpfApp1.Service;

//namespace WarehouseSystem.Windows
//{
//    public partial class SalesInvoiceFormWindow : Window
//    {
//        private readonly ProductService _productService;
//        private readonly CustomerService _customerService;
//        private readonly SalesInvoiceService _salesInvoiceService;

//        public ObservableCollection<SalesInvoiceDetail> _invoiceItems { get; set; }

//        private List<Product> _allProducts;
//        private List<Product> _filteredProducts;
//        private Product _selectedProduct;
//        private DispatcherTimer _searchTimer;
//        private List<Product> _quickProducts;
//        private int? _invoiceId;
//        private bool _isEditMode;

//        public SalesInvoiceFormWindow(int? invoiceId = null)
//        {
//            InitializeComponent();
//            _productService = new ProductService();
//            _customerService = new CustomerService();
//            _salesInvoiceService = new SalesInvoiceService();
//            _invoiceId = invoiceId;

//            _invoiceItems = new ObservableCollection<SalesInvoiceDetail>();
//            _filteredProducts = new List<Product>();
//            _quickProducts = new List<Product>();
//            _isEditMode = invoiceId.HasValue;


//            InitializeTimer();
//            InitializeForm();
//            LoadData();

//            if (_isEditMode)
//                LoadInvoiceForEdit();



//        }

//        private void LoadInvoiceForEdit()
//        {
//            if (!_invoiceId.HasValue) return;

//            try
//            {
//                // تحميل بيانات الفاتورة
//                var invoice = _salesInvoiceService.GetSalesInvoiceById(_invoiceId.Value);
//                if (invoice == null)
//                {
//                    MessageBox.Show("لم يتم العثور على الفاتورة", "خطأ",
//                                   MessageBoxButton.OK, MessageBoxImage.Error);
//                    Close();
//                    return;
//                }

//                // ملء البيانات الأساسية
//                txtInvoiceNumber.Text = invoice.InvoiceNumber;
//                cmbCustomers.SelectedValue = invoice.CustomerId;
//                dpInvoiceDate.SelectedDate = invoice.InvoiceDate;

//                // تحميل تفاصيل الفاتورة
//                var details = _salesInvoiceService.GetSalesInvoiceDetails(_invoiceId.Value);
//                _invoiceItems.Clear();
//                foreach (var detail in details)
//                {
//                    _invoiceItems.Add(detail);
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في تحميل بيانات الفاتورة: {ex.Message}", "خطأ",
//                               MessageBoxButton.OK, MessageBoxImage.Error);
//                Close();
//            }
//        }

//        private void InitializeTimer()
//        {
//            _searchTimer = new DispatcherTimer();
//            _searchTimer.Interval = TimeSpan.FromMilliseconds(300);
//            _searchTimer.Tick += SearchTimer_Tick;
//        }

//        private void InitializeForm()
//        {
//            dgInvoiceItems.ItemsSource = _invoiceItems;
//            txtInvoiceNumber.Text = GenerateInvoiceNumber();
//            dpInvoiceDate.SelectedDate = DateTime.Today;

//            _invoiceItems.CollectionChanged += InvoiceItems_CollectionChanged;
//        }

//        private void LoadData()
//        {
//            try
//            {
//                // تحميل المنتجات
//                _allProducts = _productService.GetAllProducts();

//                // تحميل العملاء
//                var customers = _customerService.GetAllCustomers();
//                cmbCustomers.ItemsSource = customers;

//                // تحميل المنتجات السريعة
//                LoadQuickProducts();

//                // تركيز على حقل البحث
//                txtProductSearch.Focus();
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في تحميل البيانات: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }

//        private void LoadQuickProducts()
//        {
//            try
//            {
//                // تحميل أكثر 8 منتجات مبيعاً أو استخداماً
//                _quickProducts = _allProducts.Take(8).ToList();

//                // مسح الأزرار الحالية
//                pnlQuickProducts.Children.Clear();

//                // إضافة أزرار المنتجات السريعة
//                foreach (var product in _quickProducts)
//                {
//                    var button = new Button
//                    {
//                        Content = $"{product.ProductName}\n{product.ReferencePrice:F2} ج",
//                        Tag = product,
//                        Style = (Style)FindResource("QuickProductButtonStyle"),
//                        ToolTip = $"{product.ProductName} - {product.ReferencePrice:F2} جنيه"
//                    };

//                    button.Click += QuickProductButton_Click;
//                    pnlQuickProducts.Children.Add(button);
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في تحميل المنتجات السريعة: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//        }

//        private string GenerateInvoiceNumber()
//        {
//            return $"S{DateTime.Now:yyyyMMddHHmmss}";
//        }

//        #region البحث والتصفية

//        private void TxtProductSearch_TextChanged(object sender, TextChangedEventArgs e)
//        {
//            _searchTimer.Stop();
//            _searchTimer.Start();
//        }

//        private void SearchTimer_Tick(object sender, EventArgs e)
//        {
//            _searchTimer.Stop();
//            PerformSearch();
//        }

//        private void PerformSearch()
//        {
//            try
//            {
//                string searchText = txtProductSearch.Text.Trim();

//                if (string.IsNullOrEmpty(searchText))
//                {
//                    popupProductSearch.IsOpen = false;
//                    return;
//                }

//                if (searchText.Length < 2)
//                    return;

//                _filteredProducts = _allProducts.Where(p =>
//                    p.ProductName.Contains(searchText) ||
//                    p.Barcode.Contains(searchText) ||
//                    p.ProductId.ToString().Contains(searchText)
//                ).Take(10).ToList();

//                if (_filteredProducts.Any())
//                {
//                    lstProductSearch.ItemsSource = _filteredProducts;
//                    popupProductSearch.IsOpen = true;
//                }
//                else
//                {
//                    popupProductSearch.IsOpen = false;
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في البحث: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//        }

//        private void TxtProductSearch_KeyDown(object sender, KeyEventArgs e)
//        {
//            if (!popupProductSearch.IsOpen)
//                return;

//            switch (e.Key)
//            {
//                case Key.Down:
//                    if (lstProductSearch.Items.Count > 0)
//                    {
//                        lstProductSearch.SelectedIndex = lstProductSearch.SelectedIndex < 0 ? 0 :
//                            Math.Min(lstProductSearch.SelectedIndex + 1, lstProductSearch.Items.Count - 1);
//                        lstProductSearch.ScrollIntoView(lstProductSearch.SelectedItem);
//                    }
//                    e.Handled = true;
//                    break;

//                case Key.Up:
//                    if (lstProductSearch.Items.Count > 0)
//                    {
//                        lstProductSearch.SelectedIndex = lstProductSearch.SelectedIndex <= 0 ?
//                            lstProductSearch.Items.Count - 1 : lstProductSearch.SelectedIndex - 1;
//                        lstProductSearch.ScrollIntoView(lstProductSearch.SelectedItem);
//                    }
//                    e.Handled = true;
//                    break;

//                case Key.Enter:
//                    if (lstProductSearch.SelectedItem != null)
//                    {
//                        SelectProduct((Product)lstProductSearch.SelectedItem);
//                    }
//                    e.Handled = true;
//                    break;

//                case Key.Escape:
//                    popupProductSearch.IsOpen = false;
//                    e.Handled = true;
//                    break;
//            }
//        }

//        private void LstProductSearch_SelectionChanged(object sender, SelectionChangedEventArgs e)
//        {
//            if (lstProductSearch.SelectedItem != null)
//            {
//                SelectProduct((Product)lstProductSearch.SelectedItem);
//            }
//        }

//        private void LstProductSearch_KeyDown(object sender, KeyEventArgs e)
//        {
//            if (e.Key == Key.Enter && lstProductSearch.SelectedItem != null)
//            {
//                SelectProduct((Product)lstProductSearch.SelectedItem);
//                e.Handled = true;
//            }
//        }

//        private void SelectProduct(Product product)
//        {
//            try
//            {
//                _selectedProduct = product;
//                txtProductSearch.Text = product.ProductName;

//                // الحصول على السعر الحقيقي من قاعدة البيانات
//                var stockInfo = _salesInvoiceService.GetProductStockInfo(product.ProductId);
//                if (stockInfo != null)
//                {
//                    txtPrice.Text = stockInfo.ReferencePrice.ToString("F2");

//                    // عرض حالة المخزون
//                    DisplayStockStatus(stockInfo);
//                }
//                else
//                {
//                    txtPrice.Text = product.ReferencePrice .ToString("F2");
//                }

//                popupProductSearch.IsOpen = false;

//                // إضافة للمنتجات السريعة إذا لم يكن موجوداً
//                AddToQuickProducts(product);

//                // التركيز على حقل الكمية
//                txtQuantity.Focus();
//                txtQuantity.SelectAll();
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في اختيار المنتج: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//        }

//        private void DisplayStockStatus(ProductStockInfo stockInfo)
//        {
//            // يمكن إضافة label لعرض حالة المخزون
//            // أو عرض رسالة في الـ status bar
//            if (stockInfo.CurrentStock <= 0)
//            {
//                MessageBox.Show($"تحذير: المنتج '{stockInfo.ProductName}' غير متوفر في المخزون",
//                              "نفاد المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//            else if (stockInfo.IsLowStock)
//            {
//                MessageBox.Show($"تحذير: المنتج '{stockInfo.ProductName}' كمية قليلة - المتوفر: {stockInfo.CurrentStock}",
//                              "مخزون قليل", MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//        }

//        #endregion

//        #region مسح الباركود

//        private void TxtBarcodeScan_TextChanged(object sender, TextChangedEventArgs e)
//        {
//            string barcode = txtBarcodeScan.Text.Trim();

//            if (barcode.Length >= 8) // افتراض أن الباركود على الأقل 8 خانات
//            {
//                SearchByBarcode(barcode);
//            }
//        }

//        private void TxtBarcodeScan_KeyDown(object sender, KeyEventArgs e)
//        {
//            if (e.Key == Key.Enter)
//            {
//                string barcode = txtBarcodeScan.Text.Trim();
//                if (!string.IsNullOrEmpty(barcode))
//                {
//                    SearchByBarcode(barcode);
//                }
//            }
//        }

//        private void SearchByBarcode(string barcode)
//        {
//            try
//            {
//                var product = _allProducts.FirstOrDefault(p => p.Barcode == barcode);

//                if (product != null)
//                {
//                    SelectProduct(product);
//                    txtBarcodeScan.Text = "";
//                }
//                else
//                {
//                    MessageBox.Show($"لم يتم العثور على منتج بالباركود: {barcode}", "منتج غير موجود",
//                                  MessageBoxButton.OK, MessageBoxImage.Information);
//                    txtBarcodeScan.SelectAll();
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في البحث بالباركود: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }

//        #endregion

//        #region المنتجات السريعة

//        private void QuickProductButton_Click(object sender, RoutedEventArgs e)
//        {
//            try
//            {
//                var button = sender as Button;
//                var product = button?.Tag as Product;

//                if (product != null)
//                {
//                    SelectProduct(product);
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في اختيار المنتج السريع: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Warning);
//            }
//        }

//        private void AddToQuickProducts(Product product)
//        {
//            try
//            {
//                if (!_quickProducts.Any(p => p.ProductId == product.ProductId))
//                {
//                    _quickProducts.Insert(0, product);

//                    // الحفاظ على 8 منتجات فقط
//                    if (_quickProducts.Count > 8)
//                    {
//                        _quickProducts = _quickProducts.Take(8).ToList();
//                    }

//                    // إعادة تحميل الأزرار
//                    LoadQuickProducts();
//                }
//            }
//            catch (Exception ex)
//            {
//                // تجاهل الخطأ لأنه غير مهم
//            }
//        }

//        #endregion

//        #region إدارة العناصر

//        private void BtnAddItem_Click(object sender, RoutedEventArgs e)
//        {
//            AddCurrentItem();
//        }

//        private void AddCurrentItem()
//        {
//            try
//            {
//                if (_selectedProduct == null)
//                {
//                    MessageBox.Show("يرجى اختيار منتج أولاً", "تنبيه",
//                                  MessageBoxButton.OK, MessageBoxImage.Warning);
//                    txtProductSearch.Focus();
//                    return;
//                }

//                if (!decimal.TryParse(txtQuantity.Text, out decimal quantity) || quantity <= 0)
//                {
//                    MessageBox.Show("يرجى إدخال كمية صحيحة", "تنبيه",
//                                  MessageBoxButton.OK, MessageBoxImage.Warning);
//                    txtQuantity.Focus();
//                    txtQuantity.SelectAll();
//                    return;
//                }

//                if (!decimal.TryParse(txtPrice.Text, out decimal price) || price < 0)
//                {
//                    MessageBox.Show("يرجى إدخال سعر صحيح", "تنبيه",
//                                  MessageBoxButton.OK, MessageBoxImage.Warning);
//                    txtPrice.Focus();
//                    txtPrice.SelectAll();
//                    return;
//                }

//                // التحقق من توفر الكمية في المخزون
//                int availableStock = _salesInvoiceService.GetProductAvailableStock(_selectedProduct.ProductId);
//                if (availableStock < quantity)
//                {
//                    MessageBox.Show($"الكمية المطلوبة غير متوفرة!\nالمتوفر: {availableStock}, المطلوب: {quantity}",
//                                  "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
//                    txtQuantity.Focus();
//                    txtQuantity.SelectAll();
//                    return;
//                }

//                // التحقق من وجود المنتج مسبقاً في الفاتورة
//                var existingItem = _invoiceItems.FirstOrDefault(item => item.ProductId == _selectedProduct.ProductId);

//                if (existingItem != null)
//                {
//                    var result = MessageBox.Show("هذا المنتج موجود بالفعل في الفاتورة. هل تريد زيادة الكمية؟",
//                                               "منتج موجود", MessageBoxButton.YesNo, MessageBoxImage.Question);

//                    if (result == MessageBoxResult.Yes)
//                    {
//                        // التحقق من إجمالي الكمية المطلوبة
//                        decimal totalNeeded = existingItem.Quantity + quantity;
//                        if (availableStock < totalNeeded)
//                        {
//                            MessageBox.Show($"الكمية الإجمالية غير متوفرة!\nالمتوفر: {availableStock}, الإجمالي المطلوب: {totalNeeded}",
//                                          "نقص في المخزون", MessageBoxButton.OK, MessageBoxImage.Warning);
//                            return;
//                        }

//                        existingItem.Quantity = (int)totalNeeded; // تحديث الكمية
//                        existingItem.UnitPrice = price; // تحديث السعر
//                    }
//                }
//                else
//                {
//                    // إضافة عنصر جديد
//                    var newItem = new SalesInvoiceDetail
//                    {
//                        ProductId = _selectedProduct.ProductId,
//                        ProductName = _selectedProduct.ProductName,
//                        Barcode = _selectedProduct.Barcode,
//                        Quantity = (int)quantity,
//                        UnitPrice = price
//                    };

//                    _invoiceItems.Add(newItem);
//                }

//                // مسح الحقول وإعادة التركيز
//                ClearInputFields();
//                txtProductSearch.Focus();
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في إضافة العنصر: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }

//        private void BtnDeleteItem_Click(object sender, RoutedEventArgs e)
//        {
//            try
//            {
//                var button = sender as Button;
//                var item = button?.DataContext as SalesInvoiceDetail;

//                if (item != null)
//                {
//                    var result = MessageBox.Show($"هل أنت متأكد من حذف {item.ProductName}؟",
//                                               "تأكيد الحذف", MessageBoxButton.YesNo, MessageBoxImage.Question);

//                    if (result == MessageBoxResult.Yes)
//                    {
//                        _invoiceItems.Remove(item);
//                    }
//                }
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في حذف العنصر: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }

//        private void InvoiceItems_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
//        {
//            UpdateTotals();
//        }

//        private void UpdateTotals()
//        {
//            try
//            {
//                decimal total = _invoiceItems.Sum(item => item.TotalPrice);
//                int itemsCount = _invoiceItems.Count;

//                txtTotalAmount.Text = $"{total:F2} جنيه";
//                txtItemsCount.Text = itemsCount.ToString();
//            }
//            catch (Exception ex)
//            {
//                // تجاهل الخطأ في حساب الإجماليات
//                txtTotalAmount.Text = "0.00 جنيه";
//                txtItemsCount.Text = "0";
//            }
//        }

//        #endregion

//        #region اختصارات لوحة المفاتيح

//        private void TxtQuantity_KeyDown(object sender, KeyEventArgs e)
//        {
//            if (e.Key == Key.Enter)
//            {
//                txtPrice.Focus();
//                txtPrice.SelectAll();
//            }
//        }

//        private void TxtPrice_KeyDown(object sender, KeyEventArgs e)
//        {
//            if (e.Key == Key.Enter)
//            {
//                AddCurrentItem();
//            }
//        }

//        #endregion

//        #region أزرار التحكم

//        private void BtnSave_Click(object sender, RoutedEventArgs e)
//        {
//            SaveInvoice();
//        }

//        private void SaveInvoice()
//        {
//            try
//            {
//                if (cmbCustomers.SelectedItem == null)
//                {
//                    MessageBox.Show("يرجى اختيار عميل", "تنبيه",
//                                  MessageBoxButton.OK, MessageBoxImage.Warning);
//                    cmbCustomers.Focus();
//                    return;
//                }

//                if (!_invoiceItems.Any())
//                {
//                    MessageBox.Show("يرجى إضافة عناصر للفاتورة", "تنبيه",
//                                  MessageBoxButton.OK, MessageBoxImage.Warning);
//                    txtProductSearch.Focus();
//                    return;
//                }

//                // إنشاء كائن الفاتورة
//                var invoice = new SalesInvoice
//                {
//                    InvoiceId = _invoiceId??0 ,
//                    InvoiceNumber = txtInvoiceNumber.Text,
//                    CustomerId = (int)cmbCustomers.SelectedValue,
//                    InvoiceDate = dpInvoiceDate.SelectedDate ?? DateTime.Today,
//                    TotalAmount = _invoiceItems.Sum(item => item.TotalPrice),
//                    Notes = ""
//                };
//                int? invoiceId = _invoiceId;
//                // تحويل العناصر إلى List<SalesInvoiceDetail>
//                var details = _invoiceItems.ToList();

//                // حفظ الفاتورة مع التفاصيل
//                if (_isEditMode)
//                {
//                    // تعديل فاتورة موجودة
//                    _salesInvoiceService.UpdateSalesInvoice(invoice, details);
//                    MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح",
//                                   MessageBoxButton.OK, MessageBoxImage.Information);
//                }
//                else
//                {
//                    // إضافة فاتورة جديدة
//                    invoiceId = _salesInvoiceService.AddSalesInvoice(invoice, details);
//                    MessageBox.Show($"تم إضافة الفاتورة بنجاح\nرقم الفاتورة: {invoice.InvoiceNumber}", "نجح",
//                                   MessageBoxButton.OK, MessageBoxImage.Information);
//                }

//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في حفظ الفاتورة: {ex.Message}", "خطأ",
//                              MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }

//        private void BtnCancel_Click(object sender, RoutedEventArgs e)
//        {
//            var result = MessageBox.Show("هل أنت متأكد من إلغاء الفاتورة؟ سيتم فقدان جميع البيانات المدخلة.",
//                                       "تأكيد الإلغاء", MessageBoxButton.YesNo, MessageBoxImage.Question);

//            if (result == MessageBoxResult.Yes)
//            {
//                this.Close();
//            }
//        }

//        private void BtnClear_Click(object sender, RoutedEventArgs e)
//        {
//            var result = MessageBox.Show("هل أنت متأكد من مسح جميع بيانات الفاتورة؟",
//                                       "تأكيد المسح", MessageBoxButton.YesNo, MessageBoxImage.Question);

//            if (result == MessageBoxResult.Yes)
//            {
//                ClearForm();
//            }
//        }

//        #endregion

//        #region مساعد

//        private void ClearInputFields()
//        {
//            txtProductSearch.Text = "";
//            txtBarcodeScan.Text = "";
//            txtQuantity.Text = "";
//            txtPrice.Text = "";
//            _selectedProduct = null;
//            popupProductSearch.IsOpen = false;
//        }

//        private void ClearForm()
//        {
//            ClearInputFields();
//            _invoiceItems.Clear();
//            cmbCustomers.SelectedItem = null;
//            txtInvoiceNumber.Text = GenerateInvoiceNumber();
//            dpInvoiceDate.SelectedDate = DateTime.Today;
//            txtProductSearch.Focus();
//        }

//        #endregion
//    }
//}