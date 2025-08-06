using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Data;
using WarehouseSystem.Data;
using WarehouseSystem.Models;
using WarehouseSystem.Windows;

namespace WarehouseSystem.Controls
{
    public partial class ProductsControl : UserControl
    {
        private DatabaseHelper dbHelper;
        private List<ProductViewModel> allProducts;

        public ProductsControl()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            LoadProducts();
        }

        public List<ProductViewModel> LoadProducts()
        {
            try
            {
                string query = @"
                    SELECT 
                        p.ProductId,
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
                    GROUP BY p.ProductId, p.Barcode, p.ProductName, p.ReferencePrice, p.CreatedDate
                    ORDER BY p.ProductName";

                DataTable dt = dbHelper.ExecuteQuery(query);

                allProducts = new List<ProductViewModel>();

                foreach (DataRow row in dt.Rows)
                {
                    allProducts.Add(new ProductViewModel
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"].ToString(),
                        ProductName = row["ProductName"].ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        CurrentStock = Convert.ToInt32(row["CurrentStock"]),
                        AverageCost = Convert.ToDecimal(row["AverageCost"]),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }
               

                dgProducts.ItemsSource = allProducts;
                UpdateStatusBar();
                return allProducts;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل المنتجات:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return allProducts=null;
            }
        }

        private void UpdateStatusBar()
        {
            if (allProducts != null)
            {
                lblTotalProducts.Text = $"إجمالي المنتجات: {allProducts.Count}";

                int lowStockCount = allProducts.Count(p => p.CurrentStock < 5);
                lblLowStock.Text = $"منتجات أقل من الحد الأدنى: {lowStockCount}";

                lblLastUpdate.Text = $"آخر تحديث: {DateTime.Now:yyyy/MM/dd HH:mm}";
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            PerformSearch();
        }

        private void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            PerformSearch();
        }

        private void PerformSearch()
        {
            if (allProducts == null) return;

            string searchText = txtSearch.Text.Trim().ToLower();

            if (string.IsNullOrEmpty(searchText))
            {
                dgProducts.ItemsSource = allProducts;
            }
            else
            {
                var filteredProducts = allProducts.Where(p =>
                    p.ProductName.ToLower().Contains(searchText) ||
                    p.Barcode.ToLower().Contains(searchText)
                ).ToList();

                dgProducts.ItemsSource = filteredProducts;
            }
        }

        private void BtnShowAll_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = "";
            dgProducts.ItemsSource = allProducts;
        }

        private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
        {
            var addProductWindow = new AddEditProductWindow();
            if (addProductWindow.ShowDialog() == true)
            {
                LoadProducts(); // إعادة تحميل المنتجات
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var editProductWindow = new AddEditProductWindow(product.ProductId);
                if (editProductWindow.ShowDialog() == true)
                {
                    LoadProducts(); // إعادة تحميل المنتجات
                }
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var result = MessageBox.Show(
                    $"هل أنت متأكد من حذف المنتج '{product.ProductName}'؟\n\n" +
                    "تحذير: سيتم حذف جميع حركات المخزون المرتبطة بهذا المنتج!",
                    "تأكيد الحذف",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        // التحقق من وجود مخزون
                        if (product.CurrentStock > 0)
                        {
                            MessageBox.Show(
                                "لا يمكن حذف منتج يحتوي على مخزون.\n" +
                                "يرجى بيع أو تصريف المخزون أولاً.",
                                "تحذير",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }

                        // حذف المنتج
                        string deleteQuery = @"
                            DELETE FROM StockMovements WHERE ProductId = @ProductId;
                            DELETE FROM PurchaseInvoiceDetails WHERE ProductId = @ProductId;
                            DELETE FROM SalesInvoiceDetails WHERE ProductId = @ProductId;
                            DELETE FROM Products WHERE ProductId = @ProductId;";

                        var parameters = new Dictionary<string, object>
                        {
                            { "@ProductId", product.ProductId }
                        };

                        int rowsAffected = dbHelper.ExecuteNonQuery(deleteQuery, parameters);

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("تم حذف المنتج بنجاح!", "نجحت العملية",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadProducts();
                        }
                        else
                        {
                            MessageBox.Show("فشل في حذف المنتج!", "خطأ",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"خطأ في حذف المنتج:\n{ex.Message}", "خطأ",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void BtnDetails_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var product = button?.Tag as ProductViewModel;

            if (product != null)
            {
                var detailsWindow = new ProductDetailsWindow(product.ProductId);
                detailsWindow.ShowDialog();
            }
        }

        public void RefreshData()
        {
            LoadProducts();
        }

    }


    // فئة مساعدة لعرض البيانات
    public class ProductViewModel
    {
        public int ProductId { get; set; }
        public string Barcode { get; set; }
        public string ProductName { get; set; }
        public decimal ReferencePrice { get; set; }
        public int CurrentStock { get; set; }
        public decimal AverageCost { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}