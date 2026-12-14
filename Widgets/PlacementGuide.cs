using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Observer.ControlCenter.Widgets;

internal sealed class PlacementGuide : Window
{
    private readonly GridDrawing _drawing = new();

    internal PlacementGuide()
    {
        var area = WidgetDesktop.Area;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        Topmost = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = area.Left;
        Top = area.Top;
        Width = area.Width;
        Height = area.Height;
        Content = _drawing;
        SourceInitialized += (_, _) =>
        {
            const int extendedStyle = -20, transparent = 0x20, noActivate = 0x08000000;
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, extendedStyle, GetWindowLong(hwnd, extendedStyle) | transparent | noActivate);
        };
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll", SetLastError=true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    internal void ShowBehind(Window card)
    {
        Show();
        const uint keepSize = 0x0001, keepPosition = 0x0002, noActivate = 0x0010;
        SetWindowPos(new WindowInteropHelper(this).Handle, new WindowInteropHelper(card).Handle,
            0, 0, 0, 0, keepSize | keepPosition | noActivate);
    }

    internal void Mark(WidgetInstance? target) => _drawing.Mark(target);

    private sealed class GridDrawing : FrameworkElement
    {
        private readonly Pen _edge = new(new SolidColorBrush(Color.FromArgb(48, 210, 222, 236)), 1);
        private readonly Brush _fill = new SolidColorBrush(Color.FromArgb(12, 120, 136, 160));
        private readonly Pen _selected = new(Brushes.LightSkyBlue, 2);
        private readonly Brush _highlight = new SolidColorBrush(Color.FromArgb(52, 112, 192, 255));
        private WidgetInstance? _target;

        internal void Mark(WidgetInstance? target)
        {
            if (_target == target) return;
            _target = target;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            const double cell = WidgetDesktop.Cell, gap = WidgetDesktop.Gap;
            for (int row = 0; row < WidgetDesktop.Rows; row++)
                for (int col = 0; col < WidgetDesktop.Columns; col++)
                    dc.DrawRoundedRectangle(_fill, _edge,
                        new Rect(col * cell + gap/2, row * cell + gap/2, cell-gap, cell-gap), 10, 10);
            if (_target is { } w)
                dc.DrawRoundedRectangle(_highlight, _selected, new Rect(w.Column * cell + gap/2,
                    w.Row * cell + gap/2, w.Size.Columns * cell-gap, w.Size.Rows * cell-gap), 10, 10);
        }
    }
}
