using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WarehouseSystem.Models;
using WarehouseSystem.Services;
using WarehouseSystem.Windows;
using WpfApp1.windows;
using static WpfApp1.windows.Exportinvoice; // Add this namespace if the class is defined in a different namespace

namespace WarehouseSystem.Views
{
    public partial class PurchaseInvoicesView : UserControl
    {
        private readonly PurchaseInvoiceService _purchaseService;
        private List<PurchaseInvoice> _allInvoices;
        private List<PurchaseInvoice> _filteredInvoices;

        public PurchaseInvoicesView()
        {
            InitializeComponent();
            _purchaseService = new PurchaseInvoiceService();
            InitializeView();
            LoadInvoices();
        }

        #region التهيئة

        private void InitializeView()
        {
            // تعيين placeholder للبحث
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

            // تعيين النص المبدئي
            txtSearch.Text = txtSearch.Tag.ToString();
            txtSearch.Foreground = System.Windows.Media.Brushes.Gray;

            // تعيين التواريخ الافتراضية
            dpFromDate.SelectedDate = DateTime.Today.AddMonths(-1);
            dpToDate.SelectedDate = DateTime.Today;
        }

        #endregion

        #region تحميل البيانات

        private async void LoadInvoices()
        {
            try
            {
                // عرض مؤشر التحميل
                dgInvoices.IsEnabled = false;
                Mouse.OverrideCursor = Cursors.Wait;

                // تحميل الفواتير
                await System.Threading.Tasks.Task.Run(() =>
                {
                    _allInvoices = _purchaseService.GetAllPurchaseInvoices();
                });

                // تطبيق الفلترة
                ApplyFilters();

                // تحديث الإحصائيات
                UpdateStatistics();

                // تحديث وقت آخر تحديث
                lblLastUpdate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل الفواتير: {ex.Message}", "خطأ",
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
                // فلتر البحث النصي
                bool textMatch = true;
                if (!string.IsNullOrWhiteSpace(txtSearch.Text) && txtSearch.Text != txtSearch.Tag.ToString())
                {
                    string searchText = txtSearch.Text.Trim().ToLower();
                    textMatch = invoice.InvoiceNumber.ToLower().Contains(searchText) ||
                               invoice.SupplierName.ToLower().Contains(searchText);
                }

                // فلتر التاريخ من
                bool fromDateMatch = !dpFromDate.SelectedDate.HasValue ||
                                   invoice.InvoiceDate >= dpFromDate.SelectedDate.Value;

                // فلتر التاريخ إلى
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

        #endregion

        #region أحداث الأزرار الرئيسية

        private void BtnAddInvoice_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var addInvoiceWindow = new PurchaseInvoiceFormWindow();
                addInvoiceWindow.Owner = Window.GetWindow(this);
                addInvoiceWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

                if (addInvoiceWindow.ShowDialog() == true)
                {
                    LoadInvoices(); // إعادة تحميل البيانات
                    MessageBox.Show("تم إضافة الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في فتح نافذة إضافة الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnEditInvoice_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = GetSelectedInvoice(sender);
            if (selectedInvoice == null) return;

            try
            {
                var editInvoiceWindow = new PurchaseInvoiceFormWindow(selectedInvoice.InvoiceId);
                editInvoiceWindow.Owner = Window.GetWindow(this);
                editInvoiceWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

                if (editInvoiceWindow.ShowDialog() == true)
                {
                    LoadInvoices(); // إعادة تحميل البيانات
                    MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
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

            var result = MessageBox.Show(
                $"هل أنت متأكد من حذف فاتورة الشراء رقم: {selectedInvoice.InvoiceNumber}؟\n\n" +
                "تحذير: سيتم حذف جميع تفاصيل الفاتورة وتحديث المخزون تلقائياً",
                "تأكيد الحذف",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    _purchaseService.DeletePurchaseInvoice(selectedInvoice.InvoiceId);
                    LoadInvoices(); // إعادة تحميل البيانات
                    MessageBox.Show("تم حذف الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"خطأ في حذف الفاتورة: {ex.Message}", "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnViewDetails_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = GetSelectedInvoice(sender);
            if (selectedInvoice == null) return;

            try
            {
                var detailsWindow = new PurchaseInvoiceDetailsWindow(selectedInvoice.InvoiceId);
                detailsWindow.Owner = Window.GetWindow(this);
                detailsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                detailsWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض تفاصيل الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            LoadInvoices();
        }

        #endregion

        #region أحداث البحث والفلترة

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

        #endregion

        #region أحداث الجدول

        private void DgInvoices_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // يمكن إضافة منطق عند تغيير الاختيار
        }

        private void DgInvoices_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgInvoices.SelectedItem is PurchaseInvoice selectedInvoice)
            {
                BtnViewDetails_Click(sender, new RoutedEventArgs());
            }
        }

        #endregion

        #region الدوال المساعدة

        /// <summary>
        /// الحصول على الفاتورة المحددة من الزر المضغوط أو المحدد في الجدول
        /// </summary>
        private PurchaseInvoice GetSelectedInvoice(object sender)
        {
            // إذا كان الضغط من زر في الجدول
            if (sender is Button button && button.Tag != null)
            {
                int invoiceId = Convert.ToInt32(button.Tag);
                return _filteredInvoices?.FirstOrDefault(i => i.InvoiceId == invoiceId);
            }

            // إذا كان الضغط من الأزرار العلوية
            return dgInvoices.SelectedItem as PurchaseInvoice;
        }

        /// <summary>
        /// تحديث البيانات من الخارج (يمكن استدعاؤها من النوافذ الأخرى)
        /// </summary>
        public void RefreshData()
        {
            LoadInvoices();
        }

        #endregion


        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = dgInvoices.SelectedItem as PurchaseInvoice;
            if (selectedInvoice == null)
            {
                MessageBox.Show("اختر فاتورة أولاً");
                return;
            }

            PurchasInvoiceDTO selectedInvoiceDTO = new PurchasInvoiceDTO
            {
                purchesInvoiceId = selectedInvoice.InvoiceId,
                InvoiceNumber = selectedInvoice.InvoiceNumber,
                InvoiceDate = selectedInvoice.InvoiceDate,
                SupplierName = selectedInvoice.SupplierName,
                TotalAmount = selectedInvoice.TotalAmount,
                Note = selectedInvoice.Notes
            };

            var selectedInvoiceDetails = _purchaseService.GetPurchaseInvoiceDetails(selectedInvoice.InvoiceId);

            selectedInvoiceDTO.Items = selectedInvoiceDetails.Select(d => new PurchasInvoiceItemDTO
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
                Exportinvoice.ExportPurchesInvoiceToExcel(selectedInvoiceDTO, saveDialog.FileName);
                MessageBox.Show("تم تصدير الفاتورة إلى Excel بنجاح");
            }
        }

        private void BtnExportPdf_Click(object sender, RoutedEventArgs e)
        {
            var selectedInvoice = dgInvoices.SelectedItem as PurchaseInvoice;
            if (selectedInvoice == null)
            {
                MessageBox.Show("اختر فاتورة أولاً");
                return;
            }

            PurchasInvoiceDTO selectedInvoiceDTO = new PurchasInvoiceDTO
            {
                purchesInvoiceId = selectedInvoice.InvoiceId,
                InvoiceNumber = selectedInvoice.InvoiceNumber,
                InvoiceDate = selectedInvoice.InvoiceDate,
                SupplierName = selectedInvoice.SupplierName,
                TotalAmount = selectedInvoice.TotalAmount,
                Note = selectedInvoice.Notes

            };

            var selectedInvoiceDetails = _purchaseService.GetPurchaseInvoiceDetails(selectedInvoice.InvoiceId);

            selectedInvoiceDTO.Items = selectedInvoiceDetails.Select(d => new PurchasInvoiceItemDTO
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
                 Exportinvoice.ExportPurcheInvoiceToPdf(selectedInvoiceDTO, saveDialog.FileName);
                MessageBox.Show("تم تصدير الفاتورة إلى PDF بنجاح");
            }
        }

    }
}