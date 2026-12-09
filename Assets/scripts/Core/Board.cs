using System;

namespace Slide.Core
{
    public enum Dir : byte { Up = 0, Down = 1, Left = 2, Right = 3 }

    public static class DirExt
    {
        public static readonly Dir[] All = { Dir.Up, Dir.Down, Dir.Left, Dir.Right };
        public static int Dx(this Dir d) => d == Dir.Left ? -1 : d == Dir.Right ? 1 : 0;
        /// <summary>Row delta. Row 0 is the TOP row, so Up is -1.</summary>
        public static int Dy(this Dir d) => d == Dir.Up ? -1 : d == Dir.Down ? 1 : 0;
        public static char ToChar(this Dir d) => "UDLR"[(int)d];
    }

    /// <summary>
    /// The static part of a level: grid size, walls, stop pads, and one target per piece.
    /// Cells are indexed row-major, <c>cell = y * Width + x</c>, row 0 at the top.
    /// Piece i must end on Targets[i]; a target of -1 marks a grey block that has no home and
    /// only gets in the way. A piece that slides onto a stop pad stops there.
    /// Positions live in a separate <see cref="int"/>[] "state" so the solver can copy states cheaply.
    /// </summary>
    [Serializable]
    public sealed class Board
    {
        public const int MaxPieces = 6;
        public const int MaxCells = 256; // positions are packed into 8 bits each

        public readonly int Width, Height;
        public readonly bool[] Wall;
        /// <summary>Stop pads (may be null: none).</summary>
        public readonly bool[] Stop;
        public readonly int[] Targets;
        public readonly int[] Start;

        public int PieceCount => Targets.Length;
        public int CellCount => Width * Height;

        public Board(int width, int height, bool[] wall, int[] start, int[] targets, bool[] stop = null)
        {
            if (width < 1 || height < 1 || width * height > MaxCells) throw new ArgumentException("bad size");
            if (wall.Length != width * height) throw new ArgumentException("wall length");
            if (stop != null && stop.Length != width * height) throw new ArgumentException("stop length");
            if (start.Length != targets.Length || start.Length < 1 || start.Length > MaxPieces) throw new ArgumentException("piece count");
            Width = width; Height = height; Wall = wall; Start = start; Targets = targets; Stop = stop;
        }

        public bool IsNeutral(int piece) => Targets[piece] < 0;
        public bool IsStop(int cell) => Stop != null && Stop[cell];

        public int ColoredCount
        {
            get { int n = 0; for (int i = 0; i < Targets.Length; i++) if (Targets[i] >= 0) n++; return n; }
        }

        public int X(int cell) => cell % Width;
        public int Y(int cell) => cell / Width;
        public int Cell(int x, int y) => y * Width + x;
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public bool IsOpen(int x, int y) => InBounds(x, y) && !Wall[Cell(x, y)];

        public int[] NewState() => (int[])Start.Clone();

        public bool IsSolved(int[] state)
        {
            for (int i = 0; i < state.Length; i++) if (Targets[i] >= 0 && state[i] != Targets[i]) return false;
            return true;
        }

        /// <summary>
        /// Tilts the board: every piece slides in <paramref name="dir"/> until it hits a wall, the edge,
        /// or a piece that has already stopped. Writes the result into <paramref name="result"/>
        /// (may be the same array as <paramref name="state"/>). Returns true if anything moved.
        /// </summary>
        public bool Move(int[] state, Dir dir, int[] result)
        {
            int n = state.Length, dx = dir.Dx(), dy = dir.Dy();
            Span<int> order = stackalloc int[MaxPieces];
            Span<int> lead = stackalloc int[MaxPieces];
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                // How far along the move direction the piece already is: the front-most piece moves first.
                lead[i] = X(state[i]) * dx + Y(state[i]) * dy;
            }
            // insertion sort by lead, descending (n <= 6)
            for (int i = 1; i < n; i++)
            {
                int o = order[i], j = i - 1;
                while (j >= 0 && lead[order[j]] < lead[o]) { order[j + 1] = order[j]; j--; }
                order[j + 1] = o;
            }

