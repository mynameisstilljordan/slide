using System.Diagnostics;
using NUnit.Framework;
using Slide.Core;

namespace Slide.Core.Tests
{
    public class BoardTests
    {
        [Test]
        public void PieceSlidesUntilWall()
        {
            var b = Board.Parse(
                "A..#.\n" +
                ".....\n" +
                "....a");
            var s = b.NewState();
            Assert.IsTrue(b.Move(s, Dir.Right, s));
            Assert.AreEqual(b.Cell(2, 0), s[0]);
            Assert.IsFalse(b.Move(s, Dir.Right, s), "already against the wall");
        }

        [Test]
        public void PiecesStackInMoveDirection()
        {
            var b = Board.Parse(
                "AB...\n" +
                "a...b");
            var s = b.NewState();
            b.Move(s, Dir.Right, s);
            Assert.AreEqual(b.Cell(3, 0), s[0], "A stops against B");
            Assert.AreEqual(b.Cell(4, 0), s[1], "B reaches the edge");
            b.Move(s, Dir.Left, s);
            Assert.AreEqual(b.Cell(0, 0), s[0]);
            Assert.AreEqual(b.Cell(1, 0), s[1]);
        }

        [Test]
        public void ResultArrayCanDifferFromInput()
        {
            var b = Board.Parse("A...a");
            var s = b.NewState();
            var r = new int[1];
            b.Move(s, Dir.Right, r);
            Assert.AreEqual(b.Cell(0, 0), s[0], "input untouched");
            Assert.AreEqual(b.Cell(4, 0), r[0]);
            Assert.IsTrue(b.IsSolved(r));
        }

        [Test]
        public void StopPadCatchesASlidingPiece()
        {
            var b = Board.Parse("A.o..a");
            var s = b.NewState();
            b.Move(s, Dir.Right, s);
            Assert.AreEqual(b.Cell(2, 0), s[0], "stops on the pad");
            b.Move(s, Dir.Right, s);
            Assert.AreEqual(b.Cell(5, 0), s[0], "leaves the pad on the next move");
            Assert.IsTrue(b.IsSolved(s));
        }

        [Test]
        public void PiecesStackBehindAPieceOnAPad()
        {
            var b = Board.Parse("AB.o.\nab...");
            var s = b.NewState();
            b.Move(s, Dir.Right, s);
            Assert.AreEqual(b.Cell(3, 0), s[1], "B stops on the pad");
            Assert.AreEqual(b.Cell(2, 0), s[0], "A stops against B");
        }

        [Test]
        public void GreyBlocksMoveButNeedNoTarget()
        {
            var b = Board.Parse("X..A\n...a");
            Assert.AreEqual(2, b.PieceCount);
            Assert.AreEqual(1, b.ColoredCount);
            Assert.IsTrue(b.IsNeutral(1));
            var s = b.NewState();
            b.Move(s, Dir.Down, s);
            Assert.IsTrue(b.IsSolved(s), "grey block's position doesn't matter");
            Assert.AreEqual(b.Cell(0, 1), s[1], "grey block slid too");
        }

        [Test]
        public void PackRoundTrips()
        {
            var s = new[] { 0, 17, 255, 42 };
            var r = new int[4];
            Board.Unpack(Board.Pack(s), r);
            CollectionAssert.AreEqual(s, r);
        }
    }

    public class SolverTests
    {
        [Test]
        public void FindsShortestSolution()
        {
            // A must reach the bottom-right corner: Right then Down.
            var b = Board.Parse(
                "A...\n" +
                "....\n" +
                "...a");
            var r = Solver.Solve(b, b.NewState());
            Assert.AreEqual(2, r.Par);
            Assert.IsTrue(Replay(b, r.Path));
        }

        [Test]
        public void DetectsUnsolvable()
        {
            // The target is in the open middle: a sliding piece can never stop there.
            var b = Board.Parse(
                "A....\n" +
                "..a..\n" +
                ".....");
            var r = Solver.Solve(b, b.NewState());
            Assert.IsFalse(r.Solvable);
            Assert.IsFalse(r.Truncated);
        }

        [Test]
        public void SolvedBoardHasParZero()
        {
            var b = Board.Parse("#a#");
            var s = new[] { 1 };
            Assert.AreEqual(0, Solver.Solve(b, s).Par);
        }

        static bool Replay(Board b, Dir[] path)
        {
            var s = b.NewState();
            foreach (var d in path) b.Move(s, d, s);
            return b.IsSolved(s);
        }
    }

