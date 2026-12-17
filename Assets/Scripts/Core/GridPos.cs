using System;
using System.Collections.Generic;

namespace DungeonDelver.Core
{
    /// <summary>Integer grid coordinate. Origin is top-left; Y grows downward.</summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Cardinal directions in a fixed order (N, E, S, W) so BFS
        /// tie-breaking is deterministic across runs and ports.</summary>
        public static readonly GridPos[] CardinalDirections =
        {
            new GridPos(0, -1),
            new GridPos(1, 0),
            new GridPos(0, 1),
            new GridPos(-1, 0),
        };

        public GridPos Offset(int dx, int dy) => new GridPos(X + dx, Y + dy);

        public int ManhattanDistanceTo(GridPos other) =>
            Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

        public IEnumerable<GridPos> CardinalNeighbours()
        {
            for (int i = 0; i < CardinalDirections.Length; i++)
                yield return Offset(CardinalDirections[i].X, CardinalDirections[i].Y);
        }

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPos other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Y;
        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);
        public override string ToString() => $"({X}, {Y})";
    }
}
