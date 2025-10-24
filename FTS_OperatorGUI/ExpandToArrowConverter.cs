using OpenTap;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public class ExpandToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Example: value could be a boolean like IsExpanded
            if (value is bool isExpanded)
            {
                // Return an icon path or character based on expanded state
                return isExpanded ? "▼" : "▶";
            }
            return DependencyProperty.UnsetValue;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ExpandToArrowConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isExpanded = (bool)value;

            if (isExpanded)
            {

                // Downward triangle
                return Geometry.Parse("M 0 0 L 8 0 L 4 6 Z");
            }
            else
            {
                // Rightward triangle
                return Geometry.Parse("M 0 0 L 6 4 L 0 8 Z");

            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return null; // Not needed for this case
        }
    }

    public class ExpandCollapseGeometryConverter : IValueConverter
    {
        private static readonly Geometry ExpandedGeometry = Geometry.Parse("M 0 0 L 8 8 L 16 0 Z"); // ▼ triangle
        private static readonly Geometry CollapsedGeometry = Geometry.Parse("M 0 0 L 8 8 L 0 16 Z"); // ► triangle

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isExpanded = value is bool b && b;
            return isExpanded ? ExpandedGeometry : CollapsedGeometry;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

}
