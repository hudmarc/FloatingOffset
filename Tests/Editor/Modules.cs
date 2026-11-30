using System;
using System.Linq;
using FloatingOffset.Runtime;
using NUnit.Framework;
using UnityEngine;

// UNITY ONLY
namespace FloatingOffset.Editor.Tests
{
    // this test partially machine-generated based off spec in HashGrid3d.cs
    public class Modules
    {
        private const bool SKIP_BENCH = false;

        // Grid squares are 10 units wide in these tests.
        private const int SEARCH_RADIUS = 10;
        private const int MAX_NEIGHBOURHOOD_RADIUS = 100;

        private static HashGrid NewGrid() => new HashGrid(SEARCH_RADIUS, MAX_NEIGHBOURHOOD_RADIUS);

        [Test]
        public void HashGridInitialization()
        {
            HashGrid test = NewGrid();
            Assert.NotNull(test);
            Assert.AreEqual(0, test.Count);
        }

        [Test]
        public void HashGridSearchPatternIsUnitaryAndUnitCube()
        {
            HashGrid test = NewGrid();
            Assert.IsTrue(HashGrid.SEARCH_PATTERN.Distinct().Count() == 27, "Hash Grid SEARCH PATTERN does not have 27 distinct entries");

            foreach (var v in HashGrid.SEARCH_PATTERN)
            {
                Assert.IsTrue(v.x == 0 || Math.Abs(v.x) == 1, $"Vector {v} is not composed of 1's and 0's");
                Assert.IsTrue(v.y == 0 || Math.Abs(v.y) == 1, $"Vector {v} is not composed of 1's and 0's");
                Assert.IsTrue(v.z == 0 || Math.Abs(v.z) == 1, $"Vector {v} is not composed of 1's and 0's");
            }
        }

