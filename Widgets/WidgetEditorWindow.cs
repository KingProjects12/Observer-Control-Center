using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Observer.ControlCenter.Services;
namespace Observer.ControlCenter.Widgets;

internal sealed class WidgetEditorWindow : Window
{
    private readonly Func<WidgetKind,WidgetReading> _read;
    private readonly Canvas _canvas=new();
    private readonly TextBlock _hint=new(){TextWrapping=TextWrapping.Wrap};
    private readonly ComboBox _size=new();
    private readonly int _cols=WidgetDesktop.Columns,_rows=WidgetDesktop.Rows;
    private const double Cell=WidgetDesktop.Cell, Gap=WidgetDesktop.Gap;
    private static readonly WidgetSize[] Sizes={new(1,1),new(2,1),new(1,2),new(2,2),new(3,2),new(2,3)};
    internal WidgetLayout Result{get;}
    internal WidgetEditorWindow(WidgetLayout layout,Func<WidgetKind,WidgetReading> read)
    {
        _read=read;Result=layout with{Widgets=layout.Widgets.ToList(),Panels=new(layout.Panels),IslandItems=new(layout.IslandItems)};
        Title=UiText.T("Observer · Desktop widgets","Observer · Виджеты рабочего стола");Width=1180;Height=740;MinWidth=740;MinHeight=500;WindowStartupLocation=WindowStartupLocation.CenterScreen;DarkTitleBar.Apply(this);
        SetResourceReference(BackgroundProperty,"WindowBg");SetResourceReference(ForegroundProperty,"TextMain");
        var root=new DockPanel{Margin=new Thickness(16)};
        var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        Button MakeButton(string t,Action act){var b=new Button{Content=t,Padding=new Thickness(12,6,12,6),Margin=new Thickness(3)};b.SetResourceReference(FrameworkElement.StyleProperty,"FlatButton");b.Click+=(_,_)=>act();return b;}
        footer.Children.Add(MakeButton(UiText.T("Clear widgets","Очистить виджеты"),()=>{Result.Widgets.Clear();Render();}));
        footer.Children.Add(MakeButton(UiText.T("Cancel","Отмена"),()=>DialogResult=false));
        footer.Children.Add(MakeButton(UiText.T("Done","Готово"),()=>DialogResult=true));
        var heading=new StackPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        heading.Children.Add(new TextBlock{Text=UiText.T("Arrange your workspace","Настройте рабочее пространство"),FontSize=24,FontWeight=FontWeights.SemiBold});
        _hint.Text=UiText.T("Choose a widget, drag its top bar, right-click for size and settings.","Выберите виджет, перетащите за верхнюю полоску; правой кнопкой откройте размер и настройки.");heading.Children.Add(_hint);
        var side=new StackPanel{Width=280,Margin=new Thickness(14,0,0,0)};
        var scroll=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};DockPanel.SetDock(scroll,Dock.Right);root.Children.Add(scroll);
        side.Children.Add(new TextBlock{Text=UiText.T("Widget gallery","Галерея виджетов"),FontSize=17,FontWeight=FontWeights.SemiBold});
        _size.ItemsSource=Sizes.Select(v=>$"{v.Columns} × {v.Rows}").ToArray();_size.SelectedIndex=1;side.Children.Add(_size);
        foreach(var kind in Enum.GetValues<WidgetKind>())
        {
            var k=kind;
            var preview=new WidgetCard(new WidgetInstance{Kind=k,Size=new(2,1),MonitorId="primary",Appearance=new(){ShowControls=false}},(_,_)=>Task.CompletedTask);
            preview.Update(_read(k));preview.Height=112;preview.IsHitTestVisible=false;
            side.Children.Add(preview);side.Children.Add(MakeButton("+ "+WidgetDesktop.Title(k),()=>Add(k)));
        }
        side.Children.Add(new TextBlock{Text=UiText.T("Main window panels","Панели главного окна"),FontSize=16,Margin=new Thickness(0,14,0,5)});
        foreach(var kind in new[]{WidgetKind.Routers,WidgetKind.Connections,WidgetKind.Tcp,WidgetKind.Issues,WidgetKind.Log,WidgetKind.Collection})
        {
            var k=kind;side.Children.Add(new TextBlock{Text=WidgetDesktop.Title(k)});
            var names=new[]{UiText.T("Main window","Главное окно"),UiText.T("Widget only","Только виджет"),UiText.T("Both","Везде"),UiText.T("Hidden","Скрыть")};
            var box=new ComboBox{ItemsSource=k==WidgetKind.Collection?names.Take(3).ToArray():names,SelectedIndex=Math.Clamp((int)Result.Panels.GetValueOrDefault(k,PanelPlacement.Main),0,k==WidgetKind.Collection?2:3)};
            box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0)Result.Panels[k]=(PanelPlacement)box.SelectedIndex;};side.Children.Add(box);
        }
        side.Children.Add(new TextBlock{Text="Dynamic Island",FontSize=16,Margin=new Thickness(0,14,0,5)});
        foreach(var kind in new[]{WidgetKind.Collection,WidgetKind.Connections,WidgetKind.Updates})
        {
            var k=kind;var check=new CheckBox{Content=WidgetDesktop.Title(k),IsChecked=Result.IslandItems.GetValueOrDefault(k,true),Margin=new Thickness(0,4,0,4)};
            check.Checked+=(_,_)=>Result.IslandItems[k]=true;check.Unchecked+=(_,_)=>Result.IslandItems[k]=false;side.Children.Add(check);
        }
        _canvas.Width=_cols*Cell;_canvas.Height=_rows*Cell;_canvas.Background=new SolidColorBrush(Color.FromRgb(14,19,27));_canvas.ClipToBounds=true;
        root.Children.Add(new Viewbox{Child=_canvas,Stretch=Stretch.Uniform});Content=root;Render();
    }
    private void Add(WidgetKind kind)
    {
        var size=Sizes[Math.Max(0,_size.SelectedIndex)];
        for(int r=0;r<_rows;r++)for(int c=0;c<_cols;c++)
        {
            var w=new WidgetInstance{Kind=kind,MonitorId="primary",Column=c,Row=r,Size=size};
            if(WidgetGrid.CanPlace(w,Result.Widgets,_cols,_rows)){Result.Widgets.Add(w);Render();return;}
        }
        _hint.Text=UiText.T("No free cells for this size.","Нет свободного места для такого размера.");
    }
    private void Replace(WidgetInstance w){int i=Result.Widgets.FindIndex(x=>x.Id==w.Id);if(i>=0){Result.Widgets[i]=w;Render();}}
    private void Render()
    {
        _canvas.Children.Clear();
        for(int r=0;r<_rows;r++)for(int c=0;c<_cols;c++)
        {
            var cell=new Border{Width=Cell-Gap,Height=Cell-Gap,CornerRadius=new CornerRadius(14),Background=new SolidColorBrush(Color.FromArgb(36,140,165,190)),BorderBrush=new SolidColorBrush(Color.FromArgb(60,140,165,190)),BorderThickness=new Thickness(1)};
            Canvas.SetLeft(cell,c*Cell+Gap/2);Canvas.SetTop(cell,r*Cell+Gap/2);_canvas.Children.Add(cell);
        }
        foreach(var w in Result.Widgets.Where(w=>w.MonitorId=="primary"&&WidgetGrid.CanPlace(w,Result.Widgets,_cols,_rows)).ToArray())
        {
            var card=new WidgetCard(w,(_,_)=>Task.CompletedTask);card.Update(_read(w.Kind));card.IsHitTestVisible=false;
            var frame=new Grid{Width=w.Size.Columns*Cell-Gap,Height=w.Size.Rows*Cell-Gap,Background=Brushes.Transparent};frame.Children.Add(card);
            var grip=new Thumb{Height=16,VerticalAlignment=VerticalAlignment.Top,Background=Brushes.Transparent,Cursor=w.Locked?System.Windows.Input.Cursors.Arrow:System.Windows.Input.Cursors.SizeAll,ToolTip=UiText.T("Drag to move","Перетащите для перемещения")};frame.Children.Add(grip);
            var marker=new Border{BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(14),IsHitTestVisible=false,Visibility=Visibility.Collapsed};_canvas.Children.Add(marker);
            double dx=0,dy=0;WidgetInstance proposed=w;bool valid=false;
            grip.DragStarted+=(_,_)=>{dx=dy=0;proposed=w;valid=false;};
            grip.DragDelta+=(_,e)=>{
                if(w.Locked)return;dx+=e.HorizontalChange;dy+=e.VerticalChange;
                int c=w.Column+(int)Math.Round(dx/Cell),r=w.Row+(int)Math.Round(dy/Cell);
                proposed=w with{Column=c,Row=r};valid=WidgetGrid.CanPlace(proposed,Result.Widgets,_cols,_rows);
                marker.Width=frame.Width;marker.Height=frame.Height;marker.BorderBrush=valid?Brushes.MediumAquamarine:Brushes.IndianRed;
                Canvas.SetLeft(marker,c*Cell+Gap/2);Canvas.SetTop(marker,r*Cell+Gap/2);Panel.SetZIndex(marker,20);marker.Visibility=Visibility.Visible;
            };
            grip.DragCompleted+=(_,e)=>{marker.Visibility=Visibility.Collapsed;if(valid&&!e.Canceled)Replace(proposed);};
            var menu=new ContextMenu();void Item(string text,Action a){var item=new MenuItem{Header=text};item.Click+=(_,_)=>a();menu.Items.Add(item);}
            Item(UiText.T("Configure…","Настроить…"),()=>{var d=new WidgetOptionsWindow(w,_read(w.Kind)){Owner=this};if(d.ShowDialog()==true)Replace(d.Result);});
            foreach(var size in Sizes){var z=size;Item($"{z.Columns} × {z.Rows}",()=>{if(WidgetGrid.TryMove(w,w.Column,w.Row,z,"primary",Result.Widgets,_cols,_rows,out var next))Replace(next);else _hint.Text=UiText.T("Size unavailable or position locked.","Размер недоступен или положение закреплено.");});}
            Item(UiText.T("Lock / unlock","Закрепить / открепить"),()=>Replace(w with{Locked=!w.Locked}));
            Item(UiText.T("Remove","Удалить"),()=>{Result.Widgets.RemoveAll(x=>x.Id==w.Id);Render();});frame.ContextMenu=menu;
            Canvas.SetLeft(frame,w.Column*Cell+Gap/2);Canvas.SetTop(frame,w.Row*Cell+Gap/2);_canvas.Children.Add(frame);
        }
    }
}
