using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Fool_WPF
{
    /// <summary>
    /// Builds the clipped-corner rectangle that the whole interface is cut from - the CSS
    /// clip-path shape from the Blacksmith Forge site expressed as a WPF geometry.
    ///
    /// Bind ActualWidth and ActualHeight of the element being shaped, and pass which corners to
    /// cut as the parameter: "size;corners;inset", e.g. "10;TL,BR;0.5".
    /// Corners are TL, TR, BR, BL in any order. The inset pulls the outline in by half a stroke
    /// so a 1px border lands on whole pixels instead of straddling the edge.
    /// </summary>
    class Chamfer_Converter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            double w = ToDouble(values.Length > 0 ? values[0] : null);
            double h = ToDouble(values.Length > 1 ? values[1] : null);

            double cut = 10, inset = 0;
            bool tl = false, tr = false, br = false, bl = false;

            string[] parts = (parameter as string ?? "10;TL,BR;0").Split(';');
            if (parts.Length > 0)
                Double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out cut);
            if (parts.Length > 1)
            {
                string corners = parts[1].ToUpperInvariant();
                tl = corners.Contains("TL");
                tr = corners.Contains("TR");
                br = corners.Contains("BR");
                bl = corners.Contains("BL");
            }
            if (parts.Length > 2)
                Double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out inset);

            double l = inset, t = inset, r = w - inset, b = h - inset;
            if (r <= l || b <= t)
                return Geometry.Empty;

            // Never let the cut eat more than half the shorter side, or the outline self-crosses
            // on small elements such as the icon buttons.
            cut = Math.Max(0, Math.Min(cut, Math.Min(r - l, b - t) / 2));

            StreamGeometry geo = new StreamGeometry();
            using (StreamGeometryContext c = geo.Open())
            {
                c.BeginFigure(new Point(l + (tl ? cut : 0), t), true, true);

                c.LineTo(new Point(r - (tr ? cut : 0), t), true, false);
                if (tr) c.LineTo(new Point(r, t + cut), true, false);

                c.LineTo(new Point(r, b - (br ? cut : 0)), true, false);
                if (br) c.LineTo(new Point(r - cut, b), true, false);

                c.LineTo(new Point(l + (bl ? cut : 0), b), true, false);
                if (bl) c.LineTo(new Point(l, b - cut), true, false);

                c.LineTo(new Point(l, t + (tl ? cut : 0)), true, false);
            }
            geo.Freeze();
            return geo;
        }

        static double ToDouble(object v)
        {
            if (v is double d && !Double.IsNaN(d) && !Double.IsInfinity(d))
                return d;
            return 0;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
