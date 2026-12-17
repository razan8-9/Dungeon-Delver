using System.Collections.Generic;

namespace DungeonDelver.Core
{
    public enum TileType
    {
        Wall = 0,
        Floor = 1,
    }

    /// <summary>An axis-aligned rectangular room carved into the map.</summary>
    public readonly struct Room
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public Room(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public GridPos Center => new GridPos(X + Width / 2, Y + Height / 2);

        /// <summary>True if this room (inflated by <paramref name="padding"/>
        /// tiles on every side) intersects <paramref name="other"/>.</summary>
        public bool Overlaps(Room other, int padding)
        {
            return X - padding < other.X + other.Width
                && X + Width + padding > other.X
                && Y - padding < other.Y + other.Height
                && Y + Height + padding > other.Y;
        }
    }

    /// <summary>
    /// One generated dungeon floor: tile grid, the rooms that were placed,
    /// the player start and the stairs down. Pure data — no Unity types.
    /// </summary>
    public sealed class DungeonMap
    {
        private readonly TileType[] _tiles;

        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<Room> Rooms { get; }
        public GridPos Start { get; }
        public GridPos Stairs { get; }

        internal DungeonMap(int width, int height, TileType[] tiles,
            List<Room> rooms, GridPos start, GridPos stairs)
        {
            Width = width;
            Height = height;
            _tiles = tiles;
            Rooms = rooms;
            Start = start;
            Stairs = stairs;
        }

        public bool InBounds(GridPos pos) =>
            pos.X >= 0 && pos.Y >= 0 && pos.X < Width && pos.Y < Height;

        public TileType TileAt(GridPos pos) =>
            InBounds(pos) ? _tiles[pos.Y * Width + pos.X] : TileType.Wall;

        public bool IsWalkable(GridPos pos) => TileAt(pos) == TileType.Floor;

        public int FloorTileCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _tiles.Length; i++)
                    if (_tiles[i] == TileType.Floor) count++;
                return count;
            }
        }
    }
}
