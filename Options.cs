using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

internal class Options : Window
{
    internal const int MinSize = 40, MaxSize = 250;
    internal event Action<int> PreviewSize;
    internal event Action ConnectionRequested;
    static readonly string[] Titles = { "桌面显示", "陪伴与提醒", "散步", "关于" };
    readonly StackPanel[] pages = new StackPanel[Titles.Length];
    readonly Button[] tabs = new Button[Titles.Length];
    readonly ScrollViewer scroll=new ScrollViewer();
    private static readonly Brush Ink = Paint(0x172D45), Muted = Paint(0x52677D),
        Accent = Paint(0x3D628B), Line = Paint(0xDBE4ED), Tint = Paint(0xE8EFF7),
        Warn = Paint(0xA53846);

    private readonly Dictionary<string, string> settings;
    private readonly Dictionary<string, CheckBox> toggles = new Dictionary<string, CheckBox>();
    private readonly Slider scale, opacity;
    private readonly ComboBox freq = new ComboBox(), mode = new ComboBox();
    private readonly Dictionary<string, Slider> pace = new Dictionary<string, Slider>();
    private readonly TextBox rest, water;
    private readonly TextBlock hint;
    private readonly WrapPanel timers;
    private const string Limits = "间隔可设为 1 至 240 分钟";

    public Options(Dictionary<string, string> values)
    {
        if (values == null) throw new ArgumentNullException("values");
        settings = values;
        Title = "凌波丽 · 设置";
        FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        FontSize = 14;
        Foreground = Ink;
        Background = Paint(0xF3F6FA);
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SizeToContent = SizeToContent.Height;
        Width = Math.Min(468, SystemParameters.WorkArea.Width - 12);
        MinWidth = Math.Min(328, Width);
        MaxHeight = Math.Max(180, SystemParameters.WorkArea.Height - 20);
        MinHeight = Math.Min(300, MaxHeight);

        var root = new DockPanel { Background=Background };
        var nav=new UniformGrid { Rows=1, Columns=Titles.Length, Margin = new Thickness(16,14,16,0) };
        for(int i=0;i<Titles.Length;i++){
            int index=i;
            pages[i] = new StackPanel();
            tabs[i]=ActionButton(Titles[i],false);
            tabs[i].Padding = new Thickness(2, 4, 2, 4);
            tabs[i].Click+=delegate{Page(index);};
            nav.Children.Add(tabs[i]);
            pages[i].Margin=new Thickness(16,12,16,4);
        }
        DockPanel.SetDock(nav,Dock.Top);root.Children.Add(nav);
        var body = pages[0];

        var display = Section(body);
        display.Children.Add(Text("桌面显示", Ink, 16, true));
        scale = Range(display, "scale", "大小", MinSize);
        display.Children.Add(Text("拖动即可预览，右侧显示站立高度。取消可还原。", Muted, 12));
        opacity = Range(display, "opacity", "不透明度", 40);
        display.Children.Add(new Border { Background = Line, Height = 1, Margin = new Thickness(0, 9, 0, 6) });
        var switches = new WrapPanel { ItemWidth = 169 };
        switches.Children.Add(Switch("top", "始终置顶"));
        switches.Children.Add(Switch("full", "全屏时隐藏"));
        switches.Children.Add(Switch("roam", "偶尔散步"));
        switches.Children.Add(Switch("startup", "开机启动"));
        display.Children.Add(switches);
        display.Children.Add(Switch("hoodDown","穿牛角扣大衣时放下帽子"));

        var mouse = Section(body);
        var pass = Switch("pass", "鼠标穿透", true);
        mouse.Children.Add(pass);
        var explain = Text("开启后，点击会穿过桌宠，直接操作下方窗口。", Muted, 13);
        explain.Margin = new Thickness(0, 3, 0, 9);
        mouse.Children.Add(explain);
        var keys = new DockPanel();
        var altKey = new Border {
            CornerRadius = new CornerRadius(5), Background = Tint,
            Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center, Child = Text("按住 Alt", Accent, 13, true)
        };
        altKey.Visibility=Visibility.Collapsed;
        pass.Checked+=delegate{altKey.Visibility=Visibility.Visible;};
        pass.Unchecked+=delegate{altKey.Visibility=Visibility.Collapsed;};
        keys.Children.Add(altKey);
        keys.Children.Add(Text("轻点或长按只回复，姿势不变。双击聊天，右键看菜单。拖动移位，滚轮缩放。", Ink, 13));
        mouse.Children.Add(keys);

        body=pages[1];
        var care=Section(body);
        care.Children.Add(Text("陪伴",Ink,16,true));
        Choice(care,"主动关心",freq,new[]{"安静 · 只保留工作提醒","陪伴 · 30–60 分钟","亲近 · 15–30 分钟","活泼 · 6–14 分钟"});
        care.Children.Add(Text("忙碌时会安静看书，长时间没回应会减少打扰。",Muted,12));
        var reminders = Section(body);
        var enabled = Switch("remind", "工作提醒", true);
        reminders.Children.Add(enabled);
        timers = new WrapPanel { ItemWidth = 169, Margin = new Thickness(0, 3, 0, 4) };
        rest = Minutes("rest", "休息");
        water = Minutes("water", "喝水");
        reminders.Children.Add(timers);
        hint = Text(Limits, Muted, 12);
        reminders.Children.Add(hint);
        enabled.Checked += RefreshTimers;
        enabled.Unchecked += RefreshTimers;
        rest.TextChanged += ClearError;
        water.TextChanged += ClearError;

        var connection=Section(body);
        var row = new DockPanel();
        var button=ActionButton("AI 连接…",false);
        button.Name="ConnectionSettings";
        button.Background=Tint;
        button.MinWidth=98;
        button.Click+=delegate{if(ConnectionRequested!=null)ConnectionRequested();};
        DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);
        row.Children.Add(Text("对话设置",Ink,16,true));connection.Children.Add(row);
        connection.Children.Add(Text("默认在本机聊天。连接方式和分享范围在这里单独保存。",Muted,12));
        var company=Section(pages[2]);
        company.Children.Add(Text("走走停停",Ink,16,true));
        Choice(company,"活动范围",mode,new[]{"附近散步","自由散步 · 当前屏幕"});
        company.Children.Add(Text("走几步，停一会儿，在新位置坐下。右键可让她回到出发点。想让她留在原地，可关闭「桌面显示」里的「偶尔散步」。",Muted,12));
        WalkSlider(company,"speed","速度",10,90,5," px/s");
        WalkSlider(company,"radius","附近半径",80,800,20," px");
        WalkSlider(company,"walkMin","间隔下限",1,120,1," 分钟");
        WalkSlider(company,"walkMax","间隔上限",1,120,1," 分钟");
        WalkSlider(company,"spanMin","短程时长",10,180,5," 秒");
        WalkSlider(company,"spanMax","长程时长",10,180,5," 秒");
        company.Children.Add(Text("时长含停步。附近空间较小时，她会提前坐下。",Muted,12));
        mode.SelectionChanged+=delegate{pace["radius"].IsEnabled=mode.SelectedIndex==0;};
        AddAboutPage(pages[3]);
        var actions = new DockPanel { Margin = new Thickness(14, 10, 16, 10) };
        var defaults = ActionButton("恢复默认", false);
        defaults.Click += delegate { Populate(null); };
        actions.Children.Add(defaults);
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = ActionButton("取消", false);
        cancel.IsCancel = true;
        right.Children.Add(cancel);
        var save = ActionButton("保存", true);
        save.Margin = new Thickness(8, 0, 0, 0);
        save.IsDefault = true;
        save.Click += Save;
        right.Children.Add(save);
        actions.Children.Add(right);
        var footer = new Border {
            Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = actions
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        scroll.Focusable=false;
        root.Children.Add(scroll);
        SizeToContent=SizeToContent.Manual;
        Height=Math.Min(MaxHeight,566);
        Content = root;
        Populate(values);
        Page(0);
        scale.ValueChanged += delegate {
            if (PreviewSize != null) PreviewSize((int)Math.Round(scale.Value));
        };
    }

