using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Duskbreaker.Anim;
using Duskbreaker.Combat;
using Godot;

namespace Duskbreaker.Dev;

/// <summary>Headless balance report: <c>godot --headless --path . res://Scenes/Dev/Balance.tscn</c>. AI against AI, no rendering, fixed seeds, sides swapped.</summary>
public partial class Balance : Node
{
    private static readonly uint Off = uint.TryParse(OS.GetEnvironment("BALANCE_OFF"), out var o) ? o : 0; // other seed set
    private const int PerPairing = 40, Mirror = 14, Clock = 99 * 60, Threads = 4;
    private enum Src { Normal, Tilt, Jutsu, Ultimate, Shuriken, Throw, Assist, Counter, Other }
    private static readonly string[] SrcName = { "normal", "tilt", "jutsu", "ultimate", "shuriken", "throw", "assist", "counter", "other" };
    private static readonly HashSet<string> JutsuIds = new() { "pSand", "pFire", "pIce", "pCrescent", "pBolt", "pCyclone", "pVoid" };

    private readonly record struct Job(int A, int B, int La, int Lb, int? Pa, int? Pb, uint Seed);

    private sealed class Res
    {
        public int Winner, Ticks; public bool TimeOut;
        public readonly float[,] Dmg = new float[2, 9]; public readonly float[] StatDmg = new float[2];
        public readonly int[,] Count = new int[2, 4]; // perfect guards, substitutions, counters, ultimates
        public readonly List<int>[] Combos = { new(), new() };
    }

    private static Src Classify(CombatEvent e)
    {
        string id = e.Move!.Id;
        if (e.A!.Team.Partner == e.A && e.A != e.A.Team.Active) return Src.Assist;
        if (id == "throw") return Src.Throw;
        if (id.StartsWith("tilt")) return Src.Tilt;
        if (id is "pStar" or "pStarChakra") return Src.Shuriken;
        if (JutsuIds.Contains(id)) return Src.Jutsu;
        if (id == "counterBlast") return Src.Counter;
        if (id is "burst" or "clashWin") return Src.Other;
        return Src.Normal;
    }

    private static Res Play(Job j)
    {
        var w = new CombatWorld(j.Seed, Roster.All[j.A], j.Pa is { } x ? Roster.All[x] : null, Roster.All[j.B], j.Pb is { } y ? Roster.All[y] : null) { BossPhases = false };
        w.Brains[0] = new FighterAI(w, j.La, Roster.All[j.A].Style); w.Brains[1] = new FighterAI(w, j.Lb, Roster.All[j.B].Style);
        var r = new Res(); var prev = new int[2]; var none = default(InputFrame);
        void Close(int t, int c) { if (c > 0) r.Combos[t].Add(c); }
        for (int i = 0; i < Clock && !w.Over; i++)
        {
            w.Step(none, none);
            foreach (var e in w.Events)
            {
                int t = e.A?.Team.Index ?? 0;
                switch (e.Kind)
                {
                    case EvKind.Hit when e.Move != null && e.Move.Id != "grab": r.Dmg[t, (int)Classify(e)] += e.Power; break; // "grab" only starts the throw, the throw deals the damage
                    case EvKind.UltEnd: r.Dmg[t, (int)Src.Ultimate] += e.Power; break;
                    case EvKind.PerfectGuard: r.Count[t, 0]++; break;
                    case EvKind.Substitute: r.Count[t, 1]++; break;
                    case EvKind.CounterTrigger: r.Count[t, 2]++; break;
                    case EvKind.UltCine: r.Count[t, 3]++; break;
                }
            }
            w.Events.Clear();
            for (int t = 0; t < 2; t++) { int c = w.Teams[t].Combo; if (c < prev[t]) Close(t, prev[t]); prev[t] = c; }
        }
        for (int t = 0; t < 2; t++) { Close(t, prev[t]); r.StatDmg[t] = w.Teams[t].Stats.Damage; }
        if (!w.Over) { r.TimeOut = true; w.TimeUp(); }
        r.Winner = w.Winner; r.Ticks = w.Tick; return r;
    }

    private static Res[] RunAll(List<Job> jobs)
    {
        var res = new Res[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k => res[k] = Play(jobs[k]));
        return res;
    }

    /// <summary>Score of the left side (1 win, .5 draw).</summary>
    private static double Left(Res r) => r.Winner == 0 ? 1 : r.Winner < 0 ? .5 : 0;
    private static string Pct(double v) => $"{v * 100,5:0.0}%";

