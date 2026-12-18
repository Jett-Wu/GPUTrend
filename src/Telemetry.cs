using System;
using static LabMon.Locale;
using System.Collections.Generic;
using System.Linq;

namespace LabMon
{
    sealed class History
    {
        public readonly List<Reading> Cpu = new List<Reading>(), Mem = new List<Reading>(), Rx = new List<Reading>(), Tx = new List<Reading>();
        public readonly Dictionary<int, List<Reading>[]> Cards = new Dictionary<int, List<Reading>[]>();
        public double End { get; private set; }
        public Snapshot Latest { get; private set; }
        public int SelectedGpu = -1;
        public DateTime ReceivedAt { get; private set; }
        public bool Interrupted { get; set; }
        public double MaxGap => Math.Max(3.5, Latest.interval * 2.5);

        // Snap to a recorded point only on a drawn segment or immediately beside its endpoint.
        public int Nearest(double time)
        {
            if (Cpu.Count == 0) return -1;
            int i = Cpu.Count - 1;
            while (i > 0 && time < (Cpu[i].Time + Cpu[i - 1].Time) / 2) i--;
            var point = Cpu[i];
            if (double.IsNaN(point.Value)) return -1;
            if (Math.Abs(time - point.Time) <= .5) return i;
            int j = time < point.Time ? i - 1 : i + 1;
            return j >= 0 && j < Cpu.Count && !double.IsNaN(Cpu[j].Value) &&
                Math.Abs(Cpu[j].Time - point.Time) <= MaxGap ? i : -1;
        }
        static void Push(List<Reading> list, double t, double? v)
        {
            list.Add(new Reading(t, v ?? double.NaN));
            int n = 0;
            while (n < list.Count && (list[n].Time < t - 60 || list.Count - n > 181))
                n++;
            if (n > 0)
                list.RemoveRange(0, n);
        }
        public void Add(Snapshot s)
        {
            Latest = s;
            if (s.ts == End)
                return;
            ReceivedAt = DateTime.Now;
            if (s.ts < End)
            { Cpu.Clear(); Mem.Clear(); Rx.Clear(); Tx.Clear(); Cards.Clear(); }
            if (Interrupted && End > 0 && s.ts - End > Math.Max(1.5, s.interval * 1.5))
            {
                double gap = (End + s.ts) / 2;
                foreach (var line in new[] { Cpu, Mem, Rx, Tx }.Concat(Cards.Values.SelectMany(pair => pair)))
                    Push(line, gap, null);
            }
            Interrupted = false;
            End = s.ts;
            Push(Cpu, End, s.cpu.busy);
            Push(Mem, End, 100.0 * s.mem.used / s.mem.total);
            Push(Rx, End, s.net[0]);
            Push(Tx, End, s.net[1]);
            var ids = new HashSet<int>(s.gpu.Select(g => g.i));
            if (ids.Count > 0 && !ids.Contains(SelectedGpu)) SelectedGpu = s.gpu[0].i;
            foreach (int old in Cards.Keys.Where(id => !ids.Contains(id)).ToArray())
            {
                var pair = Cards[old];
                if (!pair.Any(line => line.Any(r => r.Time >= End - 60 && !double.IsNaN(r.Value))))
                    Cards.Remove(old);
                else if (pair.Any(line => !double.IsNaN(line[line.Count - 1].Value)))
                    foreach (var line in pair) Push(line, End, null);
            }
            foreach (var g in s.gpu)
            {
                if (!Cards.TryGetValue(g.i, out var pair))
                    Cards[g.i] = pair = new[] { new List<Reading>(), new List<Reading>() };
                Push(pair[0], End, g.util);
                Push(pair[1], End, g.MemoryPercent);
            }
        }
    }

    static class Fmt
    {
        static readonly string[] Units = { "B", "KiB", "MiB", "GiB", "TiB" };
        public static string N(double? v, string format = "0") => v.HasValue ? v.Value.ToString(format, Locale.Culture) : "—";
        public static string Bytes(double v, bool rate = false)
        {
            int i = 0;
            while (v >= 1024 && i < Units.Length - 1)
            { v /= 1024; i++; }
            return N(v, v >= 100 || i == 0 ? "0" : "0.#") + " " + Units[i] + (rate ? "/s" : "");
        }
        public static string Up(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, Math.Min(seconds, 3153600000)));
            return t.Days > 0 ? T("daysHours", t.Days, t.Hours) : t.Hours > 0 ? T("hoursMins", t.Hours, t.Minutes) : t.Minutes > 0 ? T("minutes", t.Minutes) : T("seconds", t.Seconds);
        }
        public static string Vram(Gpu g)
        {
            if (g.mem == null && g.memtot == null) return "—";
            if (g.mem > 0 && g.mem < 102.4)
                return Bytes(g.mem.Value * 1048576) + " / " + N(g.memtot / 1024, "0.#") + " GiB";
            return N(g.mem / 1024, "0.#") + " / " + N(g.memtot / 1024, "0.#") + " GiB";
        }
        public static string Free(Gpu g) => g.memfree >= 0 ? T("freeVram", Bytes(g.memfree.Value * 1048576)) :
            g.memtot > 0 && g.mem.HasValue
            ? T("freeVram", "≈ " + Bytes(Math.Max(0, g.memtot.Value - g.mem.Value) * 1048576)) : null;
        public static string Model(string name) => (name ?? "GPU").Replace("NVIDIA ", "").Replace("-SXM4-", " · ").Replace("-SXM5-", " · ");
    }
}
