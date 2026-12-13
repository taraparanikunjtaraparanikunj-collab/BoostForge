using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace BoostForge.App.Ui;

/// <summary>Lightweight line chart for the network page. No chart library, no animation.</summary>
public sealed class LineChart : FrameworkElement
{
    private IReadOnlyList<double> _values = Array.Empty<double>();
    private double _maximum = 1;
    private string _unit = "ms";
    private Brush _lineBrush = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
    private Brush _textBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0xA4, 0xB2));
    private Brush _gridBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x2D, 0x38));

    public void SetSeries(IEnumerable<double> values, double maximum, string unit = "ms")
    {
        _values = values.ToList();
        _maximum = maximum <= 0 ? 1 : maximum;
        _unit = unit;
        InvalidateVisual();
    }

    public void SetBrushes(Brush line, Brush text, Brush grid)
    {
        _lineBrush = line;
        _textBrush = text;
        _gridBrush = grid;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 40 || height < 40)
        {
            return;
        }

        const double leftPad = 44;
        const double bottomPad = 20;
        var plotWidth = width - leftPad - 8;
        var plotHeight = height - bottomPad - 8;

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var gridPen = new Pen(_gridBrush, 1);
        for (var i = 0; i <= 4; i++)
        {
            var y = 8 + plotHeight * i / 4.0;
            dc.DrawLine(gridPen, new Point(leftPad, y), new Point(leftPad + plotWidth, y));
            var label = (_maximum * (4 - i) / 4.0).ToString("0.#", CultureInfo.InvariantCulture) + " " + _unit;
            dc.DrawText(Text(label), new Point(2, y - 8));
        }

        if (_values.Count < 2)
        {
            dc.DrawText(Text("Waiting for samples..."), new Point(leftPad + 8, 8 + plotHeight / 2));
            return;
        }

        var step = plotWidth / Math.Max(1, _values.Count - 1);
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var i = 0; i < _values.Count; i++)
            {
                var x = leftPad + step * i;
                var normalized = Math.Clamp(_values[i] / _maximum, 0, 1);
                var y = 8 + plotHeight * (1 - normalized);
                if (i == 0)
                {
                    context.BeginFigure(new Point(x, y), false, false);
                }
                else
                {
                    context.LineTo(new Point(x, y), true, false);
                }
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(null, new Pen(_lineBrush, 1.6), geometry);
    }

    private FormattedText Text(string text) => new(
        text,
        CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight,
        new Typeface("Segoe UI"),
        10.5,
        _textBrush,
        VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
