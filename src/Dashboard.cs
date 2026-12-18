using System;
using static LabMon.Locale;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using static LabMon.Ui;

namespace LabMon
{
    sealed class Metric : Border
    {
        readonly TextBlock number = Text("", 29, "Ink", true), unit = Text("", 13, "Sub", true), detail = Text("", 12, "Sub");
        public readonly Trend Plot;
        public Metric(string title, string icon, string tint)
        {
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(16, 13, 16, 10);
            Color(this, BackgroundProperty, "Surface");
            Color(this, BorderBrushProperty, "Line");
            BorderThickness = new Thickness(1);
            var content = new StackPanel();
            Child = content;
            content.Children.Add(Row(Icon(icon, 16, tint), Caption(title, 13, "Sub", true).Gap(7)));
            content.Children.Add(Row(number, unit.Gap(4, 9)).Gap(0, 4));
            content.Children.Add(detail);
            Plot = new Trend { Tint = tint, Other = "Muted", Height = 34, Margin = new Thickness(0, 3, 0, 0) };
            content.Children.Add(Plot);
        }
        public void Update(string value, string suffix, string sub, History history, List<Reading> data, List<Reading> other = null, double limit = 100)
        {
            number.Text = value;
            unit.Text = suffix;
            detail.Text = sub;
            detail.ToolTip = sub;
            Plot.Update(history, data, other, limit);
        }
    }

    sealed class CompactPanel : StackPanel
    {
        readonly Button device;
        readonly FrameworkElement arrow = Icon("chev", 14, "HeroCompute");
        readonly TextBlock load = Text("", 17, "HeroCompute", true), memory = Text("", 14, "HeroMemory", true);
        readonly TextBlock system = Text("", 13, "Ink", true), network = Text("", 13, "Sub");
        readonly Trend plot = new Trend { Hero = true, Height = 70, Tint = "HeroCompute", Other = "HeroMemory" };
        History history;

        public CompactPanel()
        {
            device = Button("", () => {
                var cards = history.Latest.gpu;
                int i = Array.FindIndex(cards, c => c.i == history.SelectedGpu);
                history.SelectedGpu = cards[(i + 1) % cards.Length].i;
                Refresh(history);
            });
            device.Content = Row(load, arrow.Gap(3));
            device.Padding = new Thickness(0, 2, 5, 2);
            device.HorizontalAlignment = HorizontalAlignment.Left;
            device.MinHeight = 26;
            Bind(plot, ToolTipProperty, "last60");
            Children.Add(Pair(device, memory));
            Children.Add(plot.Gap(0, 7, 0, 9));
            Children.Add(Pair(system, network));
        }

        public void Refresh(History data)
        {
            history = data;
            var snap = data.Latest;
            var gpu = snap.gpu.FirstOrDefault(c => c.i == data.SelectedGpu);
            string cpu = "CPU  " + Usage.Percent(snap.cpu.busy);
            string ram = T("ram") + "  " + Usage.Percent(data.Mem.Last().Value);
            bool multiple = snap.gpu.Length > 1;
            arrow.Visibility = multiple ? Visibility.Visible : Visibility.Collapsed;
            device.IsHitTestVisible = device.Focusable = multiple;
            load.Text = gpu == null ? cpu : "GPU " + gpu.i + "   " + Usage.Percent(gpu.util);
            Tip(device, multiple ? load.Text + "  ·  " + T("nextGpu") : load.Text);
            memory.Text = gpu == null ? ram : T("vram") + "  " + Fmt.Vram(gpu);
            memory.ToolTip = gpu == null ? Fmt.Bytes(snap.mem.used) + " / " + Fmt.Bytes(snap.mem.total) : Fmt.Free(gpu);
            system.Text = gpu == null ? "↓  " + Fmt.Bytes(snap.net[0], true) : cpu + "     " + ram;
            network.Text = gpu == null ? "↑  " + Fmt.Bytes(snap.net[1], true) : "↓↑  " + Fmt.Bytes(snap.net.Sum(), true);
            var pair = gpu == null ? null : data.Cards[gpu.i];
            plot.Update(data, pair?[0] ?? data.Cpu, pair?[1] ?? data.Mem);
        }
    }

    sealed class GpuTab : StackPanel
    {
        readonly TextBlock label = new TextBlock { TextAlignment = TextAlignment.Center };
        readonly Border track;
        readonly ScaleTransform fill = new ScaleTransform(0, 1);
        readonly bool dense;

