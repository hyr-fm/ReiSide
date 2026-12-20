using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

internal sealed partial class ChatWindow
{
    // Resource references allow a live theme change without replacing the draft,
    // password field or an open editor.
    private void Theme(bool night)
    {
        dark = night;
        string[] keys = {
            "ink", "muted", "faint", "accent", "accentHover", "accentInk", "tag", "line",
            "surface", "input", "sheet", "veil", "ruby", "blush", "online", "subtle",
            "start", "end", "outline", "echo", "active", "track", "white", "transparent"
        };
        string[] colors = night ? new[] {
            "E9F2FE","B3C4D8","91ABC8","416DAC","4F7DC2","A8CEFF","2A405C","36475D",
            "ED243244","1C293A","1A2637","A109111F","FFADB4","502E41","81DECA","8235455C",
            "F51E2C40","EE161F30","52647B","295473","304961","4A6078","FFFFFF","00000000"
        } : new[] {
            "1B354F","526C86","607B96","39659B","2C5385","2C598A","E0EDFB","D6E4F1",
            "EDFFFFFF","FBFDFF","F7FBFF","81223951","A7364C","FCE8EC","257765","C7EAF2FA",
            "F1E4F0FD","E9F3F8FD","FAFFFFFF","D9E9F9","FFFFFF","A8BACF","FFFFFF","00000000"
        };
        for (int i = 0; i < keys.Length; i++)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + colors[i]));
            b.Freeze();
            Resources[keys[i]] = b;
        }
        var gradient = new LinearGradientBrush(((SolidColorBrush)Resources["start"]).Color,
            ((SolidColorBrush)Resources["end"]).Color, 77);
        gradient.Freeze();
        Resources["panel"] = gradient;
        if (themeButton != null)
        {
            string label = dark ? "切换浅色" : "切换深色";
            themeButton.Content = Symbol(dark ? "sun" : "moon", 17, "muted");
            themeButton.ToolTip = label;
            AutomationProperties.SetName(themeButton, label);
        }
    }

    private static TextBlock Label(string caption, double size = 14, string color = "ink",
                                   bool strong = false)
    {
        var t = new TextBlock {
            Text = caption, TextWrapping = TextWrapping.Wrap,
            FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }

    private static Border PanelBox(UIElement child, string fill, double radius, Thickness padding,
                                   string stroke = null)
    {
        var b = new Border {
            Child = child, Padding = padding, CornerRadius = new CornerRadius(radius)
        };
        b.SetResourceReference(Border.BackgroundProperty, fill);
        if (stroke != null)
        {
            b.BorderThickness = new Thickness(1);
            b.SetResourceReference(Border.BorderBrushProperty, stroke);
        }
        return b;
    }

    private static T Spaced<T>(T child, double left, double top, double right, double bottom)
        where T : FrameworkElement
    {
        child.Margin = new Thickness(left, top, right, bottom);
        return child;
    }

    private static StackPanel Row()
    {
        return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    }

    private static DockPanel Sides(UIElement left, UIElement right)
    {
        var p = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        p.Children.Add(right);
        p.Children.Add(left);
        return p;
    }

    private static ScrollViewer Scroller(UIElement child)
    {
        return new ScrollViewer {
            Content = child, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false,
            PanningMode = PanningMode.VerticalOnly
        };
    }

    private static Style ScrollStyle()
    {
        // WPF Track owns the range and drag behavior. Only its visible parts are styled.
        const string template = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
             xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
            <Grid Background='Transparent'>
              <Grid.Resources>
                <Style TargetType='{x:Type RepeatButton}'>
                  <Setter Property='Focusable' Value='False'/>
                  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type RepeatButton}'>
                    <Border Background='Transparent'/>
                  </ControlTemplate></Setter.Value></Setter>
                </Style>
              </Grid.Resources>
              <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
                <Track.DecreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageUpCommand}'/></Track.DecreaseRepeatButton>
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>
                      <Border Background='Transparent' Padding='3,1,2,1'>
                        <Border x:Name='bar' CornerRadius='3' Background='{DynamicResource faint}' Opacity='0.40'/>
                      </Border>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Opacity' Value='0.90'/></Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate></Thumb.Template>
                  </Thumb>
                </Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageDownCommand}'/></Track.IncreaseRepeatButton>
              </Track>
            </Grid></ControlTemplate>";
        var style = new Style(typeof(ScrollBar));
        var vertical = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Vertical };
        vertical.Setters.Add(new Setter(WidthProperty, 10.0));
        vertical.Setters.Add(new Setter(TemplateProperty, (ControlTemplate)System.Windows.Markup.XamlReader.Parse(template)));
        style.Triggers.Add(vertical);
        return style;
    }

    private static readonly Dictionary<string, string> Strokes = new Dictionary<string, string> {
        {"chat", "M8,19 L3,22 4,16 Q2,14 2,10 C2,5 6,2 12,2 C18,2 22,6 22,11 C22,16 18,20 12,20 Q10,20 8,19 M8,10 L16,10 M8,14 L13,14"},
        {"diary", "M12,6 Q7,3 2,5 L2,19 Q7,17 12,20 Q17,17 22,19 L22,5 Q17,3 12,6 L12,20"},
        {"memory", "M12,21 C9,18 2,14 2,8 C2,2 9,1 12,6 C15,1 22,2 22,8 C22,14 15,18 12,21 Z"},
        {"moon", "M21,14 A9,9 0 1 1 10,3 A8,8 0 0 0 21,14 Z"},
        {"sun", "M17,12 A5,5 0 1 1 7,12 A5,5 0 1 1 17,12 M12,1 V4 M12,20 V23 M1,12 H4 M20,12 H23 M4,4 L6,6 M18,18 L20,20 M20,4 L18,6 M4,20 L6,18"},
        {"close", "M5,5 L19,19 M19,5 L5,19"},
        {"send", "M2,9 L22,2 15,22 11,13 Z M11,13 L22,2"},
        {"edit", "M4,15 L16,3 Q17,2 18,3 L21,6 Q22,7 21,8 L9,20 3,21 Z M14,5 L19,10"},
        {"delete", "M3,6 H21 M6,6 L7,21 H17 L18,6 M9,6 V3 H15 V6 M10,10 V17 M14,10 V17"},
        {"add", "M12,4 V20 M4,12 H20"},
        {"copy", "M8,8 H21 V21 H8 Z M4,16 H3 V3 H16 V4"},
        {"back", "M14,5 L7,12 14,19"}
    };

    private static Viewbox Symbol(string kind, double size, string color)
    {
        var glyph = new Path {
            Data = Geometry.Parse(Strokes[kind]), StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, SnapsToDevicePixels = false
        };
        glyph.SetResourceReference(Shape.StrokeProperty, color);
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(glyph);
        return new Viewbox {
            Child = canvas, Height = size, Width = size, IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center, UseLayoutRounding = false
        };
    }

    private static ControlTemplate RoundTemplate(double radius, string hover)
    {
        var frame = new FrameworkElementFactory(typeof(Border), "frame");
        frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        frame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        frame.AppendChild(content);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
        var over = new Trigger { Property = IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hover), "frame"));
        template.Triggers.Add(over);
        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(OpacityProperty, .69));
        template.Triggers.Add(pressed);
        var inactive = new Trigger { Property = IsEnabledProperty, Value = false };
        inactive.Setters.Add(new Setter(OpacityProperty, .52));
        template.Triggers.Add(inactive);
        return template;
    }

    private static Button ButtonOf(string name, object content, Action click, string fill = "transparent",
                                   string hover = "tag", double radius = 9)
    {
        var button = new Button {
            Content = content, Template = RoundTemplate(radius, hover), Cursor = Cursors.Hand,
            MinHeight = 30, Padding = new Thickness(8, 4, 8, 4)
        };
        AutomationProperties.SetName(button, name);
        button.Click += delegate { click(); };
        button.SetResourceReference(BackgroundProperty, fill);
        return button;
    }

    private static Button TextButton(string text, Action click, string mode = "plain")
    {
        bool main = mode == "main", danger = mode == "danger";
        return ButtonOf(text, Label(text, 13, main ? "white" : danger ? "ruby" : "accentInk", main),
            click, main ? "accent" : danger ? "blush" : mode == "soft" ? "surface" : "transparent",
            main ? "accentHover" : danger ? "blush" : "tag");
    }

    private static Button Tool(string glyph, string text, Action action, bool destructive = false)
    {
        var button = ButtonOf(text, Symbol(glyph, 16, destructive ? "ruby" : "muted"), action,
                              "transparent", destructive ? "blush" : "tag");
        button.Padding = new Thickness(0);
        button.Width = 30;
        button.ToolTip = text;
        return button;
    }

    private static Border Input(Control field, string name, string placeholder, bool multiline = false)
    {
        field.Background = Brushes.Transparent;
        field.FontSize = 14;
        field.Padding = new Thickness(0);
        field.BorderThickness = new Thickness(0);
        field.SetResourceReference(ForegroundProperty, "ink");
        field.VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center;
        AutomationProperties.SetName(field, name);
        var hint = Label(placeholder, 13, "faint");
        hint.IsHitTestVisible = false;
        hint.TextWrapping = TextWrapping.NoWrap;
        hint.TextTrimming = TextTrimming.CharacterEllipsis;
        hint.VerticalAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center;
        hint.Margin = new Thickness(2, multiline ? 1 : 0, 2, 0);
        var grid = new Grid();
        grid.Children.Add(field);
        grid.Children.Add(hint);
        var entry = field as TextBox;
        if (entry != null)
        {
            entry.SetResourceReference(TextBoxBase.CaretBrushProperty, "ink");
            entry.TextChanged += delegate { hint.Visibility = entry.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            if (entry.Text.Length > 0) hint.Visibility = Visibility.Collapsed;
            if (multiline)
            {
                entry.AcceptsReturn = true;
                entry.TextWrapping = TextWrapping.Wrap;
                entry.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            }
        }
        var secret = field as PasswordBox;
        if (secret != null)
        {
            secret.SetResourceReference(PasswordBox.CaretBrushProperty, "ink");
            secret.PasswordChanged += delegate {
                using (var s = secret.SecurePassword) hint.Visibility = s.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            };
        }
        var border = PanelBox(grid, "input", 9, new Thickness(9, 7, 9, 7), "line");
        border.MinHeight = 36;
        border.IsKeyboardFocusWithinChanged += delegate {
            border.SetResourceReference(Border.BorderBrushProperty, border.IsKeyboardFocusWithin ? "accentInk" : "line");
        };
        return border;
    }

    private static Border Toggle(string name, bool value, Action<bool> changed, out CheckBox control)
    {
        var c = new CheckBox {
            IsChecked = value, Cursor = Cursors.Hand, MinHeight = 30, Content = name
        };
        AutomationProperties.SetName(c, name);
        var dock = new FrameworkElementFactory(typeof(DockPanel));
        dock.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var track = new FrameworkElementFactory(typeof(Border), "track");
        track.SetValue(DockPanel.DockProperty, Dock.Right);
        track.SetValue(WidthProperty, 34.0);
        track.SetValue(HeightProperty, 20.0);
        track.SetValue(MarginProperty, new Thickness(8,0,0,0));
        track.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        track.SetResourceReference(Border.BackgroundProperty, "track");
        var knob = new FrameworkElementFactory(typeof(Border), "knob");
        knob.SetValue(WidthProperty, 14.0);
        knob.SetValue(HeightProperty, 14.0);
        knob.SetValue(MarginProperty, new Thickness(3));
        knob.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        knob.SetValue(Border.BackgroundProperty, Brushes.White);
        knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        track.AppendChild(knob);
        dock.AppendChild(track);
        var t = new FrameworkElementFactory(typeof(TextBlock));
        t.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        t.SetValue(TextBlock.TextProperty, name);
        t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        t.SetResourceReference(TextBlock.ForegroundProperty, "ink");
        dock.AppendChild(t);
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = dock };
        var check = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        check.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Right, "knob"));
        check.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("accent"), "track"));
        template.Triggers.Add(check);
        c.Template = template;
        c.Checked += delegate { changed(true); };
        c.Unchecked += delegate { changed(false); };
        control = c;
        return new Border { Child = c };
    }

    private static ImageSource portrait;
    private static FrameworkElement Portrait(double size)
    {
        if (portrait == null)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("desk.png"))
            {
                if (stream != null)
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = 384;
                    image.StreamSource = stream;
                    image.EndInit();
                    int width = image.PixelWidth;
                    var face = new CroppedBitmap(image, new Int32Rect((int)(width * .236), (int)(width * .012),
                         (int)(width * .434), (int)(width * .434)));
                    var copy = new WriteableBitmap(face);
                    copy.Freeze();
                    portrait = copy;
                }
            }
        }
        var bg = new Grid { Width = size, Height = size };
        var ring = new Ellipse { StrokeThickness = 1.2 };
        ring.SetResourceReference(Shape.FillProperty, "echo");
        ring.SetResourceReference(Shape.StrokeProperty, "outline");
        bg.Children.Add(ring);
        if (portrait == null) bg.Children.Add(new Viewbox { Child = Label("丽", 15, "accentInk"), Margin = new Thickness(6) });
        else
        {
            var photo = new Ellipse { Fill = new ImageBrush(portrait) { Stretch = Stretch.UniformToFill }, Margin = new Thickness(1.5) };
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            bg.Children.Add(photo);
        }
        return bg;
    }
}
