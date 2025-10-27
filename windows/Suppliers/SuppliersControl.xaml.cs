// SuppliersControl.xaml.cs
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WarehouseSystem.Data;
using WarehouseSystem.Windows;

namespace WarehouseSystem.Controls
{
    public partial class SuppliersControl : UserControl
    {
        private DatabaseHelper dbHelper;
        private List<SupplierViewModel> allSuppliers;

        public SuppliersControl()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            LoadSuppliers();
        }

        private void LoadSuppliers()
        {
            try
            {
                string query = @"
                    SELECT SupplierId, SupplierName, Phone, Address, CreatedDate
                    FROM Suppliers
                    ORDER BY SupplierName";

                DataTable dt = dbHelper.ExecuteQuery(query);
                allSuppliers = new List<SupplierViewModel>();

                foreach (DataRow row in dt.Rows)
                {
                    allSuppliers.Add(new SupplierViewModel
                    {
                        SupplierId = Convert.ToInt32(row["SupplierId"]),
                        SupplierName = row["SupplierName"].ToString(),
                        Phone = row["Phone"].ToString(),
                        Address = row["Address"].ToString(),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }

                dgSuppliers.ItemsSource = allSuppliers;
                UpdateStatusBar();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل الموردين:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateStatusBar()
        {
            if (allSuppliers != null)
            {
                lblTotalSuppliers.Text = $"إجمالي الموردين: {allSuppliers.Count}";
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
            if (allSuppliers == null) return;

            string searchText = txtSearch.Text.Trim().ToLower();
            if (string.IsNullOrEmpty(searchText))
            {
                dgSuppliers.ItemsSource = allSuppliers;
            }
            else
            {
                var filtered = allSuppliers.Where(s =>
                    s.SupplierName.ToLower().Contains(searchText) ||
                    s.Phone.ToLower().Contains(searchText)
                ).ToList();

                dgSuppliers.ItemsSource = filtered;
            }
        }

        private void BtnShowAll_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = "";
            dgSuppliers.ItemsSource = allSuppliers;
        }

        private void BtnAddSupplier_Click(object sender, RoutedEventArgs e)
        {
            var addWindow = new AddEditSupplierWindow();
            if (addWindow.ShowDialog() == true)
            {
                LoadSuppliers();
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var supplier = btn?.Tag as SupplierViewModel;

            if (supplier != null)
            {
                var editWindow = new AddEditSupplierWindow(supplier.SupplierId);
                if (editWindow.ShowDialog() == true)
                {
                    LoadSuppliers();
                }
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var supplier = btn?.Tag as SupplierViewModel;

            if (supplier != null)
            {
                var result = MessageBox.Show(
                    $"هل أنت متأكد من حذف المورد '{supplier.SupplierName}'؟",
                    "تأكيد الحذف", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        string deleteQuery = "DELETE FROM Suppliers WHERE SupplierId = @SupplierId";
                        var parameters = new Dictionary<string, object> { { "@SupplierId", supplier.SupplierId } };

                        int rows = dbHelper.ExecuteNonQuery(deleteQuery, parameters);
                        if (rows > 0)
                        {
                            MessageBox.Show("تم حذف المورد بنجاح!", "نجاح", MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadSuppliers();
                        }
                        else
                        {
                            MessageBox.Show("فشل في حذف المورد!", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"خطأ في حذف المورد:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        //private void BtnDetails_Click(object sender, RoutedEventArgs e)
        //{
        //    var btn = sender as Button;
        //    var supplier = btn?.Tag as SupplierViewModel;
        //    if (supplier != null)
        //    {
        //        var detailsWindow = new SupplierDetailsWindow(supplier.SupplierId);
        //        detailsWindow.ShowDialog();
        //    }
        //}
    }

    public class SupplierViewModel
    {
        public int SupplierId { get; set; }
        public string SupplierName { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
