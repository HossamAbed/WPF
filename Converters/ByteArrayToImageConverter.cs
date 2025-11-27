using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace WarehouseSystem.Converters
{
    /// <summary>
    /// محول لتحويل byte[] إلى صورة BitmapImage
    /// </summary>
    public class ImagePathToImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string imagePath && !string.IsNullOrEmpty(imagePath))
            {
                try
                {
                    string imagesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages");
                    string fullPath = Path.Combine(imagesFolder, imagePath);

                    if (File.Exists(fullPath))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                        bitmap.DecodePixelWidth = 100; // حجم معقول للأداء
                        bitmap.EndInit();
                        bitmap.Freeze();
                        return bitmap;
                    }
                }
                catch
                {
                    // في حالة خطأ، نرجع صورة افتراضية
                }
            }

            // صورة افتراضية إذا مفيش صورة
            return GetDefaultImage();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        private BitmapImage GetDefaultImage()
        {
            try
            {
                // محاولة تحميل صورة افتراضية من Resources
                var uri = new Uri("pack://application:,,,/Resources/no-image.png");
                return new BitmapImage(uri);
            }
            catch
            {
                return null;
            }
        }
    }
}