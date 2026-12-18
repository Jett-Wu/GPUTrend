using System;
using static LabMon.Locale;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static LabMon.Ui;

namespace LabMon
{
    sealed class HostButton : Button
    {
        readonly TextBlock name, metric;
        readonly Border dot = Box(null, "Muted", 4).WithSize(7, 7);
        readonly Trend trend;
        readonly Server server;
        string state;

        public HostButton(Server server, bool compact)
        {
            SetResourceReference(StyleProperty, typeof(Button));
            this.server = server;
            name = Text(server.DisplayName, compact ? 12 : 14, "Ink", true);
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Margin = new Thickness(9, 2, 9, 2);
            Padding = new Thickness(compact ? 2 : 12, 10, compact ? 2 : 12, 10);
            var glyph = Ui.Icon(server.IsLocal ? "system" : "server", 17, "Sub");
            var stack = new StackPanel();
            if (compact)
            {
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
                name.TextAlignment = TextAlignment.Center;
                stack.Children.Add(glyph);
                stack.Children.Add(name.Gap(0, 3));
                dot.HorizontalAlignment = HorizontalAlignment.Right;
                dot.VerticalAlignment = VerticalAlignment.Top;
                var box = new Grid();
                box.Children.Add(stack);
                box.Children.Add(dot.Gap(0, 0, 2));
                Content = box;
            }
            else
            {
                var line = new DockPanel();
                line.Children.Add(glyph.Gap(0, 0, 8));
                DockPanel.SetDock(dot, Dock.Right);
                line.Children.Add(dot.Gap(6));
                line.Children.Add(name);
                stack.Children.Add(line);
                metric = Text(server.Endpoint, 12, "Muted");
                trend = new Trend { Mini = true, Height = 20, Width = 68, IsHitTestVisible = false };
                stack.Children.Add(Pair(metric, trend).Gap(0, 5));
                Content = stack;
            }
        }

        public void Select(bool active)
        {
            if (active) Color(this, BackgroundProperty, "Selected");
            else ClearValue(BackgroundProperty);
            Color(name, TextBlock.ForegroundProperty, active ? "Accent" : "Ink");
        }

        public void Update(MonitorSession session)
        {
            string next = session?.State ?? (server.RequireToken && string.IsNullOrEmpty(server.Token) ? "authRequired" : "");
            bool changed = state != next;
            if (changed)
            {
                state = next;
                bool failed = state == "offline" || state == "readFailed" || state == "stale";
                Color(dot, Border.BackgroundProperty, state == "live" ? "Online" : failed ? "Danger" : "Muted");
                dot.Visibility = state == "" ? Visibility.Hidden : Visibility.Visible;
                Tip(this, server.DisplayName + " · " + server.Endpoint + (state == "" ? "" : " · " + T(state)));
            }
            if (trend == null) return;
            var history = session?.History;
            var sample = history?.Latest;
            bool live = state == "live" && sample != null;
            trend.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
            if (!live)
            {
                metric.Text = state == "" ? server.Endpoint : T(state);
                return;
            }
            if (!changed && trend.End == history.End) return;
            Gpu busiest = null;
            foreach (var gpu in sample.gpu)
                if (gpu.util.HasValue && (busiest == null || gpu.util > busiest.util)) busiest = gpu;
            string label = busiest == null ? "CPU" : sample.gpu.Length == 1 ? "GPU" : "GPU " + busiest.i;
            metric.Text = label + "  " + Fmt.N(busiest?.util ?? sample.cpu.busy, "0.#") + "%";
            trend.Update(history, busiest != null && history.Cards.TryGetValue(busiest.i, out var series) ? series[0] : history.Cpu);
        }
    }

    public sealed class MainForm : Window
    {
        readonly Store store;
        Settings settings;
        readonly MonitorClient client = new MonitorClient();
        readonly Grid shell = new Grid(), rail = new Grid();
        readonly StackPanel nav = new StackPanel(), foot = new StackPanel(), page = new StackPanel { MaxWidth = 1510 };
        readonly ScrollViewer serverList;
        readonly Border side, footer;
        readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        readonly TextBlock status = Text("", 12, "Accent", true), meta = Text("", 13, "Sub"), title = Text("", 30, "Ink", true);
        readonly StackPanel actions = Row();
        readonly TextBlock notice = Text("", 13, "Accent", true);
        readonly Border noticePopup;
        readonly StackPanel heading = new StackPanel();
        readonly Button retry, pauseButton, switcher, settingsButton, languageButton, compact;
        Rect previousBounds;
        bool wasMaximized;
        readonly Dictionary<Server, HostButton> hosts = new Dictionary<Server, HostButton>();
        readonly Border topWrap;
        readonly TextBlock welcomeCaption = Caption("connections", 22, "Ink", true);
        readonly DispatcherTimer noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        readonly ContentControl body = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        readonly Border pill;
        Server current;
        MonitorSession selected;
        readonly Dictionary<Server, MonitorSession> sessions = new Dictionary<Server, MonitorSession>();
        Dashboard dashboard;
        bool narrow, closing, loadFailed, minimized;
        string view = "", messageDetail;
        Func<string> noticeText;

