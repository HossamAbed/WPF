using Microsoft.Win32;
using OfficeOpenXml;
using System.Data;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using WarehouseSystem.Data;

namespace WarehouseSystem.Windows
{
    public partial class AddEditProductWindow : Window
    {
        private DatabaseHelper dbHelper;
        private int? productId;
        private bool isEditMode;

        // ✅ تغيير من byte[] إلى string
        private string _tempImagePath; // مسار مؤقت للصورة الجديدة
        private string _currentImagePath; // المسار الحالي في قاعدة البيانات

        // Constructor للإضافة
        public AddEditProductWindow()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            isEditMode = false;
            InitializeWindow();
        }

        // Constructor للتعديل
        public AddEditProductWindow(int productId)
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            this.productId = productId;
            isEditMode = true;
            InitializeWindow();
            LoadProductData();
        }

        private void InitializeWindow()
        {
            if (isEditMode)
            {
                lblTitle.Text = "تعديل المنتج";
                this.Title = "تعديل المنتج";
                btnSave.Content = "💾 حفظ التعديلات";
                pnlEditInfo.Visibility = Visibility.Visible;
                pnlAddInfo.Visibility = Visibility.Collapsed;
            }
            else
            {
                lblTitle.Text = "إضافة منتج جديد";
                this.Title = "إضافة منتج جديد";
                btnSave.Content = "💾 إضافة المنتج";
                pnlEditInfo.Visibility = Visibility.Collapsed;
                pnlAddInfo.Visibility = Visibility.Visible;
                txtCreatedDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
            }

            // معالج للنصوص الرقمية
            txtReferencePrice.PreviewTextInput += NumericTextBox_PreviewTextInput;
            txtReferencePrice.PreviewKeyDown += NumericTextBox_PreviewKeyDown;
        }

        #region Image Handling

        // ✅ اختيار صورة
        private void BtnSelectImage_Click(object sender, RoutedEventArgs e)
        {
            var openDialog = new OpenFileDialog
            {
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Title = "اختر صورة المنتج"
            };

            if (openDialog.ShowDialog() == true)
            {
                try
                {
                    // التحقق من حجم الصورة (حد أقصى 2MB)
                    var fileInfo = new FileInfo(openDialog.FileName);
                    if (fileInfo.Length > 4 * 1024 * 1024)
                    {
                        MessageBox.Show("حجم الصورة كبير جداً! الحد الأقصى 2MB",
                                      "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    // حفظ المسار المؤقت
                    _tempImagePath = openDialog.FileName;

                    // عرض الصورة
                    DisplayImageFromPath(_tempImagePath);
                    txtImageFileName.Text = Path.GetFileName(_tempImagePath);
                    txtNoImageIcon.Visibility = Visibility.Collapsed;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في قراءة الصورة:\n{ex.Message}",
                                  "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        private void DisplayImageFromPath(string imagePath)
        {
            try
            {
                if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
                {
                    imgProduct.Source = null;
                    return;
                }

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                imgProduct.Source = bitmap;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة:\n{ex.Message}",
                              "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ✅ حذف الصورة
        private void BtnRemoveImage_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("هل تريد حذف صورة المنتج؟",
                                       "تأكيد الحذف",
                                       MessageBoxButton.YesNo,
                                       MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _tempImagePath = null;
                imgProduct.Source = null;
                txtImageFileName.Text = "لا توجد صورة";
                txtNoImageIcon.Visibility = Visibility.Visible;
            }
        }


        #endregion

        #region Load/Save Product

        private void LoadProductData()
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
                    p.ImagePath,
                    p.CreatedDate,
                    ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                    ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) AS CurrentStock,
                    CASE 
                        WHEN SUM(sm.Quantity) > 0 
                        THEN SUM(sm.Quantity * sm.UnitCost) / SUM(sm.Quantity)
                        ELSE 0 
                    END as AverageCost
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
                WHERE p.ProductId = @ProductId
                GROUP BY 
                    p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, 
                    p.MinimumStock, p.ImagePath, p.CreatedDate";

                var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

                DataTable dt = dbHelper.ExecuteQuery(query, parameters);

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];

                    txtBarcode.Text = row["Barcode"].ToString();
                    txtProductName.Text = row["ProductName"].ToString();
                    txtReferencePrice.Text = Convert.ToDecimal(row["ReferencePrice"]).ToString("F2");

                    // ✅ تحميل الصورة من المسار
                    _currentImagePath = row["ImagePath"]?.ToString();

                    if (!string.IsNullOrEmpty(_currentImagePath))
                    {
                        string imagesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages");
                        string fullPath = Path.Combine(imagesFolder, _currentImagePath);

                        if (File.Exists(fullPath))
                        {
                            DisplayImageFromPath(fullPath);
                            txtImageFileName.Text = _currentImagePath;
                            txtNoImageIcon.Visibility = Visibility.Collapsed;
                        }
                        else
                        {
                            txtImageFileName.Text = "الصورة غير موجودة";
                            txtNoImageIcon.Visibility = Visibility.Visible;
                        }
                    }
                    else
                    {
                        txtImageFileName.Text = "لا توجد صورة";
                        txtNoImageIcon.Visibility = Visibility.Visible;
                    }

                    lblCurrentStock.Text = row["CurrentStock"].ToString();
                    lblAverageCost.Text = Convert.ToDecimal(row["AverageCost"]).ToString("F2") + " ج.م";
                    lblCreatedDate.Text = Convert.ToDateTime(row["CreatedDate"]).ToString("yyyy/MM/dd HH:mm");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل بيانات المنتج:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                this.Close();
            }
        }
        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (ValidateInput())
            {
                try
                {
                    if (isEditMode)
                    {
                        UpdateProduct();
                    }
                    else
                    {
                        AddProduct();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في حفظ البيانات:\n{ex.Message}", "خطأ",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void AddProduct()
        {
            string imagePath = null;

            // ✅ حفظ الصورة إذا تم اختيارها
            if (!string.IsNullOrEmpty(_tempImagePath) && File.Exists(_tempImagePath))
            {
                try
                {
                    byte[] imageBytes = File.ReadAllBytes(_tempImagePath);
                    imagePath = DatabaseHelper.SaveProductImage(imageBytes, txtBarcode.Text.Trim());
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في حفظ الصورة: {ex.Message}", "خطأ",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            string query = @"
            INSERT INTO Products (Barcode, ProductName, ReferencePrice, ImagePath, CreatedDate)
            VALUES (@Barcode, @ProductName, @ReferencePrice, @ImagePath, @CreatedDate)";

            var parameters = new Dictionary<string, object>
        {
            { "@Barcode", txtBarcode.Text.Trim() },
            { "@ProductName", txtProductName.Text.Trim() },
            { "@ReferencePrice", decimal.Parse(txtReferencePrice.Text) },
            { "@ImagePath", imagePath ?? (object)DBNull.Value },
            { "@CreatedDate", DateTime.Now }
        };

            int rowsAffected = dbHelper.ExecuteNonQuery(query, parameters);

            if (rowsAffected > 0)
            {
                MessageBox.Show("تم إضافة المنتج بنجاح!", "نجحت العملية",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                // مسح الحقول
                txtBarcode.Clear();
                txtProductName.Clear();
                txtReferencePrice.Clear();
                _tempImagePath = null;
                _currentImagePath = null;
                imgProduct.Source = null;
                txtImageFileName.Text = "لا توجد صورة";
                txtNoImageIcon.Visibility = Visibility.Visible;

                txtBarcode.Focus();
            }
        }

        private void UpdateProduct()
        {
            string imagePath = _currentImagePath;

            // ✅ إذا تم اختيار صورة جديدة
            if (!string.IsNullOrEmpty(_tempImagePath) && File.Exists(_tempImagePath))
            {
                try
                {
                    // حذف الصورة القديمة
                    if (!string.IsNullOrEmpty(_currentImagePath))
                    {
                        DatabaseHelper.DeleteProductImage(_currentImagePath);
                    }

                    // حفظ الصورة الجديدة
                    byte[] imageBytes = File.ReadAllBytes(_tempImagePath);
                    imagePath = DatabaseHelper.SaveProductImage(imageBytes, txtBarcode.Text.Trim());
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في تحديث الصورة: {ex.Message}", "خطأ",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            string query = @"
            UPDATE Products 
            SET Barcode = @Barcode, 
                ProductName = @ProductName, 
                ReferencePrice = @ReferencePrice,
                ImagePath = @ImagePath
            WHERE ProductId = @ProductId";

            var parameters = new Dictionary<string, object>
        {
            { "@Barcode", txtBarcode.Text.Trim() },
            { "@ProductName", txtProductName.Text.Trim() },
            { "@ReferencePrice", decimal.Parse(txtReferencePrice.Text) },
            { "@ImagePath", imagePath ?? (object)DBNull.Value },
            { "@ProductId", productId }
        };

            int rowsAffected = dbHelper.ExecuteNonQuery(query, parameters);

            if (rowsAffected > 0)
            {
                MessageBox.Show("تم تحديث المنتج بنجاح!", "نجحت العملية",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
        }
        private void BtnViewImage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrEmpty(_tempImagePath) && File.Exists(_tempImagePath))
                {
                    // عرض الصورة المؤقتة
                    byte[] imageBytes = File.ReadAllBytes(_tempImagePath);
                    var viewer = new ImageViewerWindow("imageBytes", txtProductName?.Text ?? "المنتج");
                    viewer.ShowDialog();
                }
                else if (!string.IsNullOrEmpty(_currentImagePath))
                {
                    // عرض الصورة الحالية من قاعدة البيانات
                    string imagesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages");
                    string fullPath = Path.Combine(imagesFolder, _currentImagePath);

                    if (File.Exists(fullPath))
                    {
                        byte[] imageBytes = File.ReadAllBytes(fullPath);
                        var viewer = new ImageViewerWindow("imageBytes", txtProductName?.Text ?? "المنتج");
                        viewer.ShowDialog();
                    }
                    else
                    {
                        MessageBox.Show("ملف الصورة غير موجود", "تنبيه",
                                       MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    MessageBox.Show("لا توجد صورة لعرضها", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        #endregion

        #region Validation

        private bool ValidateInput()
        {
            bool isValid = true;
            HideAllErrors();

            // التحقق من الباركود
            if (string.IsNullOrWhiteSpace(txtBarcode.Text))
            {
                string id = Guid.NewGuid().ToString("N").Substring(0, 6);
                txtBarcode.Text = id;
            }
            else if (IsBarcodeExists(txtBarcode.Text.Trim()))
            {
                ShowError(lblBarcodeError, "هذا الباركود موجود مسبقاً");
                isValid = false;
            }

            // التحقق من اسم المنتج
            if (string.IsNullOrWhiteSpace(txtProductName.Text))
            {
                ShowError(lblProductNameError, "اسم المنتج مطلوب");
                isValid = false;
            }
            else if (IsNameExists(txtProductName.Text.Trim()))
            {
                ShowError(lblProductNameError, "اسم المنتج موجود مسبقاً");
                isValid = false;
            }

            // التحقق من السعر المرجعي
            if (string.IsNullOrWhiteSpace(txtReferencePrice.Text))
            {
                ShowError(lblReferencePriceError, "السعر المرجعي مطلوب");
                isValid = false;
            }
            else if (!decimal.TryParse(txtReferencePrice.Text, out decimal price) || price <= 0)
            {
                ShowError(lblReferencePriceError, "يرجى إدخال سعر صحيح أكبر من صفر");
                isValid = false;
            }

            return isValid;
        }

        private bool IsNameExists(string name)
        {
            try
            {
                string query;
                var parameters = new Dictionary<string, object>
                {
                    { "@ProductName", name }
                };

                if (isEditMode)
                {
                    query = "SELECT COUNT(*) FROM Products WHERE ProductName = @ProductName AND ProductId != @ProductId";
                    parameters.Add("@ProductId", productId);
                }
                else
                {
                    query = "SELECT COUNT(*) FROM Products WHERE ProductName = @ProductName";
                }

                object result = dbHelper.ExecuteScalar(query, parameters);
                return Convert.ToInt32(result) > 0;
            }
            catch
            {
                return false;
            }
        }

        private bool IsBarcodeExists(string barcode)
        {
            try
            {
                string query;
                var parameters = new Dictionary<string, object>
                {
                    { "@Barcode", barcode }
                };

                if (isEditMode)
                {
                    query = "SELECT COUNT(*) FROM Products WHERE Barcode = @Barcode AND ProductId != @ProductId";
                    parameters.Add("@ProductId", productId);
                }
                else
                {
                    query = "SELECT COUNT(*) FROM Products WHERE Barcode = @Barcode";
                }

                object result = dbHelper.ExecuteScalar(query, parameters);
                return Convert.ToInt32(result) > 0;
            }
            catch
            {
                return false;
            }
        }

        private void HideAllErrors()
        {
            lblBarcodeError.Visibility = Visibility.Collapsed;
            lblProductNameError.Visibility = Visibility.Collapsed;
            lblReferencePriceError.Visibility = Visibility.Collapsed;
        }

        private void ShowError(System.Windows.Controls.TextBlock errorLabel, string message)
        {
            errorLabel.Text = message;
            errorLabel.Visibility = Visibility.Visible;
        }

        #endregion

        #region Import from Excel

        private void BtnImportFromExcel_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog();
            openFileDialog.Filter = "Excel Files (*.xlsx)|*.xlsx";

            if (openFileDialog.ShowDialog() == true)
            {
                string filePath = openFileDialog.FileName;
                ImportProductsFromExcel(filePath);
            }
        }

        private void ImportProductsFromExcel(string filePath)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(new FileInfo(filePath)))
                {
                    ExcelWorksheet worksheet = package.Workbook.Worksheets[0];
                    int rowCount = worksheet.Dimension.Rows;

                    int addedCount = 0;
                    List<string> skippedRows = new();

                    // نحضّر قاموس لتخزين الصور حسب الصف
                    var imageMap = new Dictionary<int, byte[]>();

                    // 🖼️ نقرأ كل الصور من الشيت ونربطها بالصف الذي تنتمي إليه
                    foreach (var drawing in worksheet.Drawings)
                    {
                        if (drawing is OfficeOpenXml.Drawing.ExcelPicture picture)
                        {
                            int row = picture.From.Row + 1; // الصف الفعلي (EPPlus صفرّي)
                            using (var ms = new MemoryStream())
                            {
                                picture.Image.Save(ms, picture.Image.RawFormat);
                                imageMap[row] = ms.ToArray();
                            }
                        }
                    }

                    for (int row = 2; row <= rowCount; row++)
                    {
                        string barcode = worksheet.Cells[row, 1].Text?.Trim();
                        string name = worksheet.Cells[row, 2].Text?.Trim();
                        string referencePriceText = worksheet.Cells[row, 3].Text?.Trim();

                        if (string.IsNullOrWhiteSpace(barcode) || string.IsNullOrWhiteSpace(name) ||
                            string.IsNullOrWhiteSpace(referencePriceText))
                        {
                            skippedRows.Add($"الصف {row} - بيانات ناقصة");
                            continue;
                        }

                        if (!decimal.TryParse(referencePriceText, out decimal referencePrice))
                        {
                            skippedRows.Add($"الصف {row} - السعر غير صحيح: {referencePriceText}");
                            continue;
                        }

                        if (IsBarcodeExists(barcode))
                        {
                            skippedRows.Add($"الصف {row} - الباركود مكرر: {barcode}");
                            continue;
                        }
                   
                            byte[]? imageBytes = imageMap.ContainsKey(row) ? imageMap[row] : null;

                        string query = @"
                    INSERT INTO Products (Barcode, ProductName, ReferencePrice, CreatedDate, ProductImage)
                    VALUES (@Barcode, @ProductName, @ReferencePrice, @CreatedDate, @ProductImage)";

                        var parameters = new Dictionary<string, object>
                {
                    { "@Barcode", barcode },
                    { "@ProductName", name },
                    { "@ReferencePrice", referencePrice },
                    { "@CreatedDate", DateTime.Now },
                    { "@ProductImage", imageBytes ?? (object)DBNull.Value }
                };

                        int rows = dbHelper.ExecuteNonQuery(query, parameters);
                        if (rows > 0)
                            addedCount++;
                    }

                    string message = $"✅ تم استيراد {addedCount} منتج بنجاح.";
                    if (skippedRows.Count > 0)
                    {
                        message += "\n\n⚠️ المنتجات المتخطاة:\n" + string.Join("\n", skippedRows);
                    }

                    MessageBox.Show(message, "نتيجة الاستيراد", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("فشل في استيراد البيانات من Excel:\n" + ex.Message, "خطأ",
                              MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Helper Methods

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void NumericTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (!char.IsDigit(e.Text, 0) && e.Text != ".")
            {
                e.Handled = true;
                return;
            }

            var textBox = sender as System.Windows.Controls.TextBox;
            if (e.Text == "." && textBox.Text.Contains("."))
            {
                e.Handled = true;
            }
        }

        private void NumericTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Back || e.Key == Key.Delete || e.Key == Key.Tab ||
                e.Key == Key.Left || e.Key == Key.Right)
            {
                return;
            }
        }

        #endregion
    }

    // ✅ Converter للـ Visibility
    public class InverseBoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter,
                            CultureInfo culture)
        {
            if (value is bool boolValue)
                return boolValue ? Visibility.Collapsed : Visibility.Visible;
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter,
                                CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}