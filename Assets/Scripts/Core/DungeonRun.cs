using System;
using System.Collections.Generic;

namespace DungeonDelver.Core
{
    /// <summary>
    /// The whole turn-based game state and rules, with no Unity dependency:
    /// player actions (move / bump-attack / wait / potion / descend),
    /// enemy turns (BFS chase when the player is in sight and aggro range,
    /// otherwise idle or wander), pickups, fog of war, permadeath and run
    /// stats. The Unity layer only renders this and forwards input; the web
    /// demo ports the same rules.
    ///
    /// A run is fully determined by its seed plus the player's choices:
    /// floor layouts come from <see cref="DungeonGenerator"/>, spawns from a
    /// per-floor stream, and combat rolls from a run-long stream.
    /// </summary>
    public sealed class DungeonRun
    {
        public const int PlayerMaxHp = 30;
        public const int PlayerMinDamage = 3;
        public const int PlayerMaxDamage = 6;
        public const int ViewRadius = 8;
        private const int MaxLogLines = 60;

        private readonly SeededRandom _combatRng;
        private readonly List<EnemyState> _enemies = new List<EnemyState>();
        private readonly List<ItemState> _items = new List<ItemState>();
        private readonly List<string> _log = new List<string>();
        private readonly HashSet<GridPos> _explored = new HashSet<GridPos>();
        private HashSet<GridPos> _visible = new HashSet<GridPos>();
        private int _nextEnemyId = 1;

        public int Seed { get; }
        public int Floor { get; private set; }
        public DungeonMap Map { get; private set; }
        public GridPos PlayerPos { get; private set; }
        public int PlayerHp { get; private set; }
        public int Potions { get; private set; }
        public int Gold { get; private set; }
        public int Kills { get; private set; }
        public int Turns { get; private set; }
        public bool IsAlive => PlayerHp > 0;
        public bool IsOnStairs => PlayerPos == Map.Stairs;

        public IReadOnlyList<EnemyState> Enemies => _enemies;
        public IReadOnlyList<ItemState> Items => _items;
        public IReadOnlyList<string> Log => _log;
        public IReadOnlyCollection<GridPos> Explored => _explored;
        public IReadOnlyCollection<GridPos> Visible => _visible;

        public RunStats Stats => new RunStats(Seed, Floor, Kills, Gold, Turns);

        public DungeonRun(int seed)
        {
            Seed = seed;
            _combatRng = new SeededRandom(unchecked(seed ^ 0x51AB3C9D));
            Floor = 1;
            PlayerHp = PlayerMaxHp;
            Potions = 1;
            LoadFloor();
            AddLog($"You enter the dungeon. Seed {Seed}. Find the stairs (>) and go deeper.");
        }

        // ---------------------------------------------------------- actions

        /// <summary>
        /// Move one tile, or bump-attack an enemy standing there. Returns
        /// false (and does not consume a turn) for walls / dead runs.
        /// </summary>
        public bool TryMove(int dx, int dy)
        {
            if (!IsAlive) return false;
            if (Math.Abs(dx) + Math.Abs(dy) != 1) return false;
            GridPos target = PlayerPos.Offset(dx, dy);

            EnemyState enemy = EnemyAt(target);
            if (enemy != null)
            {
                AttackEnemy(enemy);
                EndPlayerTurn();
                return true;
            }
            if (!Map.IsWalkable(target)) return false;

            PlayerPos = target;
            CollectItemsAt(PlayerPos);
            if (IsOnStairs)
                AddLog("Stairs lead down. Press Enter to descend.");
            EndPlayerTurn();
            return true;
        }

        /// <summary>Wait a turn in place (enemies still act).</summary>
        public bool Wait()
        {
            if (!IsAlive) return false;
            EndPlayerTurn();
            return true;
        }

