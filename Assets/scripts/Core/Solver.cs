using System.Collections.Generic;

namespace Slide.Core
{
    public readonly struct SolveResult
    {
        /// <summary>Fewest moves to solve, or -1 if unsolvable (within the search limits).</summary>
        public readonly int Par;
        /// <summary>One optimal move sequence (empty when unsolvable or already solved).</summary>
        public readonly Dir[] Path;
        /// <summary>Distinct states visited: a rough measure of how big the puzzle "feels".</summary>
        public readonly int StatesExplored;
        /// <summary>True when the search stopped at a limit, so "unsolvable" is not proven.</summary>
        public readonly bool Truncated;

        public SolveResult(int par, Dir[] path, int states, bool truncated)
        {
            Par = par; Path = path; StatesExplored = states; Truncated = truncated;
        }

        public bool Solvable => Par >= 0;
    }

    /// <summary>Breadth-first search over tilt states. Finds a shortest solution.</summary>
    public static class Solver
    {
        public const int DefaultMaxStates = 400_000;

        public static SolveResult Solve(Board board, int[] from, int maxDepth = int.MaxValue, int maxStates = DefaultMaxStates)
        {
            int n = board.PieceCount;
            if (board.IsSolved(from)) return new SolveResult(0, new Dir[0], 1, false);

            ulong startKey = Board.Pack(from);
            // parent key + move into this state; the start maps to itself.
            var parent = new Dictionary<ulong, (ulong key, Dir dir)>(4096) { [startKey] = (startKey, Dir.Up) };
            var frontier = new List<ulong> { startKey };
            var next = new List<ulong>();
            var cur = new int[n];
            var res = new int[n];
            bool truncated = false;

            for (int depth = 1; depth <= maxDepth && frontier.Count > 0; depth++)
            {
                next.Clear();
                foreach (ulong key in frontier)
                {
                    Board.Unpack(key, cur);
                    foreach (Dir d in DirExt.All)
                    {
                        if (!board.Move(cur, d, res)) continue;
                        ulong k = Board.Pack(res);
                        if (parent.ContainsKey(k)) continue;
                        parent[k] = (key, d);
                        if (board.IsSolved(res)) return new SolveResult(depth, BuildPath(parent, k, startKey, depth), parent.Count, false);
                        next.Add(k);
                    }
                }
                if (parent.Count > maxStates) { truncated = true; break; }
                var t = frontier; frontier = next; next = t;
            }
            if (frontier.Count > 0) truncated = true; // hit maxDepth with states left
            return new SolveResult(-1, new Dir[0], parent.Count, truncated);
        }

        static Dir[] BuildPath(Dictionary<ulong, (ulong key, Dir dir)> parent, ulong end, ulong start, int length)
        {
            var path = new Dir[length];
            ulong k = end;
            for (int i = length - 1; i >= 0; i--)
            {
                var p = parent[k];
                path[i] = p.dir;
                k = p.key;
            }
            return path;
        }
    }
}