        public MainForm(Store profiles = null)
        {
            SetResourceReference(StyleProperty, typeof(Window));
            store = profiles ?? new Store();
            Exception loadError = null;
            try
            { settings = store.Load(); }
            catch (Exception ex) { settings = new Settings(); loadFailed = true; loadError = ex; }
            Locale.Select(settings.Language);
            Language = XmlLanguage.GetLanguage(Locale.Code);
            Theme(settings.Theme);
            Bind(this, TitleProperty, "appTitle");
            Width = Math.Min(1230, SystemParameters.WorkArea.Width);
            Height = Math.Min(850, SystemParameters.WorkArea.Height);
            SetMinimumSize();
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            UseLayoutRounding = true;
            Color(this, BackgroundProperty, "Canvas");
            Color(this, ForegroundProperty, "Ink");
            TitleBar(this);
            Color(shell, Panel.BackgroundProperty, "Canvas");
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(214) });
            shell.ColumnDefinitions.Add(new ColumnDefinition());
            side = Box(rail, "Sidebar", 0);
            side.BorderThickness = new Thickness(0, 0, 1, 0);
            Color(side, Border.BorderBrushProperty, "Line");
            Add(shell, side);
            rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rail.RowDefinitions.Add(new RowDefinition());
            rail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            serverList = new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            serverList.SetResourceReference(ScrollViewer.TemplateProperty, "DashboardScrollTemplate");
            footer = Box(foot, "Sidebar", 0);
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            Color(footer, Border.BorderBrushProperty, "Line");
            footer.Padding = new Thickness(0, 7, 0, 0);
            var center = new Grid();
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            center.RowDefinitions.Add(new RowDefinition());
            switcher = Button("switchServer", () => switcher.ContextMenu.IsOpen = true, "server");
            switcher.ContextMenu = PopupMenu(switcher);
            switcher.ContextMenu.Opened += (_, __) => FillServerMenu();
            compact = Button("", ToggleCompact);
            actions.Children.Add(compact);
            pauseButton = Button("pause", TogglePause, "pause");
            actions.Children.Add(pauseButton);
            settingsButton = Button("settings", () => Edit(current), "edit", "Surface", "Ink", true);
            actions.Children.Add(settingsButton.Gap(5));
            languageButton = Button("language", () => languageButton.ContextMenu.IsOpen = true, "globe");
            var languages = PopupMenu(languageButton);
            languages.MinWidth = 178;
            foreach (var code in new[] { "system" }.Concat(Locale.Codes))
            {
                var item = new MenuItem { Tag = code, IsCheckable = true };
                if (code == "system") { Bind(item, HeaderedItemsControl.HeaderProperty, "system"); item.Margin = new Thickness(0, 0, 0, 4); }
                else { item.Header = NativeName(code); item.Language = XmlLanguage.GetLanguage(code); }
                item.Click += (_, __) => ChangeLanguage(code);
                languages.Items.Add(item);
            }
            languages.Opened += (_, __) => {
                foreach (var item in languages.Items.OfType<MenuItem>()) item.IsChecked = (string)item.Tag == settings.Language;
            };
            languageButton.ContextMenu = languages;
            pill = Box(Row(Box(null, "Accent", 5).WithSize(6, 6), status.Gap(6)), "Soft", 12);
            pill.Padding = new Thickness(9, 4, 9, 4);
            pill.VerticalAlignment = VerticalAlignment.Center;
            var identity = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
            DockPanel.SetDock(pill, Dock.Right);
            identity.Children.Add(pill.Gap(10));
            identity.Children.Add(title);
            heading.Children.Add(identity);
            retry = Button("retry", Retry, "refresh", "Soft", "Sub");
            retry.Visibility = Visibility.Collapsed;
            var main = new Grid();
            main.Children.Add(welcomeCaption);
            main.Children.Add(heading);
            var buttons = Row(switcher, retry, actions.Gap(4), languageButton.Gap(5));
            var header = new StackPanel();
            header.Children.Add(Pair(main, buttons));
            header.Children.Add(meta.Gap(0, 2));
            topWrap = Box(header, "Canvas", 0);
            topWrap.BorderThickness = new Thickness(0, 0, 0, 1);
            Color(topWrap, Border.BorderBrushProperty, "Line");
            Add(center, topWrap);
            scroll.SetResourceReference(ScrollViewer.TemplateProperty, "DashboardScrollTemplate");
            scroll.Content = page;
            Add(center, scroll, 0, 1);
            Add(shell, center, 1);
            Content = shell;
            notice.TextWrapping = TextWrapping.Wrap;
            noticePopup = Box(notice, "Surface", 8, 10, "Line");
            noticePopup.HorizontalAlignment = HorizontalAlignment.Right;
            noticePopup.VerticalAlignment = VerticalAlignment.Bottom;
            noticePopup.Margin = new Thickness(14);
            noticePopup.IsHitTestVisible = false;
            noticePopup.Visibility = Visibility.Collapsed;
            Add(center, noticePopup, 0, 1);
            Deactivated += (_, __) => dashboard?.EndInspection();
            PreviewKeyDown += HandleShortcuts;
            AllowDrop = true;
            PreviewDragOver += (_, e) => {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Effects = !Topmost && SingleFile(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            PreviewDrop += (_, e) => {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled = true;
                if (!Topmost && SingleFile(e) is string file) ImportFile(file);
            };
            page.Children.Add(body);
            scroll.ScrollChanged += (_, e) => { if (e.ViewportWidthChange != 0) LayoutShell(); };
            SizeChanged += (_, __) => LayoutShell();
            StateChanged += (_, __) =>
            {
                if (WindowState == WindowState.Minimized)
                { minimized = true; foreach (var session in sessions.Values) session.Stop(); }
                else if (minimized)
                {
                    minimized = false;
                    foreach (var session in sessions.Values) { session.Start(); Display(session, false); }
                }
            };
            noticeTimer.Tick += (_, __) => { noticeTimer.Stop(); noticePopup.Visibility = Visibility.Collapsed; noticeText = null; };
            Loaded += (_, __) => { LayoutShell(); SelectServer(settings.Servers.FirstOrDefault()); if (loadError != null) Note(() => T("loadConfigError", Describe(loadError))); };
            SystemEvents.UserPreferenceChanged += SystemThemeChanged;
            Closed += (_, __) => { closing = true; noticeTimer.Stop(); foreach (var session in sessions.Values) session.Stop(); client.Dispose(); SystemEvents.UserPreferenceChanged -= SystemThemeChanged; };
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        static void UpdateFrame(Window w) { var h = new WindowInteropHelper(w).Handle; if (h != IntPtr.Zero) { int v = Dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref v, 4); } }
        public static void TitleBar(Window w) { w.SourceInitialized += (_, __) => UpdateFrame(w); }
        void SystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (closing) return;
            Dispatcher.BeginInvoke(new Action(() => {
                if (closing) return;
                if (e.Category == UserPreferenceCategory.Locale && settings.Language == "system") ApplyLanguage();
                if (settings.Theme == "system") ApplyTheme();
            }));
        }
        void ChangeLanguage(string code)
        {
            if (code == settings.Language) return;
            settings.Language = code;
            ApplyLanguage();
            if (!loadFailed)
            {
                try { store.Save(settings); return; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
            }
            Note(() => T("languageSession"));
        }
        void ApplyLanguage()
        {
            Locale.Select(settings.Language);
            Language = XmlLanguage.GetLanguage(Locale.Code);
            title.Text = current?.DisplayName ?? "";
            title.ToolTip = current?.DisplayName;
            if (view != "login") meta.Text = current?.Endpoint ?? "";
            DrawRail();
            if (noticePopup.IsVisible && noticeText != null) notice.Text = noticeText();
            dashboard?.RefreshLanguage();
            if (selected != null) Display(selected, true);
        }
        void ApplyTheme()
        {
            Theme(settings.Theme);
            UpdateFrame(this);
            DrawRail();
            dashboard?.RefreshPalette();
            (body.Content as CompactPanel)?.Refresh(selected.History);
        }
        void LayoutShell()
        {
            bool small = Topmost || ActualWidth < 980;
            if (narrow != small || rail.Children.Count == 0)
            {
                narrow = small;
                SetButtonContent(switcher, "switchServer", "server", iconOnly: true);
                SetButtonContent(retry, "retry", "refresh", iconOnly: narrow);
                SetButtonContent(settingsButton, "settings", "edit", iconOnly: narrow);
                SetButtonContent(languageButton, "language", "globe", iconOnly: narrow);
                UpdateActions();
                DrawRail();
            }
            double pad = ActualWidth < 700 ? 14 : ActualWidth < 1100 ? 23 : 33;
            title.FontSize = Topmost ? 18 : ActualWidth < 680 ? 21 : 26;
            shell.ColumnDefinitions[0].Width = new GridLength(Topmost ? 0 : narrow ? 68 : 228);
            topWrap.Padding = Topmost ? new Thickness(14, 7, 8, 7) : new Thickness(pad, 15, pad, 14);
            page.Margin = Topmost ? new Thickness(16, 9, 16, 14) : new Thickness(pad, 16, pad, 22);
        }
        void SetMinimumSize()
        {
            MinWidth = Math.Min(470, SystemParameters.WorkArea.Width);
            MinHeight = Math.Min(390, SystemParameters.WorkArea.Height);
        }
        void ToggleCompact()
        {
            if (current == null || (!Topmost && view == "login")) return;
            if (!Topmost)
            {
                if (view == "data") selected.View.Offset = scroll.VerticalOffset;
                wasMaximized = WindowState == WindowState.Maximized;
                previousBounds = RestoreBounds;
                WindowState = WindowState.Normal;
                Topmost = true;
                ResizeMode = ResizeMode.CanMinimize;
                MinWidth = MinHeight = 0;
                Width = Math.Min(414, SystemParameters.WorkArea.Width);
                Height = Math.Min(248, SystemParameters.WorkArea.Height);
                Left = previousBounds.Right - Width;
                scroll.ScrollToTop();
            }
            else
            {
                Topmost = false;
                ResizeMode = ResizeMode.CanResize;
                SetMinimumSize();
                Left = previousBounds.Left; Top = previousBounds.Top;
                Width = previousBounds.Width; Height = previousBounds.Height;
                if (wasMaximized) WindowState = WindowState.Maximized;
            }
            side.Visibility = settingsButton.Visibility = languageButton.Visibility =
                meta.Visibility = Topmost ? Visibility.Collapsed : Visibility.Visible;
            LayoutShell();
            UpdateActions();
            selected?.SetForeground(!Topmost);
            if (selected != null && view != "login") Display(selected, true);
        }
        void HandleShortcuts(object sender, KeyEventArgs e)
        {
            var modifiers = Keyboard.Modifiers;
            if ((modifiers == ModifierKeys.Control && e.Key == Key.M) || (Topmost && e.Key == Key.Escape))
            {
                if (!e.IsRepeat) ToggleCompact();
                e.Handled = true;
                return;
            }
            if (modifiers == ModifierKeys.Control && e.Key == Key.F && dashboard != null)
            {
                dashboard.FocusSearch();
                e.Handled = true;
            }
            if (e.Key != Key.Tab || (modifiers & ~ModifierKeys.Shift) != ModifierKeys.Control || settings.Servers.Count < 2) return;
            var list = settings.Servers;
            int step = modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            SelectServer(list[(list.IndexOf(current) + step + list.Count) % list.Count]);
            e.Handled = true;
        }
        void DrawRail()
        {
            bool showSwitcher = narrow && settings.Servers.Count > 1;
            switcher.Visibility = showSwitcher ? Visibility.Visible : Visibility.Collapsed;
            hosts.Clear();
            rail.Children.Clear();
            nav.Children.Clear();
            foot.Children.Clear();
            var brand = Row(Ui.Icon("logo", 36, "HeroCompute"));
            if (!narrow) brand.Children.Add(Text("GPU Trend", 23, "Ink", true).Gap(8));
            brand.Margin = narrow ? new Thickness(15, 20, 0, 22) : new Thickness(18, 22, 0, 24);
            Add(rail, brand);
            var add = Button("", () => Edit(null), "plus");
            Tip(add, T("addServer"));
            add.Padding = new Thickness(6);
            FrameworkElement cap = narrow ? (FrameworkElement)add : Pair(Caption("servers", 13, "Sub", true), add);
            cap.Margin = narrow ? new Thickness(12, 0, 12, 7) : new Thickness(18, 0, 13, 7);
            Add(rail, cap, 0, 1);
            foreach (var s in settings.Servers)
            {
                var b = hosts[s] = new HostButton(s, narrow);
                b.Click += (_, __) => SelectServer(s);
                b.Select(s == current);
                sessions.TryGetValue(s, out var session);
                b.Update(session);
                var menu = PopupMenu();
                var edit = new MenuItem { Header = T("editConnection") };
                edit.Click += (_, __) => Edit(s);
                menu.Items.Add(edit);
                b.ContextMenu = menu;
                nav.Children.Add(b);
            }
            Add(rail, serverList, 0, 2);
            foot.Children.Add(NavButton(T("import"), "import", Import));
            var export = NavButton(T("export"), "export", Export);
            export.IsEnabled = settings.Servers.Count > 0;
            foot.Children.Add(export);
            var modes = new UniformGrid { Columns = narrow ? 1 : 3, Rows = narrow ? 3 : 1 };
            var modeNames = new[] { "system", "light", "dark" };
            var icons = new[] { "system", "sun", "moon" };
            for (int i = 0; i < 3; i++)
            {
                string id = modeNames[i];
                bool active = settings.Theme == id;
                var b = Button("", () => { if (!active && Save(settings.Servers, id)) ApplyTheme(); }, icons[i], active ? "Surface" : "Soft", active ? "Accent" : "Sub");
                b.Padding = new Thickness(4);
                b.Margin = new Thickness(2);
                Tip(b, T(id));
                modes.Children.Add(b);
            }
            var theme = Box(modes, "Soft", 8, 1);
            theme.Margin = new Thickness(narrow ? 12 : 13, 8, narrow ? 12 : 13, 15);
            foot.Children.Add(theme);
            Add(rail, footer, 0, 3);
        }
        internal static ContextMenu PopupMenu(Button below = null)
        {
            var menu = new ContextMenu();
            menu.SetResourceReference(StyleProperty, "PopupMenu");
            if (below != null) { menu.PlacementTarget = below; menu.Placement = PlacementMode.Bottom; }
            return menu;
        }
        void FillServerMenu()
        {
            var menu = switcher.ContextMenu;
            menu.Items.Clear();
            foreach (var server in settings.Servers)
            {
                var item = new MenuItem { Header = server.DisplayName + "  ·  " + server.Endpoint, IsCheckable = true, IsChecked = server == current };
                item.Click += (_, __) => SelectServer(server);
                menu.Items.Add(item);
            }
        }
        Button NavButton(string label, string glyph, Action click)
        {
            var b = Button("", click);
            var icon = Ui.Icon(glyph, 18, "Sub");
            b.Content = narrow ? icon : Row(icon, Text(label, 14, "Ink").Gap(10));
            b.HorizontalContentAlignment = narrow ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            b.Margin = new Thickness(10, 1, 10, 2);
            Tip(b, label);
            return b;
        }
        bool Save(List<Server> servers, string theme = null)
        {
            if (loadFailed && MessageBox.Show(this, T("confirmReplace"), T("replaceConfig"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return false;
            var next = new Settings { Servers = servers, Theme = theme ?? settings.Theme, Language = settings.Language };
            try
            {
                store.Save(next);
                settings = next;
                loadFailed = false;
                return true;
            }
            catch (Exception ex) { Alert(T("saveError"), ex.Message); return false; }
        }
        void Edit(Server s)
        {
            var dialog = new ProfileDialog(this, s, settings.Servers);
            if (dialog.ShowDialog() == true)
                ApplyProfile(s, dialog.Deleted ? null : dialog.Result);
        }
        void ApplyProfile(Server previous, Server next)
        {
            var list = new List<Server>(settings.Servers);
            int index = list.IndexOf(previous);
            if (previous == null) list.Add(next);
            else if (next == null) list.RemoveAt(index);
            else list[index] = next;
            if (!Save(list)) return;

            if (previous != null && sessions.TryGetValue(previous, out var session))
            {
                sessions.Remove(previous);
                if (next != null && !session.NeedsLogin && previous.Address == next.Address &&
                    previous.RequireToken == next.RequireToken && (!next.RequireToken || previous.Token == next.Token) &&
                    previous.Legacy == next.Legacy && previous.SshTarget == next.SshTarget)
                {
                    session.Profile = next;
                    sessions[next] = session;
                    if (next.RememberAfterLogin && session.History.Latest != null) RememberLogin(next);
                    if (previous == current)
                    { current = next; title.Text = next.DisplayName; title.ToolTip = next.DisplayName; }
                    DrawRail();
                    return;
                }
                session.Stop();
                if (next != null && (!next.RequireToken || !string.IsNullOrEmpty(next.Token)))
                {
                    var replacement = new MonitorSession(next, client, Display);
                    sessions[next] = replacement;
                    if (session.Paused) replacement.TogglePause();
                    else if (previous != current && !minimized) replacement.Start();
                }
            }
            DrawRail();
            if (previous == null || previous == current)
                SelectServer(next ?? (list.Count == 0 ? null : list[Math.Min(index, list.Count - 1)]));
        }
        void Import()
        {
            var f = new OpenFileDialog { Title = T("importServers"), Filter = T("profilesFile") + " (*.txt;*.json)|*.txt;*.json|" + T("allFiles") + " (*.*)|*.*" };
            if (f.ShowDialog(this) == true)
                ImportFile(f.FileName);
        }
        void ImportFile(string path)
        {
            try
            {
                var profiles = Store.Import(Store.ReadText(path));
                var list = new List<Server>(settings.Servers);
                var keys = new HashSet<string>(list.Select(s => s.Address), StringComparer.OrdinalIgnoreCase);
                var added = profiles.Where(s => keys.Add(s.Address)).ToList();
                list.AddRange(added);
                int skipped = profiles.Count - added.Count;
                if (added.Count > 0)
                {
                    if (!Save(list)) return;
                    DrawRail();
                    if (current == null) SelectServer(added[0]);
                }
                Note(() => T("imported", added.Count) + (skipped > 0 ? " · " + T("duplicates", skipped) : ""));
            }
            catch (Exception ex) { Alert(T("importError"), ex.Message); }
        }
        void Export()
        {
            var f = new SaveFileDialog { Title = T("exportList"), FileName = "GPUTrend-servers.txt", Filter = T("textFile") + " (*.txt)|*.txt", DefaultExt = ".txt" };
            if (f.ShowDialog(this) != true)
                return;
            try
            { Store.AtomicWrite(f.FileName, Store.Export(settings.Servers)); Note(() => T("exported")); }
            catch (Exception ex) { Alert(T("exportError"), ex.Message); }
        }
        void Note(Func<string> text) { noticeTimer.Stop(); noticeText = text; notice.Text = text(); noticePopup.Visibility = Visibility.Visible; noticeTimer.Start(); }
        void Alert(string titleText, string message) => MessageBox.Show(this, message, titleText, MessageBoxButton.OK, MessageBoxImage.Information);
        void SelectServer(Server s)
        {
            if (s != null && s == current && view != "") return;
            if (selected != null && view == "data") selected.View.Offset = scroll.VerticalOffset;
            selected?.SetForeground(false);
            if (current != null && hosts.TryGetValue(current, out var old)) old.Select(false);
            selected = null;
            current = s;
            dashboard = null;
            view = "";
            retry.Visibility = Visibility.Collapsed;
            noticePopup.Visibility = Visibility.Collapsed;
            noticeTimer.Stop();
            noticeText = null;
            scroll.ScrollToTop();
            heading.Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
            meta.Visibility = s == null || Topmost ? Visibility.Collapsed : Visibility.Visible;
            welcomeCaption.Visibility = s == null ? Visibility.Visible : Visibility.Collapsed;
            title.Text = s?.DisplayName ?? "";
            title.ToolTip = s?.DisplayName;
            meta.Text = s?.Endpoint ?? "";
            meta.ToolTip = null;
            if (s == null) { Welcome(); return; }
            if (hosts.TryGetValue(s, out var item))
            {
                item.Select(true);
                item.BringIntoView();
            }
            if (s.RequireToken && string.IsNullOrEmpty(s.Token)) { Login(false); return; }
            if (!sessions.TryGetValue(s, out selected))
                sessions[s] = selected = new MonitorSession(s, client, Display);
            selected.SetForeground(!Topmost);
            if (!minimized) selected.Start();
            Display(selected, true);
            UpdateActions();
        }
        void Welcome()
        {
            UpdateActions();
            var layout = new StackPanel();
            var cover = new Grid { MinHeight = 211 };
            Color(cover, Panel.BackgroundProperty, "HeroSurface");
            var art = new Contours { HorizontalAlignment = HorizontalAlignment.Stretch, IsHitTestVisible = false };
            var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            mask.GradientStops.Add(new GradientStop(Colors.Black, .42));
            art.OpacityMask = mask;
            cover.Children.Add(art);
            var intro = new StackPanel { Margin = new Thickness(29, 24, 24, 26), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            intro.Children.Add(Box(Ui.Icon("server", 21, "HeroCompute"), "Surface", 9, 0, "HeroLine").WithSize(38, 38).AlignLeft());
            var welcomeTitle = Caption("welcome", 30, "HeroInk", true);
            welcomeTitle.TextWrapping = TextWrapping.Wrap;
            intro.Children.Add(welcomeTitle.Gap(0, 12));
            var subtitle = Caption("welcomeHint", 14, "HeroSub");
            subtitle.TextWrapping = TextWrapping.Wrap;
            intro.Children.Add(subtitle.Gap(0, 7));
            cover.Children.Add(intro);
            cover.SizeChanged += (_, __) => { art.Width = cover.ActualWidth * .68; art.HorizontalAlignment = HorizontalAlignment.Right; cover.Clip = new RectangleGeometry(new Rect(0, 0, cover.ActualWidth, cover.ActualHeight), 13, 13); };
            layout.Children.Add(cover);
            var upload = new StackPanel();
            var icon = Box(Ui.Icon("import", 22, "Accent"), "Selected", 10).WithSize(41, 41);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            upload.Children.Add(icon);
            upload.Children.Add(Caption("importServers", 20, "Ink", true).Gap(0, 10));
            var help = Caption("dropHint", 14, "Sub");
            help.TextWrapping = TextWrapping.Wrap;
            upload.Children.Add(help.Gap(0, 5));
            var browse = Button("chooseFile", Import, "import", "Accent", "OnAccent");
            browse.Padding = new Thickness(14, 9, 14, 9);
            var manual = Button("manual", () => Edit(null), "plus", "Surface", "Ink", true);
            manual.Padding = new Thickness(14, 9, 14, 9);
            var choices = new WrapPanel();
            choices.Children.Add(browse.Gap(0, 0, 8, 5));
            choices.Children.Add(manual.Gap(0, 0, 8, 5));
            var local = Button("watchLocal", () => ApplyProfile(null, Server.Create("", Server.LocalAddress, false)), "system", "Soft", "Ink");
            local.Padding = manual.Padding;
            choices.Children.Add(local.Gap(0, 0, 0, 5));
            upload.Children.Add(choices.Gap(0, 16));
            var zone = Box(upload, "Surface", 12, 22, "Line");
            zone.Margin = new Thickness(0, 14, 0, 0);
            layout.Children.Add(zone);
            body.Content = layout;
            Appear(layout);
        }
        static string SingleFile(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files?.Length != 1) return null;
            string ext = Path.GetExtension(files[0]);
            return ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) || ext.Equals(".json", StringComparison.OrdinalIgnoreCase) ? files[0] : null;
        }
        void RememberLogin(Server profile)
        {
            try { profile.SetToken(profile.Token, true); store.Save(settings); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is System.Security.Cryptography.CryptographicException || ex is System.Security.SecurityException)
            { profile.SetToken(profile.Token, false); Note(() => T("rememberError", profile.DisplayName, ex.Message)); }
        }
        void Display(MonitorSession session, bool changed)
        {
            if (closing) return;
            var profile = session.Profile;
            if (profile.RememberAfterLogin && session.State == "live") RememberLogin(profile);
            if (minimized) return;
            if (hosts.TryGetValue(profile, out var item)) item.Update(session);
            if (session != selected) return;
            if (session.NeedsLogin) { if (view != "login") Login(true); return; }
            SetStatus(session.State);
            var history = session.History;
            var snap = history.Latest;
            string error = session.Error;
            pill.ToolTip = snap != null && session.State != "live"
                ? T("lastSample", history.ReceivedAt.ToString("T", Locale.Culture)) + (error == null ? "" : "\n" + error)
                : error;
            retry.Visibility = (snap != null || Topmost) && error != null ? Visibility.Visible : Visibility.Collapsed;
            if (snap == null)
            {
                if (session.Paused)
                    ShowMessage("samplingPaused", T("resumeHint"), "pause", false);
                else if (error != null)
                    ShowMessage(profile.IsLocal ? "localUnavailable" : "unavailable", error + "  " + T("retryIn"), "server", true);
                else
                    ShowMessage(profile.IsLocal ? "readingLocal" : "connectingCollector", profile.Endpoint, "pulse", false);
                return;
            }
            if (Topmost)
            {
                if (view != "compact")
                {
                    dashboard = null;
                    body.Content = new CompactPanel();
                    view = "compact";
                    changed = true;
                }
                if (changed) ((CompactPanel)body.Content).Refresh(history);
                return;
            }
            meta.Text = profile.Endpoint + "   ·   " + (session.State != "live" ?
                T("lastSample", history.ReceivedAt.ToString("T", Locale.Culture)) + (error != null ? "   ·   " + T("waitingRetry") : "") :
                T("uptime", Fmt.Up(snap.up)) + "   ·   " + T(profile.IsLocal ? "samplingMs" : "responseMs", session.Latency));
            meta.ToolTip = error ?? snap.host + "   ·   " + T("samplingMs", Fmt.N(snap.cost, "0.##"));
            bool opening = view != "data";
            if (opening)
            {
                dashboard = body.Content as Dashboard ?? new Dashboard();
                dashboard.Attach(session.View);
                body.Content = dashboard;
                view = "data";
                changed = true;
            }
            if (changed) dashboard.Update(snap, history);
            if (opening && session.View.Offset > 0) scroll.ScrollToVerticalOffset(session.View.Offset);
        }
        void SetStatus(string value)
        {
            if ((string)status.Tag == value)
                return;
            status.Tag = value;
            Bind(status, TextBlock.TextProperty, value);
            bool failed = value == "offline" || value == "readFailed" || value == "stale";
            string tint = failed ? "Danger" : "Sub";
            Color(status, TextBlock.ForegroundProperty, tint);
            Color((Border)((StackPanel)pill.Child).Children[0], Border.BackgroundProperty, value == "live" ? "Online" : tint);
            Color(pill, Border.BackgroundProperty, failed ? "AlertFill" : "Soft");
        }
        void UpdateActions()
        {
            actions.Visibility = current == null ? Visibility.Collapsed : Visibility.Visible;
            compact.Visibility = pauseButton.Visibility = view == "login" ? Visibility.Collapsed : Visibility.Visible;
            string mode = Topmost ? "expand" : "pin";
            SetButtonContent(compact, mode, mode, iconOnly: true);
            bool paused = selected?.Paused == true;
            SetButtonContent(pauseButton, paused ? "resume" : "pause", paused ? "play" : "pause", iconOnly: narrow);
        }
        void TogglePause() { selected?.TogglePause(); UpdateActions(); }
        void Retry() { if (selected != null) { selected.Retry(); Display(selected, false); } }
        void ShowMessage(string label, string sub, string glyph, bool retry)
        {
            if (view == label && messageDetail == sub && (body.Content is StackPanel) == Topmost)
                return;
            view = label;
            messageDetail = sub;
            dashboard = null;
            var p = new StackPanel { Margin = new Thickness(6), HorizontalAlignment = HorizontalAlignment.Left };
            if (Topmost)
            {
                p.Children.Add(Caption(label, 16, "Ink", true));
                var summary = Text(sub, 13, "Sub");
                summary.TextWrapping = TextWrapping.Wrap;
                summary.MaxHeight = 76;
                summary.ToolTip = sub;
                p.Children.Add(summary.Gap(0, 6));
                body.Content = p;
                return;
            }
            p.Children.Add(Ui.Icon(glyph, 25, "Accent").AlignLeft());
            var message = Caption(label, 20, "Ink", true);
            message.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(message.Gap(0, 12));
            var line = Text(sub, 14, "Sub");
            line.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(line.Gap(0, 5));
            if (retry)
                p.Children.Add(Button("retry", Retry, "refresh", "Selected", "Accent").AlignLeft().Gap(0, 14));
            body.Content = Box(p, "Surface", 13, 20, "Line");
        }
        void Login(bool rejected)
        {
            view = "login";
            dashboard = null;
            if (Topmost) ToggleCompact();
            scroll.ScrollToTop();
            pill.ToolTip = meta.ToolTip = null;
            retry.Visibility = Visibility.Collapsed;
            SetStatus("authRequired");
            UpdateActions();
            meta.Text = current.Address;
            var p = new StackPanel();
            p.Children.Add(Caption("enterToken", 20, "Ink", true));
            var hint = Caption(rejected ? "tokenRejected" : "verifyHint", 13, rejected ? "Danger" : "Sub");
            hint.TextWrapping = TextWrapping.Wrap;
            p.Children.Add(hint.Gap(0, 5));
            var pass = new PasswordBox { MaxWidth = 340, MaxLength = 2048, HorizontalAlignment = HorizontalAlignment.Stretch };
            Bind(pass, AutomationProperties.NameProperty, "token");
            pass.Loaded += (_, __) => { if (IsActive) pass.Focus(); };
            var column = new StackPanel();
            column.Children.Add(pass);
            var remember = new CheckBox { IsChecked = current.Remember || current.RememberAfterLogin };
            var label = Caption("remember");
            label.TextWrapping = TextWrapping.Wrap;
            remember.Content = label;
            Bind(remember, AutomationProperties.NameProperty, "remember");
            Bind(remember, ToolTipProperty, "rememberHint");
            column.Children.Add(remember.Gap(0, 9));
            Action connect = () =>
            {
                if (string.IsNullOrWhiteSpace(pass.Password))
                { pass.Focus(); return; }
                var next = current.Copy();
                next.RequireToken = true;
                try
                { next.SetLogin(pass.Password, remember.IsChecked == true); }
                catch (Exception ex) { Alert(T("saveTokenError"), ex.Message); return; }
                ApplyProfile(current, next);
            };
            var submit = Button("connect", connect, "arrow", "Accent", "OnAccent");
            submit.IsEnabled = false;
            pass.PasswordChanged += (_, __) => submit.IsEnabled = !string.IsNullOrWhiteSpace(pass.Password);
            column.Children.Add(submit.AlignLeft().Gap(0, 13));
            pass.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; connect(); } };
            p.Children.Add(column.Gap(0, 14));
            var card = Box(p, "Surface", 13, 20, "Line");
            card.MaxWidth = 382;
            body.Content = card;
        }
    }

    static class AlignHelper { public static T AlignLeft<T>(this T item) where T : FrameworkElement { item.HorizontalAlignment = HorizontalAlignment.Left; return item; } }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int command);
        [STAThread]
        static void Main()
        {
            using (var guard = new Mutex(true, @"Local\GPUTrend.Desktop", out var first))
            {
                if (!first)
                {
                    var me = Process.GetCurrentProcess();
                    foreach (var p in Process.GetProcessesByName(me.ProcessName))
                        using (p)
                            if (p.Id != me.Id && p.SessionId == me.SessionId && p.MainWindowTitle.StartsWith("GPU Trend · ", StringComparison.Ordinal))
                            { ShowWindowAsync(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); break; }
                    return;
                }
                ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
                var app = new Application();
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GPUTrend.Theme"))
                    app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
                app.Run(new MainForm());
            }
        }
    }
}
