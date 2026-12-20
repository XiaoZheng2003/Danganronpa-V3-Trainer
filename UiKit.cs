using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

namespace V3Studio
{
    internal static class UiKit
    {
        internal const string Ink="#1B1D2B", Muted="#697187", Accent="#DC165A", Green="#007A66", Navy="#222534", Pale="#FFF0F5", Soft="#F4F5FA";
        private static readonly Dictionary<string,SolidColorBrush> BrushesCache = new Dictionary<string,SolidColorBrush>();
        internal static SolidColorBrush Paint(string color)
        {
            if(!BrushesCache.TryGetValue(color,out var brush))
            {
                brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));brush.Freeze();BrushesCache.Add(color,brush);
            }
            return brush;
        }
        internal static TextBlock Txt(string text,double size=13,string color=Ink,bool bold=false)
        {
            return new TextBlock { Text=text,FontSize=size,Foreground=Paint(color),
                FontWeight=bold?FontWeights.DemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
                TextTrimming=TextTrimming.CharacterEllipsis };
        }
        internal static TextBlock Icon(string glyph,double size=16,string color=Muted)
        {
            var t=Txt(glyph,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
        }
        internal static TextBlock Note(string text,string color=Muted,double size=12.5)
        {
            var t=Txt(text,size,color);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+7;t.TextTrimming=TextTrimming.None;return t;
        }
        internal static T Gap<T>(this T item,double left=0,double top=0,double right=0,double bottom=0) where T : FrameworkElement
        {item.Margin=new Thickness(left,top,right,bottom);return item;}
        internal static T Wide<T>(this T item,double width) where T:FrameworkElement {item.Width=width;return item;}
        internal static T High<T>(this T item,double height) where T:FrameworkElement {item.Height=height;return item;}
        internal static T With<T>(this T item,string hint) where T:FrameworkElement
        {
            item.ToolTip=hint;AutomationProperties.SetName(item,hint);return item;
        }
        internal static T Centered<T>(this T item) where T:FrameworkElement
        {item.HorizontalAlignment=HorizontalAlignment.Center;item.VerticalAlignment=VerticalAlignment.Center;return item;}
        internal static T Add<T>(this T container,params UIElement[] children) where T:Panel
        {foreach(var c in children)if(c!=null)container.Children.Add(c);return container;}
        internal static StackPanel Col(params UIElement[] children)=>new StackPanel().Add(children);
        internal static StackPanel Row(params UIElement[] children)=> new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center}.Add(children);
        internal static WrapPanel Wrap(params UIElement[] children)=>new WrapPanel {Orientation=Orientation.Horizontal}.Add(children);
        internal static UniformGrid Tiles(int cols,params UIElement[] children)=>new UniformGrid{Columns=cols}.Add(children);
        internal static Grid GridCols(double[] widths,params UIElement[] children)
        {
            var grid=new Grid();
            foreach(double w in widths)grid.ColumnDefinitions.Add(new ColumnDefinition { Width=w==0?GridLength.Auto:w<0?new GridLength(-w,GridUnitType.Star):new GridLength(w) });
            for(int i=0;i<children.Length;i++)
                if(children[i]!=null){Grid.SetColumn(children[i],i);grid.Children.Add(children[i]);}
            return grid;
        }
        internal static Grid Pair(UIElement left,UIElement right,double size=-1,double second=0)=>GridCols(new[]{size,second},left,right);
        internal static Grid Rows(UIElement first,UIElement middle,UIElement last=null)
        {
            var grid=new Grid();
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            if(first!=null)grid.Children.Add(first);
            if(middle!=null){Grid.SetRow(middle,1);grid.Children.Add(middle);}
            if(last!=null){Grid.SetRow(last,2);grid.Children.Add(last);}
            return grid;
        }
        internal static Border Box(UIElement child,double pad=16,string bg="White",double radius=10,string edge="#E2E5EF")
        {
            return new Border {Background=Paint(bg),CornerRadius=new CornerRadius(radius),BorderBrush=Paint(edge),BorderThickness=new Thickness(edge=="Transparent"?0:1),Padding=new Thickness(pad),Child=child};
        }
        internal static Border Chip(string name,string bg=Soft,string fg=Muted,double font=12)
        {
            var c=Box(Txt(name,font,fg,true).Centered(),0,bg,5,"Transparent");
            c.Padding=new Thickness(8,4,8,4);c.VerticalAlignment=VerticalAlignment.Center;c.HorizontalAlignment=HorizontalAlignment.Left;
            return c;
        }
        internal static Border Rank(int r)
        {
            var chip=Chip(Catalog.Ranks[r],new[]{"#EEF0F7","#E2F1FD","#FFF0CA"}[r],new[]{"#5F6780","#1A64A3","#97590C"}[r]);
            chip.Width=29;return chip;
        }
        internal static Border Rule(double v=13) => new Border {Height=1,Background=Paint("#EAEBF2")}.Gap(0,v,0,v);
        internal static ScrollViewer Pane(UIElement content)
        {
            return new ScrollViewer {Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto, PanningMode=PanningMode.VerticalOnly};
        }
        internal static Button ButtonFor(object title,Action action,string variant="",string hint=null)
        {
            var b=new Button{Content=title,VerticalAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
            if(variant=="primary" || variant=="dark")
            {
                b.Background=Paint(variant=="primary"?Accent:Navy);b.BorderBrush=b.Background;b.Foreground=Brushes.White;
            }
            if(variant=="soft")
            {
                b.Background=Paint(Pale);b.Foreground=Paint(Accent);b.BorderBrush=Paint("#FAD5E4");
            }
            if(variant=="link")
            {
                b.Background=Brushes.Transparent;b.Foreground=Paint(Accent);b.BorderBrush=Brushes.Transparent;
                b.Padding=new Thickness(5,2,5,2);b.MinHeight=28;
            }
            if(variant=="small")
            {
                b.Padding=new Thickness(10,3,10,3);b.MinHeight=28;b.FontSize=12;
            }
            if(hint!=null)b.With(hint);
            b.Click+=(s,e)=>{e.Handled=true;action();};
            return b;
        }
        internal static TextBox Edit(string value,string hint,bool number=false)
        {
            var box=new TextBox{Text=value,MaxLength=number?9:50,FontSize=number?16:13, VerticalAlignment=VerticalAlignment.Center}.With(hint);
            if(number)
            {
                InputMethod.SetIsInputMethodEnabled(box,false);
                box.FontFamily=new FontFamily("Segoe UI");
                box.FontWeight=FontWeights.SemiBold;
                box.PreviewTextInput+=(s,e)=>e.Handled=e.Text.Any(c=>c<'0'||c>'9');
            }
            box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
            box.PreviewMouseLeftButtonDown+=(s,e)=>{ if(!box.IsKeyboardFocusWithin){e.Handled=true;box.Focus();}};
            return box;
        }
        internal static ComboBox Choose(System.Collections.IEnumerable choices,int selected=0,string hint=null)
        {
            var select=new ComboBox{ItemsSource=choices, SelectedIndex=selected,VerticalAlignment=VerticalAlignment.Center};
            if(hint!=null)select.With(hint);
            return select;
        }
        internal static StackPanel Caption(string title,UIElement value,string detail=null)
            =>Col(Txt(title,12.5,Muted,true).Gap(0,0,0,6),value,detail==null?null:Txt(detail,11.5,Muted).Gap(0,4));
        internal static StackPanel SearchField(TextBox box,string hint)
        {
            var grid=new Grid();
            var placeholder=Txt(hint,13,"#777F93").Gap(11);
            placeholder.IsHitTestVisible=false;
            Action update=()=>placeholder.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            box.TextChanged+=(s,e)=>update();update();grid.Add(box,placeholder);
            return Col(grid);
        }
        internal static Border Info(string message,bool warn=false)
        {
            var fg=warn?"#805313":"#48536E";
            return Box(Pair(Icon(warn?"\uE7BA":"\uE946",15,fg).Gap(0,0,9),Note(message,fg),0,-1),
                11,warn?"#FFF6DE":"#F0F3FA",7,"Transparent");
        }
    }
}