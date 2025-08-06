using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using WarehouseSystem.Data;

namespace WarehouseSystem.Windows
{
    public partial class AddEditProductWindow : Window
    {
        private DatabaseHelper dbHelper;
        private int? productId;
        private bool isEditMode;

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
                btnSave.Content = "حفظ التعديلات";
                pnlEditInfo.Visibility = Visibility.Visible;
            }
            else
            {
                lblTitle.Text = "إضافة منتج جديد";
                this.Title = "إضافة منتج جديد";
                btnSave.Content = "إضافة المنتج";
                pnlEditInfo.Visibility = Visibility.Collapsed;
            }

            // إضافة معالج للنصوص الرقمية
            txtReferencePrice.PreviewTextInput += NumericTextBox_PreviewTextInput;
            txtReferencePrice.PreviewKeyDown += NumericTextBox_PreviewKeyDown;
        }

        private void LoadProductData()
        {
            try
            {
                string query = @"
                    SELECT 
                        p.Barcode,
                        p.ProductName,
                        p.ReferencePrice,
                        p.CreatedDate,
                        ISNULL(SUM(sm.Quantity), 0) as CurrentStock,
                        CASE 
                            WHEN SUM(sm.Quantity) > 0 
                            THEN SUM(sm.Quantity * sm.UnitCost) / SUM(sm.Quantity)
                            ELSE 0 
                        END as AverageCost
                    FROM Products p
                    LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId AND sm.RemainingQuantity > 0
                    WHERE p.ProductId = @ProductId
                    GROUP BY p.Barcode, p.ProductName, p.ReferencePrice, p.CreatedDate";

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

                    lblCurrentStock.Text = row["CurrentStock"].ToString();
                    lblAverageCost.Text = Convert.ToDecimal(row["AverageCost"]).ToString("F2") + " ج.م";
                    lblCreatedDate.Text = Convert.ToDateTime(row["CreatedDate"]).ToString("yyyy/MM/dd HH:mm");

                    // اقتراح تحديث السعر المرجعي
                    decimal averageCost = Convert.ToDecimal(row["AverageCost"]);
                    decimal referencePrice = Convert.ToDecimal(row["ReferencePrice"]);

                    if (averageCost > 0 && Math.Abs(averageCost - referencePrice) > 0.1m)
                    {
                        chkUpdateReferencePrice.IsChecked = true;
                        chkUpdateReferencePrice.Content = $"تحديث السعر المرجعي إلى {averageCost:F2} ج.م (متوسط سعر الشراء)";
                    }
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

        private bool ValidateInput()
        {
            bool isValid = true;

            // إخفاء جميع رسائل الخطأ
            HideAllErrors();

            // التحقق من الباركود
            if (string.IsNullOrWhiteSpace(txtBarcode.Text))
            {
                ShowError(lblBarcodeError, "الباركود مطلوب");
                isValid = false;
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

        private void AddProduct()
        {
            string query = @"
                INSERT INTO Products (Barcode, ProductName, ReferencePrice, CreatedDate)
                VALUES (@Barcode, @ProductName, @ReferencePrice, @CreatedDate)";

            var parameters = new Dictionary<string, object>
            {
                { "@Barcode", txtBarcode.Text.Trim() },
                { "@ProductName", txtProductName.Text.Trim() },
                { "@ReferencePrice", decimal.Parse(txtReferencePrice.Text) },
                { "@CreatedDate", DateTime.Now }
            };

            int rowsAffected = dbHelper.ExecuteNonQuery(query, parameters);

            if (rowsAffected > 0)
            {
                MessageBox.Show("تم إضافة المنتج بنجاح!", "نجحت العملية",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            else
            {
                MessageBox.Show("فشل في إضافة المنتج!", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateProduct()
        {
            decimal newReferencePrice = decimal.Parse(txtReferencePrice.Text);

            // إذا كان المستخدم اختار تحديث السعر بناءً على متوسط التكلفة
            if (chkUpdateReferencePrice.IsChecked == true)
            {
                // الحصول على متوسط التكلفة
                string avgQuery = @"
                    SELECT 
                        CASE 
                            WHEN SUM(sm.Quantity) > 0 
                            THEN SUM(sm.Quantity * sm.UnitCost) / SUM(sm.Quantity)
                            ELSE 0 
                        END as AverageCost
                    FROM StockMovements sm 
                    WHERE sm.ProductId = @ProductId AND sm.RemainingQuantity > 0";

                var avgParams = new Dictionary<string, object>
                {
                    { "@ProductId", productId }
                };

                object avgResult = dbHelper.ExecuteScalar(avgQuery, avgParams);
                if (avgResult != null && avgResult != DBNull.Value)
                {
                    newReferencePrice = Convert.ToDecimal(avgResult);
                }
            }

            string query = @"
                UPDATE Products 
                SET Barcode = @Barcode, 
                    ProductName = @ProductName, 
                    ReferencePrice = @ReferencePrice
                WHERE ProductId = @ProductId";

            var parameters = new Dictionary<string, object>
            {
                { "@Barcode", txtBarcode.Text.Trim() },
                { "@ProductName", txtProductName.Text.Trim() },
                { "@ReferencePrice", newReferencePrice },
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
            else
            {
                MessageBox.Show("فشل في تحديث المنتج!", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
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

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        // معالج الإدخال الرقمي للسعر
        private void NumericTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // السماح بالأرقام والنقطة العشرية فقط
            if (!char.IsDigit(e.Text, 0) && e.Text != ".")
            {
                e.Handled = true;
                return;
            }

            // منع إدخال أكثر من نقطة عشرية واحدة
            var textBox = sender as System.Windows.Controls.TextBox;
            if (e.Text == "." && textBox.Text.Contains("."))
            {
                e.Handled = true;
            }
        }

        private void NumericTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // السماح بمفاتيح التحكم (Backspace, Delete, Tab, etc.)
            if (e.Key == Key.Back || e.Key == Key.Delete || e.Key == Key.Tab ||
                e.Key == Key.Left || e.Key == Key.Right)
            {
                return;
            }
        }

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
                // السماح بالرخصة (حتى لو عليها تحذير)
#pragma warning disable CS0618
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
#pragma warning restore CS0618

                using (var package = new ExcelPackage(new FileInfo(filePath)))
                {
                    ExcelWorksheet worksheet = package.Workbook.Worksheets[0];
                    int rowCount = worksheet.Dimension.Rows;

                    int addedCount = 0;
                    List<string> skippedRows = new();

                    for (int row = 2; row <= rowCount; row++) // ابدأ من الصف 2 لتخطي رؤوس الأعمدة
                    {
                        string barcode = worksheet.Cells[row, 1].Text?.Trim();
                        string name = worksheet.Cells[row, 2].Text?.Trim();
                        string referencePriceText = worksheet.Cells[row, 3].Text?.Trim();

                        // تجاهل الصف إذا البيانات ناقصة
                        if (string.IsNullOrWhiteSpace(barcode) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(referencePriceText))
                        {
                            skippedRows.Add($"الصف {row} - بيانات ناقصة");
                            continue;
                        }

                        // محاولة تحويل السعر
                        if (!decimal.TryParse(referencePriceText, out decimal referencePrice))
                        {
                            skippedRows.Add($"الصف {row} - السعر غير صحيح: {referencePriceText}");
                            continue;
                        }

                        // التحقق من التكرار
                        if (IsBarcodeExists(barcode))
                        {
                            skippedRows.Add($"الصف {row} - الباركود مكرر: {barcode}");
                            continue;
                        }

                        // تنفيذ الإضافة
                        string query = @"
                    INSERT INTO Products (Barcode, ProductName, ReferencePrice, CreatedDate)
                    VALUES (@Barcode, @ProductName, @ReferencePrice, @CreatedDate)";

                        var parameters = new Dictionary<string, object>
                {
                    { "@Barcode", barcode },
                    { "@ProductName", name },
                    { "@ReferencePrice", referencePrice },
                    { "@CreatedDate", DateTime.Now }
                };

                        int rows = dbHelper.ExecuteNonQuery(query, parameters);
                        if (rows > 0)
                            addedCount++;
                    }

                    // إظهار النتيجة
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
                MessageBox.Show("فشل في استيراد البيانات من Excel:\n" + ex.Message, "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

    }
}