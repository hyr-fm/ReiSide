using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal class Options : Window
{
    internal const int MinSize = 40, MaxSize = 250;
    internal event Action<int> PreviewSize;
    internal event Action ConnectionRequested;
    static readonly string[] Titles = { "桌面显示", "陪伴与提醒", "每日作息", "关于" };
    readonly StackPanel[] pages = new StackPanel[Titles.Length];
    readonly Button[] tabs = new Button[Titles.Length];
    readonly ScrollViewer scroll=new ScrollViewer();
    private static readonly Brush Ink = Paint(0x172D45), Muted = Paint(0x52677D),
        Accent = Paint(0x3D628B), Line = Paint(0xDBE4ED), Tint = Paint(0xE8EFF7),
        Warn = Paint(0xA53846);

    private readonly Dictionary<string, string> settings;
    private readonly Dictionary<string, CheckBox> toggles = new Dictionary<string, CheckBox>();
    private readonly Slider scale, opacity;
    private readonly ComboBox freq = new ComboBox(), displayMode = new ComboBox();
    private readonly ComboBox voicePace = new ComboBox { Name="voicePace" };
    private readonly ComboBox outfit = new ComboBox { Name="outfit", Height=32, VerticalContentAlignment=VerticalAlignment.Center };
    private readonly ComboBox hood = new ComboBox {
        Name="hood", ItemsSource=new[]{"戴上帽子","放下帽子"}, Width=96, Height=32,
        Margin=new Thickness(8,0,0,0), VerticalContentAlignment=VerticalAlignment.Center
    };
    private readonly Image portrait = new Image { Name="outfitPreview", Height=136, Stretch=Stretch.Uniform };

    private readonly TextBox rest, water;
    private readonly TextBlock hint, watchHint;
    private readonly TextBox lunchStart,lunchEnd,nightStart,nightEnd;
    private readonly TextBlock scheduleHint;
    private const string TimeHelp = "按本机时间填写，可跨零点。起止时间相同可关闭该时段。";
    private readonly WrapPanel timers;
    private readonly Button connectionButton;
    private const string Limits = "间隔可设为 1 至 240 分钟";

    public Options(Dictionary<string, string> values)
    {
        if (values == null) throw new ArgumentNullException("values");
        settings = values;
        Title = CompanionName.Product + " · 设置";
        FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        FontSize = 14;
        Foreground = Ink;
        Background = Paint(0xF3F6FA);
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = Portrait;
        SizeToContent = SizeToContent.Height;
        Width = Math.Min(468, SystemParameters.WorkArea.Width - 12);
        MinWidth = Math.Min(328, Width);
        MaxHeight = Math.Max(180, SystemParameters.WorkArea.Height - 20);
        MinHeight = Math.Min(300, MaxHeight);

        var root = new DockPanel { Background=Background };
        var nav=new Grid { Margin = new Thickness(16,14,16,0) };
        for(int i=0;i<Titles.Length;i++){
            int index=i;
            pages[i] = new StackPanel();
            tabs[i]=ActionButton(Titles[i],false);
            tabs[i].MinWidth=0;
            tabs[i].FontSize=13;
            nav.ColumnDefinitions.Add(new ColumnDefinition {
                Width = new GridLength(Titles[i].Length + 1, GridUnitType.Star)
            });
            Grid.SetColumn(tabs[i],i);
            tabs[i].Padding = new Thickness(2, 4, 2, 4);
            tabs[i].Click+=delegate{Page(index);};
            nav.Children.Add(tabs[i]);
            pages[i].Margin=new Thickness(16,12,16,4);
        }
        DockPanel.SetDock(nav,Dock.Top);root.Children.Add(nav);
        var body = pages[0];

        var identity = new DockPanel { Margin = new Thickness(3,0,3,10) };
        var version = Text("v" + typeof(Options).Assembly.GetName().Version.ToString(3), Muted, 13);
        version.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(version,Dock.Right);
        identity.Children.Add(version);
        identity.Children.Add(Text(CompanionName.Product, Ink, 18, true));
        body.Children.Add(identity);
        AddWardrobe(body);
        var display = Section(body);
        display.Children.Add(Text("桌面显示", Ink, 16, true));
        scale = Range(display, "scale", "大小", MinSize);
        display.Children.Add(Text("拖动即可预览，右侧显示站立高度。取消可还原。", Muted, 12));
        opacity = Range(display, "opacity", "不透明度", 40);
        display.Children.Add(new Border { Background = Line, Height = 1, Margin = new Thickness(0, 9, 0, 6) });
        Choice(display, "显示方式", displayMode, DisplayModes.Labels);
        AutomationProperties.SetName(displayMode, "显示方式");
        var displayHint = Text("", Muted, 12);
        displayMode.SelectionChanged += delegate {
            switch ((DisplayMode)displayMode.SelectedIndex)
            {
                case DisplayMode.Normal: displayHint.Text = "与普通窗口一样，可能被其他窗口挡住。"; break;
                case DisplayMode.HideOnFullscreen: displayHint.Text = "所在屏幕有前台全屏窗口时隐藏，退出全屏后恢复。"; break;
                case DisplayMode.AlwaysOnTop: displayHint.Text = "尽量显示在全屏窗口上方。独占全屏时可能看不到。"; break;
            }
        };
        display.Children.Add(displayHint);
        display.Children.Add(Switch("hideShortcut", Pet.HideShortcut + "  暂时隐藏或显示"));
        display.Children.Add(Switch("startup", "开机启动"));

        var mouse = Section(body);
        var pass = Switch("pass", "鼠标穿透", true);
        mouse.Children.Add(pass);
        var explain = Text("开启后可直接点击她身后的窗口。陪看时也能从托盘随时开关。", Muted, 13);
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
        keys.Children.Add(Text("轻点她会回应。快速双击只打开快捷聊天。连点从第三下起，每点一下换一句。右键可选聊天或互动。拖到边缘松手贴紧，滚轮缩放。右键托盘图标可调整显示。", Ink, 13));
        mouse.Children.Add(keys);

        body=pages[1];
        var care=Section(body);
        care.Children.Add(Text("陪伴",Ink,16,true));
        Choice(care,"主动关心",freq,new[]{"安静 · 只保留工作提醒","陪伴 · 30–60 分钟","亲近 · 15–30 分钟","活泼 · 6–14 分钟"});
        care.Children.Add(Text("没回应时，她会逐渐少说话。说「退出安静模式」可恢复原来的频率。",Muted,12));
        var speech=Section(body);
        var sound=Switch(LocalVoice.Setting,"播放本地日语短句",true);
        speech.Children.Add(sound);
        var greet=Switch(LocalVoice.Startup,"启动时语音问候");
        speech.Children.Add(greet);
        var farewell=Switch(LocalVoice.OnExit,"退出时语音告别");
        speech.Children.Add(farewell);
        Choice(speech,"互动间隔",voicePace,new[]{"舒缓 · 30 秒","自然 · 5 秒","积极 · 上一句播完即可"});
        RoutedEventHandler toggleSpeech=delegate{greet.IsEnabled=farewell.IsEnabled=voicePace.IsEnabled=sound.IsChecked==true;};
        sound.Checked+=toggleSpeech;sound.Unchecked+=toggleSpeech;toggleSpeech(null,null);
        int extra=LocalVoice.ExternalCount();
        string clips="内置 "+LocalVoice.BuiltInCount+" 个语音文件。"+
            (extra>0?"另识别 "+extra+" 个外部文件，同名优先。":"");
        speech.Children.Add(Text(clips+"启动问候遵守免打扰。安静或免打扰时仍会播放退出告别，可单独关闭。",Muted,12));
        var reminders = Section(body);
        var enabled = Switch("remind", "工作提醒", true);
        reminders.Children.Add(enabled);
        timers = new WrapPanel { ItemWidth = 169, Margin = new Thickness(0, 3, 0, 4) };
        rest = Minutes("rest", "休息");
        water = Minutes("water", "喝水");
        reminders.Children.Add(timers);
        hint = Text(Limits, Muted, 12);
        reminders.Children.Add(hint);
        var watch = Switch("remindWhileWatching", "陪看时照常提醒");
        reminders.Children.Add(watch);
        watchHint = Text("", Muted, 12);
        reminders.Children.Add(watchHint);
        watch.Checked += RefreshTimers;
        watch.Unchecked += RefreshTimers;
        enabled.Checked += RefreshTimers;
        enabled.Unchecked += RefreshTimers;
        rest.TextChanged += ClearError;
        water.TextChanged += ClearError;

#if MEDIA_SESSIONS
        var video=Section(body);
        video.Children.Add(Switch(VideoSessions.Setting,"增强视频识别",true));
        video.Children.Add(Text("帮助识别浏览器和网盘中的视频。只在本机核对播放会话、时长、进度、解码活动和屏幕常亮请求，不读取标题、画面或声音。关闭后只识别系统标为视频的播放。",Muted,12));
#endif
        var apps=Section(body);
        apps.Children.Add(Switch(AppActivity.Setting,"识别前台应用类别（L1）",true));
        apps.Children.Add(Text("默认关闭，保存后生效。办公时安静读书，游戏时淡化。",Ink,13));
        var privacy=Text("仅在本机按进程名判断类别、停留时长和切换。不读窗口标题、文件内容、聊天或键入文字，不截图，不保存或上传使用记录。",Muted,12);
        privacy.Margin=new Thickness(0,5,0,0);
        apps.Children.Add(privacy);

        var connection=Section(body);
        var row = new DockPanel();
        connectionButton=ActionButton("AI 连接…",false);
        connectionButton.Name="ConnectionSettings";
        connectionButton.Background=Tint;
        connectionButton.MinWidth=98;
        connectionButton.Click+=delegate{if(ConnectionRequested!=null)ConnectionRequested();};
        DockPanel.SetDock(connectionButton,Dock.Right);row.Children.Add(connectionButton);
        row.Children.Add(Text("对话设置",Ink,16,true));connection.Children.Add(row);
        connection.Children.Add(Text("默认在本机聊天。连接方式和分享范围在这里单独保存。",Muted,12));
        var rhythm=Section(pages[2]);
        rhythm.Children.Add(Text("每日作息",Ink,16,true));
        rhythm.Children.Add(Text("午休时会小睡，夜里会犯困。平时她会留在你放好的位置，读书、托腮或抱膝。",Muted,12));
        scheduleHint=Text(TimeHelp,Muted,12);
        TimeRow(rhythm,"lunch","午休",out lunchStart,out lunchEnd);
        TimeRow(rhythm,"night","夜间",out nightStart,out nightEnd);
        scheduleHint.Margin=new Thickness(0,6,0,0);
        rhythm.Children.Add(scheduleHint);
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
        Height=Math.Min(MaxHeight,708);
        Content = root;
        Populate(values);
        Page(0);
        scale.ValueChanged += delegate {
            if (PreviewSize != null) PreviewSize((int)Math.Round(scale.Value));
        };
    }

    private void AddWardrobe(Panel page)
    {
        var row=new DockPanel();
        RenderOptions.SetBitmapScalingMode(portrait,BitmapScalingMode.HighQuality);
        row.Children.Add(new Border {
            Width=74, Background=Paint(0xF0F5FA), CornerRadius=new CornerRadius(8),
            Padding=new Thickness(4,6,4,6), Margin=new Thickness(0,0,14,0), Child=portrait
        });
        var controls=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        controls.Children.Add(Text("衣柜",Ink,16,true));
        outfit.ItemsSource=OutfitChoice.All;
        var selection=new DockPanel { Margin=new Thickness(0,8,0,6) };
        AutomationProperties.SetName(outfit,"选择服装");
        AutomationProperties.SetName(hood,"牛角扣大衣的帽子");
        DockPanel.SetDock(hood,Dock.Right);
        selection.Children.Add(hood);
        selection.Children.Add(outfit);
        controls.Children.Add(selection);
        var caption=Text("",Muted,12);
        controls.Children.Add(caption);
        row.Children.Add(controls);
        Section(page).Children.Add(row);

        Action preview=delegate {
            var item=(OutfitChoice)outfit.SelectedItem;
            if(item==null)return;
            int id=OutfitChoice.WithHood(item.Id,hood.SelectedIndex==1);
            portrait.Source=OutfitChoice.Portrait(id);
            AutomationProperties.SetName(portrait,Wardrobe.NameOf(id)+"站姿预览");
            hood.Visibility=item.Id==4?Visibility.Visible:Visibility.Collapsed;
            caption.Text=id==Wardrobe.RadioFila?"蓝白运动外套，搭配竖条纹长裙和运动鞋。":id==Wardrobe.McEva?"白色高领衫、棕色百褶裙和黑色长靴。":id==Wardrobe.Chibi?"拿着零号机玩偶的 Q 版校服":"保存后换上所选服装。";
        };
        outfit.SelectionChanged+=delegate{preview();};
        hood.SelectionChanged+=delegate{preview();};
    }

    // Keep the ICO decoder on the frame so WPF can pick the small and large window icons.
    private static readonly BitmapFrame Portrait = ReadPortrait();
    private static BitmapFrame ReadPortrait()
    {
        using (var stream = typeof(Options).Assembly.GetManifestResourceStream("rei.ico"))
        {
            var frames = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
            var largest = frames[0];
            foreach (var frame in frames)
                if (frame.PixelWidth > largest.PixelWidth) largest = frame;
            return largest;
        }
    }

    private readonly Expander licenseDetails = new Expander();
    private void AddAboutPage(Panel page)
    {
        var header = new DockPanel();
        Section(page).Children.Add(header);
        var avatar = new Image {
            Source = Portrait, Width = 48, Height = 48,
            Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(avatar, BitmapScalingMode.HighQuality);
        header.Children.Add(avatar);
        var product = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(product);
        product.Children.Add(Text(CompanionName.Project, Accent, 23, true));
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
        terms.Children.Add(Text("个人使用永久免费，禁止商用", Warn, 16, true));
        var notice = Text("可自行修改并向原项目提交改进。未经许可请勿另行发布。\n" +
            "禁止倒卖、付费分发、捆绑销售和广告变现。\n" +
            "如遇售卖，请向交易平台举报。\n" +
            "发生侵权时，相关权利人保留依法追究法律责任的权利。\n" +
            "非官方同人作品。角色、原作和配音等权利归各权利人。", Muted, 13);
        notice.LineHeight = 21;
        notice.Margin = new Thickness(0, 6, 0, 0);
        terms.Children.Add(notice);
        using (var reader = new System.IO.StreamReader(typeof(Options).Assembly.GetManifestResourceStream("LICENSE")))
        {
            var fullText = Text(reader.ReadToEnd().Trim(), Ink, 13);
            fullText.LineHeight = 21;
            fullText.Margin = new Thickness(0, 8, 0, 0);
            licenseDetails.Header = "查看完整许可";
            licenseDetails.Foreground = Accent;
            licenseDetails.FontSize = 14;
            licenseDetails.Margin = new Thickness(0, 10, 0, 0);
            licenseDetails.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            licenseDetails.Content = fullText;
            terms.Children.Add(licenseDetails);
        }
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
            if(Titles[i]=="关于"){
                licenseDetails.IsExpanded=true;
                UpdateLayout();
                var fullText=licenseDetails.Content as TextBlock;
                if(fullText==null || !fullText.IsVisible || fullText.ActualWidth<=0 ||
                   !fullText.Text.Contains("六、侵权与法律责任") || !fullText.Text.Contains("依法追究法律责任"))
                    throw new Exception("Missing license in About");
                licenseDetails.IsExpanded=false;
                UpdateLayout();
            }
            if(i==0){
                var original=OutfitChoice.Read(settings);
                if(outfit.SelectedItem!=original)throw new Exception("settings outfit");
                var radio=OutfitChoice.ForArt(Wardrobe.RadioFila);
                outfit.SelectedItem=radio;
                portrait.BringIntoView();UpdateLayout();
                if(portrait.Source!=OutfitChoice.Portrait(radio.Id)||OutfitChoice.Read(settings)!=original)
                    throw new Exception("settings outfit preview");
                Verification.Capture((FrameworkElement)Content,"settings-wardrobe.png");
                if(!TrySave()||settings["outfit"]!="radio-fila")throw new Exception("settings outfit save");
                outfit.SelectedItem=original;
                Populate(new Dictionary<string,string>(settings));
                if(outfit.SelectedItem!=radio||portrait.Source!=OutfitChoice.Portrait(radio.Id))
                    throw new Exception("settings outfit reload");
            }
            if(i==1)connectionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if(opened!=1)throw new Exception("connection entry in settings");
    }

    private static void Choice(Panel parent,string label,ComboBox options,string[] items){
        var row=new DockPanel{Margin=new Thickness(0,7,0,6)};
        var title=Text(label,Ink,14);title.Width=86;row.Children.Add(title);
        options.ItemsSource=items;options.Height=30;options.VerticalContentAlignment=VerticalAlignment.Center;
        row.Children.Add(options);parent.Children.Add(row);
    }
    internal static Brush Paint(int rgb)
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
        var toggle = Toggle(key, label, heading);
        toggles.Add(key, toggle);
        return toggle;
    }

    private static CheckBox Toggle(string key, string label, bool heading = false)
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
        return toggle;
    }

    private void TimeRow(Panel parent,string key,string label,out TextBox start,out TextBox end)
    {
        var row=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,0) };
        var name=Text(label,Ink,14);name.Width=64;row.Children.Add(name);
        start=TimeField(key+"Start",label+"开始");end=TimeField(key+"End",label+"结束");
        row.Children.Add(start);
        var to=Text("至",Muted,13);to.Margin=new Thickness(10,0,10,0);
        row.Children.Add(to);row.Children.Add(end);parent.Children.Add(row);
    }

    private TextBox TimeField(string key,string label)
    {
        var field=new TextBox { Name=key,Width=68,Height=29,TextAlignment=TextAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Paint(0xABBDCF),Foreground=Ink,
            ToolTip="24 小时制，如 08:30" };
        AutomationProperties.SetName(field,label+"时间");
        field.TextChanged+=delegate{scheduleHint.Text=TimeHelp;scheduleHint.Foreground=Muted;};
        return field;
    }

    private bool ReadSchedule(out DailySchedule schedule)
    {
        schedule=null;
        var fields=new[]{lunchStart,lunchEnd,nightStart,nightEnd};
        var times=new int[fields.Length];
        for(int i=0;i<fields.Length;i++){
            if(!DailySchedule.TryTime(fields[i].Text,out times[i]))
                return ScheduleError(fields[i],"请用 24 小时制填写"+AutomationProperties.GetName(fields[i])+"，如 08:30。");
        }
        schedule=new DailySchedule(times[0],times[1],times[2],times[3]);
        if(schedule.Lunch.Overlaps(schedule.Night))
            return ScheduleError(lunchStart,"午休和夜间不能重叠。请检查两个时段的起止时间。");
        return true;
    }

    private bool ScheduleError(TextBox field,string message)
    {
        Page(2);scheduleHint.Text=message;scheduleHint.Foreground=Warn;
        field.Focus();field.SelectAll();scheduleHint.BringIntoView();
        return false;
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

    internal static Button ActionButton(string caption, bool primary)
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
        var watch = toggles["remindWhileWatching"];
        watch.IsEnabled = timers.IsEnabled;
        watch.Opacity = timers.Opacity = timers.IsEnabled ? 1 : 0.6;
        watchHint.Text = watch.IsChecked == true
            ? "播放时也会显示提醒卡片。她会继续抱膝坐着。"
            : "播放时只显示小标记，暂停或结束后再展开卡片。";
        watchHint.Visibility = timers.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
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

    internal static bool ReadSwitch(Dictionary<string, string> data, string key)
    {
        if (key == AppActivity.Setting) return AppActivity.Allowed(data);
        bool off = key == "pass" || key == "startup" || key == "hoodDown" || key == "remindWhileWatching";
        return Read(data, key, off ? 0 : 1, 0, 1) == 1;
    }

    private void Populate(Dictionary<string, string> data)
    {
        scale.Value = Read(data, "scale", 100, MinSize, MaxSize);
        opacity.Value = Read(data, "opacity", 100, 40, 100);
        displayMode.SelectedIndex = (int)DisplayModes.Read(data);
        foreach (var pair in toggles) pair.Value.IsChecked = ReadSwitch(data, pair.Key);
        hood.SelectedIndex=ReadSwitch(data,"hoodDown")?1:0;
        outfit.SelectedItem=OutfitChoice.Read(data);
        rest.Text = Read(data, "rest", 45, 1, 240).ToString();
        water.Text = Read(data, "water", 90, 1, 240).ToString();
        var schedule=DailySchedule.Load(data);
        lunchStart.Text=DailySchedule.Format(schedule.Lunch.Start);
        lunchEnd.Text=DailySchedule.Format(schedule.Lunch.End);
        nightStart.Text=DailySchedule.Format(schedule.Night.Start);
        nightEnd.Text=DailySchedule.Format(schedule.Night.End);
        freq.SelectedIndex=Read(data,"talk",1,0,3);
        voicePace.SelectedIndex=LocalVoice.ReadPace(data);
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
        if (TrySave()) DialogResult = true;
    }

    private bool TrySave()
    {
        int r, w;
        if (!Interval(rest, 45, out r) || !Interval(water, 90, out w)) return false;
        DailySchedule schedule;
        if(!ReadSchedule(out schedule))return false;
        schedule.Save(settings);
        settings["talk"]=freq.SelectedIndex.ToString();
        settings[LocalVoice.Pace]=voicePace.SelectedIndex.ToString(CultureInfo.InvariantCulture);
        settings["scale"] = scale.Value.ToString("0", CultureInfo.InvariantCulture);
        settings["opacity"] = opacity.Value.ToString("0", CultureInfo.InvariantCulture);
        DisplayModes.Write(settings, (DisplayMode)displayMode.SelectedIndex);
        settings["rest"] = r.ToString(CultureInfo.InvariantCulture);
        settings["water"] = w.ToString(CultureInfo.InvariantCulture);
        settings["hoodDown"]=hood.SelectedIndex==1?"1":"0";
        settings["outfit"]=((OutfitChoice)outfit.SelectedItem).Key;
        foreach (var pair in toggles)
            settings[pair.Key] = pair.Value.IsChecked == true ? "1" : "0";
        return true;
    }
}
