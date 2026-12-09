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
        var bg=C(a.Background??p.Panel);bg.A=(byte)(255*a.Opacity/100);
        Background=new SolidColorBrush(bg);
        var accent=new SolidColorBrush(C(a.Accent??p.Accent));
        BorderBrush=a.Glow?accent:new SolidColorBrush(C(p.Stroke));BorderThickness=new Thickness(1);CornerRadius=new CornerRadius(a.CornerRadius);
        Padding=new Thickness(11);ClipToBounds=true;
        if(a.Glow)Effect=new DropShadowEffect{Color=C(a.Accent??p.Accent),BlurRadius=12,ShadowDepth=0,Opacity=.35};
        var stack=new StackPanel();
        TextBlock Text(double font,Brush color,bool bold=false)=>new(){FontSize=font*a.TextScale/100,Foreground=color,FontFamily=new FontFamily(a.FontFamily??"Segoe UI"),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
        _title=Text(12,Brushes.White);_title.Visibility=a.ShowTitle?Visibility.Visible:Visibility.Collapsed;stack.Children.Add(_title);
        _value=Text(instance.Size.Columns==1?21:25,accent,true);_value.Margin=new Thickness(0,5,0,2);stack.Children.Add(_value);
        _detail=Text(11,Brushes.White);_detail.TextWrapping=TextWrapping.Wrap;stack.Children.Add(_detail);
        _progress=new ProgressBar{Minimum=0,Maximum=1,Height=5,Margin=new Thickness(0,5,0,0),Foreground=accent,Visibility=Visibility.Collapsed};stack.Children.Add(_progress);
        _extra=Text(10,Brushes.White);_extra.TextWrapping=TextWrapping.Wrap;_extra.MaxHeight=instance.Size.Rows>1?96:25;stack.Children.Add(_extra);
        var buttons=new WrapPanel{Margin=new Thickness(0,4,0,0)};
        Button Add(string text,string action)
        {
            var b=new Button{Content=text,Padding=new Thickness(7,3,7,3),Margin=new Thickness(0,0,4,0),FontSize=10};
            b.SetResourceReference(FrameworkElement.StyleProperty,"FlatButton");
            b.Click+=async (_,_)=>{try{await command(instance.Kind,action);}catch(Exception ex){MessageBox.Show(ex.Message);}};
            buttons.Children.Add(b);return b;
        }
        if(a.ShowControls&&instance.Size.Columns>=2)
        {
            if(instance.Kind==WidgetKind.Collection){_start=Add(UiText.T("Start","Старт"),"start");_stop=Add(UiText.T("Stop","Стоп"),"stop");}
            Add(UiText.T("Open","Открыть"),"open");stack.Children.Add(buttons);
        }
        Child=stack;
    }
    internal void Update(WidgetReading reading)
    {
        _title.Text=_instance.Appearance.Title??reading.Title;
        _value.Text=reading.Value;_value.ToolTip=reading.Value;
        _detail.Text=reading.Detail;_detail.ToolTip=reading.Detail;
        _extra.Text=_instance.Size.Rows>1||_instance.Size.Columns>1?reading.Extra:"";_extra.ToolTip=reading.Extra;
        _progress.Visibility=reading.Progress.HasValue?Visibility.Visible:Visibility.Collapsed;_progress.Value=reading.Progress??0;
        if(_start!=null)_start.IsEnabled=!reading.Busy;
        if(_stop!=null)_stop.IsEnabled=reading.Busy;
    }
}