    private static void AddAboutPage(Panel page)
    {
        var product = Section(page);
        product.Children.Add(Text("ReiSide", Accent, 23, true));
        product.Children.Add(Text(Shell.Edition, Ink, 14));
        var credits = Section(page);
        credits.Children.Add(Text("制作与贡献", Ink, 16, true));
        using (var reader = new System.IO.StreamReader(typeof(Options).Assembly.GetManifestResourceStream("CREDITS.txt")))
        {
            var names = Text(reader.ReadToEnd().Trim(), Ink, 14);
            names.Margin = new Thickness(0, 6, 0, 0);
            names.LineHeight = 23;
            credits.Children.Add(names);
        }
        var terms = Section(page);
        terms.Children.Add(Text("非官方同人作品", Ink, 16, true));
        var notice = Text("可免费自用、修改并向原项目提交改进。禁止商用，未经许可请勿另行发布。角色及原作权利归相应权利人。", Muted, 13);
        notice.LineHeight = 21;
        notice.Margin = new Thickness(0, 6, 0, 0);
        terms.Children.Add(notice);
    }

    void Page(int index){
        for(int i=0;i<tabs.Length;i++){
            tabs[i].Background=i==index?Brushes.White:Brushes.Transparent;
            tabs[i].FontWeight=i==index?FontWeights.SemiBold:FontWeights.Normal;
            tabs[i].Foreground=i==index?Accent:Muted;
        }
        scroll.Content=pages[index];
        scroll.ScrollToTop();
    }

