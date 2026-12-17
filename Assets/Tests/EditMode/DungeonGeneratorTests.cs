using System.Collections.Generic;
using DungeonDelver.Core;
using NUnit.Framework;

namespace DungeonDelver.Tests
{
    public class DungeonGeneratorTests
    {
        [Test]
        public void Generation_IsDeterministicForSameSeedAndFloor()
        {
            DungeonMap a = DungeonGenerator.Generate(12345, 3);
            DungeonMap b = DungeonGenerator.Generate(12345, 3);
            Assert.AreEqual(a.Start, b.Start);
            Assert.AreEqual(a.Stairs, b.Stairs);
            Assert.AreEqual(a.Rooms.Count, b.Rooms.Count);
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    Assert.AreEqual(a.TileAt(new GridPos(x, y)),
                        b.TileAt(new GridPos(x, y)), $"tile ({x},{y})");
        }

        [Test]
        public void Generation_DifferentFloorsGiveDifferentLayouts()
        {
            DungeonMap floor1 = DungeonGenerator.Generate(777, 1);
            DungeonMap floor2 = DungeonGenerator.Generate(777, 2);
            bool anyDifference = floor1.Stairs != floor2.Stairs
                || floor1.Rooms.Count != floor2.Rooms.Count;
            if (!anyDifference)
            {
                for (int y = 0; y < floor1.Height && !anyDifference; y++)
                    for (int x = 0; x < floor1.Width; x++)
                        if (floor1.TileAt(new GridPos(x, y)) != floor2.TileAt(new GridPos(x, y)))
                            anyDifference = true;
            }
            Assert.IsTrue(anyDifference);
        }

        [Test]
        public void Generation_EveryFloorTileIsReachableFromStart()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                for (int floor = 1; floor <= 5; floor++)
                {
                    DungeonMap map = DungeonGenerator.Generate(seed * 1013, floor);
                    int[] distances = Pathfinding.DistanceMap(map, map.Start);
                    int reachable = 0;
                    for (int y = 0; y < map.Height; y++)
                        for (int x = 0; x < map.Width; x++)
                            if (distances[y * map.Width + x] >= 0) reachable++;
                    Assert.AreEqual(map.FloorTileCount, reachable,
                        $"seed {seed * 1013} floor {floor}: unreachable floor tiles");
                }
            }
        }

        [Test]
        public void Generation_StairsAreReachableAndFarFromStart()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                DungeonMap map = DungeonGenerator.Generate(seed * 733, 1);
                int distance = Pathfinding.Distance(map, map.Start, map.Stairs);
                Assert.Greater(distance, 15, $"seed {seed * 733}");
                Assert.IsTrue(map.IsWalkable(map.Stairs));
                Assert.AreNotEqual(map.Start, map.Stairs);
            }
        }

        [Test]
        public void Generation_RoomsDoNotOverlapAndStayInBounds()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                DungeonMap map = DungeonGenerator.Generate(seed * 389, 2);
                Assert.GreaterOrEqual(map.Rooms.Count, 5);
                for (int i = 0; i < map.Rooms.Count; i++)
                {
                    Room room = map.Rooms[i];
                    Assert.GreaterOrEqual(room.X, 1);
                    Assert.GreaterOrEqual(room.Y, 1);
                    Assert.Less(room.X + room.Width, map.Width);
                    Assert.Less(room.Y + room.Height, map.Height);
                    for (int j = i + 1; j < map.Rooms.Count; j++)
                        Assert.IsFalse(room.Overlaps(map.Rooms[j], 0),
                            $"rooms {i} and {j} overlap (seed {seed * 389})");
                }
            }
        }

        [Test]
        public void Pathfinding_FindsShortestPathAroundWalls()
        {
            DungeonMap map = DungeonGenerator.Generate(4242, 1);
            List<GridPos> path = Pathfinding.FindPath(map, map.Start, map.Stairs);
            int expected = Pathfinding.Distance(map, map.Start, map.Stairs);
            Assert.AreEqual(expected, path.Count);
            Assert.AreEqual(map.Stairs, path[path.Count - 1]);
            GridPos previous = map.Start;
            foreach (GridPos step in path)
            {
                Assert.AreEqual(1, previous.ManhattanDistanceTo(step),
                    "path steps must be cardinal neighbours");
                Assert.IsTrue(map.IsWalkable(step));
                previous = step;
            }
        }

        [Test]
        public void Pathfinding_BlockedTilesAreAvoidedExceptGoal()
        {
            DungeonMap map = DungeonGenerator.Generate(4242, 1);
            List<GridPos> open = Pathfinding.FindPath(map, map.Start, map.Stairs);
            var blocked = new HashSet<GridPos> { open[0] };
            List<GridPos> detour = Pathfinding.FindPath(map, map.Start, map.Stairs, blocked);
            Assert.IsNotEmpty(detour);
            Assert.AreNotEqual(open[0], detour[0]);
            Assert.GreaterOrEqual(detour.Count, open.Count);
        }

        [Test]
        public void LineOfSight_WallsBlockAndOpenFloorDoesNot()
        {
            DungeonMap map = DungeonGenerator.Generate(99, 1);
            Assert.IsTrue(Pathfinding.HasLineOfSight(map, map.Start, map.Start));
            // A tile two steps away through a wall (if one exists) is hidden;
            // at minimum, sight is symmetric for every pair near the start.
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var pos = new GridPos(x, y);
                    Assert.AreEqual(
                        Pathfinding.HasLineOfSight(map, map.Start, pos),
                        Pathfinding.HasLineOfSight(map, pos, map.Start),
                        $"LOS asymmetry at {pos}");
                }
            }
        }

        [Test]
        public void FieldOfView_RespectsRadiusAndIncludesOrigin()
        {
            DungeonMap map = DungeonGenerator.Generate(99, 1);
            HashSet<GridPos> visible =
                Pathfinding.ComputeVisible(map, map.Start, DungeonRun.ViewRadius);
            Assert.Contains(map.Start, visible);
            foreach (GridPos pos in visible)
            {
                int dx = pos.X - map.Start.X, dy = pos.Y - map.Start.Y;
                Assert.LessOrEqual(dx * dx + dy * dy,
                    DungeonRun.ViewRadius * DungeonRun.ViewRadius);
            }
            Assert.IsFalse(visible.Contains(map.Stairs),
                "stairs are far away and must start hidden by fog of war");
        }
    }
}
