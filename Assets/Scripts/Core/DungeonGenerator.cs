using System.Collections.Generic;

namespace DungeonDelver.Core
{
    /// <summary>
    /// Seeded room-and-corridor dungeon generation.
    ///
    /// Rooms are placed by rejection sampling (non-overlapping, one tile of
    /// padding), then connected in a chain with L-shaped corridors, plus a
    /// couple of extra loop corridors so the floor is not a pure tree.
    /// Because every room joins the chain, the whole floor is guaranteed
    /// connected: every floor tile is reachable from the start. The stairs
    /// sit on the floor tile farthest from the start by BFS distance, so
    /// descending always means crossing most of the floor.
    ///
    /// The web demo implements this exact algorithm with the same PRNG, so
    /// seed + floor produce the identical layout in both.
    /// </summary>
    public static class DungeonGenerator
    {
        public const int DefaultWidth = 44;
        public const int DefaultHeight = 30;
        public const int MaxRooms = 12;
        private const int PlacementAttempts = 240;
        private const int ExtraLoopCorridors = 2;

        /// <summary>Per-floor seed derived from the run seed, so each floor
        /// of a run is different but the whole run is reproducible.</summary>
        public static int FloorSeed(int runSeed, int floor)
        {
            unchecked
            {
                return runSeed ^ (floor * unchecked((int)0x9E3779B9));
            }
        }

        public static DungeonMap Generate(int runSeed, int floor,
            int width = DefaultWidth, int height = DefaultHeight)
        {
            var rng = new SeededRandom(FloorSeed(runSeed, floor));
            var tiles = new TileType[width * height];
            var rooms = new List<Room>();

            for (int attempt = 0; attempt < PlacementAttempts && rooms.Count < MaxRooms; attempt++)
            {
                int roomWidth = rng.NextInt(4, 10);
                int roomHeight = rng.NextInt(3, 8);
                int x = rng.NextInt(1, width - roomWidth);
                int y = rng.NextInt(1, height - roomHeight);
                var candidate = new Room(x, y, roomWidth, roomHeight);

                bool overlaps = false;
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (candidate.Overlaps(rooms[i], 1)) { overlaps = true; break; }
                }
                if (overlaps) continue;

                rooms.Add(candidate);
                for (int ry = y; ry < y + roomHeight; ry++)
                    for (int rx = x; rx < x + roomWidth; rx++)
                        tiles[ry * width + rx] = TileType.Floor;
            }

            // Chain-connect room centres: guarantees full connectivity.
            for (int i = 1; i < rooms.Count; i++)
                CarveCorridor(tiles, width, rooms[i - 1].Center, rooms[i].Center, rng);

            // A few extra loops so there is usually more than one route.
            for (int i = 0; i < ExtraLoopCorridors && rooms.Count > 2; i++)
            {
                int a = rng.NextInt(0, rooms.Count);
                int b = rng.NextInt(0, rooms.Count);
                if (a != b)
                    CarveCorridor(tiles, width, rooms[a].Center, rooms[b].Center, rng);
            }

            GridPos start = rooms[0].Center;

            // Stairs on the BFS-farthest floor tile from the start.
            var probe = new DungeonMap(width, height, tiles, rooms, start, start);
            int[] distances = Pathfinding.DistanceMap(probe, start);
            GridPos stairs = start;
            int bestDistance = -1;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int distance = distances[y * width + x];
                    if (distance > bestDistance)
                    {
                        bestDistance = distance;
                        stairs = new GridPos(x, y);
                    }
                }
            }

            return new DungeonMap(width, height, tiles, rooms, start, stairs);
        }

        private static void CarveCorridor(TileType[] tiles, int width,
            GridPos from, GridPos to, SeededRandom rng)
        {
            bool horizontalFirst = rng.NextBool();
            if (horizontalFirst)
            {
                CarveHorizontal(tiles, width, from.X, to.X, from.Y);
                CarveVertical(tiles, width, from.Y, to.Y, to.X);
            }
            else
            {
                CarveVertical(tiles, width, from.Y, to.Y, from.X);
                CarveHorizontal(tiles, width, from.X, to.X, to.Y);
            }
        }

        private static void CarveHorizontal(TileType[] tiles, int width,
            int x0, int x1, int y)
        {
            int step = x1 >= x0 ? 1 : -1;
            for (int x = x0; ; x += step)
            {
                tiles[y * width + x] = TileType.Floor;
                if (x == x1) break;
            }
        }

        private static void CarveVertical(TileType[] tiles, int width,
            int y0, int y1, int x)
        {
            int step = y1 >= y0 ? 1 : -1;
            for (int y = y0; ; y += step)
            {
                tiles[y * width + x] = TileType.Floor;
                if (y == y1) break;
            }
        }
    }
}
