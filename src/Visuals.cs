using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Xml.Linq;
using Microsoft.Win32;

namespace LabMon
{
    static class Ui
    {
        static readonly Dictionary<string, SolidColorBrush> paints = new Dictionary<string, SolidColorBrush>();
        static readonly Dictionary<string, Geometry> symbols = new Dictionary<string, Geometry>();
        public static bool Dark { get; private set; }
        public static readonly Geometry Logo;
        static Ui()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GPUTrend.Logo"))
                Logo = Geometry.Parse(XDocument.Load(stream).Root.Elements().Single().Attribute("d").Value);
            Logo.Freeze();
            string[] shapes = {
                "globe|M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M2,12 H22 M12,2 C6,7 6,17 12,22 C18,17 18,7 12,2",
                "server|M4,3.5 H20 Q21,3.5 21,5 V9 Q21,10.5 20,10.5 H4 Q3,10.5 3,9 V5 Q3,3.5 4,3.5 Z M4,13.5 H20 Q21,13.5 21,15 V19 Q21,20.5 20,20.5 H4 Q3,20.5 3,19 V15 Q3,13.5 4,13.5 Z M7,7 H9 M7,17 H9",
                "grid|M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
                "plus|M12,4 V20 M4,12 H20","import|M12,3 V15 M7,10 L12,15 17,10 M4,15 V20 H20 V15",
                "export|M12,16 V4 M7,9 L12,4 17,9 M4,15 V20 H20 V15","arrow|M4,12 H20 M14,6 L20,12 14,18",
                "chev|M9,5 L16,12 9,19","play|M7,4 L20,12 7,20 Z","pause|M8,5 V19 M16,5 V19",
                "sun|M12,1.5 V4 M12,20 V22.5 M1.5,12 H4 M20,12 H22.5 M4.5,4.5 L6.3,6.3 M17.7,17.7 L19.5,19.5 M4.5,19.5 L6.3,17.7 M17.7,6.3 L19.5,4.5 M17,12 A5,5 0 1 1 7,12 A5,5 0 1 1 17,12",
                "moon|M20.7,14.2 A8.8,8.8 0 0 1 9.8,3.3 A9.1,9.1 0 1 0 20.7,14.2 Z","system|M3,4 H21 V17 H3 Z M12,17 V21 M7,21 H17",
                "edit|M4,20 L9,19 20,8 16,4 5,15 Z M13,7 L17,11","chip|M6,6 H18 V18 H6 Z M9,2.5 V6 M15,2.5 V6 M9,18 V21.5 M15,18 V21.5 M2.5,9 H6 M2.5,15 H6 M18,9 H21.5 M18,15 H21.5 M10,10 H14 V14 H10 Z",
                "memory|M2.5,6 H21.5 V17 H2.5 Z M6,9 V13 M10,9 V13 M14,9 V13 M18,9 V13 M6,17 V20 M10,17 V20 M14,17 V20 M18,17 V20",
                "network|M7,20 V4 M3,8 L7,4 11,8 M17,4 V20 M13,16 L17,20 21,16",
                "pulse|M2,13 H7 L10,5 14,19 17,11 H22",
                "pin|M3,4 H21 V20 H3 Z M12,10 H17 V16 H12 Z",
                "expand|M4,10 V4 H10 M14,4 H20 V10 M20,14 V20 H14 M10,20 H4 V14",
                "check|M4,12 L10,18 20,6",
                "copy|M8,8 H21 V21 H8 Z M15,5 V3 H3 V15 H5",
                "filter|M3,5 H21 L14,13 V19 L10,21 V13 Z",
                "close|M6,6 L18,18 M18,6 L6,18",
                "search|M17,17 L22,22 M18,10.5 A7.5,7.5 0 1 1 3,10.5 A7.5,7.5 0 1 1 18,10.5",
                "temperature|M10,14 V5 A3,3 0 1 1 16,5 V14 A5,5 0 1 1 10,14 M13,10 V18",
                "bolt|M13,2 L4,14 H11 L10,22 20,9 H13 Z",
                "refresh|M20,10 A8,8 0 1 0 20,15 M20,3 V10 H13"
            };
            foreach (string pair in shapes)
            { var p = pair.Split('|'); var g = Geometry.Parse(p[1]); g.Freeze(); symbols[p[0]] = g; }
        }
        public static SolidColorBrush Paint(string color)
        {
            if (!paints.TryGetValue(color, out var b))
            { b = (SolidColorBrush)new BrushConverter().ConvertFromString(color); b.Freeze(); paints[color] = b; }
            return b;
        }
        public static SolidColorBrush Brush(string key) => key.StartsWith("#") ? Paint(key) : (SolidColorBrush)Application.Current.Resources[key];
        public static void Color(FrameworkElement e, DependencyProperty p, string key)
        {
            if (key.StartsWith("#"))
                e.SetValue(p, Paint(key));
            else
                e.SetResourceReference(p, key);
        }
        public static void Theme(string value)
        {
            Dark = value == "dark" || (value != "light" && Convert.ToInt32(Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) ?? 1) == 0);
            void Set(string key, string light, string dark) => Application.Current.Resources[key] = Paint(Dark ? dark : light);
            Set("Canvas",     "#F6F8FC", "#12151D");
            Set("Sidebar",    "#EEF2F8", "#181C26");
            Set("Surface",    "#FFFFFF", "#1B202B");
            Set("Ink",        "#1C2941", "#F2F4FA");
            Set("Sub",        "#455675", "#C2CBDB");
            Set("Muted",      "#586986", "#99A7BF");
            Set("Line",       "#D9E1EE", "#303849");
            Set("Soft",       "#EFF3F8", "#252C3A");
            Set("Selected",   "#DDE5FD", "#293553");
            Set("Accent",     "#374FAE", "#ABBDFF");
            Set("OnAccent",   "#FFFFFF", "#192447");
            Set("Hover",      "#6682BF", "#ADC0F8");
            Set("Network",    "#216E84", "#7BCDE0");
            Set("Memory",     "#975420", "#F0B981");
            Set("Danger",     "#A2474C", "#EDACA5");
            Set("AlertFill",  "#F9EDEE", "#453333");
            Set("Online",     "#237151", "#81CBA8");
            Set("HeroSurface","#F1F5FF", "#1D2536");
            Set("HeroInk",    "#1B2A48", "#F5F7FF");
            Set("HeroSub",    "#475A79", "#BFCCE2");
            Set("HeroLine",   "#D4DEEF", "#354159");
            Set("HeroGrid",   "#B9C9E3", "#43506B");
            Set("HeroCompute","#405DCB", "#9FB6FF");
            Set("HeroMemory", "#A15620", "#F0B981");
        }
        public static TextBlock Text(string value, double size = 14, string color = "Ink", bool bold = false)
        {
            var t = new TextBlock
            {
                Text = value,
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Color(t, TextBlock.ForegroundProperty, color);
            Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
            return t;
        }
        public static TextBlock Caption(string key, double size = 14, string color = "Ink", bool bold = false)
        {
            var text = Text("", size, color, bold);
            Locale.Bind(text, TextBlock.TextProperty, key);
            return text;
        }
        public static StackPanel Row(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var c in items)
                p.Children.Add(c);
            return p;
        }
        public static T Gap<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
        { e.Margin = new Thickness(l, t, r, b); return e; }
        public static Border Box(UIElement child, string bg, double radius = 10, double pad = 0, string border = null)
        {
            var b = new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(pad) };
            Color(b, Border.BackgroundProperty, bg);
            if (border != null)
            { Color(b, Border.BorderBrushProperty, border); b.BorderThickness = new Thickness(1); }
            return b;
        }
        public static FrameworkElement Icon(string name, double size = 18, string color = "Sub")
        {
            bool logo = name == "logo";
            var path = new Path
            {
                Data = logo ? Logo : symbols[name],
                StrokeThickness = 1.65,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            Color(path, logo ? Shape.FillProperty : Shape.StrokeProperty, color);
            var canvas = new Canvas { Width = logo ? 48 : 24, Height = logo ? 48 : 24 };
            canvas.Children.Add(path);
            return new Viewbox { Child = canvas, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        }
        public static void SetButtonContent(Button button, string key, string glyph, string fg = "Ink", bool iconOnly = false)
        {
            var row = Row();
            if (glyph != null)
                row.Children.Add(Icon(glyph, 16, fg));
            if (key != "" && !iconOnly)
                row.Children.Add(Caption(key, 13, fg, true).Gap(glyph == null ? 0 : 7));
            button.Content = row;
            if (key != "") Locale.Bind(button, AutomationProperties.NameProperty, key);
            if (iconOnly) Locale.Bind(button, FrameworkElement.ToolTipProperty, key);
            else button.ClearValue(FrameworkElement.ToolTipProperty);
        }
        public static Button Button(string label, Action action, string glyph = null, string bg = null, string fg = "Ink", bool border = false)
        {
            var b = new Button { MinHeight = 31 };
            if (label.Length > 0 || glyph != null) SetButtonContent(b, label, glyph, fg);
            if (bg != null)
                Color(b, Control.BackgroundProperty, bg);
            if (border)
            { Color(b, Control.BorderBrushProperty, "Line"); b.BorderThickness = new Thickness(1); }
            if (action != null)
                b.Click += (_, __) => action();
            return b;
        }
        public static void Tip(FrameworkElement e, string tip)
        {
            if (Equals(e.ToolTip, tip)) return;
            e.ToolTip = tip;
            AutomationProperties.SetName(e, tip);
        }
        public static Grid Pair(UIElement left, UIElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Add(g, left);
            Add(g, right, 1);
            return g;
        }
        public static void Add(Grid g, UIElement e, int col = 0, int row = 0)
        { Grid.SetColumn(e, col); Grid.SetRow(e, row); g.Children.Add(e); }
        public static void Appear(FrameworkElement element)
        {
            if (SystemParameters.ClientAreaAnimation)
                element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.32, 1, TimeSpan.FromMilliseconds(190)) { FillBehavior = FillBehavior.Stop });
        }
    }

    // Vector signal contours for the first-run cover, drawn at the window's actual DPI.
    sealed class Contours : FrameworkElement
    {
        static readonly DependencyProperty StrokeProperty = Shape.StrokeProperty.AddOwner(typeof(Contours),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Contours() { SetResourceReference(StrokeProperty, "HeroCompute"); }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 20)
                return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            for (int k = 0; k < 31; k++)
            {
                double a = k / 30.0;
                var line = new StreamGeometry();
                using (var g = line.Open())
                {
                    for (int i = 0; i <= 90; i++)
                    {
                        double x = i / 90.0, peak = .37 + .23 * a;
                        double y = .74 + .53 * a - (.47 + .2 * a) * Math.Exp(-Math.Pow((x - peak) / (.19 + .16 * a), 2))
                          - .36 * Math.Exp(-Math.Pow((x - 1.09) / .32, 2)) + .085 * Math.Sin(6 * x + 2.2 * a);
                        Point p = new Point(w * x, h * y);
                        if (i == 0)
                            g.BeginFigure(p, false, false);
                        else
                            g.LineTo(p, true, false);
                    }
                }
                dc.PushOpacity((Ui.Dark ? .26 : .11) + .22 * (1 - a));
                dc.DrawGeometry(null, new Pen((Brush)GetValue(StrokeProperty), k % 5 == 0 ? 1.45 : .85), line);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    struct Reading
    {
        public double Time, Value;
        public Reading(double time, double value) { Time = time; Value = value; }
    }

    sealed class Gauge : FrameworkElement
    {
        double? value;
        public double? Value
        {
            set { if (this.value != value) { this.value = value; InvalidateVisual(); } }
        }
        protected override void OnRender(DrawingContext dc)
        {
            const double start = .75 * Math.PI, length = 1.5 * Math.PI;
            double r = ActualWidth / 2;
            Point At(double angle) => new Point(r + (r - 5) * Math.Cos(angle), r + (r - 5) * Math.Sin(angle));
            void Arc(double fraction, string tint)
            {
                if (fraction <= 0) return;
                double sweep = length * Math.Min(1, fraction);
                var path = new StreamGeometry();
                using (var ctx = path.Open())
                {
                    ctx.BeginFigure(At(start), false, false);
                    ctx.ArcTo(At(start + sweep), new Size(r - 5, r - 5), 0, sweep > Math.PI, SweepDirection.Clockwise, true, false);
                }
                var pen = new Pen(Ui.Brush(tint), 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawGeometry(null, pen, path);
            }
            Arc(1, "HeroLine");
            Arc(value.GetValueOrDefault() / 100, "HeroCompute");
        }
    }

    sealed class Trend : FrameworkElement
    {
        IReadOnlyList<Reading> primary, secondary;
        public string Tint = "Accent", Other = "Muted";
        public bool Hero, Mini;
        public double? CursorTime;
        public double End { get; private set; }
        double limit, maxGap;
        TranslateTransform slide;

        public void Update(History data, IReadOnlyList<Reading> values, IReadOnlyList<Reading> other = null, double scale = 100)
        {
            double step = data.End - End;
            if (primary != values) slide = null;
            else if (Hero && !CursorTime.HasValue && step > 0 && step <= 3.5 && IsVisible &&
                ActualWidth > 7 && SystemParameters.ClientAreaAnimation && Window.GetWindow(this)?.IsActive == true)
            {
                double offset = (ActualWidth - 7) * step / 60;
                if (slide == null) slide = new TranslateTransform();
                slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(135))
                { FillBehavior = FillBehavior.Stop, DecelerationRatio = .6 });
            }
            primary = values;
            secondary = other;
            limit = scale;
            maxGap = Math.Max(3.5, data.Latest.interval * 2.5);
            End = data.End;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 8 || h < 10) return;
            var bounds = new Rect(0, 0, w, h);
            dc.PushClip(new RectangleGeometry(bounds));
            if (!Mini) dc.DrawRectangle(Brushes.Transparent, null, bounds);
            double top = Mini ? 2 : 5, bottom = h - top;
            double X(double time) => w - 4 - (End - time) * (w - 7) / 60;
            if (Hero)
            {
                var grid = new Pen(Ui.Brush("HeroGrid"), .85) { DashStyle = DashStyles.Dot };
                for (int i = 0; i < 3; i++)
                {
                    double y = top + (bottom - top) * i / 2;
                    dc.DrawLine(grid, new Point(3, y), new Point(w - 4, y));
                }
            }
            if (CursorTime.HasValue)
            {
                double x = X(CursorTime.Value);
                dc.DrawLine(new Pen(Ui.Brush("Muted"), 1), new Point(x, 0), new Point(x, h));
            }
            else if (slide != null) dc.PushTransform(slide);
            Draw(primary, Tint, true);
            Draw(secondary, Other, false);
            if (!CursorTime.HasValue && slide != null) dc.Pop();
            dc.Pop();

            void Draw(IReadOnlyList<Reading> readings, string key, bool primary)
            {
                if (readings == null || readings.Count == 0) return;
                var ink = Ui.Brush(key);
                var pen = new Pen(ink, Mini ? 1.35 : primary ? 2 : 1.45) { LineJoin = PenLineJoin.Round };
                if (Hero && !primary) pen.DashStyle = DashStyles.Dash;
                var path = new StreamGeometry();
                Point? last = null, mark = null;
                double previous = 0;
                using (var ctx = path.Open())
                {
                    for (int i = 0; i < readings.Count; i++)
                    {
                        var r = readings[i];
                        if (r.Time < End - 60 || r.Time > End + .05) continue;
                        if (double.IsNaN(r.Value) || r.Time - previous > maxGap)
                        {
                            if (last.HasValue) ctx.LineTo(new Point(last.Value.X, bottom), false, false);
                            last = null;
                            if (double.IsNaN(r.Value)) continue;
                        }
                        var point = new Point(X(r.Time), bottom - (bottom - top) * Math.Max(0, Math.Min(1, r.Value / limit)));
                        if (!last.HasValue) ctx.BeginFigure(new Point(point.X, bottom), primary, false);
                        ctx.LineTo(point, last.HasValue, false);
                        if (r.Time == CursorTime) mark = point;
                        previous = r.Time;
                        last = point;
                    }
                    if (last.HasValue) ctx.LineTo(new Point(last.Value.X, bottom), false, false);
                }
                Brush fill = null;
                if (primary)
                {
                    var c = ink.Color;
                    fill = new LinearGradientBrush(Color.FromArgb((byte)(Hero ? 67 : 40), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B), 90);
                }
                path.Freeze();
                pen.Freeze();
                fill?.Freeze();
                dc.DrawGeometry(fill, pen, path);
                if (mark.HasValue) dc.DrawEllipse(ink, new Pen(Ui.Brush("Surface"), 1.5), mark.Value, 4, 4);
                else if (!Mini && last.HasValue) dc.DrawEllipse(ink, null, last.Value, primary ? 2.6 : 1.85, primary ? 2.6 : 1.85);
            }
        }
    }

}
