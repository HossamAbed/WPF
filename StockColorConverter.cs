using System;
using System.Globalization;
using System.Windows.Data;

namespace WarehouseSystem.Converters
{
    public class StockColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int stock)
            {
                if (stock < 10) return "Low";     // كمية قليلة
                if (stock < 50) return "Medium";  // كمية متوسطة
                return "High";                     // كمية كبيرة
            }
            return "Low";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
