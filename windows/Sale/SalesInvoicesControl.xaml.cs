// SalesInvoicesView.xaml.cs
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WarehouseSystem.Models;
using WarehouseSystem.Services;
using WarehouseSystem.Windows;
using WpfApp1.windows;

namespace WarehouseSystem.Views
{
    public partial class SalesInvoicesView : UserControl
    {
        private readonly SalesInvoiceService _salesService;
        private List<SalesInvoice> _allInvoices;
        private List<SalesInvoice> _filteredInvoices;
        public ObservableCollection<SalesInvoiceDetail> _invoiceItems { get; set; }
        // private Exportinvoice _exportinvoice;

        public SalesInvoicesView()
        {
            InitializeComponent();
            _salesService = new SalesInvoiceService();
            //_exportinvoice = new Exportinvoice();
            InitializeView();
            LoadInvoices();
        }

        private void InitializeView()
        {
            txtSearch.GotFocus += (s, e) =>
            {
                if (txtSearch.Text == txtSearch.Tag.ToString())
                {
                    txtSearch.Text = "";
                    txtSearch.Foreground = System.Windows.Media.Brushes.Black;
                }
            };

            txtSearch.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtSearch.Text))
                {
                    txtSearch.Text = txtSearch.Tag.ToString();
                    txtSearch.Foreground = System.Windows.Media.Brushes.Gray;
                }
            };

            txtSearch.Text = txtSearch.Tag.ToString();
            txtSearch.Foreground = System.Windows.Media.Brushes.Gray;

            dpFromDate.SelectedDate = DateTime.Today.AddMonths(-1);
            dpToDate.SelectedDate = DateTime.Today;
        }

        private async void LoadInvoices()
        {
            try
            {
                dgInvoices.IsEnabled = false;
                Mouse.OverrideCursor = Cursors.Wait;

                await System.Threading.Tasks.Task.Run(() =>
                {
                    _allInvoices = _salesService.GetAllSalesInvoices();
                });

                ApplyFilters();
                UpdateStatistics();
                lblLastUpdate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل فواتير البيع: {ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                dgInvoices.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        private void ApplyFilters()
        {
            if (_allInvoices == null) return;

            _filteredInvoices = _allInvoices.Where(invoice =>
            {
                bool textMatch = true;
                if (!string.IsNullOrWhiteSpace(txtSearch.Text) && txtSearch.Text != txtSearch.Tag.ToString())
                {
                    string searchText = txtSearch.Text.Trim().ToLower();
                    textMatch = invoice.InvoiceNumber.ToLower().Contains(searchText) ||
                                invoice.CustomerName.ToLower().Contains(searchText);
                }

                bool fromDateMatch = !dpFromDate.SelectedDate.HasValue ||
                                     invoice.InvoiceDate >= dpFromDate.SelectedDate.Value;

                bool toDateMatch = !dpToDate.SelectedDate.HasValue ||
                                   invoice.InvoiceDate <= dpToDate.SelectedDate.Value;

                return textMatch && fromDateMatch && toDateMatch;
            }).ToList();

            dgInvoices.ItemsSource = _filteredInvoices;
        }

        private void UpdateStatistics()
        {
            if (_filteredInvoices != null)
            {
                lblTotalInvoices.Text = _filteredInvoices.Count.ToString();
                lblTotalAmount.Text = _filteredInvoices.Sum(i => i.TotalAmount).ToString("N2");
            }
            else
            {
                lblTotalInvoices.Text = "0";
                lblTotalAmount.Text = "0.00";
            }
        }

        private void BtnAddInvoice_Click(object sender, RoutedEventArgs e)
        {
            var addWindow = new SalesInvoiceFormWindow();
            addWindow.Owner = Window.GetWindow(this);
            addWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            if (addWindow.ShowDialog() == true)
            {
                LoadInvoices();
                MessageBox.Show("تم إضافة الفاتورة بنجاح", "نجح", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnEditInvoice_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = GetSelectedInvoice(sender);
            if (selectedInvoice == null) return;
            try
            {
                var editWindow = new SalesInvoiceFormWindow(selectedInvoice.InvoiceId);
            editWindow.Owner = Window.GetWindow(this);
            editWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            if (editWindow.ShowDialog() == true)
            {
                LoadInvoices();
                MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في فتح نافذة تعديل الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteInvoice_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = GetSelectedInvoice(sender);
            if (selectedInvoice == null) return;

            var result = MessageBox.Show($"هل أنت متأكد من حذف الفاتورة رقم: {selectedInvoice.InvoiceNumber}؟\n\n" +
                                         "تحذير: سيتم حذف جميع تفاصيل الفاتورة وتحديث المخزون تلقائيًا",
                "تأكيد الحذف", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                _salesService.DeleteSalesInvoice(selectedInvoice.InvoiceId);
                LoadInvoices();
                MessageBox.Show("تم حذف الفاتورة بنجاح", "نجح", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        //private void BtnViewDetails_Click(object sender, RoutedEventArgs e)
        //{
        //    var selectedInvoice = GetSelectedInvoice(sender);
        //    if (selectedInvoice == null) return;

        //    //var detailsWindow = new SalesInvoiceDetailsWindow(selectedInvoice.InvoiceId);
        //    detailsWindow.Owner = Window.GetWindow(this);
        //    detailsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        //    detailsWindow.ShowDialog();
        //}

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            LoadInvoices();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtSearch.Text == txtSearch.Tag.ToString()) return;
            ApplyFilters();
            UpdateStatistics();
        }

        private void DateFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
            UpdateStatistics();
        }

        private void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = txtSearch.Tag.ToString();
            txtSearch.Foreground = System.Windows.Media.Brushes.Gray;
            dpFromDate.SelectedDate = DateTime.Today.AddMonths(-1);
            dpToDate.SelectedDate = DateTime.Today;
            ApplyFilters();
            UpdateStatistics();
        }

        private SalesInvoice GetSelectedInvoice(object sender)
        {
            if (sender is Button button && button.Tag != null)
            {
                int invoiceId = Convert.ToInt32(button.Tag);
                return _filteredInvoices?.FirstOrDefault(i => i.InvoiceId == invoiceId);
            }

            return dgInvoices.SelectedItem as SalesInvoice;
        }

        public void RefreshData()
        {
            LoadInvoices();
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = dgInvoices.SelectedItem as SalesInvoice;
            if (selectedInvoice == null)
            {
                MessageBox.Show("اختر فاتورة أولاً");
                return;
            }

            SalesInvoiceDTO selectedInvoiceDTO = new SalesInvoiceDTO
            {
                SalesInvoiceId = selectedInvoice.InvoiceId,
                InvoiceNumber = selectedInvoice.InvoiceNumber,
                InvoiceDate = selectedInvoice.InvoiceDate,
                CustomerName = selectedInvoice.CustomerName,
                TotalAmount = selectedInvoice.TotalAmount,
                Note = selectedInvoice.Notes

            };

            var selectedInvoiceDetails = _salesService.GetSalesInvoiceDetails(selectedInvoice.InvoiceId);

            selectedInvoiceDTO.Items = selectedInvoiceDetails.Select(d => new SalesInvoiceItemDTO
            {
                ProductCode = d.Barcode,
                ProductName = d.ProductName,
                Quantity = d.Quantity,
                UnitPrice = d.UnitPrice,

            }).ToList();
          

            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel Files|*.xlsx",
                FileName = $"Invoice_{selectedInvoice.InvoiceId}.xlsx"
            };

            if (saveDialog.ShowDialog() == true)
            {
                Exportinvoice.ExportSalesInvoiceToExcel(selectedInvoiceDTO, saveDialog.FileName);
                MessageBox.Show("تم تصدير الفاتورة إلى Excel بنجاح");
            }
        }

        private void BtnExportPdf_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = dgInvoices.SelectedItem as SalesInvoice;
            if (selectedInvoice == null)
            {
                MessageBox.Show("اختر فاتورة أولاً");
                return;
            }

            SalesInvoiceDTO selectedInvoiceDTO = new SalesInvoiceDTO
            {
                SalesInvoiceId = selectedInvoice.InvoiceId,
                InvoiceNumber = selectedInvoice.InvoiceNumber,
                InvoiceDate = selectedInvoice.InvoiceDate,
                CustomerName = selectedInvoice.CustomerName,
                TotalAmount = selectedInvoice.TotalAmount,
                Note = selectedInvoice.Notes
            };

            var selectedInvoiceDetails = _salesService.GetSalesInvoiceDetails(selectedInvoice.InvoiceId);

            selectedInvoiceDTO.Items = selectedInvoiceDetails.Select(d => new SalesInvoiceItemDTO
            {
                ProductCode = d.Barcode,
                ProductName = d.ProductName,
                Quantity = d.Quantity,
                UnitPrice = d.UnitPrice,
                

            }).ToList();


            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PDF Files|*.pdf",
                FileName = $"Invoice_{selectedInvoice.InvoiceId}.pdf"
            };

            if (saveDialog.ShowDialog() == true)
            {
                Exportinvoice.ExportSalesInvoiceToPdf(selectedInvoiceDTO, saveDialog.FileName);
                MessageBox.Show("تم تصدير الفاتورة إلى PDF بنجاح");
            }
        }

    }


}

