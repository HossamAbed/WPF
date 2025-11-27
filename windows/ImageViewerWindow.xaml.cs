using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace WarehouseSystem.Windows
{
    public partial class ImageViewerWindow : Window
    {
        public ImageViewerWindow(string imagePath, string productName = "")
        {
            InitializeComponent();
            LoadImageFromPath(imagePath);

            if (!string.IsNullOrEmpty(productName))
            {
                Title = $"معاينة صورة - {productName}";
                txtImageInfo.Text = $"{productName} | اضغط في أي مكان أو ESC للإغلاق";
            }
        }

        private void LoadImageFromPath(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath))
            {
                MessageBox.Show("لا توجد صورة لعرضها", "تنبيه",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                Close();
                return;
            }

            try
            {
                string fullPath = imagePath;

                // لو المسار مش كامل، بنكمله
                if (!Path.IsPathRooted(imagePath))
                {
                    string imagesFolder = Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory,
                        "ProductImages"
                    );
                    fullPath = Path.Combine(imagesFolder, imagePath);
                }

                if (!File.Exists(fullPath))
                {
                    MessageBox.Show($"الصورة غير موجودة:\n{fullPath}", "تنبيه",
                                   MessageBoxButton.OK, MessageBoxImage.Warning);
                    Close();
                    return;
                }

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                imgPreview.Source = bitmap;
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