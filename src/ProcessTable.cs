using System;
using static LabMon.Locale;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static LabMon.Ui;

namespace LabMon
{
    sealed class UsageListState
    {
        public string Query = "", Expanded;
        public bool Descending = true;
        public int Sort = 2, Page, Slot;
    }

    sealed class ProcessTable : StackPanel
    {
        static readonly double[] Widths = { 1.8, .95, 1.05, .8, 1.05, .65, 1 };
        readonly Button users, processes, previous, next, back, deviceFilter, all, chooseGpu, clear, reset;
        readonly Border scope;
        int? gpu;
        readonly Button[] columns = new Button[Widths.Length];
        readonly TextBox filter = new TextBox { MinHeight = 31, Padding = new Thickness(26, 3, 25, 3), MaxLength = 200 };
        readonly TextBlock placeholder = Text("", 12, "Muted"), count = Text("", 12, "Muted");
        readonly TextBlock empty = Text("", 13, "Muted"), position = Text("", 12, "Muted");
        readonly Grid header = Line();
        readonly StackPanel body = new StackPanel(), pager;
        readonly Dictionary<string, Grid> rows = new Dictionary<string, Grid>();
        List<Usage> items = new List<Usage>();
        Snapshot snapshot;
        DashboardState view;
        UsageListState ListState => view.CurrentList;
        bool compact, narrow;

