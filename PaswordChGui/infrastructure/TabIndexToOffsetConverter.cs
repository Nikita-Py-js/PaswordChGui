using System;
using System.Globalization;
using System.Windows.Data;

namespace PaswordChGui.Infrastructure
{
    public class TabIndexToOffsetConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2) return 0.0;
            if (values[0] == null || values[1] == null) return 0.0;

            int index = System.Convert.ToInt32(values[0]);
            bool isManager = System.Convert.ToBoolean(values[1]);

            // Ширина вкладки 140 + отступ 4 = 144
            if (isManager)
            {
                return index * 144.0;
            }
            else
            {
                if (index == 0) return 0.0;
                if (index == 2) return 144.0;
                if (index == 3) return 288.0;
                return 0.0;
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}