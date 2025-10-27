// CustomersControl.xaml.cs
using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WarehouseSystem.Data;
using WarehouseSystem.Models;
using WarehouseSystem.Windows;

using WpfApp1.Service;

namespace WarehouseSystem.Controls
{
    public partial class CustomersControl : UserControl
    {
        private DatabaseHelper dbHelper;
        private List<Customer> allCustomers;
        private CustomerService customerService;

        public CustomersControl()
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            customerService = new CustomerService();
            LoadCustomers();
        }

        private void LoadCustomers()
        {
            try
            {
                allCustomers = customerService.GetAllCustomers();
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
            var customer = btn?.Tag as Customer;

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
            var customer = btn?.Tag as Customer;

            if (customer != null)
            {
                var result = MessageBox.Show(
                    $"هل أنت متأكد من حذف العميل '{customer.CustomerName}'؟",
                    "تأكيد الحذف", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {

                        bool rows = customerService.DeleteCustomer(customer.CustomerId);
                        if (rows)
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



   
    }