    internal void VerifyPages(){
        int opened=0;
        ConnectionRequested+=delegate{opened++;};
        Opacity=0;ShowActivated=false;ShowInTaskbar=false;Show();UpdateLayout();
        for(int i=0;i<tabs.Length;i++){
            tabs[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
            if(scroll.Content!=pages[i])throw new Exception("settings page");
            Verification.Capture((FrameworkElement)Content,"settings"+i+".png");
            if(i==1){
                var section=(StackPanel)((Border)pages[1].Children[2]).Child;
                var row=(DockPanel)section.Children[0];
                ((Button)row.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        if(opened!=1)throw new Exception("connection entry in settings");
    }

    private static void Choice(Panel parent,string label,ComboBox options,string[] items){
        var row=new DockPanel{Margin=new Thickness(0,7,0,6)};
        var title=Text(label,Ink,14);title.Width=86;row.Children.Add(title);
        options.ItemsSource=items;options.Height=30;options.VerticalContentAlignment=VerticalAlignment.Center;
        row.Children.Add(options);parent.Children.Add(row);
    }
    private void WalkSlider(Panel parent,string key,string label,int min,int max,int step,string units){
        var row=new DockPanel{Margin=new Thickness(0,7,0,3)};
        var title=Text(label,Ink,13);title.Width=75;row.Children.Add(title);
        var value=Text("",Accent,13);value.Width=80;value.TextAlignment=TextAlignment.Right;
        DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
        var s=new Slider{Minimum=min,Maximum=max,TickFrequency=step,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,SmallChange=step,LargeChange=step};
        AutomationProperties.SetName(s,label);
        value.Text=min+units;s.ValueChanged+=delegate{value.Text=s.Value.ToString("0")+units;};
        row.Children.Add(s);parent.Children.Add(row);pace[key]=s;
    }

    private static Brush Paint(int rgb)
    {
        var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255)));
        b.Freeze();
        return b;
    }

    private static TextBlock Text(string text, Brush color, int size, bool bold = false)
    {
        return new TextBlock {
            Text = text, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private static StackPanel Section(Panel body)
    {
        var panel = new StackPanel();
        body.Children.Add(new Border {
            Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 11, 16, 12),
            Margin = new Thickness(0, 0, 0, 10), Child = panel
        });
        return panel;
    }

    private static Slider Range(Panel parent, string key, string label, int minimum)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0), MinHeight = 26 };
        var name = Text(label, Ink, 14);
        name.Width = 64;
        row.Children.Add(name);
        var number = Text("", Accent, 13, true);
        number.TextAlignment = TextAlignment.Right;
        number.Width = 106;
        DockPanel.SetDock(number, Dock.Right);
        row.Children.Add(number);
        var slider = new Slider {
            Name = key, Minimum = minimum, Maximum = key == "scale" ? MaxSize : 100,
            TickFrequency = 1, SmallChange = 1, LargeChange = 10, IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(slider, label + "百分比");
        Action sync = delegate {
            number.Text = slider.Value.ToString("0") + "%";
            if (key == "scale") number.Text += " · " + Math.Round(slider.Value * 1.8) + " px";
        };
        slider.ValueChanged += delegate { sync(); };
        sync();
        row.Children.Add(slider);
        parent.Children.Add(row);
        return slider;
    }