    public override void _Ready()
    {
        var sb = new StringBuilder(); var total = System.Diagnostics.Stopwatch.StartNew();
        try { Report(sb); } catch (Exception e) { sb.AppendLine(e.ToString()); GD.PrintErr(e.ToString()); }
        sb.AppendLine($"\ntotal {total.Elapsed.TotalSeconds:0.0} s on {Threads} threads");
        GD.Print(sb.ToString()); GetTree().Quit();
    }

    private static void Warm()
    {
        // every lazy static is built on this thread before any worker starts
        _ = MoveLibrary.Moves.Count; _ = PoseLibrary.All.Count; _ = RigData.Parents;
        foreach (var a in Roster.All) foreach (var b in Roster.All) Play(new(a.Index, b.Index, 2, 2, null, null, 1));
    }

    private static void Report(StringBuilder sb)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); Warm(); sb.AppendLine($"warm-up (49 full matches, serial) {sw.Elapsed.TotalSeconds:0.0} s");
        var all = new List<(string Name, Res[] R, List<Job> J)>();

        // (a) 1v1 round robin per level
        foreach (int lv in new[] { 1, 2 })
        {
            sw.Restart(); var jobs = new List<Job>(); uint seed = (uint)(lv * 100000) + Off;
            for (int a = 0; a < 7; a++) for (int b = a; b < 7; b++)
            {
                int n = a == b ? Mirror : PerPairing;
                for (int k = 0; k < n; k++) jobs.Add(k % 2 == 0 ? new(a, b, lv, lv, null, null, ++seed) : new(b, a, lv, lv, null, null, ++seed));
            }
            var res = RunAll(jobs); all.Add(($"level {lv}", res, jobs)); Round(sb, lv, jobs, res); sb.AppendLine($"[{sw.Elapsed.TotalSeconds:0.0} s, {jobs.Count} matches]");
        }

        // (b) level against level
        foreach (var (hi, lo) in new[] { (1, 0), (2, 1), (2, 0) })
        {
            sw.Restart(); var mir = new List<Job>(); var mix = new List<Job>(); uint seed = (uint)(hi * 1000 + lo) * 100000 + Off;
            for (int f = 0; f < 7; f++) for (int rep = 0; rep < 8; rep++) { mir.Add(new(f, f, hi, lo, null, null, ++seed)); mir.Add(new(f, f, lo, hi, null, null, ++seed)); }
            for (int a = 0; a < 7; a++) for (int b = 0; b < 7; b++) if (a != b) for (int rep = 0; rep < 2; rep++) { mix.Add(new(a, b, hi, lo, null, null, ++seed)); mix.Add(new(a, b, lo, hi, null, null, ++seed)); }
            var rm = RunAll(mir); var rx = RunAll(mix);
            double Hi(List<Job> js, Res[] rs) => Enumerable.Range(0, js.Count).Average(k => js[k].La == hi ? Left(rs[k]) : 1 - Left(rs[k]));
            int Dr(Res[] rs) => rs.Count(r => r.Winner < 0);
            sb.AppendLine($"(b) level {hi} vs level {lo}: mirror {Pct(Hi(mir, rm))} ({mir.Count} matches, {Dr(rm)} draws, {rm.Count(r => r.TimeOut)} time-outs)   mixed {Pct(Hi(mix, rx))} ({mix.Count} matches, {Dr(rx)} draws, {rx.Count(r => r.TimeOut)} time-outs)   [{sw.Elapsed.TotalSeconds:0.0} s]");
            all.Add(($"{hi}v{lo} mirror", rm, mir)); all.Add(($"{hi}v{lo} mixed", rx, mix));
        }

        // (c) assists only exist with partners: one level-2 batch with them
        sw.Restart(); var pj = new List<Job>(); for (int g = 0; g < 140; g++) { int a = g % 7, b = (g / 7 + a + 1) % 7; pj.Add(new(a, b, 2, 2, (a + 2) % 7, (b + 3) % 7, (uint)(900000 + g))); }
        var pr = RunAll(pj); sb.AppendLine($"\n=== partnered level-2 batch ({pj.Count} matches, assists and switches allowed) [{sw.Elapsed.TotalSeconds:0.0} s]");
        Shares(sb, pj, pr, 2); Counts(sb, pr);
        sb.AppendLine($"  side win rate (left): {Pct(pr.Average(Left))}; time-outs {pr.Count(r => r.TimeOut)}; avg length {pr.Average(r => r.Ticks) / 60:0.0} s");

        // (d) side bias over everything without partners
        sb.AppendLine("\n=== (d) left side win rate, all sections");
        foreach (var (name, r, j) in all) sb.AppendLine($"  {name,-14} left {Pct(r.Average(Left))}  left wins {r.Count(x => x.Winner == 0)}, right wins {r.Count(x => x.Winner == 1)}, draws {r.Count(x => x.Winner < 0)} of {r.Length}");
        var mirrors = all.Take(2).SelectMany(s => s.R.Where((_, k) => s.J[k].A == s.J[k].B)).ToArray();
        sb.AppendLine($"  same fighter both sides (a, levels 1+2): left {Pct(mirrors.Average(Left))} over {mirrors.Length} matches");
    }

    private static void Round(StringBuilder sb, int lv, List<Job> jobs, Res[] res)
    {
        sb.AppendLine($"\n=== (a) AI level {lv}, 1v1, no partners, {jobs.Count} matches ({PerPairing} per pairing, {Mirror} per mirror), BossPhases off");
        var score = new double[7, 7]; var n = new int[7, 7];
        for (int k = 0; k < jobs.Count; k++)
        {
            var (a, b, s) = (jobs[k].A, jobs[k].B, Left(res[k])); score[a, b] += s; n[a, b]++;
            if (a != b) { score[b, a] += 1 - s; n[b, a]++; }
        }
        sb.AppendLine("matrix: row fighter's score against column fighter (diagonal = left side's score in the mirror)");
        sb.Append("          "); foreach (var d in Roster.All) sb.Append($"{d.English,8}"); sb.AppendLine("     overall");
        foreach (var d in Roster.All)
        {
            sb.Append($"{d.English,-10}"); double sum = 0; int cnt = 0;
            for (int j = 0; j < 7; j++) { sb.Append($"{score[d.Index, j] / n[d.Index, j] * 100,7:0}%"); if (j != d.Index) { sum += score[d.Index, j]; cnt += n[d.Index, j]; } }
            sb.AppendLine($"   {Pct(sum / cnt)} ({cnt})");
        }
        sb.AppendLine($"matches: avg length {res.Average(r => r.Ticks) / 60:0.0} s, median {res.Select(r => r.Ticks).OrderBy(t => t).ElementAt(res.Length / 2) / 60.0:0.0} s, time-outs {res.Count(r => r.TimeOut)} ({Pct(res.Count(r => r.TimeOut) / (double)res.Length)}), draws {res.Count(r => r.Winner < 0)}, KO {res.Count(r => !r.TimeOut)}");
        Shares(sb, jobs, res, lv); Counts(sb, res);
    }

    private static void Shares(StringBuilder sb, List<Job> jobs, Res[] res, int lv)
    {
        sb.AppendLine($"(c) damage share by source, per fighter (event-derived; level {lv})");
        sb.Append($"{"",-10}"); foreach (var s in SrcName) sb.Append($"{s,9}"); sb.AppendLine("   avg dmg/match  coverage");
        for (int f = 0; f <= 7; f++)
        {
            var sum = new double[9]; double stat = 0; int m = 0;
            for (int k = 0; k < jobs.Count; k++) for (int t = 0; t < 2; t++)
            {
                if (f < 7 && (t == 0 ? jobs[k].A : jobs[k].B) != f) continue;
                m++; stat += res[k].StatDmg[t]; for (int s = 0; s < 9; s++) sum[s] += res[k].Dmg[t, s];
            }
            double tot = sum.Sum(); sb.Append($"{(f < 7 ? Roster.All[f].English : "ALL"),-10}");
            for (int s = 0; s < 9; s++) sb.Append($"{sum[s] / tot * 100,8:0.0}%");
            sb.AppendLine($"   {tot / m,10:0}      {tot / stat * 100:0.0}%");
        }
    }

    private static void Counts(StringBuilder sb, Res[] res)
    {
        var all = res.SelectMany(r => r.Combos[0].Concat(r.Combos[1])).OrderBy(c => c).ToArray(); var big = all.Where(c => c >= 2).ToArray();
        double P95(int[] a) => a.Length == 0 ? 0 : a[Math.Min(a.Length - 1, (int)Math.Ceiling(a.Length * .95) - 1)];
        sb.AppendLine($"combos (hits before the chain drops): all {all.Length / (double)res.Length:0.0}/match avg {all.Average():0.0} p95 {P95(all):0}; only 2+ hits: {big.Length / (double)res.Length:0.0}/match avg {big.Average():0.0} p95 {P95(big):0} max {all[^1]}");
        string[] n = { "perfect guards", "substitutions", "counters triggered", "ultimates" };
        sb.AppendLine("per match (both sides together): " + string.Join(", ", Enumerable.Range(0, 4).Select(i => $"{n[i]} {res.Average(r => r.Count[0, i] + r.Count[1, i]):0.00}")));
    }
}
