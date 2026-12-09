using System;
using System.Collections.Generic;

namespace Slide.Core
{
    /// <summary>Small deterministic PRNG (SplitMix64) so a seed gives the same level on every device and runtime.</summary>
    public sealed class Rng
    {
        ulong _s;
        public Rng(ulong seed) { _s = seed; }
        public ulong NextU64()
        {
            ulong z = (_s += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        /// <summary>Uniform int in [min, max).</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextU64() % (ulong)(max - min));
        public double NextDouble() => (NextU64() >> 11) * (1.0 / (1UL << 53));
        public bool Chance(double p) => NextDouble() < p;
    }

    public enum Difficulty { Easy, Normal, Hard, Expert }

    public struct LevelSpec
    {
        public int Width, Height, Pieces, WallsMin, WallsMax, ParMin, ParMax;
        /// <summary>Grey blocks: slide like pieces but have no target.</summary>
        public int Neutrals;
        /// <summary>Stop pads: anything sliding onto one stops there.</summary>
        public int StopsMin, StopsMax;
        public override string ToString() =>
            $"{Width}x{Height} p{Pieces} n{Neutrals} s{StopsMin}-{StopsMax} w{WallsMin}-{WallsMax} par{ParMin}-{ParMax}";
    }

    public enum Mechanic { None, GreyBlocks, StopPads }

    public sealed class Level
    {
        public int Number;
        public ulong Seed;
        public Board Board;
        public int Par;
        public Dir[] Solution;
        public LevelSpec Spec;
        public Difficulty Difficulty;
        public int Attempts;
        /// <summary>Set on the level where a mechanic first appears, so the game can explain it.</summary>
        public Mechanic Introduces;
    }

    public static class LevelGenerator
    {
        public const int MaxAttempts = 400;
        public const int GreyBlocksFrom = 16, StopPadsFrom = 30;

        /// <summary>The difficulty curve. Level numbers start at 1. Mechanics arrive at fixed levels, then mix in.</summary>
        public static LevelSpec SpecFor(int level)
        {
            if (level <= 1) return new LevelSpec { Width = 4, Height = 4, Pieces = 1, WallsMin = 1, WallsMax = 2, ParMin = 2, ParMax = 3 };
            if (level <= 4) return new LevelSpec { Width = 5, Height = 5, Pieces = 1, WallsMin = 2, WallsMax = 4, ParMin = 3, ParMax = 5 };
            if (level <= 12) return new LevelSpec { Width = 5, Height = 5, Pieces = 2, WallsMin = 2, WallsMax = 5, ParMin = 3, ParMax = 6 };
            if (level < GreyBlocksFrom) return new LevelSpec { Width = 6, Height = 6, Pieces = 2, WallsMin = 4, WallsMax = 8, ParMin = 5, ParMax = 8 };
            if (level <= 25) return new LevelSpec { Width = 6, Height = 6, Pieces = 2, Neutrals = 1, WallsMin = 3, WallsMax = 7, ParMin = 5, ParMax = 9 };
            if (level < StopPadsFrom) return new LevelSpec { Width = 6, Height = 6, Pieces = 3, WallsMin = 5, WallsMax = 9, ParMin = 6, ParMax = 10 };
            if (level <= 34) return new LevelSpec { Width = 6, Height = 6, Pieces = 2, StopsMin = 1, StopsMax = 2, WallsMin = 3, WallsMax = 7, ParMin = 5, ParMax = 9 };
            if (level <= 40) return new LevelSpec { Width = 6, Height = 6, Pieces = 3, StopsMin = 1, StopsMax = 2, WallsMin = 4, WallsMax = 8, ParMin = 6, ParMax = 11 };

            // Endless: a sawtooth every 10 levels (a breather after each "boss"), with size, piece count
            // and mechanics varying per level so consecutive puzzles don't feel the same.
            var r = new Rng(Mix(level, 0x5EEDUL));
            int beat = level % 10;
            bool big = r.Chance(Math.Min(0.75, 0.35 + level / 400.0));
            int size = big ? 7 : 6;
            int pieces = r.Chance(Math.Min(0.8, 0.5 + level / 500.0)) ? 3 : 2;
            int wMin = big ? 7 : 5, wMax = big ? 13 : 9;
            var spec = new LevelSpec { Width = size, Height = size, Pieces = pieces, WallsMin = wMin, WallsMax = wMax };
            if (r.Chance(0.35)) spec.Neutrals = 1;
            if (r.Chance(0.35)) { spec.StopsMin = 1; spec.StopsMax = big ? 3 : 2; }
            if (beat == 0) { spec.Pieces = 3; spec.ParMin = 11; spec.ParMax = 15; }
            else if (beat == 1 || beat == 2) { spec.ParMin = 4; spec.ParMax = 7; }
            else { spec.ParMin = 7; spec.ParMax = 11; }
            return spec;
        }

        public static Mechanic IntroducedAt(int level) =>
            level == GreyBlocksFrom ? Mechanic.GreyBlocks : level == StopPadsFrom ? Mechanic.StopPads : Mechanic.None;

        public static Difficulty Rate(int par) =>
            par <= 5 ? Difficulty.Easy : par <= 9 ? Difficulty.Normal : par <= 13 ? Difficulty.Hard : Difficulty.Expert;

        public static Level Generate(int level)
        {
            var l = Generate(level, SpecFor(level), Mix(level, 0x511DEUL));
            l.Introduces = IntroducedAt(level);
            return l;
        }

        // ---------------------------------------------------------------- daily puzzle

        /// <summary>Day 1 of the daily puzzle. Daily #n is n-1 days after this.</summary>
        public static readonly DateTime DailyEpoch = new DateTime(2026, 12, 1);

        public static int DailyNumber(DateTime localDate) => (int)(localDate.Date - DailyEpoch).TotalDays + 1;

        /// <summary>The same puzzle for everyone on a calendar date: a meaty board that uses the mechanics.</summary>
        public static Level Daily(DateTime localDate)
        {
            int key = localDate.Year * 10000 + localDate.Month * 100 + localDate.Day;
            var r = new Rng(Mix(key, 0xDA11UL));
            bool big = r.Chance(0.5);
            var spec = new LevelSpec
            {
                Width = big ? 7 : 6, Height = big ? 7 : 6, Pieces = 3,
                WallsMin = big ? 6 : 4, WallsMax = big ? 11 : 8,
                Neutrals = r.Chance(0.4) ? 1 : 0, ParMin = 8, ParMax = 12
            };
            if (r.Chance(0.4)) { spec.StopsMin = 1; spec.StopsMax = 2; }
            var l = Generate(DailyNumber(localDate), spec, Mix(key, 0xDA1E5UL));
            return l;
        }

        public static Level Generate(int number, LevelSpec spec, ulong seed)
        {
            var rng = new Rng(seed);
            Board best = null; int bestPar = -1; Dir[] bestPath = null;
            int attempt;
            for (attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                var b = TryBuild(spec, rng, out int par, out Dir[] path);
                if (b == null) continue;
                if (par >= spec.ParMin) { best = b; bestPar = par; bestPath = path; break; }
                if (par > bestPar) { best = b; bestPar = par; bestPath = path; }
            }
            if (best == null) throw new InvalidOperationException($"No level generated for {number} ({spec})");
            return new Level
            {
                Number = number, Seed = seed, Board = best, Par = bestPar, Solution = bestPath,
                Spec = spec, Difficulty = Rate(bestPar), Attempts = Math.Min(attempt, MaxAttempts)
            };
        }

        static Board TryBuild(LevelSpec spec, Rng rng, out int par, out Dir[] path)
        {
            par = -1; path = null;
            int w = spec.Width, h = spec.Height, cells = w * h;
            int colored = spec.Pieces, total = spec.Pieces + spec.Neutrals;
            var wall = new bool[cells];
            int walls = rng.Range(spec.WallsMin, spec.WallsMax + 1);
            for (int i = 0; i < walls; i++) wall[rng.Range(0, cells)] = true;
            KeepLargestRegion(w, h, wall);

            var open = new List<int>();
            for (int c = 0; c < cells; c++) if (!wall[c]) open.Add(c);
            if (open.Count < total * 3 + spec.StopsMax) return null;

            var start = new int[total];
            for (int i = 0; i < total; i++)
            {
                int k = rng.Range(i, open.Count);
                (open[i], open[k]) = (open[k], open[i]);
                start[i] = open[i];
            }

            bool[] stop = null;
            int stops = rng.Range(spec.StopsMin, spec.StopsMax + 1);
            if (stops > 0)
            {
                // Pads only where a piece would otherwise slide straight through (open on both sides of an
                // axis): a pad in a corner or dead end does nothing. Never under a starting piece.
                var padCells = new List<int>();
                for (int i = total; i < open.Count; i++)
                {
                    int c = open[i], x = c % w, y = c / w;
                    bool horiz = x > 0 && x < w - 1 && !wall[c - 1] && !wall[c + 1];
                    bool vert = y > 0 && y < h - 1 && !wall[c - w] && !wall[c + w];
                    if (horiz || vert) padCells.Add(c);
                }
                if (padCells.Count < stops) return null;
                stop = new bool[cells];
                for (int i = 0; i < stops; i++) stop[padCells[rng.Range(0, padCells.Count)]] = true;
            }

            // Breadth-first over every reachable state. For each arrangement of the COLOURED pieces
            // (grey blocks can be anywhere) remember the first, i.e. shallowest, state that shows it:
            // that depth is exactly the par of a level whose targets are that arrangement.
            var probe = new Board(w, h, wall, start, (int[])start.Clone(), stop);
            var byDepth = Explore(probe, start, colored, spec.ParMax, out var parents, out var witness);
            int deepest = byDepth.Count - 1;
            if (deepest < spec.ParMin) return null;

            int lo = spec.ParMin, hi = Math.Min(spec.ParMax, deepest);
            int want = lo + (int)Math.Round((hi - lo) * Math.Sqrt(rng.NextDouble()));
            var targets = new int[colored];
            for (int d = want; d >= lo; d--)
            {
                var layer = byDepth[d];
                for (int tries = 0; tries < 24 && layer.Count > 0; tries++)
                {
                    ulong proj = layer[rng.Range(0, layer.Count)];
                    Board.Unpack(proj, targets);
                    if (!Acceptable(start, targets)) continue;
                    var t = new int[total];
                    for (int i = 0; i < total; i++) t[i] = i < colored ? targets[i] : -1;
                    var board = new Board(w, h, wall, start, t, stop);
                    var candidatePath = TracePath(parents, witness[proj], Board.Pack(start), d);
                    if (!MechanicsMatter(board, candidatePath, d)) continue;
                    par = d;
                    path = candidatePath;
                    return board;
                }
            }
            return null;
        }

        /// <summary>
        /// A level that has pads or grey blocks must need them: the optimal solution rests a piece on a pad,
        /// and taking the grey blocks away changes the puzzle (different par, or no solution).
        /// </summary>
        static bool MechanicsMatter(Board board, Dir[] path, int par)
        {
            if (board.Stop != null)
            {
                bool usedPad = false;
                var s = board.NewState();
                foreach (var dir in path)
                {
                    board.Move(s, dir, s);
                    for (int i = 0; i < s.Length && !usedPad; i++) if (board.Stop[s[i]]) usedPad = true;
                    if (usedPad) break;
                }
                if (!usedPad) return false;
            }
            int colored = board.ColoredCount;
            if (colored < board.PieceCount)
            {
                var start = new int[colored]; var targets = new int[colored];
                System.Array.Copy(board.Start, start, colored);
                System.Array.Copy(board.Targets, targets, colored);
                var without = new Board(board.Width, board.Height, board.Wall, start, targets, board.Stop);
                var r = Solver.Solve(without, without.NewState(), maxDepth: par + 6, maxStates: 60_000);
                if (r.Solvable && r.Par == par) return false;
            }
            return true;
        }

        /// <summary>Every coloured piece must actually travel (targets come from a real state, so they never overlap).</summary>
        static bool Acceptable(int[] start, int[] targets)
        {
            for (int i = 0; i < targets.Length; i++)
                if (start[i] == targets[i]) return false;
            return true;
        }

        static ulong PackFirst(int[] state, int n)
        {
            ulong key = 0;
            for (int i = 0; i < n; i++) key |= (ulong)(byte)state[i] << (8 * i);
            return key;
        }

        /// <summary>
        /// BFS from the start. Returns, per depth, the coloured-piece arrangements first seen at that depth,
        /// plus a witness full state for each (to rebuild the solution path).
        /// </summary>
        static List<List<ulong>> Explore(Board b, int[] start, int colored, int maxDepth,
            out Dictionary<ulong, (ulong, Dir)> parents, out Dictionary<ulong, ulong> witness)
        {
            int n = start.Length;
            ulong s = Board.Pack(start);
            parents = new Dictionary<ulong, (ulong, Dir)> { [s] = (s, Dir.Up) };
            witness = new Dictionary<ulong, ulong> { [PackFirst(start, colored)] = s };
            var byDepth = new List<List<ulong>> { new List<ulong> { PackFirst(start, colored) } };
            var frontier = new List<ulong> { s };
            var cur = new int[n]; var res = new int[n];
            for (int d = 1; d <= maxDepth; d++)
            {
                var next = new List<ulong>();
                var fresh = new List<ulong>();
                foreach (ulong key in frontier)
                {
                    Board.Unpack(key, cur);
                    foreach (Dir dir in DirExt.All)
                    {
                        if (!b.Move(cur, dir, res)) continue;
                        ulong k = Board.Pack(res);
                        if (parents.ContainsKey(k)) continue;
                        parents[k] = (key, dir);
                        next.Add(k);
                        ulong proj = PackFirst(res, colored);
                        if (!witness.ContainsKey(proj)) { witness[proj] = k; fresh.Add(proj); }
                    }
                }
                if (next.Count == 0) break;
                byDepth.Add(fresh);
                frontier = next;
                if (parents.Count > Solver.DefaultMaxStates) break;
            }
            return byDepth;
        }

        static Dir[] TracePath(Dictionary<ulong, (ulong, Dir)> parents, ulong end, ulong start, int length)
        {
            var p = new Dir[length];
            ulong k = end;
            for (int i = length - 1; i >= 0; i--) { var e = parents[k]; p[i] = e.Item2; k = e.Item1; }
            return p;
        }

        /// <summary>Walls can cut the grid into islands; seal every open cell outside the biggest region.</summary>
        static void KeepLargestRegion(int w, int h, bool[] wall)
        {
            int cells = w * h;
            var region = new int[cells];
            for (int i = 0; i < cells; i++) region[i] = -1;
            int bestId = -1, bestSize = 0, id = 0;
            var stack = new Stack<int>();
            for (int c = 0; c < cells; c++)
            {
                if (wall[c] || region[c] >= 0) continue;
                int size = 0;
                stack.Push(c); region[c] = id;
                while (stack.Count > 0)
                {
                    int v = stack.Pop(); size++;
                    int x = v % w, y = v / w;
                    if (x > 0) Visit(v - 1, id);
                    if (x < w - 1) Visit(v + 1, id);
                    if (y > 0) Visit(v - w, id);
                    if (y < h - 1) Visit(v + w, id);
                }
                if (size > bestSize) { bestSize = size; bestId = id; }
                id++;
            }
            for (int c = 0; c < cells; c++) if (!wall[c] && region[c] != bestId) wall[c] = true;

            void Visit(int v, int regionId)
            {
                if (wall[v] || region[v] >= 0) return;
                region[v] = regionId;
                stack.Push(v);
            }
        }

        public static ulong Mix(int level, ulong salt)
        {
            ulong z = (ulong)(uint)level * 0x9E3779B97F4A7C15UL ^ salt;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
