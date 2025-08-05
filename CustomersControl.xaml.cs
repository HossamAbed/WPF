// CustomersControl.xaml.cs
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
    public partial class CustomersControl : UserControl
    {
        private DatabaseHelper dbHelper;
        private List<CustomerViewModel> allCustomers;

        public CustomersControl()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            LoadCustomers();
        }

        private void LoadCustomers()
        {
            try
            {
                string query = @"
                    SELECT CustomerId, CustomerName, Phone, Address, CreatedDate
                    FROM Customers
                    ORDER BY CustomerName";

                DataTable dt = dbHelper.ExecuteQuery(query);
                allCustomers = new List<CustomerViewModel>();

                foreach (DataRow row in dt.Rows)
                {
                    allCustomers.Add(new CustomerViewModel
                    {
                        CustomerId = Convert.ToInt32(row["CustomerId"]),
                        CustomerName = row["CustomerName"].ToString(),
                        Phone = row["Phone"].ToString(),
                        Address = row["Address"].ToString(),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                    });
                }

                dgCustomers.ItemsSource = allCustomers;
                UpdateStatusBar();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل العملاء:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateStatusBar()
        {
            if (allCustomers != null)
            {
                lblTotalCustomers.Text = $"إجمالي العملاء: {allCustomers.Count}";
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
            if (allCustomers == null) return;

            string searchText = txtSearch.Text.Trim().ToLower();
            if (string.IsNullOrEmpty(searchText))
            {
                dgCustomers.ItemsSource = allCustomers;
            }
            else
            {
                var filtered = allCustomers.Where(c =>
                    c.CustomerName.ToLower().Contains(searchText) ||
                    c.Phone.ToLower().Contains(searchText)
                ).ToList();

                dgCustomers.ItemsSource = filtered;
            }
        }

        private void BtnShowAll_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = "";
            dgCustomers.ItemsSource = allCustomers;
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var addWindow = new AddEditCustomerWindow();
            if (addWindow.ShowDialog() == true)
            {
                LoadCustomers();
            }
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var customer = btn?.Tag as CustomerViewModel;

            if (customer != null)
            {
                var editWindow = new AddEditCustomerWindow(customer.CustomerId);
                if (editWindow.ShowDialog() == true)
                {
                    LoadCustomers();
                }
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var customer = btn?.Tag as CustomerViewModel;

            if (customer != null)
            {
                var result = MessageBox.Show(
                    $"هل أنت متأكد من حذف العميل '{customer.CustomerName}'؟",
                    "تأكيد الحذف", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        string deleteQuery = "DELETE FROM Customers WHERE CustomerId = @CustomerId";
                        var parameters = new Dictionary<string, object> { { "@CustomerId", customer.CustomerId } };

                        int rows = dbHelper.ExecuteNonQuery(deleteQuery, parameters);
                        if (rows > 0)
                        {
                            MessageBox.Show("تم حذف العميل بنجاح!", "نجاح", MessageBoxButton.OK, MessageBoxImage.Information);
                            LoadCustomers();
                        }
                        else
                        {
                            MessageBox.Show("فشل في حذف العميل!", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"خطأ في حذف العميل:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }
    }

    public class CustomerViewModel
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
