namespace DungeonDelver.Core
{
    public enum EnemyKind
    {
        Rat = 0,
        Goblin = 1,
        Orc = 2,
        Wraith = 3,
    }

    public enum ItemKind
    {
        Gold = 0,
        Potion = 1,
    }

    /// <summary>Base stats for an enemy kind, before floor scaling.</summary>
    public readonly struct EnemyTemplate
    {
        public readonly string Name;
        public readonly char Symbol;
        public readonly int MaxHp;
        public readonly int MinDamage;
        public readonly int MaxDamage;
        public readonly int GoldMin;
        public readonly int GoldMax;
        public readonly int AggroRange;

        public EnemyTemplate(string name, char symbol, int maxHp,
            int minDamage, int maxDamage, int goldMin, int goldMax, int aggroRange)
        {
            Name = name;
            Symbol = symbol;
            MaxHp = maxHp;
            MinDamage = minDamage;
            MaxDamage = maxDamage;
            GoldMin = goldMin;
            GoldMax = goldMax;
            AggroRange = aggroRange;
        }
    }

    /// <summary>Enemy catalogue, floor scaling and loot tables.</summary>
    public static class EnemyCatalog
    {
        public static EnemyTemplate Template(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Rat:
                    return new EnemyTemplate("Rat", 'r', 6, 1, 2, 0, 4, 6);
                case EnemyKind.Goblin:
                    return new EnemyTemplate("Goblin", 'g', 10, 2, 3, 3, 9, 7);
                case EnemyKind.Orc:
                    return new EnemyTemplate("Orc", 'o', 17, 3, 5, 6, 15, 7);
                case EnemyKind.Wraith:
                    return new EnemyTemplate("Wraith", 'w', 13, 4, 6, 10, 22, 8);
                default:
                    return new EnemyTemplate("Rat", 'r', 6, 1, 2, 0, 4, 6);
            }
        }

        /// <summary>Stats for a kind on a given floor: tougher and harder
        /// hitting the deeper you go.</summary>
        public static EnemyTemplate Scaled(EnemyKind kind, int floor)
        {
            EnemyTemplate t = Template(kind);
            int depth = floor - 1;
            if (depth <= 0) return t;
            int hpBonus = depth * (kind == EnemyKind.Orc || kind == EnemyKind.Wraith ? 3 : 2);
            int damageBonus = depth / 2;
            return new EnemyTemplate(t.Name, t.Symbol, t.MaxHp + hpBonus,
                t.MinDamage + damageBonus, t.MaxDamage + damageBonus,
                t.GoldMin + depth, t.GoldMax + depth * 2, t.AggroRange);
        }

        /// <summary>
        /// Weighted kind pick for a floor. Goblins appear from floor 1,
        /// orcs from floor 2, wraiths from floor 3; rats fade out.
        /// </summary>
        public static EnemyKind PickKind(SeededRandom rng, int floor)
        {
            int ratWeight = floor >= 4 ? 1 : 4;
            int goblinWeight = 4;
            int orcWeight = floor >= 2 ? 2 + floor / 2 : 0;
            int wraithWeight = floor >= 3 ? 1 + floor / 3 : 0;
            int total = ratWeight + goblinWeight + orcWeight + wraithWeight;
            int roll = rng.NextInt(0, total);
            if (roll < ratWeight) return EnemyKind.Rat;
            roll -= ratWeight;
            if (roll < goblinWeight) return EnemyKind.Goblin;
            roll -= goblinWeight;
            if (roll < orcWeight) return EnemyKind.Orc;
            return EnemyKind.Wraith;
        }

        public static int EnemyCountForFloor(int floor)
        {
            int count = 5 + floor * 2;
            return count > 18 ? 18 : count;
        }

        public static int GoldPileCountForFloor(int floor)
        {
            int count = 3 + floor;
            return count > 8 ? 8 : count;
        }

        public const int PotionsPerFloor = 2;
        public const int PotionHealAmount = 10;
        public const int DescendHealAmount = 4;

        /// <summary>Gold in a floor pile; deeper floors pay better.</summary>
        public static int GoldPileAmount(SeededRandom rng, int floor) =>
            rng.NextInt(5, 16) + (floor - 1) * 2;

        /// <summary>Chance an enemy drops gold when killed.</summary>
        public const double GoldDropChance = 0.65;
    }

    /// <summary>A live enemy on the current floor.</summary>
    public sealed class EnemyState
    {
        public int Id { get; }
        public EnemyKind Kind { get; }
        public string Name { get; }
        public char Symbol { get; }
        public GridPos Pos { get; internal set; }
        public int Hp { get; internal set; }
        public int MaxHp { get; }
        public int MinDamage { get; }
        public int MaxDamage { get; }
        public int GoldMin { get; }
        public int GoldMax { get; }
        public int AggroRange { get; }

        public bool IsAlive => Hp > 0;

        internal EnemyState(int id, EnemyKind kind, GridPos pos, int floor)
        {
            EnemyTemplate t = EnemyCatalog.Scaled(kind, floor);
            Id = id;
            Kind = kind;
            Name = t.Name;
            Symbol = t.Symbol;
            Pos = pos;
            Hp = t.MaxHp;
            MaxHp = t.MaxHp;
            MinDamage = t.MinDamage;
            MaxDamage = t.MaxDamage;
            GoldMin = t.GoldMin;
            GoldMax = t.GoldMax;
            AggroRange = t.AggroRange;
        }
    }

    /// <summary>A pickup lying on the floor (gold pile or potion).</summary>
    public sealed class ItemState
    {
        public ItemKind Kind { get; }
        public GridPos Pos { get; }
        public int Amount { get; }

        internal ItemState(ItemKind kind, GridPos pos, int amount)
        {
            Kind = kind;
            Pos = pos;
            Amount = amount;
        }
    }

    /// <summary>End-of-run summary shown on death (permadeath stats).</summary>
    public readonly struct RunStats
    {
        public readonly int Seed;
        public readonly int FloorsReached;
        public readonly int Kills;
        public readonly int Gold;
        public readonly int Turns;

        public RunStats(int seed, int floorsReached, int kills, int gold, int turns)
        {
            Seed = seed;
            FloorsReached = floorsReached;
            Kills = kills;
            Gold = gold;
            Turns = turns;
        }
    }
}
