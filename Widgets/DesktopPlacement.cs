using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Observer.ControlCenter.Widgets;

// The widget window keeps mouse capture. The guide is shown only for a real drag.
internal sealed class DesktopPlacement
{
    private readonly Window _window;
    private readonly WidgetCard _card;
    private readonly Func<WidgetInstance> _current;
    private readonly Func<IEnumerable<WidgetInstance>> _neighbors;
    private readonly Action<WidgetInstance> _save;
    private Point? _pressed;
    private Point _origin;
    private Matrix _fromPixels;
    private PlacementGuide? _guide;

    internal DesktopPlacement(Window window, WidgetCard card, Func<WidgetInstance> current,
        Func<IEnumerable<WidgetInstance>> neighbors, Action<WidgetInstance> save)
    {
        _window = window;
        _card = card;
        _current = current;
        _neighbors = neighbors;
        _save = save;
        card.MouseLeftButtonDown += Press;
        card.MouseMove += Move;
        card.MouseLeftButtonUp += Release;
        card.LostMouseCapture += (_, _) => End();
        window.Deactivated += (_, _) => End();
        window.Closed += (_, _) => End();
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _pressed.HasValue)
            {
                End();
                e.Handled = true;
            }
        };
    }

    private void Press(object sender, MouseButtonEventArgs e)
    {
        if (_current().Locked || e.ChangedButton != MouseButton.Left || _pressed.HasValue) return;
        for (var node = e.OriginalSource as DependencyObject; node is Visual && node != _card;
             node = VisualTreeHelper.GetParent(node))
            if (node is ButtonBase) return;
        var target = PresentationSource.FromVisual(_card)?.CompositionTarget;
        if (target == null || !_card.CaptureMouse()) return;
        _fromPixels = target.TransformFromDevice;
        _pressed = _card.PointToScreen(e.GetPosition(_card));
        _origin = new Point(_window.Left, _window.Top);
        _window.Activate();
        Keyboard.Focus(_card);
        e.Handled = true;
    }

    private Vector Offset(MouseEventArgs e) =>
        _fromPixels.Transform(_card.PointToScreen(e.GetPosition(_card)) - _pressed!.Value);

    private WidgetInstance? Preview(Vector offset)
    {
        var area = WidgetDesktop.Area;
        var current = _current();
        var columns = WidgetDesktop.Columns;
        var rows = WidgetDesktop.Rows;
        var size = current.Size;
        double x = Math.Clamp(current.Column + offset.X / WidgetDesktop.Cell, 0, Math.Max(0, columns - size.GridColumns));
        double y = Math.Clamp(current.Row + offset.Y / WidgetDesktop.Cell, 0, Math.Max(0, rows - size.GridRows));
        var destination = WidgetGrid.NearestFree(current, x, y, _neighbors(), columns, rows);
        _window.Left = area.Left + x * WidgetDesktop.Cell + WidgetDesktop.Gap / 2;
        _window.Top = area.Top + y * WidgetDesktop.Cell + WidgetDesktop.Gap / 2;
        _guide!.Mark(destination);
        return destination;
    }

    private void Move(object sender, MouseEventArgs e)
    {
        if (!_pressed.HasValue) return;
        if (e.LeftButton != MouseButtonState.Pressed) { End(); return; }
        var offset = Offset(e);
        if (_guide == null)
        {
            if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            _guide = new PlacementGuide();
            _guide.ShowBehind(_window);
        }
        Preview(offset);
        e.Handled = true;
    }

    private void Release(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed.HasValue) return;
        var destination = _guide == null ? null : Preview(Offset(e));
        End();
        if (destination != null && destination != _current()) _save(destination);
        e.Handled = true;
    }

    private void End()
    {
        if (!_pressed.HasValue) return;
        _pressed = null;
        if (_guide != null)
        {
            _guide.Close();
            _guide = null;
            _window.Left = _origin.X;
            _window.Top = _origin.Y;
        }
        if (_card.IsMouseCaptured) _card.ReleaseMouseCapture();
    }
}