        public GpuTab(bool dense)
        {
            this.dense = dense;
            label.FontSize = dense ? 12 : 13;
            Typography.SetNumeralAlignment(label, FontNumeralAlignment.Tabular);
            Children.Add(label);
            var bar = Box(null, "Memory", 1);
            bar.RenderTransform = fill;
            track = Box(bar, "HeroLine", 1);
            track.Height = 2;
            Children.Add(track.Gap(2, 3, 2));
        }

        public void Update(Gpu card)
        {
            label.Text = (dense ? "#" : "GPU ") + card.i + (dense ? " " : "  ") + Usage.Percent(card.util);
            track.Visibility = card.MemoryPercent.HasValue ? Visibility.Visible : Visibility.Hidden;
            fill.ScaleX = Math.Min(1, Math.Max(0, card.MemoryPercent.GetValueOrDefault() / 100));
        }
    }

    sealed class DashboardState
    {
        public double Offset;
        public bool CoresOpen, OnlyGpu, ByUser = true;
        public string Owner;
        public readonly UsageListState Users = new UsageListState(), Jobs = new UsageListState();
        public UsageListState UserJobs;
        public UsageListState CurrentList => ByUser ? Users : Owner == null ? Jobs : UserJobs;
    }

    sealed class Dashboard : StackPanel
    {
        readonly UniformGrid tabs = new UniformGrid { HorizontalAlignment = HorizontalAlignment.Right };
        readonly Grid heroGrid = new Grid(), resources = new Grid();
        readonly StackPanel hero = new StackPanel(), right = new StackPanel();
        readonly DockPanel left = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        readonly Gauge gauge = new Gauge { Width = 106, Height = 106 };
        readonly TextBlock ratio = Text("", 13, "HeroMemory", true);
        readonly Trend[] plots;
        readonly ToolTip readings = new ToolTip { Placement = PlacementMode.Top, StaysOpen = true, IsHitTestVisible = false };
        Trend inspecting;
        double fraction;
        readonly UniformGrid gpuDetails = new UniformGrid { Rows = 1, Columns = 4 };
        readonly Border gpuBox;
        readonly Button jobs;
        readonly FrameworkElement jobsArrow = Icon("chev", 13, "HeroCompute");
        readonly TextBlock gpuEmpty = Text("", 14, "Sub"), tag = Text("", 12, "HeroCompute", true), model = Text("", 20, "HeroInk", true), util = Text("", 26, "HeroInk", true);
        readonly TextBlock state = Text("", 12, "HeroSub"), vram = Text("", 16, "HeroInk", true), heat = Text("", 16, "HeroInk", true), power = Text("", 16, "HeroInk", true), tasks = Text("", 16, "HeroInk", true);
        readonly Trend gpuPlot = new Trend { Hero = true, Tint = "HeroCompute", Other = "HeroMemory", Height = 88 };
        readonly Metric cpu = new Metric("cpuUsage", "chip", "Accent"), mem = new Metric("systemMemory", "memory", "Memory"), net = new Metric("netRate", "network", "Network");
        readonly WrapPanel cores = new WrapPanel();
        readonly Border coreBox;
        readonly ProcessTable processes;
        DashboardState view;
        int[] gpuIds = Array.Empty<int>();
        Snapshot snapshot;
        History history;
        bool compactHero, compactResources;
        public Dashboard()
        {
            processes = new ProcessTable(SelectGpu);
            var heading = Pair(Caption("gpuMonitor", 18, "Ink", true), tabs);
            heading.ColumnDefinitions[0].Width = GridLength.Auto;
            heading.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            heading.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heading.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(heading.Gap(0, 0, 0, 9));
            var dial = new Grid { Width = 106, Height = 106, Background = Brushes.Transparent };
            dial.Children.Add(gauge);
            var numbers = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            util.HorizontalAlignment = HorizontalAlignment.Center;
            var caption = Caption("utilization", 11, "HeroSub");
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            numbers.Children.Add(util);
            numbers.Children.Add(caption);
            dial.Children.Add(numbers);
            left.Children.Add(dial.Gap(0, 0, 16));
            var description = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            description.Children.Add(Row(tag, Text("·", 13, "HeroSub").Gap(6, 0, 6), state));
            model.TextWrapping = TextWrapping.Wrap;
            model.MaxHeight = 60;
            description.Children.Add(model.Gap(0, 4));
            description.Children.Add(Row(Box(null, "HeroMemory", 2).WithSize(8, 8), Caption("vramRatio", 12, "HeroSub").Gap(6), ratio.Gap(6)).Gap(0, 9));
            left.Children.Add(description);
            Bind(dial, ToolTipProperty, "utilHint");
            var legends = Row(Legend("compute", "HeroCompute"), Legend("vramRatio", "HeroMemory", true).Gap(13));
            right.Children.Add(Pair(Caption("last60", 12, "HeroSub", true), legends));
            var axis = new Grid();
            axis.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            axis.ColumnDefinitions.Add(new ColumnDefinition());
            var ticks = new Grid { Width = 31, Margin = new Thickness(0, 0, 4, 0) };
            foreach (var label in new[] { "100", "50", "0" })
            {
                var t = Text(label, 10, "HeroSub");
                t.HorizontalAlignment = HorizontalAlignment.Right;
                t.VerticalAlignment = label == "100" ? VerticalAlignment.Top : label == "50" ? VerticalAlignment.Center : VerticalAlignment.Bottom;
                ticks.Children.Add(t);
            }
            Add(axis, ticks);
            Add(axis, gpuPlot, 1);
            right.Children.Add(axis.Gap(0, 8));
            right.Children.Add(Pair(Text("−60 s", 10, "HeroSub"), Caption("latest", 10, "HeroSub")).Gap(36));
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 316, Width = new GridLength(1.05, GridUnitType.Star) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.43, GridUnitType.Star) });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Add(heroGrid, left);
            Add(heroGrid, right, 1);
            right.Margin = new Thickness(18, 0, 0, 0);
            hero.Children.Add(heroGrid);
            var labels = new[] { "vramUsed", "temperature", "power", "computeProcs" };
            var values = new[] { vram, heat, power, tasks };
            var icons = new[] { "memory", "temperature", "bolt", "pulse" };
            for (int i = 0; i < 4; i++)
            {
                var p = new StackPanel();
                p.Children.Add(Row(Icon(icons[i], 15, "HeroSub"), Caption(labels[i], 12, "HeroSub").Gap(6)));
                if (i != 3) p.Children.Add(values[i].Gap(0, 3));
                else
                {
                    jobs = Button("", processes.ShowGpuJobs);
                    jobs.Content = Row(tasks, jobsArrow.Gap(5));
                    jobs.HorizontalAlignment = HorizontalAlignment.Left;
                    jobs.Padding = new Thickness(0, 0, 7, 0);
                    jobs.MinHeight = 0;
                    Bind(jobs, ToolTipProperty, "seeGpuJobs");
                    Bind(jobs, System.Windows.Automation.AutomationProperties.NameProperty, "seeGpuJobs");
                    Color(tasks, TextBlock.ForegroundProperty, "HeroCompute");
                    p.Children.Add(jobs.Gap(0, 3));
                }
                var cell = new Border
                {
                    Child = p,
                    BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                    Padding = new Thickness(i == 0 ? 0 : 14, 0, 3, 0)
                };
                Color(cell, Border.BorderBrushProperty, "HeroLine");
                gpuDetails.Children.Add(cell);
            }
            var divider = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = gpuDetails,
                Padding = new Thickness(0, 11, 0, 0),
                Margin = new Thickness(0, 12, 0, 0)
            };
            Color(divider, Border.BorderBrushProperty, "HeroLine");
            hero.Children.Add(divider);
            gpuBox = Box(hero, "HeroSurface", 14, 0, "HeroLine");
            gpuBox.Padding = new Thickness(21, 16, 21, 15);
            Children.Add(gpuBox);
            Children.Add(gpuEmpty.Gap(0, 10, 0, 10));
            var toggle = Button("cores", () => {
                view.CoresOpen = !view.CoresOpen;
                coreBox.Visibility = view.CoresOpen ? Visibility.Visible : Visibility.Collapsed;
                if (view.CoresOpen && snapshot != null) UpdateCores();
            }, "grid");
            Children.Add(Pair(Caption("systemResources", 18, "Ink", true), toggle).Gap(0, 15, 0, 7));
            for (int i = 0; i < 3; i++)
                resources.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 3; i++)
                resources.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Add(resources, cpu);
            Add(resources, mem, 1);
            Add(resources, net, 2);
            mem.Margin = new Thickness(5, 0, 5, 0);
            cpu.Margin = new Thickness(0, 0, 5, 0);
            net.Margin = new Thickness(5, 0, 0, 0);
            Children.Add(resources);
            coreBox = Box(cores, "Surface", 9, 10, "Line");
            coreBox.Margin = new Thickness(0, 7, 0, 0);
            Children.Add(coreBox);
            Children.Add(processes.Gap(0, 16));
            plots = new[] { gpuPlot, cpu.Plot, mem.Plot, net.Plot };
            foreach (var plot in plots)
            {
                plot.Cursor = Cursors.Cross;
                plot.MouseMove += Inspect;
                plot.MouseLeave += (_, __) => EndInspection();
            }
            Unloaded += (_, __) => EndInspection();
            SizeChanged += (_, __) => Reflow();
        }

        public void Attach(DashboardState state)
        {
            if (inspecting != null) EndInspection();
            view = state;
            coreBox.Visibility = view.CoresOpen ? Visibility.Visible : Visibility.Collapsed;
            processes.Attach(state);
        }

        public void FocusSearch() => processes.FocusSearch();

        void Inspect(object sender, MouseEventArgs args)
        {
            inspecting = (Trend)sender;
            double x = args.GetPosition(inspecting).X;
            fraction = Math.Max(0, Math.Min(1, (x - 3) / Math.Max(1, inspecting.ActualWidth - 7)));
            ShowReadings();
        }

        public void EndInspection()
        {
            inspecting = null;
            HideReadings();
        }

        void HideReadings()
        {
            if (!readings.IsOpen) return;
            readings.IsOpen = false;
            foreach (var plot in plots)
            {
                plot.CursorTime = null;
                plot.InvalidateVisual();
            }
        }

        void ShowReadings(bool refresh = false)
        {
            if (inspecting == null || history == null) return;
            int index = history.Nearest(history.End - (1 - fraction) * 60);
            if (index < 0) { HideReadings(); return; }
            double stamp = history.Cpu[index].Time;
            if (!refresh && inspecting.CursorTime == stamp && readings.IsOpen && readings.PlacementTarget == inspecting) return;
            foreach (var plot in plots)
            {
                plot.CursorTime = stamp;
                plot.InvalidateVisual();
            }
            string gpu = "";
            if (gpuPlot.IsVisible && history.Cards.TryGetValue(history.SelectedGpu, out var pair))
            {
                int j = pair[0].FindLastIndex(point => point.Time == stamp);
                if (j >= 0)
                    gpu = "GPU " + history.SelectedGpu + "    " + Usage.Percent(pair[0][j].Value) + "     " + T("vramRatio") + "    " +
                        Usage.Percent(pair[1][j].Value) + "\n";
            }
            var offset = (int)Math.Round(history.End - stamp);
            string time = stamp >= 0 && stamp < 253402300800
                ? DateTimeOffset.FromUnixTimeSeconds((long)stamp).ToLocalTime().ToString("HH:mm:ss", Locale.Culture) + "   ·   " : "";
            readings.Content = time + (offset == 0 ? T("latest") : "−" + T("seconds", offset)) + "\n" + gpu +
                "CPU    " + Usage.Percent(history.Cpu[index].Value) + "     " + T("ram") + "    " + Usage.Percent(history.Mem[index].Value) +
                "\n↓   " + Fmt.Bytes(history.Rx[index].Value, true) + "     ↑   " + Fmt.Bytes(history.Tx[index].Value, true);
            readings.PlacementTarget = inspecting;
            readings.PlacementRectangle = new Rect(fraction * inspecting.ActualWidth, -5, 1, 1);
            readings.IsOpen = true;
        }

        static FrameworkElement Legend(string name, string color, bool dashed = false)
        {
            var line = new System.Windows.Shapes.Line { X2 = 15, Y1 = 2, Y2 = 2, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center };
            Color(line, System.Windows.Shapes.Shape.StrokeProperty, color);
            if (dashed) line.StrokeDashArray = DashStyles.Dash.Dashes;
            return Row(line, Caption(name, 11, "HeroSub").Gap(5));
        }
        void LayoutTabs()
        {
            if (gpuIds.Length < 2 || ActualWidth <= 0) return;
            bool dense = gpuIds.Length > 4;
            bool stacked = dense && ActualWidth < 460;
            Grid.SetRow(tabs, stacked ? 1 : 0);
            Grid.SetColumn(tabs, stacked ? 0 : 1);
            Grid.SetColumnSpan(tabs, stacked ? 2 : 1);
            tabs.Margin = stacked ? new Thickness(-4, 6, 0, 0) : new Thickness(12, 0, 0, 0);
            int columns = dense ? (ActualWidth < 760 ? 4 : 8) : (ActualWidth < 574 ? 2 : 4);
            tabs.Columns = Math.Min(columns, gpuIds.Length);
            tabs.Width = stacked ? ActualWidth + 4 : Math.Max(0, Math.Min(tabs.Columns * (dense ? 74 : 104), ActualWidth - 150));
        }

        void Reflow()
        {
            LayoutTabs();
            bool small = ActualWidth < 680, stack = ActualWidth < 545;
            if (small != compactHero)
            {
                compactHero = small;
                heroGrid.ColumnDefinitions[0].MinWidth = small ? 0 : 316;
                heroGrid.ColumnDefinitions[1].Width = new GridLength(small ? 0 : 1.43, GridUnitType.Star);
                Grid.SetRow(right, small ? 1 : 0);
                Grid.SetColumn(right, small ? 0 : 1);
                right.Margin = small ? new Thickness(0, 12, 0, 0) : new Thickness(18, 0, 0, 0);
                gpuDetails.Columns = small ? 2 : 4;
                gpuDetails.Rows = small ? 2 : 1;
                for (int i = 0; i < 4; i++)
                {
                    var cell = (Border)gpuDetails.Children[i];
                    bool first = i % gpuDetails.Columns == 0;
                    cell.BorderThickness = new Thickness(first ? 0 : 1, 0, 0, 0);
                    cell.Padding = new Thickness(first ? 0 : 14, 0, 3, 0);
                    cell.Margin = new Thickness(0, small && i >= 2 ? 8 : 0, 0, 0);
                }
            }
            if (stack != compactResources)
            {
                compactResources = stack;
                var cards = new[] { cpu, mem, net };
                for (int i = 0; i < 3; i++)
                {
                    Grid.SetRow(cards[i], stack ? i : 0);
                    Grid.SetColumn(cards[i], stack ? 0 : i);
                    Grid.SetColumnSpan(cards[i], stack ? 3 : 1);
                    cards[i].Margin = stack ? new Thickness(0, i == 0 ? 0 : 6, 0, 0) : new Thickness(i == 0 ? 0 : 5, 0, i == 2 ? 0 : 5, 0);
                }
            }
        }
        public void Update(Snapshot s, History h)
        {
            snapshot = s;
            history = h;
            var ids = s.gpu.Length > 1 ? s.gpu.Select(g => g.i).ToArray() : Array.Empty<int>();
            if (!ids.SequenceEqual(gpuIds))
            {
                tabs.Children.Clear();
                gpuIds = ids;
                LayoutTabs();
                foreach (int id in ids)
                {
                    var btn = Button("", () => SelectGpu(id));
                    btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    btn.Padding = new Thickness(6, 4, 6, 5);
                    btn.Content = new GpuTab(ids.Length > 4);
                    btn.Margin = new Thickness(4, 2, 0, 2);
                    tabs.Children.Add(btn);
                }
            }
            RefreshGpu();
            cpu.Update(Fmt.N(s.cpu.busy, "0.#"), "%", T("logicalCores", s.n) + (s.cpu.load?.Length > 0 ? "  ·  " + T("load", Fmt.N(s.cpu.load[0], "0.00")) : ""), h, h.Cpu);
            mem.Update(Fmt.N(h.Mem.Last().Value, "0.#"), "%", Fmt.Bytes(s.mem.used) + " / " + Fmt.Bytes(s.mem.total), h, h.Mem);
            var throughput = Fmt.Bytes(s.net.Sum(), true).Split(' ');
            double limit = Math.Max(1024, 1.08 * Math.Max(h.Rx.Max(x => x.Value), h.Tx.Max(x => x.Value)));
            net.Update(throughput[0], throughput[1], "↓ " + Fmt.Bytes(s.net[0], true) + "   ↑ " + Fmt.Bytes(s.net[1], true), h, h.Rx, h.Tx, limit);
            if (coreBox.Visibility == Visibility.Visible)
                UpdateCores();
            processes.Update(s, s.gpu.Length == 0 ? (int?)null : h.SelectedGpu);
            ShowReadings(true);
        }
        void SelectGpu(int id)
        {
            if (history.SelectedGpu == id || !gpuIds.Contains(id)) return;
            history.SelectedGpu = id;
            RefreshGpu();
            ShowReadings(true);
            processes.SetGpu(id);
        }

        void RefreshGpu()
        {
            int selected = history.SelectedGpu;
            var g = snapshot.gpu.FirstOrDefault(x => x.i == selected);
            gpuBox.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            gpuEmpty.Visibility = g == null ? Visibility.Visible : Visibility.Collapsed;
            gpuEmpty.Text = T(snapshot.gpu_status == "disabled" ? "gpuDisabled" : snapshot.gpu_status == "pending" ? "gpuPending" : snapshot.gpu_status == "unavailable" ? "gpuUnavailable" : "noGpu");
            tabs.Visibility = gpuIds.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < tabs.Children.Count; i++)
            {
                var item = snapshot.gpu[i];
                var b = (Button)tabs.Children[i];
                ((GpuTab)b.Content).Update(item);
                string free = Fmt.Free(item);
                Tip(b, "GPU " + item.i + "  ·  " + Fmt.Model(item.name) +
                    "\n" + T("compute") + "  " + Usage.Percent(item.util) + "     " + T("vramRatio") + "  " + Usage.Percent(item.MemoryPercent) +
                    "\n" + Fmt.Vram(item) + (free == null ? "" : "  ·  " + free));
                bool active = item.i == selected;
                if (!Equals(b.Tag, active))
                {
                    b.Tag = active;
                    Color(b, Control.BackgroundProperty, active ? "Selected" : "Surface");
                    Color(b, Control.ForegroundProperty, active ? "Accent" : "Sub");
                }
            }
            if (g == null)
                return;
            tag.Text = "GPU " + g.i;
            model.Text = Fmt.Model(g.name);
            model.ToolTip = g.name;
            bool known = g.procs != null && g.processes_known != false;
            state.Text = g.util == null ? T("unknownUtil") : g.util > 0 ? T("computing") : g.procs?.Length > 0 || g.mem > Math.Max(512, (g.memtot ?? 0) * .05) ? T("memoryInUse") : known ? T("idle") : T("noCompute");
            gauge.Value = g.util;
            util.Text = Usage.Percent(g.util);
            ratio.Text = Usage.Percent(g.MemoryPercent);
            vram.ToolTip = Fmt.Free(g);
            vram.Text = Fmt.Vram(g);
            heat.Text = g.temp.HasValue ? Fmt.N(g.temp) + " °C" : "—";
            power.Text = g.power.HasValue ? Fmt.N(g.power) + " W" : "—";
            jobs.IsEnabled = known;
            jobsArrow.Visibility = known ? Visibility.Visible : Visibility.Collapsed;
            tasks.Text = known ? T("quantity", g.procs.Length) : "—";
            if (history.Cards.TryGetValue(g.i, out var pair))
                gpuPlot.Update(history, pair[0], pair[1]);
        }
        public void RefreshLanguage() => processes.UpdateLabels();
        public void RefreshPalette()
        {
            gauge.InvalidateVisual();
            foreach (var plot in plots) plot.InvalidateVisual();
        }

        void UpdateCores()
        {
            var values = snapshot.cpu.cores;
            while (cores.Children.Count > values.Length)
                cores.Children.RemoveAt(cores.Children.Count - 1);
            for (int i = 0; i < values.Length; i++)
            {
                if (i == cores.Children.Count)
                    cores.Children.Add(Box(null, "Accent", 3).WithSize(17, 13).Gap(2, 2, 2, 2));
                var b = (Border)cores.Children[i];
                b.Opacity = .18 + .82 * Math.Max(0, Math.Min(1, values[i] / 100));
                b.ToolTip = "CPU " + i + "  ·  " + Fmt.N(values[i], "0.#") + "%";
            }
        }
    }

    static class ElementSize
    {
        public static T WithSize<T>(this T e, double w, double h) where T : FrameworkElement { e.Width = w; e.Height = h; return e; }
    }
}