    private CheckBox Switch(string key, string label, bool heading = false)
    {
        var toggle = new CheckBox {
            Name = key, Content = label, MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Left,
            FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
            FontSize = heading ? 15 : 14, Foreground = Ink
        };
        var line = new FrameworkElementFactory(typeof(StackPanel));
        line.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        line.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var track = new FrameworkElementFactory(typeof(Border), "Track");
        track.SetValue(WidthProperty, 32.0);
        track.SetValue(HeightProperty, 18.0);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        track.SetValue(Border.BackgroundProperty, Paint(0x8999AA));
        track.SetValue(MarginProperty, new Thickness(0, 0, 9, 0));
        var thumb = new FrameworkElementFactory(typeof(Border), "Knob");
        thumb.SetValue(WidthProperty, 14.0);
        thumb.SetValue(HeightProperty, 14.0);
        thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        thumb.SetValue(MarginProperty, new Thickness(2));
        thumb.SetValue(Border.BackgroundProperty, Brushes.White);
        thumb.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        track.AppendChild(thumb);
        line.AppendChild(track);
        var caption = new FrameworkElementFactory(typeof(ContentPresenter));
        caption.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        line.AppendChild(caption);
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = line };
        var on = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        on.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "Track"));
        on.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Right, "Knob"));
        template.Triggers.Add(on);
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(OpacityProperty, 0.78, "Track"));
        template.Triggers.Add(hover);
        toggle.Template = template;
        toggles.Add(key, toggle);
        return toggle;
    }

    private TextBox Minutes(string key, string label)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
        row.Children.Add(Text(label, Ink, 14));
        var field = new TextBox {
            Name = key, Width = 62, Height = 29, Margin = new Thickness(9, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
            BorderBrush = Paint(0xABBDCF), Foreground = Ink, ToolTip = Limits
        };
        AutomationProperties.SetName(field, label + "间隔（分钟）");
        row.Children.Add(field);
        row.Children.Add(Text("分钟", Muted, 13));
        timers.Children.Add(row);
        return field;
    }

    private static Button ActionButton(string caption, bool primary)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        var text = new FrameworkElementFactory(typeof(ContentPresenter));
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        text.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        border.AppendChild(text);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(BackgroundProperty, primary ? Paint(0x2D5078) : Tint));
        template.Triggers.Add(hover);
        var press = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        press.Setters.Add(new Setter(BackgroundProperty, primary ? Ink : Line));
        template.Triggers.Add(press);
        return new Button {
            Template = template, Content = caption, MinWidth = 80, Height = 34,
            Foreground = primary ? Brushes.White : Accent,
            Background = primary ? Accent : Brushes.Transparent
        };
    }

    private void RefreshTimers(object sender, RoutedEventArgs e)
    {
        timers.IsEnabled = toggles["remind"].IsChecked == true;
        timers.Opacity = timers.IsEnabled ? 1 : 0.6;
        ClearError(null, null);
    }

    private void ClearError(object sender, TextChangedEventArgs e)
    {
        hint.Text = timers.IsEnabled ? Limits : "提醒已关闭";
        hint.Foreground = Muted;
    }

    private static int Read(Dictionary<string, string> data, string key, int fallback, int min, int max)
    {
        string raw;
        int n;
        return data != null && data.TryGetValue(key, out raw) && int.TryParse(raw, out n)
            && n >= min && n <= max ? n : fallback;
    }

    private void Populate(Dictionary<string, string> data)
    {
        scale.Value = Read(data, "scale", 100, MinSize, MaxSize);
        opacity.Value = Read(data, "opacity", 100, 40, 100);
        foreach (var pair in toggles)
            pair.Value.IsChecked = Read(data, pair.Key, pair.Key == "startup" || pair.Key=="hoodDown" ? 0 : 1, 0, 1) == 1;
        rest.Text = Read(data, "rest", 45, 1, 240).ToString();
        water.Text = Read(data, "water", 90, 1, 240).ToString();
        freq.SelectedIndex=Read(data,"talk",1,0,3);
        mode.SelectedIndex=Read(data,"free",0,0,1);
        foreach(var kv in new Dictionary<string,int>{{"speed",Trail.DefaultPace},{"radius",300},{"walkMin",10},{"walkMax",20},{"spanMin",Trail.DefaultMinSeconds},{"spanMax",Trail.DefaultMaxSeconds}}){
            var s=pace[kv.Key];s.Value=Read(data,kv.Key,kv.Value,(int)s.Minimum,(int)s.Maximum);
        }
        RefreshTimers(null, null);
    }

    private bool Interval(TextBox field, int fallback, out int n)
    {
        if (int.TryParse(field.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n)
            && n >= 1 && n <= 240) return true;
        if (!timers.IsEnabled)
        {
            n = Read(settings, field.Name, fallback, 1, 240);
            return true;
        }
        Page(1);
        hint.Text = "请将" + (field == rest ? "休息" : "喝水") + "间隔设为 1 至 240 的整数";
        hint.Foreground = Warn;
        field.Focus();
        field.SelectAll();
        hint.BringIntoView();
        return false;
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        int r, w;
        if (!Interval(rest, 45, out r) || !Interval(water, 90, out w)) return;
        if(pace["walkMin"].Value>pace["walkMax"].Value||pace["spanMin"].Value>pace["spanMax"].Value){
            Page(2);
            MessageBox.Show(this,"散步间隔和时长的下限不能超过上限。","凌波丽");return;
        }
        settings["talk"]=freq.SelectedIndex.ToString();settings["free"]=mode.SelectedIndex.ToString();
        foreach(var kv in pace)settings[kv.Key]=kv.Value.Value.ToString("0",CultureInfo.InvariantCulture);
        settings["scale"] = scale.Value.ToString("0", CultureInfo.InvariantCulture);
        settings["opacity"] = opacity.Value.ToString("0", CultureInfo.InvariantCulture);
        settings["rest"] = r.ToString(CultureInfo.InvariantCulture);
        settings["water"] = w.ToString(CultureInfo.InvariantCulture);
        foreach (var pair in toggles)
            settings[pair.Key] = pair.Value.IsChecked == true ? "1" : "0";
        DialogResult = true;
    }
}
