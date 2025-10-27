using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace WpfApp1.windows.Products
{
    /// <summary>
    /// Interaction logic for ImageViewerWindow.xaml
    /// </summary>
    public partial class ImageViewerWindow : Window
    {
        public ImageViewerWindow(byte[] imageBytes, string productName)
        {
            InitializeComponent();

            this.Title = $"صورة المنتج: {productName}";
            txtTitle.Text = $"صورة المنتج: {productName}";
            LoadImage(imageBytes);
        }

        private void LoadImage(byte[] imageBytes)
        {
            if (imageBytes == null || imageBytes.Length == 0)
            {
                MessageBox.Show("لا توجد صورة لعرضها", "تنبيه",
                              MessageBoxButton.OK, MessageBoxImage.Information);
                this.Close();
                return;
            }

            try
            {
                using (var ms = new MemoryStream(imageBytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = ms;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    imgViewer.Source = bitmap;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في عرض الصورة:\n{ex.Message}",
                              "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                this.Close();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