        /// <summary>Drink a potion. Consumes a turn; refused at full HP or
        /// with no potions left.</summary>
        public bool DrinkPotion()
        {
            if (!IsAlive || Potions <= 0 || PlayerHp >= PlayerMaxHp) return false;
            Potions--;
            int healed = Math.Min(EnemyCatalog.PotionHealAmount, PlayerMaxHp - PlayerHp);
            PlayerHp += healed;
            AddLog($"You drink a potion and recover {healed} HP.");
            EndPlayerTurn();
            return true;
        }

        /// <summary>
        /// Descend the stairs to the next floor: harder enemies, better
        /// loot, and a small breather heal. Only works standing on stairs.
        /// </summary>
        public bool Descend()
        {
            if (!IsAlive || !IsOnStairs) return false;
            Floor++;
            int healed = Math.Min(EnemyCatalog.DescendHealAmount, PlayerMaxHp - PlayerHp);
            PlayerHp += healed;
            LoadFloor();
            AddLog(healed > 0
                ? $"You descend to floor {Floor} and catch your breath (+{healed} HP)."
                : $"You descend to floor {Floor}.");
            return true;
        }

        // ----------------------------------------------------------- queries

        public EnemyState EnemyAt(GridPos pos)
        {
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i].Pos == pos) return _enemies[i];
            return null;
        }

        public bool IsVisible(GridPos pos) => _visible.Contains(pos);
        public bool IsExplored(GridPos pos) => _explored.Contains(pos);

        // ------------------------------------------------------------ internals

        private void EndPlayerTurn()
        {
            Turns++;
            UpdateFieldOfView();
            EnemyTurn();
            UpdateFieldOfView();
        }

        private void AttackEnemy(EnemyState enemy)
        {
            int damage = _combatRng.NextInt(PlayerMinDamage, PlayerMaxDamage + 1);
            enemy.Hp -= damage;
            if (enemy.IsAlive)
            {
                AddLog($"You hit the {enemy.Name} for {damage} ({enemy.Hp}/{enemy.MaxHp} HP).");
                return;
            }
            _enemies.Remove(enemy);
            Kills++;
            if (_combatRng.NextChance(EnemyCatalog.GoldDropChance))
            {
                int gold = _combatRng.NextInt(enemy.GoldMin, enemy.GoldMax + 1);
                Gold += gold;
                AddLog($"You slay the {enemy.Name} and loot {gold} gold.");
            }
            else
            {
                AddLog($"You slay the {enemy.Name}.");
            }
        }

        private void EnemyTurn()
        {
            // Snapshot: enemies only move/attack here, never spawn or die.
            EnemyState[] acting = _enemies.ToArray();
            foreach (EnemyState enemy in acting)
            {
                if (!IsAlive) return;
                if (enemy.Pos.ManhattanDistanceTo(PlayerPos) == 1)
                {
                    int damage = _combatRng.NextInt(enemy.MinDamage, enemy.MaxDamage + 1);
                    PlayerHp -= damage;
                    AddLog($"The {enemy.Name} hits you for {damage} ({Math.Max(PlayerHp, 0)}/{PlayerMaxHp} HP).");
                    if (!IsAlive)
                        AddLog($"You die on floor {Floor}. Permadeath: the run is over.");
                    continue;
                }

                bool canSeePlayer =
                    enemy.Pos.ManhattanDistanceTo(PlayerPos) <= enemy.AggroRange
                    && Pathfinding.HasLineOfSight(Map, enemy.Pos, PlayerPos);
                if (canSeePlayer)
                {
                    var blocked = new HashSet<GridPos>();
                    foreach (EnemyState other in _enemies)
                        if (other != enemy) blocked.Add(other.Pos);
                    List<GridPos> path = Pathfinding.FindPath(Map, enemy.Pos, PlayerPos, blocked);
                    if (path.Count == 0)
                    {
                        // Corridor plugged by other enemies: head the right
                        // way anyway if the next tile is free, instead of
                        // freezing in place.
                        path = Pathfinding.FindPath(Map, enemy.Pos, PlayerPos);
                        if (path.Count > 0 && EnemyAt(path[0]) != null)
                            path.Clear();
                    }
                    if (path.Count > 0 && path[0] != PlayerPos)
                        enemy.Pos = path[0];
                }
                else if (_combatRng.NextChance(0.25))
                {
                    // Idle wander: keeps unexplored rooms feeling alive
                    // without homing in on the player through walls.
                    GridPos dir = GridPos.CardinalDirections[_combatRng.NextInt(0, 4)];
                    GridPos target = enemy.Pos.Offset(dir.X, dir.Y);
                    if (Map.IsWalkable(target) && target != PlayerPos && EnemyAt(target) == null)
                        enemy.Pos = target;
                }
            }
        }

        private void CollectItemsAt(GridPos pos)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i].Pos != pos) continue;
                ItemState item = _items[i];
                _items.RemoveAt(i);
                if (item.Kind == ItemKind.Gold)
                {
                    Gold += item.Amount;
                    AddLog($"You pick up {item.Amount} gold.");
                }
                else
                {
                    Potions++;
                    AddLog("You pick up a health potion.");
                }
            }
        }

        private void LoadFloor()
        {
            Map = DungeonGenerator.Generate(Seed, Floor);
            PlayerPos = Map.Start;
            _enemies.Clear();
            _items.Clear();
            _explored.Clear();

            var spawnRng = new SeededRandom(
                unchecked(DungeonGenerator.FloorSeed(Seed, Floor) ^ 0x27D4EB2F));
            int[] distances = Pathfinding.DistanceMap(Map, Map.Start);

            // Enemies spawn well away from the entrance so the first turns
            // of a floor are safe; loot can be a little closer.
            List<GridPos> enemyTiles = CandidateTiles(distances, minDistance: 8);
            int enemyCount = Math.Min(EnemyCatalog.EnemyCountForFloor(Floor), enemyTiles.Count);
            for (int i = 0; i < enemyCount; i++)
            {
                GridPos pos = TakeRandomTile(spawnRng, enemyTiles);
                EnemyKind kind = EnemyCatalog.PickKind(spawnRng, Floor);
                _enemies.Add(new EnemyState(_nextEnemyId++, kind, pos, Floor));
            }

            List<GridPos> lootTiles = CandidateTiles(distances, minDistance: 3);
            foreach (EnemyState enemy in _enemies) lootTiles.Remove(enemy.Pos);
            int goldPiles = Math.Min(EnemyCatalog.GoldPileCountForFloor(Floor), lootTiles.Count);
            for (int i = 0; i < goldPiles; i++)
            {
                GridPos pos = TakeRandomTile(spawnRng, lootTiles);
                _items.Add(new ItemState(ItemKind.Gold, pos,
                    EnemyCatalog.GoldPileAmount(spawnRng, Floor)));
            }
            int potions = Math.Min(EnemyCatalog.PotionsPerFloor, lootTiles.Count);
            for (int i = 0; i < potions; i++)
            {
                GridPos pos = TakeRandomTile(spawnRng, lootTiles);
                _items.Add(new ItemState(ItemKind.Potion, pos, 1));
            }

            UpdateFieldOfView();
        }

        private List<GridPos> CandidateTiles(int[] distances, int minDistance)
        {
            var tiles = new List<GridPos>();
            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var pos = new GridPos(x, y);
                    if (pos == Map.Stairs || pos == Map.Start) continue;
                    if (distances[y * Map.Width + x] >= minDistance)
                        tiles.Add(pos);
                }
            }
            return tiles;
        }

        private static GridPos TakeRandomTile(SeededRandom rng, List<GridPos> tiles)
        {
            int index = rng.NextInt(0, tiles.Count);
            GridPos pos = tiles[index];
            tiles.RemoveAt(index);
            return pos;
        }

        private void UpdateFieldOfView()
        {
            _visible = Pathfinding.ComputeVisible(Map, PlayerPos, ViewRadius);
            foreach (GridPos pos in _visible) _explored.Add(pos);
        }

        private void AddLog(string message)
        {
            _log.Add(message);
            if (_log.Count > MaxLogLines) _log.RemoveAt(0);
        }
    }
}
