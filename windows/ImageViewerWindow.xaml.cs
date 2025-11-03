using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace WarehouseSystem.Windows
{
    public partial class ImageViewerWindow : Window
    {
        public ImageViewerWindow(byte[] imageData, string productName = "")
        {
            InitializeComponent();
            LoadImage(imageData);

            if (!string.IsNullOrEmpty(productName))
            {
                Title = $"معاينة صورة - {productName}";
                txtImageInfo.Text = $"{productName} | اضغط في أي مكان أو ESC للإغلاق";
            }
        }

        private void LoadImage(byte[] imageData)
        {
            if (imageData == null || imageData.Length == 0)
            {
                MessageBox.Show("لا توجد صورة لعرضها", "تنبيه",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                Close();
                return;
            }

            try
            {
                using (var ms = new MemoryStream(imageData))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = ms;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    imgPreview.Source = bitmap;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل الصورة: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        // إغلاق عند الضغط على أي مكان في النافذة
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                Close();
            }
        }

        // إغلاق عند الضغط على ESC
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}