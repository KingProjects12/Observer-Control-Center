using System.Windows;
using System.Windows.Controls;
using Observer.ControlCenter.Services;
namespace Observer.ControlCenter.Widgets;

internal sealed class WidgetOptionsWindow : Window
{
    internal WidgetInstance Result{get;private set;}
    internal WidgetOptionsWindow(WidgetInstance widget,WidgetReading reading)
    {
        Result=widget;Title=UiText.T("Widget settings","Настройки виджета");Width=470;Height=690;MinWidth=390;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;DarkTitleBar.Apply(this);
        SetResourceReference(BackgroundProperty,"WindowBg");SetResourceReference(ForegroundProperty,"TextMain");
        var root=new DockPanel{Margin=new Thickness(15)};var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var options=new StackPanel();root.Children.Add(new ScrollViewer{Content=options,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var preview=new ContentControl{Height=155,Margin=new Thickness(0,0,0,12)};options.Children.Add(preview);
        void Render(){var card=new WidgetCard(Result,(_,_)=>Task.CompletedTask);card.Update(reading);card.IsHitTestVisible=false;preview.Content=card;}
        void Change(WidgetAppearance a){Result=Result with{Appearance=a.Normalize()};Render();}
        void Label(string en,string ru)=>options.Children.Add(new TextBlock{Text=UiText.T(en,ru),Margin=new Thickness(0,9,0,3)});
        var a=widget.Appearance;
        Label("Title","Название");var title=new TextBox{Text=a.Title??"",MaxLength=80};options.Children.Add(title);title.TextChanged+=(_,_)=>Change(Result.Appearance with{Title=title.Text});
        Label("Theme","Тема");var ids=new[]{""}.Concat(ThemeCatalog.All.Select(p=>p.Id)).ToArray();var theme=new ComboBox{ItemsSource=new[]{UiText.T("Inherit main theme","Как в главном окне")}.Concat(ThemeCatalog.All.Select(p=>p.Name)).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(ids,a.ThemeId??""))};options.Children.Add(theme);theme.SelectionChanged+=(_,_)=>Change(Result.Appearance with{ThemeId=ids[Math.Max(0,theme.SelectedIndex)]});
        void ColorField(string en,string ru,string? current,bool accent)
        {
            Label(en,ru);var field=new TextBox{Text=current??"",MaxLength=7,ToolTip="#RRGGBB"};options.Children.Add(field);
            field.TextChanged+=(_,_)=>{string x=field.Text;if(x.Length==0||(x.Length==7&&x[0]=='#'&&x.Skip(1).All(Uri.IsHexDigit)))Change(accent?Result.Appearance with{Accent=x}:Result.Appearance with{Background=x});};
        }
        ColorField("Accent · #RRGGBB","Акцент · #RRGGBB",a.Accent,true);ColorField("Background · #RRGGBB","Фон · #RRGGBB",a.Background,false);
        Label("Font family","Шрифт");var font=new ComboBox{ItemsSource=new[]{"Segoe UI","Arial","Consolas","Calibri"},SelectedItem=a.FontFamily??"Segoe UI"};options.Children.Add(font);font.SelectionChanged+=(_,_)=>Change(Result.Appearance with{FontFamily=font.SelectedItem as string});
        void Slide(string en,string ru,int min,int max,int value,Func<WidgetAppearance,int,WidgetAppearance> apply)
        {Label(en,ru);var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,AutoToolTipPlacement=System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft};options.Children.Add(slider);slider.ValueChanged+=(_,_)=>Change(apply(Result.Appearance,(int)slider.Value));}
        Slide("Opacity","Прозрачность",15,100,a.Opacity,(x,v)=>x with{Opacity=v});
        Slide("Corner radius","Скругление",0,36,a.CornerRadius,(x,v)=>x with{CornerRadius=v});
        Slide("Text size %","Размер текста %",75,125,a.TextScale,(x,v)=>x with{TextScale=v});
        void Toggle(string en,string ru,bool value,Func<WidgetAppearance,bool,WidgetAppearance> apply)
        {var cb=new CheckBox{Content=UiText.T(en,ru),IsChecked=value,Margin=new Thickness(0,7,0,0)};options.Children.Add(cb);cb.Checked+=(_,_)=>Change(apply(Result.Appearance,true));cb.Unchecked+=(_,_)=>Change(apply(Result.Appearance,false));}
        Toggle("Show title","Показывать название",a.ShowTitle,(x,v)=>x with{ShowTitle=v});Toggle("Show controls","Показывать кнопки",a.ShowControls,(x,v)=>x with{ShowControls=v});
        Toggle("Glow","Свечение",a.Glow,(x,v)=>x with{Glow=v});Toggle("Animations","Анимации",a.Animations,(x,v)=>x with{Animations=v});
        void AddButton(string text,Action act){var b=new Button{Content=text,Margin=new Thickness(4),Padding=new Thickness(10,5,10,5)};b.SetResourceReference(FrameworkElement.StyleProperty,"FlatButton");b.Click+=(_,_)=>act();footer.Children.Add(b);}
        AddButton(UiText.T("Cancel","Отмена"),()=>DialogResult=false);AddButton(UiText.T("Reset","Сбросить"),()=>{Result=widget with{Appearance=new()};DialogResult=true;});AddButton(UiText.T("Apply","Применить"),()=>DialogResult=true);
        Content=root;Render();
    }
}