        public ProcessTable(Action<int> selectGpu)
        {
            users = Button("users", () => Mode(true, null));
            processes = Button("processes", () => Mode(false, null));
            var modes = Box(Row(users, processes.Gap(2)), "Soft", 9, 2);
            var tabs = Row(modes, count.Gap(9));
            all = Button("all", () => FilterGpu(false));
            deviceFilter = Button("", () => FilterGpu(true));
            all.Padding = deviceFilter.Padding = new Thickness(9, 4, 9, 4);
            all.MinHeight = deviceFilter.MinHeight = 27;
            chooseGpu = Button("", () => chooseGpu.ContextMenu.IsOpen = true);
            SetButtonContent(chooseGpu, "selectGpu", "chev", "Sub", true);
            ((FrameworkElement)chooseGpu.Content).LayoutTransform = new System.Windows.Media.RotateTransform(90);
            chooseGpu.Padding = new Thickness(5, 0, 5, 0);
            chooseGpu.MinHeight = 27;
            var menu = chooseGpu.ContextMenu = MainForm.PopupMenu(chooseGpu);
            menu.Opened += (_, __) => {
                menu.Items.Clear();
                foreach (var card in snapshot.gpu)
                {
                    int id = card.i;
                    var entry = new MenuItem {
                        Header = "GPU " + id + "    " + Usage.Percent(card.util) + "    ·    " + Fmt.Vram(card),
                        IsCheckable = true, IsChecked = view.OnlyGpu && gpu == id
                    };
                    entry.Click += (_, __) => { selectGpu(id); FilterGpu(true); };
                    menu.Items.Add(entry);
                }
            };
            scope = Box(Row(all, deviceFilter.Gap(2), chooseGpu), "Soft", 9, 2);
            var search = new Grid { Width = 158, HorizontalAlignment = HorizontalAlignment.Left };
            search.Children.Add(filter);
            search.Children.Add(Icon("search", 14, "Muted").AlignLeft().Gap(8));
            search.Children.Add(placeholder.Gap(28, 0, 5));
            clear = Button("", () => { filter.Clear(); filter.Focus(); });
            SetButtonContent(clear, "clearSearch", "close", "Sub", true);
            clear.Padding = new Thickness(4);
            clear.MinHeight = 24;
            clear.HorizontalAlignment = HorizontalAlignment.Right;
            clear.VerticalAlignment = VerticalAlignment.Center;
            search.Children.Add(clear.Gap(0, 0, 3));
            var tools = Row(scope.Gap(0, 0, 8), search);
            PreviewKeyDown += (_, e) => {
                if (e.Key != Key.Escape) return;
                if (ListState.Expanded != null) { ListState.Expanded = null; Refresh(); }
                else if (filter.Text.Length > 0) filter.Clear();
                else if (view.Owner != null) Mode(true, null);
                else if (view.OnlyGpu) FilterGpu(false);
                else Keyboard.ClearFocus();
                e.Handled = true;
            };
            placeholder.IsHitTestVisible = false;
            filter.TextChanged += (_, __) => {
                var list = ListState;
                if (list.Query == filter.Text) return;
                list.Query = filter.Text; list.Page = 0; list.Expanded = null; Refresh();
            };
            var toolbar = Pair(tabs, tools);
            toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(toolbar.Gap(0, 0, 0, 7));
            back = Button("", () => Mode(true, null), null, "Soft", "Sub");
            back.HorizontalAlignment = HorizontalAlignment.Left;
            Children.Add(back.Gap(0, 0, 0, 5));
            for (int i = 0; i < columns.Length; i++)
            {
                int index = i;
                var button = Button("", () => {
                    var list = ListState;
                    list.Descending = index == list.Sort ? !list.Descending : index != 0 && index != 5;
                    list.Sort = index; list.Page = 0; list.Expanded = null; UpdateHeadings(); Refresh();
                });
                button.Padding = new Thickness(5, 3, 0, 3);
                button.MinHeight = 26; button.FontSize = 12;
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                Color(button, Control.ForegroundProperty, "Sub"); columns[i] = button;
                Add(header, button, i);
            }
            var panel = new StackPanel();
            panel.Children.Add(Box(header, "Soft", 6));
            panel.Children.Add(body);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.TextWrapping = TextWrapping.Wrap;
            empty.TextAlignment = TextAlignment.Center;
            panel.Children.Add(empty.Gap(4, 12, 4, 9));
            reset = Button("resetFilters", () => {
                view.OnlyGpu = false;
                if (view.Owner != null) Mode(false, null);
                ListState.Page = 0;
                filter.Clear();
                ShowFilter();
                Refresh();
            }, null, "Selected", "Accent");
            reset.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(reset.Gap(0, 0, 0, 6));
            previous = Button("previous", () => { ListState.Expanded = null; ListState.Page--; Refresh(); });
            next = Button("next", () => { ListState.Expanded = null; ListState.Page++; Refresh(); });
            pager = Row(previous, position.Gap(6, 0, 6), next);
            pager.HorizontalAlignment = HorizontalAlignment.Right;
            panel.Children.Add(pager);
            Children.Add(Box(panel, "Surface", 10, 7, "Line"));
            SizeChanged += (_, e) => {
                bool stackSearch = ActualWidth < 640;
                Grid.SetRow(tools, stackSearch ? 1 : 0);
                Grid.SetColumn(tools, stackSearch ? 0 : 1);
                tools.HorizontalAlignment = stackSearch ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                tools.Margin = new Thickness(0, stackSearch ? 6 : 0, 0, 0);
                bool twoLines = ActualWidth < 440, shortTable = ActualWidth < 660;
                if (twoLines == compact && shortTable == narrow && e.PreviousSize.Width > 0) return;
                compact = twoLines; narrow = shortTable;
                LayoutLine(header, true);
                foreach (var row in rows.Values) LayoutLine(row, false);
                Refresh();
            };
        }

        public void Attach(DashboardState state)
        {
            view = state;
            snapshot = null;
            gpu = null;
            ShowMode();
        }