            Span<int> placed = stackalloc int[MaxPieces];
            int placedCount = 0;
            bool moved = false;
            Span<int> src = stackalloc int[MaxPieces];
            for (int i = 0; i < n; i++) src[i] = state[i];

            for (int k = 0; k < n; k++)
            {
                int p = order[k];
                int x = X(src[p]), y = Y(src[p]);
                while (true)
                {
                    int nx = x + dx, ny = y + dy;
                    if (!IsOpen(nx, ny)) break;
                    int nc = Cell(nx, ny);
                    bool blocked = false;
                    for (int q = 0; q < placedCount; q++) if (placed[q] == nc) { blocked = true; break; }
                    if (blocked) break;
                    x = nx; y = ny;
                    if (Stop != null && Stop[nc]) break; // pads catch whatever slides onto them
                }
                int c = Cell(x, y);
                if (c != src[p]) moved = true;
                result[p] = c;
                placed[placedCount++] = c;
            }
            return moved;
        }

        public static ulong Pack(int[] state)
        {
            ulong key = 0;
            for (int i = 0; i < state.Length; i++) key |= (ulong)(byte)state[i] << (8 * i);
            return key;
        }

        public static void Unpack(ulong key, int[] state)
        {
            for (int i = 0; i < state.Length; i++) state[i] = (int)((key >> (8 * i)) & 0xFF);
        }

        /// <summary>Text form for tests/debugging. '#' wall, '.' floor, 'o' stop pad, 'A'.. piece, 'a'.. target,
        /// '*' piece on own target, 'X' grey block.</summary>
        public string Render(int[] state)
        {
            var chars = new char[Height * (Width + 1)];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int c = Cell(x, y);
                    char ch = Wall[c] ? '#' : IsStop(c) ? 'o' : '.';
                    for (int i = 0; i < PieceCount; i++) if (Targets[i] == c) ch = (char)('a' + i);
                    for (int i = 0; i < PieceCount; i++)
                        if (state[i] == c) ch = Targets[i] < 0 ? 'X' : Targets[i] == c ? '*' : (char)('A' + i);
                    chars[y * (Width + 1) + x] = ch;
                }
                chars[y * (Width + 1) + Width] = '\n';
            }
            return new string(chars);
        }

        /// <summary>Parses the <see cref="Render"/> format (without '*'). Grey blocks 'X' come after the lettered pieces. Used by tests.</summary>
        public static Board Parse(string text)
        {
            var rows = text.Replace("\r", "").Trim('\n').Split('\n');
            int h = rows.Length, w = rows[0].Length;
            var wall = new bool[w * h];
            var stop = new bool[w * h];
            bool anyStop = false;
            var neutrals = new System.Collections.Generic.List<int>();
            var start = new int[MaxPieces];
            var target = new int[MaxPieces];
            int pieces = 0;
            for (int i = 0; i < MaxPieces; i++) { start[i] = -1; target[i] = -1; }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = rows[y][x];
                    int c = y * w + x;
                    if (ch == '#') wall[c] = true;
                    else if (ch == 'o') { stop[c] = true; anyStop = true; }
                    else if (ch == 'X') neutrals.Add(c);
                    else if (ch >= 'A' && ch < 'A' + MaxPieces) { start[ch - 'A'] = c; pieces = Math.Max(pieces, ch - 'A' + 1); }
                    else if (ch >= 'a' && ch < 'a' + MaxPieces) { target[ch - 'a'] = c; pieces = Math.Max(pieces, ch - 'a' + 1); }
                }
            int total = pieces + neutrals.Count;
            var s = new int[total]; var t = new int[total];
            Array.Copy(start, s, pieces); Array.Copy(target, t, pieces);
            for (int i = 0; i < neutrals.Count; i++) { s[pieces + i] = neutrals[i]; t[pieces + i] = -1; }
            return new Board(w, h, wall, s, t, anyStop ? stop : null);
        }
    }
}
