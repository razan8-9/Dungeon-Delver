using System.Collections.Generic;

namespace DungeonDelver.Core
{
    /// <summary>
    /// Breadth-first search over the tile grid: distance maps, shortest
    /// paths (enemy AI + click-to-move) and line-of-sight for aggro / fog
    /// of war. All deterministic thanks to the fixed neighbour order.
    /// </summary>
    public static class Pathfinding
    {
        /// <summary>
        /// BFS distance from <paramref name="start"/> to every tile.
        /// Unreachable tiles (and walls) are -1. Indexed [y * Width + x].
        /// </summary>
        public static int[] DistanceMap(DungeonMap map, GridPos start)
        {
            var distances = new int[map.Width * map.Height];
            for (int i = 0; i < distances.Length; i++) distances[i] = -1;
            if (!map.IsWalkable(start)) return distances;

            var queue = new Queue<GridPos>();
            distances[start.Y * map.Width + start.X] = 0;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                GridPos current = queue.Dequeue();
                int nextDistance = distances[current.Y * map.Width + current.X] + 1;
                foreach (GridPos neighbour in current.CardinalNeighbours())
                {
                    if (!map.IsWalkable(neighbour)) continue;
                    int index = neighbour.Y * map.Width + neighbour.X;
                    if (distances[index] != -1) continue;
                    distances[index] = nextDistance;
                    queue.Enqueue(neighbour);
                }
            }
            return distances;
        }

        public static int Distance(DungeonMap map, GridPos from, GridPos to)
        {
            if (!map.InBounds(to)) return -1;
            return DistanceMap(map, from)[to.Y * map.Width + to.X];
        }

        /// <summary>
        /// Shortest path from <paramref name="start"/> to
        /// <paramref name="goal"/>, excluding the start and including the
        /// goal. Empty when start == goal or no path exists.
        /// <paramref name="blocked"/> tiles are treated as walls, except the
        /// goal itself (so an enemy can path onto the player's tile).
        /// </summary>
        public static List<GridPos> FindPath(DungeonMap map, GridPos start,
            GridPos goal, HashSet<GridPos> blocked = null)
        {
            var path = new List<GridPos>();
            if (start == goal || !map.IsWalkable(goal)) return path;

            var parent = new Dictionary<GridPos, GridPos>();
            var visited = new HashSet<GridPos> { start };
            var queue = new Queue<GridPos>();
            queue.Enqueue(start);
            bool found = false;
            while (queue.Count > 0 && !found)
            {
                GridPos current = queue.Dequeue();
                foreach (GridPos neighbour in current.CardinalNeighbours())
                {
                    if (visited.Contains(neighbour) || !map.IsWalkable(neighbour))
                        continue;
                    if (blocked != null && neighbour != goal && blocked.Contains(neighbour))
                        continue;
                    visited.Add(neighbour);
                    parent[neighbour] = current;
                    if (neighbour == goal) { found = true; break; }
                    queue.Enqueue(neighbour);
                }
            }
            if (!found) return path;

            GridPos step = goal;
            while (step != start)
            {
                path.Add(step);
                step = parent[step];
            }
            path.Reverse();
            return path;
        }

        /// <summary>
        /// Bresenham line-of-sight: walls strictly between the endpoints
        /// block sight; the endpoints themselves never do.
        /// </summary>
        public static bool HasLineOfSight(DungeonMap map, GridPos from, GridPos to)
        {
            int x0 = from.X, y0 = from.Y, x1 = to.X, y1 = to.Y;
            int dx = System.Math.Abs(x1 - x0);
            int dy = System.Math.Abs(y1 - y0);
            int stepX = x0 < x1 ? 1 : -1;
            int stepY = y0 < y1 ? 1 : -1;
            int error = dx - dy;
            int x = x0, y = y0;
            while (true)
            {
                bool isEndpoint = (x == x0 && y == y0) || (x == x1 && y == y1);
                if (!isEndpoint && !map.IsWalkable(new GridPos(x, y)))
                    return false;
                if (x == x1 && y == y1) return true;
                int doubled = 2 * error;
                if (doubled > -dy) { error -= dy; x += stepX; }
                if (doubled < dx) { error += dx; y += stepY; }
            }
        }

        /// <summary>All tiles within <paramref name="radius"/> of the origin
        /// that have line-of-sight to it (the player's field of view).</summary>
        public static HashSet<GridPos> ComputeVisible(DungeonMap map,
            GridPos origin, int radius)
        {
            var visible = new HashSet<GridPos>();
            int radiusSquared = radius * radius;
            for (int y = origin.Y - radius; y <= origin.Y + radius; y++)
            {
                for (int x = origin.X - radius; x <= origin.X + radius; x++)
                {
                    var pos = new GridPos(x, y);
                    if (!map.InBounds(pos)) continue;
                    int dx = x - origin.X, dy = y - origin.Y;
                    if (dx * dx + dy * dy > radiusSquared) continue;
                    if (HasLineOfSight(map, origin, pos)) visible.Add(pos);
                }
            }
            return visible;
        }
    }
}