        [Test]
        public void EmptyGrid_HasNoRepresentatives()
        {
            HashGrid grid = NewGrid();
            Assert.IsFalse(grid.HasRepresentative(new Vector3d(5, 5, 5)));
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(5, 5, 5)));
        }

        [Test]
        public void TryAdd_NewSquare_ReturnsFalse_AndIncrementsCount()
        {
            HashGrid grid = NewGrid();

            bool joinedExisting = grid.AddToRepresentative(new Vector3d(5, 5, 5), 1) != 1;

            Assert.IsFalse(joinedExisting, "First add creates a new representative.");
            Assert.AreEqual(1, grid.Count);
            Assert.IsTrue(grid.HasRepresentative(new Vector3d(5, 5, 5)));
        }

        [Test]
        public void TryAdd_SameSquare_ReturnsTrue_AndDoesNotIncrementCount()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(1, 1, 1), 1);

            bool joinedExisting = grid.AddToRepresentative(new Vector3d(9, 9, 9), 2) != 2;

            Assert.IsTrue(joinedExisting, "Same grid square should join the existing representative.");
            Assert.AreEqual(1, grid.Count);
        }

        [Test]
        public void TryAdd_DifferentSquares_CreatesSeparateRepresentatives()
        {
            HashGrid grid = NewGrid();

            Debug.Log(grid.Quantize(new Vector3d(5, 5, 5)));
            Debug.Log(grid.Quantize(new Vector3d(15, 5, 5)));
            Debug.Log(grid.Quantize(new Vector3d(5, 15, 5)));
            Debug.Log(grid.Quantize(new Vector3d(5, 5, 15)));

            Debug.Log(Math.Floor(15d * (1d / SEARCH_RADIUS)));


            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(5, 5, 5), 1), 1);
            Debug.Log(grid.FindRepresentative(new Vector3d(15, 5, 5)));
            Assert.IsFalse(grid.HasRepresentative(new Vector3d(15, 5, 5)));
            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(15, 5, 5), 2), 2);
            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(5, 15, 5), 3), 3);
            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(5, 5, 15), 4), 4);

            Assert.AreEqual(4, grid.Count);
        }

        [Test]
        public void TryAdd_SameId_SamePosition_DoesNotThrow()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);
            Assert.DoesNotThrow(() => grid.AddToRepresentative(new Vector3d(5, 5, 5), 1));
            Assert.AreEqual(1, grid.Count);
        }

        [Test]
        public void HasRepresentative_ChecksOnlyTheExactSquare()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);

            Assert.IsTrue(grid.HasRepresentative(new Vector3d(0.1, 0.1, 0.1)));
            Assert.IsTrue(grid.HasRepresentative(new Vector3d(9.9, 9.9, 9.9)));
            Assert.IsFalse(grid.HasRepresentative(new Vector3d(10.1, 5, 5)),
                "Adjacent square has no representative of its own.");
        }

        [Test]
        public void FindRepresentative_SameSquare_ReturnsRepresentativeId()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 42);

            Assert.AreEqual(42, grid.FindRepresentative(new Vector3d(6, 6, 6)));
        }

        [Test]
        public void FindRepresentative_SecondAddInSameSquare_KeepsFirstId()
        {
            // Assumes the first value added to a square stays its representative.
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(1, 1, 1), 7);
            grid.AddToRepresentative(new Vector3d(2, 2, 2), 8);

            Assert.AreEqual(7, grid.FindRepresentative(new Vector3d(5, 5, 5)));
        }

        [Test]
        public void FindRepresentative_FindsFaceEdgeAndCornerNeighbors()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1); // square (0,0,0)

            Debug.Log(grid.Quantize(new Vector3d(5, 5, 5)));
            Debug.Log(grid.Quantize(new Vector3d(15, 5, 5)));
            Debug.Log(grid.Quantize(new Vector3d(15, 15, 5)));
            Debug.Log(grid.Quantize(new Vector3d(15, 15, 15)));

            float largest_relative_radius_squared = (float)Vector3d.SquaredMagnitude(new Vector3d(5, 5, 5) - new Vector3d(15, 5, 5));

            float c = 2 * SEARCH_RADIUS * MathF.Sqrt(largest_relative_radius_squared);

            Debug.Log($"Search Radius: {(SEARCH_RADIUS * SEARCH_RADIUS) + largest_relative_radius_squared + c}");

            Debug.Log(Vector3d.SquaredMagnitude(new Vector3d(5, 5, 5) - new Vector3d(15, 5, 5)));
            Debug.Log(Vector3d.SquaredMagnitude(new Vector3d(5, 5, 5) - new Vector3d(15, 15, 5)));
            Debug.Log(Vector3d.SquaredMagnitude(new Vector3d(5, 5, 5) - new Vector3d(15, 15, 15)));

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(15, 5, 5)), "face neighbor");
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(15, 15, 5)), "edge neighbor");
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(15, 15, 15)), "corner neighbor");

            grid.AddToRepresentative(new Vector3d(15, 5, 5), 1);

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(15, 15, 5)), "edge neighbor");
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(15, 15, 15)), "corner neighbor");

            grid.AddToRepresentative(new Vector3d(15, 15, 5), 1);

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(15, 15, 5)), "edge neighbor");
            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(15, 15, 15)), "corner neighbor");
        }

        [Test]
        public void FindRepresentative_NegativeNeighbors_AreFound()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(2, 2, 2), 1);

            Debug.Log(grid.Quantize(new Vector3d(2, 2, 2)));
            Debug.Log(grid.Quantize(new Vector3d(-2, -2, -2)));

            Debug.Log(Vector3d.Distance(new Vector3d(-2, -2, -2), new Vector3d(2, 2, 2)));

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(-2, -2, -2)));
        }

        [Test]
        public void FindRepresentative_OutsideNeighborhood_ReturnsMinusOne()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);

            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(35, 5, 5)));
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(5, -25, 5)));
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(100, 100, 100)));
        }

        [Test]
        public void SquareBoundaries_AreConsistent()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(0, 0, 0), 1);

            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(9.999, 9.999, 9.999), 2), 1, "still in square (0,0,0)");
            Assert.AreEqual(grid.AddToRepresentative(new Vector3d(10, 0, 0), 3), 3, "x = 10 starts square (1,0,0)");
            Assert.AreEqual(2, grid.Count);
        }

        [Test]
        public void LargeCoordinates_DoNotCollideIncorrectly()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(1e9, 1e9, 1e9), 1);
            grid.AddToRepresentative(new Vector3d(-1e9, -1e9, -1e9), 2);

            Assert.AreEqual(2, grid.Count);

            Debug.Log(grid.Quantize(new Vector3d(1e9, 1e9, 1e9)));
            Debug.Log(grid.Quantize(new Vector3d(-1e9, -1e9, -1e9)));

            Assert.IsTrue(grid.HasRepresentative(new Vector3d(1e9, 1e9, 1e9)));
            Assert.IsTrue(grid.HasRepresentative(new Vector3d(-1e9, -1e9, -1e9)));

            Assert.AreNotEqual(grid.Quantize(new Vector3d(1e9, 1e9, 1e9)), grid.Quantize(new Vector3d(-1e9, -1e9, -1e9)));

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(1e9, 1e9, 1e9)));
            Assert.AreEqual(2, grid.FindRepresentative(new Vector3d(-1e9, -1e9, -1e9)));
        }

        [Test]
        public void Count_TracksUniqueSquaresOnly()
        {
            HashGrid grid = NewGrid();
            for (int i = 0; i < 100; i++)
                grid.AddToRepresentative(new Vector3d(i % 10, (i / 10) % 10, 0), i); // all in square (0,0,0)

            Assert.AreEqual(1, grid.Count);

            for (int i = 0; i < 10; i++)
                grid.AddToRepresentative(new Vector3d(i * SEARCH_RADIUS + 5, 0, 0), 1000 + i); // squares (0..9, 0, 0)

            Assert.AreEqual(10, grid.Count);
        }

        private static HashGrid NewTightGrid() => new HashGrid(10, 5);

        [Test]
        public void AddToRepresentative_BeyondMaxNeighbourhoodRadius_ReturnsOwnValue_AndIsNotStored()
        {
            HashGrid grid = NewTightGrid();
            Assert.AreEqual(1, grid.AddToRepresentative(new Vector3d(0, 0, 0), 1));

            // Same cell, distance² = 243 > 25
            Assert.AreEqual(2, grid.AddToRepresentative(new Vector3d(9, 9, 9), 2));

            Assert.AreEqual(1, grid.Count, "Rejected point must not create a new entry.");
            Assert.AreEqual(0f, grid.GetNeighbourhoodRadius(new Vector3d(0, 0, 0)), 1e-6f,
                "Rejected point must not grow the radius.");
            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(0, 0, 0)));
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(9, 9, 9)));
        }

        [Test]
        public void AddToRepresentative_ExactlyAtMaxNeighbourhoodRadius_StillJoins()
        {
            HashGrid grid = NewTightGrid();
            grid.AddToRepresentative(new Vector3d(0, 0, 0), 1);

            // distance² = 25 == max²; the check is strict '>' so this joins
            Assert.AreEqual(1, grid.AddToRepresentative(new Vector3d(3, 4, 0), 2));
            // distance² = 100 > 25 -> rejected
            Assert.AreEqual(3, grid.AddToRepresentative(new Vector3d(6, 8, 0), 3));
        }

        // ───────────── Radius growth (lines 78-87) + GetNeighbourhoodRadius ─────────────

        [Test]
        public void GetNeighbourhoodRadius_EmptyCell_ReturnsOne()
        {
            HashGrid grid = NewGrid();
            Assert.AreEqual(1f, grid.GetNeighbourhoodRadius(new Vector3d(5, 5, 5)), 1e-6f);
        }

        [Test]
        public void GetNeighbourhoodRadius_SingleMember_IsZero()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);
            Assert.AreEqual(0f, grid.GetNeighbourhoodRadius(new Vector3d(5, 5, 5)), 1e-6f);
        }

        [Test]
        public void GetNeighbourhoodRadius_OnlyLooksAtExactCell()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);
            // Adjacent cell is empty -> default of 1, even though FindRepresentative would reach across
            Assert.AreEqual(1f, grid.GetNeighbourhoodRadius(new Vector3d(15, 5, 5)), 1e-6f);
        }

        [Test]
        public void Radius_GrowsToFarthestMember_AndNeverShrinks()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(0, 0, 0), 1);

            grid.AddToRepresentative(new Vector3d(3, 4, 0), 2);   // dist 5
            Assert.AreEqual(5f, grid.GetNeighbourhoodRadius(new Vector3d(0, 0, 0)), 1e-4f);

            grid.AddToRepresentative(new Vector3d(1, 0, 0), 3);   // dist 1, closer -> no change
            Assert.AreEqual(5f, grid.GetNeighbourhoodRadius(new Vector3d(0, 0, 0)), 1e-4f);

            grid.AddToRepresentative(new Vector3d(5, 5, 0), 4);   // dist ~7.07 -> grows
            Assert.AreEqual(MathF.Sqrt(50f), grid.GetNeighbourhoodRadius(new Vector3d(0, 0, 0)), 1e-4f);

            grid.AddToRepresentative(new Vector3d(3, 4, 0), 5);   // equal to earlier, smaller than current
            Assert.AreEqual(MathF.Sqrt(50f), grid.GetNeighbourhoodRadius(new Vector3d(0, 0, 0)), 1e-4f);

            Assert.AreEqual(1, grid.Count);
        }

        [Test]
        public void AddToRepresentative_JoiningMembers_ReturnRepresentativeValue()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 10);
            Assert.AreEqual(10, grid.AddToRepresentative(new Vector3d(6, 6, 6), 11));
            Assert.AreEqual(10, grid.AddToRepresentative(new Vector3d(9, 1, 3), 12));
        }

        // ───────────── FindRepresentative search behaviour (lines 119-128) ─────────────

        [Test]
        public void FindRepresentative_ExactlyAtSearchRadius_Found_JustBeyond_NotFound()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(15, 5, 5)), "distance == search radius");
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(15.01, 5, 5)), "distance just over");
        }

        [Test]
        public void FindRepresentative_SkipsOutOfRangeNeighbourAndKeepsSearching()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);    // cell (0,0,0)
            grid.AddToRepresentative(new Vector3d(25, 5, 5), 2);   // cell (2,0,0)

            // Query is in cell (1,0,0). The (+1,0,0) neighbour (id 2, dist 11) is found but too far
            // and is visited BEFORE (-1,0,0) (id 1, dist 9), so the loop must continue past it.
            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(14, 5, 5)));
        }

        [Test]
        public void FindRepresentative_GrownRadius_WidensSearchReach()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);

            // dist 14 -> distSq 196 > 100 with a zero-radius neighbourhood
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(19, 5, 5)));

            // Grow radius to 4.5: threshold becomes 100 + 20.25 + 2*10*4.5 = 210.25
            grid.AddToRepresentative(new Vector3d(9.5, 5, 5), 2);
            Assert.AreEqual(4.5f, grid.GetNeighbourhoodRadius(new Vector3d(5, 5, 5)), 1e-4f);

            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(19, 5, 5)));
        }

        // ───────────── Clear (line 109) ─────────────

        [Test]
        public void Clear_RemovesAllRepresentatives_AndGridIsReusable()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(5, 5, 5), 1);
            grid.AddToRepresentative(new Vector3d(55, 5, 5), 2);
            Assert.AreEqual(2, grid.Count);

            grid.Clear();

            Assert.AreEqual(0, grid.Count);
            Assert.IsFalse(grid.HasRepresentative(new Vector3d(5, 5, 5)));
            Assert.AreEqual(-1, grid.FindRepresentative(new Vector3d(5, 5, 5)));

            // Reusable, and old ids are not remembered
            Assert.AreEqual(9, grid.AddToRepresentative(new Vector3d(5, 5, 5), 9));
            Assert.AreEqual(1, grid.Count);
        }

        [Test]
        public void Clear_OnEmptyGrid_DoesNotThrow()
        {
            HashGrid grid = NewGrid();
            Assert.DoesNotThrow(() => grid.Clear());
            Assert.AreEqual(0, grid.Count);
        }

        // ───────────── Quantize / SymmetricFloor (lines 147-151, 154-158) ─────────────

        [Test]
        public void StaticQuantize_UsesGivenResolution()
        {
            Assert.AreEqual(new Vector3d(2, 0, 1), HashGrid.Quantize(new Vector3d(25, 5, 10), 10));
            Assert.AreEqual(new Vector3d(5, 0, 2), HashGrid.Quantize(new Vector3d(25, 4, 10), 5));
            Assert.AreEqual(new Vector3d(25, 5, 10), HashGrid.Quantize(new Vector3d(25, 5, 10), 1));
        }

        [Test]
        public void StaticQuantize_MatchesInstanceQuantize()
        {
            HashGrid grid = NewGrid();
            var p = new Vector3d(-37.2, 14.9, 1234.5);
            Assert.AreEqual(grid.Quantize(p), HashGrid.Quantize(p, SEARCH_RADIUS));
        }

        [Test]
        public void Quantize_CellsAreUniformWidth_AcrossOrigin()
        {
            Assert.AreEqual(new Vector3d(-2, -2, -2), HashGrid.Quantize(new Vector3d(-10.001, -10.001, -10.001), 10));
            Assert.AreEqual(new Vector3d(-1, -1, -1), HashGrid.Quantize(new Vector3d(-10, -10, -10), 10));
            Assert.AreEqual(new Vector3d(-1, -1, -1), HashGrid.Quantize(new Vector3d(-0.001, -0.001, -0.001), 10));
            Assert.AreEqual(new Vector3d(0, 0, 0), HashGrid.Quantize(new Vector3d(0, 0, 0), 10));
            Assert.AreEqual(new Vector3d(0, 0, 0), HashGrid.Quantize(new Vector3d(9.999, 9.999, 9.999), 10));
            Assert.AreEqual(new Vector3d(1, 1, 1), HashGrid.Quantize(new Vector3d(10, 10, 10), 10));
        }

        [Test]
        public void NegativeSideOfOrigin_IsSeparateCell_ButStillFoundAsNeighbour()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(0.1, 0.1, 0.1), 1);

            Assert.IsFalse(grid.HasRepresentative(new Vector3d(-0.1, -0.1, -0.1)), "different cell now");
            Assert.AreEqual(1, grid.FindRepresentative(new Vector3d(-0.1, -0.1, -0.1)), "but within search reach");

            Assert.AreEqual(2, grid.AddToRepresentative(new Vector3d(-0.1, -0.1, -0.1), 2),
                "adds its own representative");
            Assert.AreEqual(2, grid.Count);
        }

        [TestCase(3)]
        [TestCase(5)]
        [TestCase(7)]
        [TestCase(10)]
        [TestCase(49)]
        [TestCase(97)]
        public void Quantize_JustInsideCellEdges_StayInCell(int radius)
        {
            var grid = new HashGrid(radius, radius * 10);
            for (int k = -5; k <= 5; k++)
            {
                double lower = k * radius;
                double upper = (k + 1) * radius;

                Assert.AreEqual((double)k, grid.Quantize(new Vector3d(lower + 1e-9, 0, 0)).x,
                    $"just above lower edge, k={k}, radius={radius}");
                Assert.AreEqual((double)k, grid.Quantize(new Vector3d(upper - 1e-9, 0, 0)).x,
                    $"just below upper edge, k={k}, radius={radius}");
            }
        }

        [Test]
        public void NegativeZeroInput_HashesSameAsPositiveZero()
        {
            HashGrid grid = NewGrid();
            grid.AddToRepresentative(new Vector3d(0, 0, 0), 1);
            Assert.IsTrue(grid.HasRepresentative(new Vector3d(-0.0, -0.0, -0.0)));
        }

        [Test]
        public void Bench_InsertAndQuery()
        {
            if (SKIP_BENCH) Assert.Ignore("Benchmarks skipped.");

            const int N = 100_000;
            HashGrid grid = NewGrid();
            var rng = new System.Random(12345);

            var points = new Vector3d[N];
            for (int i = 0; i < N; i++)
                points[i] = new Vector3d(
                    rng.NextDouble() * 10_000 - 5_000,
                    rng.NextDouble() * 10_000 - 5_000,
                    rng.NextDouble() * 10_000 - 5_000);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int unique = 0;
            for (int i = 0; i < N; i++)
            {
                if (grid.AddToRepresentative(points[i], i) == i)
                {
                    unique++;
                }
            }

            sw.Stop();
            UnityEngine.Debug.Log($"HashGrid: {N} TryAdd, {unique} unique in {sw.ElapsedMilliseconds} ms (Count={grid.Count})");

            sw.Restart();
            int found = 0;
            for (int i = 0; i < N; i++)
                if (grid.FindRepresentative(points[i]) != -1) found++;
            sw.Stop();
            UnityEngine.Debug.Log($"HashGrid: {N} FindRepresentative in {sw.ElapsedMilliseconds} ms");

            // Every inserted point's own square has a representative.
            Assert.AreEqual(N, found);
        }

        [Test]
        public void UnionFind()
        {
            FastUnionFind fuf = new FastUnionFind(4);
            fuf.Union(0, 1);
            fuf.Union(1, 2);
            fuf.Union(2, 3);

            Assert.AreEqual(0, fuf.Find(3));
            Assert.AreEqual(0, fuf.Find(2));
            Assert.AreEqual(0, fuf.Find(1));
            Assert.AreEqual(0, fuf.Find(0));

            fuf.Reset();

            Assert.AreEqual(3, fuf.Find(3));
            Assert.AreEqual(2, fuf.Find(2));
            Assert.AreEqual(1, fuf.Find(1));
            Assert.AreEqual(0, fuf.Find(0));
        }
    }
}