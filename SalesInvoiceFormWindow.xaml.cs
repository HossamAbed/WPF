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
    public partial class SalesInvoiceFormWindow : Window
    {
        private readonly SalesInvoiceService _salesService;
        private readonly ObservableCollection<SalesInvoiceDetail> _invoiceDetails;

        private List<Customer> _customers;
        private List<Product> _products;

        private int? _invoiceId;
        private bool _isEditMode;

        public SalesInvoiceFormWindow(int? invoiceId = null)
        {
            InitializeComponent();

            _salesService = new SalesInvoiceService();
            _invoiceDetails = new ObservableCollection<SalesInvoiceDetail>();
            _invoiceId = invoiceId;
            _isEditMode = invoiceId.HasValue;

            InitializeWindow();
            LoadData();

            if (_isEditMode)
                LoadInvoiceForEdit();
        }

        private void InitializeWindow()
        {
            lblTitle.Text = _isEditMode ? "تعديل فاتورة البيع" : "إضافة فاتورة بيع جديدة";
            dgDetails.ItemsSource = _invoiceDetails;
            dpInvoiceDate.SelectedDate = DateTime.Today;

            if (!_isEditMode)
                txtInvoiceNumber.Text = _salesService.GenerateInvoiceNumber();

            _invoiceDetails.CollectionChanged += (s, e) => UpdateTotals();

            txtQuantity.TextChanged += ValidateNumericInput;
            txtUnitPrice.TextChanged += ValidateNumericInput;

            cmbProduct.SelectionChanged += CmbProduct_SelectionChanged;
        }

        private async void LoadData()
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;

                await System.Threading.Tasks.Task.Run(() =>
                {
                    _customers = LoadCustomersTemporary();
                    _products = LoadProductsTemporary();
                });

                cmbCustomer.ItemsSource = _customers;
                cmbProduct.ItemsSource = _products;
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void CmbProduct_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbProduct.SelectedItem is Product selectedProduct)
            {
                txtUnitPrice.Text = selectedProduct.ReferencePrice.ToString("F2");
            }
        }

        private void BtnAddProduct_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateProductInput()) return;

            var selectedProduct = cmbProduct.SelectedItem as Product;
            int quantity = int.Parse(txtQuantity.Text);
            decimal unitPrice = decimal.Parse(txtUnitPrice.Text);

            if (_invoiceDetails.Any(d => d.ProductId == selectedProduct.ProductId))
            {
                MessageBox.Show("المنتج موجود مسبقاً في الفاتورة", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var detail = new SalesInvoiceDetail
            {
                ProductId = selectedProduct.ProductId,
                ProductName = selectedProduct.ProductName,
                Barcode = selectedProduct.Barcode,
                Quantity = quantity,
                UnitPrice = unitPrice
            };

            _invoiceDetails.Add(detail);
            ClearProductInput();
        }

        private void BtnDeleteDetail_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is SalesInvoiceDetail detail)
            {
                _invoiceDetails.Remove(detail);
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateInvoiceData()) return;

            var invoice = new SalesInvoice
            {
                InvoiceId = _invoiceId ?? 0,
                InvoiceNumber = txtInvoiceNumber.Text.Trim(),
                CustomerId = (int)cmbCustomer.SelectedValue,
                InvoiceDate = dpInvoiceDate.SelectedDate.Value,
                Notes = txtNotes.Text.Trim()
            };

            var details = _invoiceDetails.ToList();

            if (_isEditMode)
                _salesService.UpdateSalesInvoice(invoice, details);
            else
                _salesService.AddSalesInvoice(invoice, details);

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            txtInvoiceNumber.Text = _isEditMode ? txtInvoiceNumber.Text : _salesService.GenerateInvoiceNumber();
            cmbCustomer.SelectedIndex = -1;
            dpInvoiceDate.SelectedDate = DateTime.Today;
            txtNotes.Text = string.Empty;
            _invoiceDetails.Clear();
            ClearProductInput();
        }

        private bool ValidateInvoiceData()
        {
            if (string.IsNullOrWhiteSpace(txtInvoiceNumber.Text))
            {
                MessageBox.Show("يجب إدخال رقم الفاتورة");
                return false;
            }
            if (cmbCustomer.SelectedValue == null)
            {
                MessageBox.Show("يجب اختيار العميل");
                return false;
            }
            if (!dpInvoiceDate.SelectedDate.HasValue)
            {
                MessageBox.Show("يجب اختيار تاريخ الفاتورة");
                return false;
            }
            if (_invoiceDetails.Count == 0)
            {
                MessageBox.Show("يجب إضافة منتج واحد على الأقل");
                return false;
            }
            return true;
        }

        private bool ValidateProductInput()
        {
            if (cmbProduct.SelectedValue == null) return false;
            if (!int.TryParse(txtQuantity.Text, out int quantity) || quantity <= 0) return false;
            if (!decimal.TryParse(txtUnitPrice.Text, out decimal unitPrice) || unitPrice <= 0) return false;
            return true;
        }

        private void ValidateNumericInput(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                string text = textBox.Text;
                bool valid = true;

                if (textBox == txtQuantity)
                    valid = int.TryParse(text, out _);
                else if (textBox == txtUnitPrice)
                    valid = decimal.TryParse(text, out _);

                textBox.Background = valid ? System.Windows.Media.Brushes.White : System.Windows.Media.Brushes.LightPink;
            }
        }

        private void ClearProductInput()
        {
            cmbProduct.SelectedIndex = -1;
            txtQuantity.Text = "1";
            txtUnitPrice.Text = string.Empty;
        }

        private void UpdateTotals()
        {
            lblTotalItems.Text = _invoiceDetails.Count.ToString();
            lblTotalAmount.Text = _invoiceDetails.Sum(d => d.TotalPrice).ToString("N2");
        }

        private List<Customer> LoadCustomersTemporary()
        {
            var dbHelper = new Data.DatabaseHelper();
            var dt = dbHelper.ExecuteQuery("SELECT * FROM Customers ORDER BY CustomerName");
            var list = new List<Customer>();
            foreach (System.Data.DataRow row in dt.Rows)
            {
                list.Add(new Customer
                {
                    CustomerId = Convert.ToInt32(row["CustomerId"]),
                    CustomerName = row["CustomerName"].ToString(),
                    Phone = row["Phone"].ToString(),
                    Address = row["Address"].ToString(),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                });
            }
            return list;
        }

        private List<Product> LoadProductsTemporary()
        {
            var dbHelper = new Data.DatabaseHelper();
            var dt = dbHelper.ExecuteQuery("SELECT * FROM Products ORDER BY ProductName");
            var list = new List<Product>();
            foreach (System.Data.DataRow row in dt.Rows)
            {
                list.Add(new Product
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                    MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                });
            }
            return list;
        }
        private void LoadInvoiceForEdit()
        {
            var invoice = _salesService.GetSalesInvoiceById(_invoiceId.Value);
            var details = _salesService.GetSalesInvoiceDetails(_invoiceId.Value);

            if (invoice == null)
            {
                MessageBox.Show("لم يتم العثور على الفاتورة", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
                return;
            }

            txtInvoiceNumber.Text = invoice.InvoiceNumber;
            dpInvoiceDate.SelectedDate = invoice.InvoiceDate;
            cmbCustomer.SelectedValue = invoice.CustomerId;
            txtNotes.Text = invoice.Notes;

            _invoiceDetails.Clear();
            foreach (var detail in details)
                _invoiceDetails.Add(detail);

            UpdateTotals();
        }




    }
}
