using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using WarehouseSystem.Models;
using WarehouseSystem.Services;

namespace WarehouseSystem.Windows
{
    public partial class PurchaseInvoiceDetailsWindow : Window
    {
        private readonly PurchaseInvoiceService _purchaseService;
        private readonly int _invoiceId;
        private PurchaseInvoice _invoice;
        private List<PurchaseInvoiceDetail> _details;

        public PurchaseInvoiceDetailsWindow(int invoiceId)
        {
            InitializeComponent();
            _purchaseService = new PurchaseInvoiceService();
            _invoiceId = invoiceId;

            LoadInvoiceDetails();
        }

        #region تحميل البيانات

        private async void LoadInvoiceDetails()
        {
            try
            {
                Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

                // تحميل بيانات الفاتورة والتفاصيل
                await System.Threading.Tasks.Task.Run(() =>
                {
                    _invoice = _purchaseService.GetPurchaseInvoiceById(_invoiceId);
                    _details = _purchaseService.GetPurchaseInvoiceDetails(_invoiceId);
                });

                if (_invoice == null)
                {
                    MessageBox.Show("لم يتم العثور على الفاتورة", "خطأ",
                                   MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                    return;
                }

                // عرض البيانات
                DisplayInvoiceData();
                DisplayInvoiceDetails();
                UpdateTotals();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل تفاصيل الفاتورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void DisplayInvoiceData()
        {
            if (_invoice == null) return;

            // البيانات الأساسية
            lblInvoiceNumber.Text = _invoice.InvoiceNumber;
            lblSupplierName.Text = _invoice.SupplierName;
            lblInvoiceDate.Text = _invoice.InvoiceDate.ToString("yyyy/MM/dd");
            lblTotalAmount.Text = _invoice.TotalAmount.ToString("N2") + " جنيه";
            lblCreatedDate.Text = _invoice.CreatedDate.ToString("yyyy/MM/dd HH:mm:ss");

            // الملاحظات
            lblNotes.Text = string.IsNullOrWhiteSpace(_invoice.Notes) ? "لا توجد ملاحظات" : _invoice.Notes;

            // تحديث عنوان النافذة
            Title = $"تفاصيل فاتورة الشراء - {_invoice.InvoiceNumber}";
        }

        private void DisplayInvoiceDetails()
        {
            if (_details == null) return;

            dgDetails.ItemsSource = _details;
            lblItemsCount.Text = _details.Count.ToString();
        }

        private void UpdateTotals()
        {
            if (_details == null || _details.Count == 0)
            {
                lblTotalQuantity.Text = "0";
                lblFinalTotal.Text = "0.00";
                return;
            }

            // حساب الإجماليات
            int totalQuantity = _details.Sum(d => d.Quantity);
            decimal finalTotal = _details.Sum(d => d.TotalPrice);

            lblTotalQuantity.Text = totalQuantity.ToString("N0");
            lblFinalTotal.Text = finalTotal.ToString("N2");
        }

        #endregion

        #region أحداث الأزرار

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // فتح نافذة التعديل
                var editWindow = new PurchaseInvoiceFormWindow(_invoiceId);
                editWindow.Owner = this;
                editWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;

                if (editWindow.ShowDialog() == true)
                {
                    // إعادة تحميل البيانات بعد التعديل
                    LoadInvoiceDetails();
                    MessageBox.Show("تم تعديل الفاتورة بنجاح", "نجح",
                                   MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في فتح نافذة التعديل: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // سيتم تطبيق الطباعة لاحقاً
                MessageBox.Show("ميزة الطباعة ستكون متاحة قريباً", "قيد التطوير",
                               MessageBoxButton.OK, MessageBoxImage.Information);

                // TODO: تطبيق الطباعة
                // PrintInvoice();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في الطباعة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        #endregion

        #region الدوال المساعدة

        /// <summary>
        /// طباعة الفاتورة (سيتم تطبيقها لاحقاً)
        /// </summary>
        private void PrintInvoice()
        {
            // TODO: تطبيق منطق الطباعة
            // يمكن استخدام:
            // 1. PrintDialog مع FlowDocument
            // 2. تصدير إلى PDF
            // 3. Crystal Reports أو RDLC

            /*
            try
            {
                PrintDialog printDialog = new PrintDialog();
                if (printDialog.ShowDialog() == true)
                {
                    // إنشاء مستند للطباعة
                    FlowDocument doc = CreatePrintDocument();
                    
                    // طباعة المستند
                    printDialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, 
                                            $"فاتورة شراء - {_invoice.InvoiceNumber}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في الطباعة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
            */
        }

        /// <summary>
        /// إنشاء مستند للطباعة (سيتم تطبيقه لاحقاً)
        /// </summary>
        private System.Windows.Documents.FlowDocument CreatePrintDocument()
        {
            // TODO: إنشاء مستند مُنسق للطباعة
            /*
            var doc = new FlowDocument();
            
            // إضافة عنوان الشركة
            var companyTitle = new Paragraph(new Run("اسم الشركة"))
            {
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };
            doc.Blocks.Add(companyTitle);
            
            // إضافة بيانات الفاتورة
            var invoiceInfo = new Paragraph();
            invoiceInfo.Inlines.Add(new Run($"رقم الفاتورة: {_invoice.InvoiceNumber}"));
            invoiceInfo.Inlines.Add(new LineBreak());
            invoiceInfo.Inlines.Add(new Run($"المورد: {_invoice.SupplierName}"));
            invoiceInfo.Inlines.Add(new LineBreak());
            invoiceInfo.Inlines.Add(new Run($"التاريخ: {_invoice.InvoiceDate:yyyy/MM/dd}"));
            doc.Blocks.Add(invoiceInfo);
            
            // إضافة جدول التفاصيل
            var table = new Table();
            // ... إضافة الأعمدة والصفوف
            doc.Blocks.Add(table);
            
            return doc;
            */
            return new System.Windows.Documents.FlowDocument();
        }

        /// <summary>
        /// تصدير إلى Excel (ميزة مستقبلية)
        /// </summary>
        private void ExportToExcel()
        {
            // TODO: تطبيق تصدير Excel
            /*
            try
            {
                SaveFileDialog saveDialog = new SaveFileDialog
                {
                    Filter = "Excel Files|*.xlsx",
                    FileName = $"فاتورة_شراء_{_invoice.InvoiceNumber}_{DateTime.Now:yyyyMMdd}.xlsx"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    // استخدام مكتبة مثل EPPlus أو ClosedXML لإنشاء ملف Excel
                    // وتصدير البيانات إليه
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في التصدير: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
            */
        }

        #endregion

        #region أحداث إضافية

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            // تنظيف الموارد إذا لزم الأمر
            _details?.Clear();
            _invoice = null;
        }

        #endregion
    }

    #region محولات XAML (Converters)

    /// <summary>
    /// محول لعرض رقم الصف في DataGrid
    /// </summary>
    public class RowNumberConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is System.Windows.Controls.DataGridRow row)
            {
                return (row.GetIndex() + 1).ToString();
            }
            return "0";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    #endregion
}