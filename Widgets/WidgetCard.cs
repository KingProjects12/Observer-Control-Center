using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Observer.ControlCenter.Services;
namespace Observer.ControlCenter.Widgets;

internal sealed record WidgetReading(string Title,string Value,string Detail,string Extra,double? Progress,bool Busy);
internal sealed class WidgetCard : Border
{
    private readonly TextBlock _title,_value,_detail,_extra;
    private readonly ProgressBar _progress;
    private readonly Button? _start,_stop;
    private readonly WidgetInstance _instance;
    internal WidgetCard(WidgetInstance instance,Func<WidgetKind,string,Task> command)
    {
        _instance=instance;var a=instance.Appearance.Normalize();
        var p=a.ThemeId==null?AppearanceTheme.Current:ThemeCatalog.Get(a.ThemeId);
        static Color C(string hex)=>(Color)ColorConverter.ConvertFromString(hex)!;
        bool routers = instance.Kind == WidgetKind.Routers;
        bool signal = a.ThemeId == null;
        var bg=C(a.Background??(signal ? WidgetStyle.Surface : p.Panel));bg.A=(byte)(255*a.Opacity/100);
        Background=new SolidColorBrush(bg);
        var accent=new SolidColorBrush(C(a.Accent??(signal ? WidgetStyle.Accent : p.Accent)));
        BorderBrush=a.Glow?accent:new SolidColorBrush(C(signal ? WidgetStyle.Outline : p.Stroke));BorderThickness=new Thickness(1);CornerRadius=new CornerRadius(a.CornerRadius);
        Padding=routers ? new Thickness(15,12,15,10) : new Thickness(11);ClipToBounds=true;
        if(a.Glow)Effect=new DropShadowEffect{Color=C(a.Accent??p.Accent),BlurRadius=12,ShadowDepth=0,Opacity=.35};
        var stack=new StackPanel();
        TextBlock Text(double font,Brush color,bool bold=false)=>new(){FontSize=font*a.TextScale/100,Foreground=color,FontFamily=new FontFamily(a.FontFamily??WidgetStyle.Font),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
        _title=Text(12,Brushes.White);_title.Visibility=a.ShowTitle?Visibility.Visible:Visibility.Collapsed;if (routers)
        {
            var header = new StackPanel { Orientation=Orientation.Horizontal, Visibility=_title.Visibility };
            var glyph = new System.Windows.Shapes.Path {
                Data=Geometry.Parse("M2,12 L18,12 18,17 2,17 Z M5,12 L5,5 M15,12 L15,3 M5,14.5 L8,14.5"),
                Stroke=accent, StrokeThickness=1.6, StrokeLineJoin=PenLineJoin.Round, Stretch=Stretch.Uniform,
                Width=17, Height=17, VerticalAlignment=VerticalAlignment.Center
            };
            header.Children.Add(glyph);
            _title.Margin=new Thickness(7,0,0,0); _title.FontWeight=FontWeights.SemiBold;
            header.Children.Add(_title); stack.Children.Add(header);
        }
        else stack.Children.Add(_title);
        _value=Text(routers ? (instance.Size.Columns==1?22:28) : (instance.Size.Columns==1?21:25),signal ? Brushes.White : accent,true);_value.Margin=new Thickness(0,routers ? 7 : 5,0,2);stack.Children.Add(_value);
        _detail=Text(routers ? 12 : 11,signal ? new SolidColorBrush(C(WidgetStyle.Secondary)) : Brushes.White);_detail.TextWrapping=TextWrapping.Wrap;stack.Children.Add(_detail);
        _progress=new ProgressBar{Minimum=0,Maximum=1,Height=5,Margin=new Thickness(0,5,0,0),Foreground=accent,Visibility=Visibility.Collapsed};stack.Children.Add(_progress);
        _extra=Text(10,Brushes.White);_extra.TextWrapping=TextWrapping.Wrap;_extra.MaxHeight=instance.Size.Rows>1?96:25;stack.Children.Add(_extra);
        var buttons=new WrapPanel{Margin=new Thickness(0,4,0,0)};
        Button Add(string text,string action)
        {
            var b=new Button{Content=text,Padding=new Thickness(7,3,7,3),Margin=new Thickness(0,0,4,0),FontSize=10};
            b.SetResourceReference(FrameworkElement.StyleProperty,"FlatButton");
            if (signal)
            {
                b.Foreground = accent; b.Background = new SolidColorBrush(C(WidgetStyle.Action));
                b.BorderThickness = new Thickness(0); b.Padding=new Thickness(10,3,10,3);
            }
            b.Click+=async (_,_)=>{try{await command(instance.Kind,action);}catch(Exception ex){MessageBox.Show(ex.Message);}};
            buttons.Children.Add(b);return b;
        }
        if(a.ShowControls&&instance.Size.Columns>=2)
        {
            if(instance.Kind==WidgetKind.Collection){_start=Add(UiText.T("Start","Старт"),"start");_stop=Add(UiText.T("Stop","Стоп"),"stop");}
            Add(routers ? UiText.T("Open routers  ›","К роутерам  ›") : UiText.T("Open","Открыть"),"open");stack.Children.Add(buttons);
        }
        Child=stack;
    }
    internal void Update(WidgetReading reading)
    {
        _title.Text=_instance.Appearance.Title??reading.Title;
        _value.Text=reading.Value;_value.ToolTip=reading.Value;
        _detail.Text=reading.Detail;_detail.ToolTip=reading.Detail;
        _extra.Text=_instance.Size.Rows>1||_instance.Size.Columns>1?reading.Extra:"";_extra.ToolTip=reading.Extra;
        _extra.Visibility=string.IsNullOrEmpty(_extra.Text) ? Visibility.Collapsed : Visibility.Visible;
        _progress.IsIndeterminate = reading.Busy && _instance.Kind == WidgetKind.Collection && !reading.Progress.HasValue;
        _progress.Visibility=reading.Progress.HasValue||_progress.IsIndeterminate?Visibility.Visible:Visibility.Collapsed;_progress.Value=reading.Progress??0;
        if(_start!=null)_start.IsEnabled=!reading.Busy;
        if(_stop!=null)_stop.IsEnabled=reading.Busy;
    }
}
