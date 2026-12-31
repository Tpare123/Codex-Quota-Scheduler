using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Markup;
using System.IO;
using System.Reflection;
using System.Globalization;
using Microsoft.Win32;
using F = System.Windows.Forms;
using P = System.Windows.Shapes.Path;
using System.Threading.Tasks;
namespace ShiQi
{
partial class MainWin : Window
{
    const string ResetGray = "#606873";
    const string Ink = "#182943", Muted = "#607392", Blue = "#285BE2", Teal = "#087F74", Line = "#E1E8F2",
                 Pale = "#F3F6FB", Navy = "#101E35", Soft = "#EAF0FF", Red = "#BC4038";
    static Brush B(string color)
    {
        return (Brush) new BrushConverter().ConvertFromString(color);
    }
    static Thickness T(double a, double b = 0, double c = 0, double d = 0)
    {
        return new Thickness(a, b, c, d);
    }
    static TextBlock Txt(string t, double n = 14, string c = Ink, bool bold = false)
    {
        return new TextBlock { Text = t,
                               FontSize = n,
                               Foreground = B(c),
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               TextWrapping = TextWrapping.Wrap,
                               VerticalAlignment = VerticalAlignment.Center };
    }
    static StackPanel V(params UIElement[] children)
    {
        var s = new StackPanel();
        foreach (var el in children)
            s.Children.Add(el);
        return s;
    }
    static StackPanel H(params UIElement[] children)
    {
        var s = V(children);
        s.Orientation = Orientation.Horizontal;
        s.VerticalAlignment = VerticalAlignment.Center;
        return s;
    }
    static TEl Pad<TEl>(TEl el, double x = 0, double y = 0, double r = 0, double b = 0)
        where TEl : FrameworkElement
    {
        el.Margin = T(x, y, r, b);
        return el;
    }
    static DockPanel Row(UIElement left, UIElement right)
    {
        var d = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        d.Children.Add(right);
        d.Children.Add(left);
        return d;
    }
    static Border Box(UIElement inner, string bg = "White", int pad = 18, int radius = 14, bool line = true)
    {
        return new Border { Background = B(bg),           Child = inner,
                            Padding = new Thickness(pad), CornerRadius = new CornerRadius(radius),
                            BorderBrush = B(Line),        BorderThickness = new Thickness(line ? 1 : 0) };
    }
    static Grid Split(UIElement a, UIElement b)
    {
        if (a is StackPanel)
            ((StackPanel)a).VerticalAlignment = VerticalAlignment.Top;
        if (b is StackPanel)
            ((StackPanel)b).VerticalAlignment = VerticalAlignment.Top;
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(b, 1);
        g.Children.Add(a);
        g.Children.Add(b);
        return g;
    }
    static ControlTemplate style = (ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        @"xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='bg' " +
        @"CornerRadius='8' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' " +
        @"BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding " +
        @"BorderBrush}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' " +
        @"VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' " +
        @"Value='True'><Setter TargetName='bg' Property='Opacity' Value='0.79'/><Setter TargetName='bg' " +
        @"Property='BorderBrush' Value='#799AFF'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter " +
        @"TargetName='bg' Property='Opacity' Value='0.6'/></Trigger><Trigger Property='IsEnabled' " +
        @"Value='False'><Setter TargetName='bg' Property='Opacity' " +
        @"Value='0.48'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    static Button Btn(string text, Action act, string color = "White", string fg = Ink)
    {
        var b = new Button { Template = style,
                             Content = text,
                             Background = B(color),
                             Foreground = B(fg),
                             BorderBrush = B(color == "White" ? Line : color),
                             BorderThickness = new Thickness(1),
                             Padding = T(15, 9, 15, 9),
                             Cursor = Cursors.Hand,
                             VerticalAlignment = VerticalAlignment.Center,
                             FontSize = 13,
                             FontWeight = FontWeights.Medium };
        b.Click += (s, ev) => act();
        return b;
    }
    static Button Primary(string text, Action a)
    {
        return Btn(text, a, Blue, "White");
    }
    static TextBox Edit(string t)
    {
        return new TextBox { Text = t,
                             Padding = T(9, 8, 9, 8),
                             VerticalContentAlignment = VerticalAlignment.Center,
                             BorderBrush = B("#C9D5E7"),
                             Foreground = B(Ink),
                             FontSize = 14 };
    }
    static ControlTemplate comboStyle = (ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
               xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
          <Grid>
            <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='outline' CornerRadius='8' Background='White' BorderBrush='#C9D5E7' BorderThickness='1'>
                    <Path Data='M0,0 L5,5 L10,0' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,14,0'
                          Stroke='#285BE2' StrokeThickness='1.6' StrokeLineJoin='Round'/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='#799AFF'/></Trigger>
                    <Trigger Property='IsChecked' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='#285BE2'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <TextBlock Margin='12,0,34,0' VerticalAlignment='Center' IsHitTestVisible='False'
                 Text='{TemplateBinding Text}' TextTrimming='CharacterEllipsis'/>
            <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
              <Border Background='White' Padding='4' Margin='0,3' CornerRadius='8' BorderThickness='1' BorderBrush='#C9D5E7'
                      MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='330'>
                <ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>");
    static ComboBox Pick(IEnumerable<string> items, int index)
    {
        return new ComboBox { Template=comboStyle, Foreground=B(Ink), ItemsSource = items.ToArray(),
                              SelectedIndex = index,
                              MinHeight = 34,
                              VerticalContentAlignment = VerticalAlignment.Center,
                              Padding = T(9, 4, 7, 4),
                              FontSize = 13 };
    }
    static CheckBox Check(string label, bool yes)
    {
        return new CheckBox { Content = label,
                              IsChecked = yes,
                              Foreground = B(Ink),
                              FontSize = 14,
                              VerticalContentAlignment = VerticalAlignment.Center,
                              Margin = T(0, 6, 0, 6) };
    }
    static FrameworkElement Field(string title, FrameworkElement control)
    {
        return Pad(V(Pad(Txt(title, 13, Muted), 0, 0, 0, 6), control), 0, 10, 0, 4);
    }
    static P Glyph(string path, string col, double size = 19)
    {
        return new P { Data = Geometry.Parse(path),
                       Stroke = B(col),
                       StrokeThickness = 1.65,
                       StrokeLineJoin = PenLineJoin.Round,
                       StrokeStartLineCap = PenLineCap.Round,
                       StrokeEndLineCap = PenLineCap.Round,
                       Width = size,
                       Height = size,
                       Stretch = Stretch.Uniform,
                       VerticalAlignment = VerticalAlignment.Center };
    }
    static string[] Icons = {
        "M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
        "M3,6 Q3,4 5,4 H19 Q21,4 21,6 V19 Q21,21 19,21 H5 Q3,21 3,19 Z M7,2 V6 M17,2 V6 M3,9 H21 M8,14 L11,17 " +
        "L16,12",
        "M3,6 H17 M3,12 H11 M3,18 H10 M15,11 L22,16 L15,21 Z",
        "M7,19 C0,19 0,10 6,10 C7,1 19,2 19,11 C25,11 25,19 19,19 Z M12,16 V9 M9,12 L12,9 L15,12",
        "M3,4 V10 H9 M3,10 A9,9 0 1 1 4,17 M12,7 V12 L16,14",
        "M3,6 H9 M15,6 H21 M3,18 H13 M19,18 H21 M9,6 A3,3 0 1 0 15,6 A3,3 0 1 0 9,6 M13,18 A3,3 0 1 0 19,18 A3,3 " +
        "0 1 0 13,18"
    };
}
}