    public class GeneratorTests
    {
        [Test]
        public void SameLevelNumberGivesSameBoard()
        {
            for (int n = 1; n < 60; n += 7)
            {
                var a = LevelGenerator.Generate(n);
                var b = LevelGenerator.Generate(n);
                Assert.AreEqual(a.Board.Render(a.Board.Start), b.Board.Render(b.Board.Start), "level " + n);
                Assert.AreEqual(a.Par, b.Par);
            }
        }

        [Test]
        public void GeneratedLevelsAreSolvableAtExactlyPar([Values(1, 2, 3, 5, 10, 13, 16, 20, 26, 30, 33, 37, 40, 41, 50, 77, 100, 250, 999, 12345, 2000000000)] int n)
        {
            var lvl = LevelGenerator.Generate(n);
            var b = lvl.Board;
            var s = b.NewState();
            foreach (var d in lvl.Solution) b.Move(s, d, s);
            Assert.IsTrue(b.IsSolved(s), "stored solution solves level " + n);

            var solved = Solver.Solve(b, b.NewState());
            Assert.AreEqual(lvl.Par, solved.Par, "par is the true optimum for level " + n);
            Assert.AreEqual(lvl.Solution.Length, lvl.Par);
            Assert.GreaterOrEqual(lvl.Par, 2);
        }

        [Test]
        public void MechanicsAppearOnSchedule()
        {
            for (int n = 1; n < LevelGenerator.GreyBlocksFrom; n++)
            {
                var b = LevelGenerator.Generate(n).Board;
                Assert.AreEqual(b.PieceCount, b.ColoredCount, "no grey blocks before level " + LevelGenerator.GreyBlocksFrom);
                Assert.IsNull(b.Stop, "no pads before level " + LevelGenerator.StopPadsFrom);
            }
            var grey = LevelGenerator.Generate(LevelGenerator.GreyBlocksFrom);
            Assert.AreEqual(Mechanic.GreyBlocks, grey.Introduces);
            Assert.AreEqual(grey.Board.PieceCount - 1, grey.Board.ColoredCount);
            var pads = LevelGenerator.Generate(LevelGenerator.StopPadsFrom);
            Assert.AreEqual(Mechanic.StopPads, pads.Introduces);
            Assert.IsNotNull(pads.Board.Stop);
        }

        [Test]
        public void DailyIsTheSameForEveryoneAndSolvable()
        {
            for (int day = 0; day < 20; day++)
            {
                var date = new System.DateTime(2027, 3, 1).AddDays(day);
                var a = LevelGenerator.Daily(date);
                var b = LevelGenerator.Daily(date);
                Assert.AreEqual(a.Board.Render(a.Board.Start), b.Board.Render(b.Board.Start));
                Assert.AreEqual(a.Par, Solver.Solve(a.Board, a.Board.NewState()).Par, "daily " + date.ToShortDateString());
            }
            Assert.AreEqual(1, LevelGenerator.DailyNumber(LevelGenerator.DailyEpoch));
            Assert.AreNotEqual(LevelGenerator.Daily(new System.DateTime(2027, 1, 1)).Board.Render(LevelGenerator.Daily(new System.DateTime(2027, 1, 1)).Board.Start),
                               LevelGenerator.Daily(new System.DateTime(2027, 1, 2)).Board.Render(LevelGenerator.Daily(new System.DateTime(2027, 1, 2)).Board.Start));
        }

        [Test]
        public void ParStaysInsideTheSpecBand()
        {
            int outside = 0;
            for (int n = 1; n <= 300; n++)
            {
                var lvl = LevelGenerator.Generate(n);
                if (lvl.Par < lvl.Spec.ParMin || lvl.Par > lvl.Spec.ParMax) outside++;
            }
            Assert.LessOrEqual(outside, 3, "levels that fell back below their difficulty band");
        }

        [Test]
        public void GenerationIsFastEnoughForPhones()
        {
            var sw = Stopwatch.StartNew();
            long worst = 0; int worstLevel = 0;
            for (int n = 1; n <= 300; n++)
            {
                long t0 = sw.ElapsedMilliseconds;
                LevelGenerator.Generate(n);
                long dt = sw.ElapsedMilliseconds - t0;
                if (dt > worst) { worst = dt; worstLevel = n; }
            }
            UnityEngine.Debug.Log($"[Gen] 300 levels in {sw.ElapsedMilliseconds} ms, worst {worst} ms (level {worstLevel})");
            Assert.Less(worst, 250, "slowest level in editor ms (phones are ~3-5x slower)");
        }
    }
}