        static Grid Line()
        {
            var grid = new Grid();
            foreach (var w in Widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            return grid;
        }

        void LayoutLine(Grid grid, bool labels)
        {
            for (int i = 0; i < Widths.Length; i++)
            {
                bool hidden = (i == 0 && compact) || (i >= 5 && narrow);
                grid.ColumnDefinitions[i].Width = hidden ? new GridLength(0) : new GridLength(Widths[i], GridUnitType.Star);
                var child = (FrameworkElement)grid.Children[i];
                child.Visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
                Grid.SetRow(child, !labels && compact && i > 0 ? 1 : 0);
            }
            if (!labels)
            {
                var name = (FrameworkElement)grid.Children[0];
                name.Visibility = Visibility.Visible;
                Grid.SetColumn(name, compact ? 1 : 0);
                Grid.SetColumnSpan(name, compact ? 4 : 1);
            }
        }

        void Mode(bool usersMode, string owner)
        {
            if (view.ByUser == usersMode && view.Owner == owner) return;
            view.ByUser = usersMode;
            view.Owner = owner;
            view.UserJobs = owner == null ? null : new UsageListState();
            ShowMode();
        }

        void ShowMode()
        {
            Color(users, Control.BackgroundProperty, view.ByUser ? "Surface" : "Soft");
            Color(processes, Control.BackgroundProperty, view.ByUser ? "Soft" : "Surface");
            UpdateLabels();
            filter.Text = ListState.Query;
            Refresh();
        }

        public void UpdateLabels()
        {
            placeholder.Text = view.ByUser ? T("findUser") : T("findJob");
            Tip(filter, T(view.ByUser ? "findUserHint" : "findJobHint") + "  ·  Ctrl+F");
            back.Visibility = view.Owner == null ? Visibility.Collapsed : Visibility.Visible;
            if (view.Owner != null)
            {
                back.Content = "‹  " + T("allUsers") + "   /   " + (view.Owner.Length == 0 ? T("unknownUser") : view.Owner);
                Tip(back, T("backUsers"));
            }
            UpdateHeadings();
            ShowFilter();
        }

        public void FocusSearch()
        {
            filter.Focus();
            filter.SelectAll();
            // Let the text box finish scrolling its caret into view first.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(RevealResults));
        }

        void RevealResults()
        {
            UpdateLayout();
            BringIntoView(new Rect(0, 0, ActualWidth, Math.Min(ActualHeight, 225)));
        }

        void FilterGpu(bool enabled)
        {
            if (view.OnlyGpu == enabled) return;
            view.OnlyGpu = enabled;
            ListState.Page = 0;
            ShowFilter();
            Refresh();
        }

        void ShowFilter()
        {
            scope.Visibility = deviceFilter.Visibility = gpu.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (!gpu.HasValue) return;
            Color(all, Control.BackgroundProperty, view.OnlyGpu ? "Soft" : "Surface");
            Color(deviceFilter, Control.BackgroundProperty, view.OnlyGpu ? "Surface" : "Soft");
            deviceFilter.Content = Text("GPU " + gpu, 13, view.OnlyGpu ? "Accent" : "Sub", true);
            Tip(all, T("allGpus"));
            Tip(deviceFilter, T("filterGpu", gpu));
        }

        public void SetGpu(int? id)
        {
            if (gpu.HasValue && view.OnlyGpu) ListState.Page = 0;
            gpu = id;
            ShowFilter();
            Refresh();
        }

        public void ShowGpuJobs()
        {
            view.OnlyGpu = true;
            view.ByUser = false;
            view.Owner = null;
            view.UserJobs = null;
            ListState.Page = 0;
            ListState.Expanded = null;
            ShowMode();
            RevealResults();
        }

        public void Update(Snapshot value, int? id)
        {
            snapshot = value;
            chooseGpu.Visibility = value.gpu.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            items = Usage.Processes(value);
            if (gpu != id) SetGpu(id);
            else Refresh();
        }

        IComparable SortValue(Usage row)
        {
            switch (ListState.Sort)
            {
                case 0: return row.Name;
                case 1: return row.Sm;
                case 2: return row.Vram;
                case 3: return row.Cpu;
                case 4: return row.Ram;
                case 5: return row.Cards;
                default: return view.ByUser ? (double?)row.Count : row.Uptime;
            }
        }

        void UpdateHeadings()
        {
            bool byUser = view.ByUser;
            var labels = new[] { byUser ? T("user") : T("jobPid"), byUser ? T("gpuTotal") : T("gpuCompute"), T("vram"), "CPU", T("ram"), T("gpuCard"), byUser ? T("procCount") : T("elapsed") };
            var hints = new[] { byUser ? T("userHint") : T("jobHint"),
                byUser ? T("sumHint") : T("smHint"),
                T("vramHint"), T("cpuHint"), T("rssHint"), T("cardHint"), byUser ? T("pidHint") : T("elapsedHint") };
            for (int i = 0; i < labels.Length; i++)
            {
                columns[i].Content = labels[i] + (i == ListState.Sort ? ListState.Descending ? " ↓" : " ↑" : "");
                columns[i].ToolTip = hints[i]; AutomationProperties.SetName(columns[i], labels[i]);
            }
        }

        void Refresh()
        {
            if (snapshot == null || ActualWidth <= 0) return;
            var state = ListState;
            string q = state.Query.Trim(), userFilter = view.Owner;
            bool byUser = view.ByUser;
            placeholder.Visibility = filter.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = filter.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            IEnumerable<Usage> list = items;
            if (view.OnlyGpu && gpu.HasValue) list = list.Where(x => x.Device == gpu);
            if (byUser) list = Usage.Users(list);
            else if (userFilter != null) list = list.Where(x => x.User == userFilter);
            var keyed = list.Where(x => q.Length == 0 || (byUser ? x.Name : x.Pid + " " + x.Name + " " + x.User + " " + x.Command)
                .IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Select(x => new { Item = x, Value = SortValue(x) });
            var ranked = keyed.OrderBy(x => x.Value == null);
            var ordered = (state.Descending ? ranked.ThenByDescending(x => x.Value) : ranked.ThenBy(x => x.Value))
                .ThenBy(x => x.Item.Name, StringComparer.Ordinal)
                .ThenBy(x => x.Item.Pid).ThenBy(x => x.Item.Device).Select(x => x.Item).ToList();
            count.Text = byUser ? T("usersCount", ordered.Count) : T("jobsCount", ordered.Select(x => x.Pid).Distinct().Count());
            bool perGpu = view.OnlyGpu && gpu.HasValue;
            empty.Text = q.Length > 0 || (userFilter != null && perGpu) ? T("noMatch") : userFilter != null
                ? T("noUserJobs") : perGpu ? T("noGpuJobs", gpu) : T("noJobs");
            empty.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            reset.Visibility = ordered.Count == 0 && (q.Length > 0 || userFilter != null || perGpu) ? Visibility.Visible : Visibility.Collapsed;
            int pageSize = byUser || compact ? 3 : 6;
            int pages = Math.Max(1, (ordered.Count + pageSize - 1) / pageSize);
            int page = state.Page = Math.Max(0, Math.Min(state.Page, pages - 1));
            position.Text = (page + 1) + " / " + pages;
            pager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
            previous.IsEnabled = page > 0; next.IsEnabled = page + 1 < pages;
            // Keep the open command under the pointer as the live ranking changes.
            if (state.Expanded != null)
            {
                int index = ordered.FindIndex(x => x.Key == state.Expanded);
                if (index < 0) state.Expanded = null;
                else
                {
                    var job = ordered[index];
                    ordered.RemoveAt(index);
                    ordered.Insert(Math.Min(ordered.Count, page * pageSize + Math.Min(state.Slot, pageSize - 1)), job);
                }
            }
            var visible = ordered.Skip(page * pageSize).Take(pageSize).ToArray();
            var keys = new HashSet<string>(visible.Select(x => x.Key));
            foreach (var old in rows.Keys.Where(k => !keys.Contains(k)).ToArray()) { body.Children.Remove(rows[old]); rows.Remove(old); }
            for (int i = 0; i < visible.Length; i++)
            {
                var item = visible[i];
                if (!rows.TryGetValue(item.Key, out var row)) rows[item.Key] = row = NewRow();
                if (i >= body.Children.Count || body.Children[i] != row) { body.Children.Remove(row); body.Children.Insert(i, row); }
                Fill(row, item);
            }
        }

        Grid NewRow()
        {
            var row = Line();
            var entity = Button("", null);
            entity.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            entity.Padding = new Thickness(5, 4, 11, 4);
            var name = new DockPanel();
            var suffix = Text("", 12, "Muted").Gap(4);
            DockPanel.SetDock(suffix, Dock.Right);
            name.Children.Add(suffix);
            name.Children.Add(Text("", 13, "Ink", true));
            entity.Content = name;
            entity.Click += (_, __) => {
                var item = (Usage)entity.Tag;
                if (view.ByUser) Mode(false, item.User);
                else
                {
                    ListState.Slot = body.Children.IndexOf(row);
                    ListState.Expanded = ListState.Expanded == item.Key ? null : item.Key;
                    Refresh();
                    if (ListState.Expanded != null) { UpdateLayout(); row.BringIntoView(); }
                }
            };
            Add(row, entity);
            for (int i = 1; i < Widths.Length; i++) Add(row, Text("", 13, i == 2 ? "Ink" : "Sub").Gap(5, 4, 2, 4), i);
            if (!view.ByUser) AddDetails(row, entity);
            var rule = Box(null, "Line", 0);
            rule.Height = 1; rule.VerticalAlignment = VerticalAlignment.Bottom; rule.IsHitTestVisible = false;
            Add(row, rule); Grid.SetColumnSpan(rule, Widths.Length); Grid.SetRowSpan(rule, 3);
            LayoutLine(row, false);
            return row;
        }

        static void AddDetails(Grid row, Button entity)
        {
            var detail = Text("", 12, "Sub");
            detail.TextWrapping = TextWrapping.Wrap;
            detail.TextTrimming = TextTrimming.None;
            var copy = Button("", null, "copy", "Soft", "Sub");
            copy.Click += async (_, __) => {
                var item = (Usage)entity.Tag;
                try { Clipboard.SetText(item.Command ?? item.Name); copy.Content = Icon("check", 16, "Accent"); }
                catch (ExternalException) { copy.Content = Icon("close", 16, "Danger"); }
                await Task.Delay(1400);
                copy.Content = Icon("copy", 16, "Sub");
            };
            copy.Padding = new Thickness(6);
            copy.VerticalAlignment = VerticalAlignment.Top;
            Bind(copy, ToolTipProperty, "copyCommand");
            Bind(copy, AutomationProperties.NameProperty, "copyCommand");
            var info = Pair(detail.Gap(5, 3, 10, 9), copy.Gap(0, 3, 5, 5));
            Add(row, info, 0, 2);
            Grid.SetColumnSpan(info, Widths.Length);
        }

        void Fill(Grid row, Usage item)
        {
            bool byUser = view.ByUser;
            var name = (Button)row.Children[0];
            name.Tag = item;
            var label = (DockPanel)name.Content;
            label.HorizontalAlignment = byUser ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            ((TextBlock)label.Children[0]).Text = byUser ? "›" :
                (narrow && item.Device.HasValue ? "GPU " + item.Device + " · " : "") + item.Pid;
            ((TextBlock)label.Children[1]).Text = item.Name;
            Tip(name, byUser ? item.Name + " · " + T("jobsCount", item.Count) + (item.Cards == "—" ? "" : " · GPU " + item.Cards) : (item.Command ?? item.Name));
            var values = new[] { Usage.Percent(item.Sm), Usage.Size(item.Vram * 1048576), Usage.Percent(item.Cpu),
                Usage.Size(item.Ram), item.Cards, byUser ? T("quantity", item.Count) : item.Uptime.HasValue ? Fmt.Up(item.Uptime.Value) : "—" };
            for (int i = 1; i < Widths.Length; i++) ((TextBlock)row.Children[i]).Text = values[i - 1];
            ((FrameworkElement)row.Children[1]).ToolTip = item.Sm.HasValue ? columns[1].ToolTip :
                item.Cards == "—" ? T("noContext") : T(snapshot?.ProbeStatus ?? "noSm");
            if (snapshot != null)
                ((FrameworkElement)row.Children[4]).ToolTip = Usage.Size(item.Ram) + " · " + T("ramShare", Usage.Percent(item.Ram * 100 / snapshot.mem.total));
            if (byUser) return;
            var info = (Grid)row.Children[Widths.Length];
            bool expanded = ListState.Expanded == item.Key;
            if (expanded != (info.Visibility == Visibility.Visible))
                Color(name, Control.BackgroundProperty, expanded ? "Selected" : "Surface");
            info.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            if (expanded)
                ((TextBlock)info.Children[0]).Text = (item.User.Length == 0 ? T("unknownUser") : item.User) + "  ·  PID " + item.Pid +
                    (item.Device.HasValue ? "  ·  GPU " + item.Cards : "") +
                    (item.Bandwidth.HasValue ? "  ·  " + T("bandwidth", Usage.Percent(item.Bandwidth)) : "") +
                    (item.Uptime.HasValue ? "  ·  " + T("uptime", Fmt.Up(item.Uptime.Value)) : "") +
                    "\n" + (item.Command ?? item.Name);
        }
    }
}
