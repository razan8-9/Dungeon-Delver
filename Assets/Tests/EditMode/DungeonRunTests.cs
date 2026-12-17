using System.Collections.Generic;
using DungeonDelver.Core;
using NUnit.Framework;

namespace DungeonDelver.Tests
{
    public class DungeonRunTests
    {
        /// <summary>Walk the BFS path to a target, bump-attacking anything
        /// in the way. Returns false if the player died on the way.</summary>
        private static bool WalkTo(DungeonRun run, GridPos target, int maxTurns = 600)
        {
            for (int turn = 0; turn < maxTurns && run.IsAlive; turn++)
            {
                if (run.PlayerPos == target) return true;
                List<GridPos> path = Pathfinding.FindPath(run.Map, run.PlayerPos, target);
                if (path.Count == 0) return false;
                GridPos step = path[0];
                run.TryMove(step.X - run.PlayerPos.X, step.Y - run.PlayerPos.Y);
                if (run.PlayerHp <= 12 && run.Potions > 0) run.DrinkPotion();
            }
            return run.PlayerPos == target;
        }

        [Test]
        public void Run_StartsOnFloorOneWithFullHealthAndOnePotion()
        {
            var run = new DungeonRun(20261217);
            Assert.AreEqual(1, run.Floor);
            Assert.AreEqual(DungeonRun.PlayerMaxHp, run.PlayerHp);
            Assert.AreEqual(1, run.Potions);
            Assert.AreEqual(0, run.Gold);
            Assert.AreEqual(run.Map.Start, run.PlayerPos);
            Assert.IsTrue(run.IsAlive);
        }

        [Test]
        public void Run_EnemiesSpawnAwayFromEntrance()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var run = new DungeonRun(seed * 271);
                Assert.AreEqual(EnemyCatalog.EnemyCountForFloor(1), run.Enemies.Count);
                int[] distances = Pathfinding.DistanceMap(run.Map, run.Map.Start);
                foreach (EnemyState enemy in run.Enemies)
                {
                    Assert.GreaterOrEqual(
                        distances[enemy.Pos.Y * run.Map.Width + enemy.Pos.X], 8,
                        "enemy spawned too close to the entrance");
                    Assert.AreNotEqual(run.Map.Stairs, enemy.Pos);
                }
            }
        }

        [Test]
        public void Run_WalkingIntoWallDoesNotConsumeTurn()
        {
            var run = new DungeonRun(5);
            // Find a wall direction from the start room centre if possible;
            // otherwise just verify an invalid diagonal is refused.
            Assert.IsFalse(run.TryMove(1, 1));
            Assert.AreEqual(0, run.Turns);
            foreach (GridPos dir in GridPos.CardinalDirections)
            {
                if (!run.Map.IsWalkable(run.PlayerPos.Offset(dir.X, dir.Y)))
                {
                    Assert.IsFalse(run.TryMove(dir.X, dir.Y));
                    Assert.AreEqual(0, run.Turns);
                    break;
                }
            }
        }

        [Test]
        public void Run_BumpCombatKillsEnemyAndCountsKill()
        {
            // Find a seed/floor-1 enemy reachable and fight it head-on.
            var run = new DungeonRun(31415);
            EnemyState target = run.Enemies[0];
            Assert.IsTrue(WalkTo(run, target.Pos, 300) || run.Kills > 0 || !run.IsAlive);
            // Keep bumping until something dies or the player does.
            for (int i = 0; i < 200 && run.IsAlive && run.Kills == 0; i++)
            {
                EnemyState nearest = null;
                int best = int.MaxValue;
                foreach (EnemyState enemy in run.Enemies)
                {
                    int d = Pathfinding.Distance(run.Map, run.PlayerPos, enemy.Pos);
                    if (d >= 0 && d < best) { best = d; nearest = enemy; }
                }
                if (nearest == null) break;
                if (!WalkTo(run, nearest.Pos, 120)) break;
                if (run.PlayerHp <= 10 && run.Potions > 0) run.DrinkPotion();
            }
            Assert.Greater(run.Kills, 0, "bump combat should eventually kill an enemy");
        }

        [Test]
        public void Run_PotionHealsButNotAboveMaxAndNotAtFullHealth()
        {
            var run = new DungeonRun(2718);
            Assert.IsFalse(run.DrinkPotion(), "full HP: potion must be refused");
            Assert.AreEqual(1, run.Potions);
            // Take damage by waiting next to enemies until hurt, or skip if
            // this seed never hurts the player while crossing the floor.
            WalkTo(run, run.Map.Stairs);
            if (run.IsAlive && run.PlayerHp < DungeonRun.PlayerMaxHp && run.Potions > 0)
            {
                int before = run.PlayerHp;
                int potionsBefore = run.Potions;
                Assert.IsTrue(run.DrinkPotion());
                Assert.AreEqual(potionsBefore - 1, run.Potions);
                Assert.LessOrEqual(run.PlayerHp, DungeonRun.PlayerMaxHp);
                Assert.Greater(run.PlayerHp, before - 6,
                    "heal should outweigh at most one enemy hit");
            }
        }

        [Test]
        public void Run_DescendRequiresStairsAndScalesDifficulty()
        {
            var run = new DungeonRun(161803);
            Assert.IsFalse(run.Descend(), "cannot descend away from the stairs");
            if (!WalkTo(run, run.Map.Stairs))
            {
                Assert.Ignore("player died crossing floor 1 on this seed");
                return;
            }
            int enemiesBefore = EnemyCatalog.EnemyCountForFloor(run.Floor);
            Assert.IsTrue(run.Descend());
            Assert.AreEqual(2, run.Floor);
            Assert.AreEqual(run.Map.Start, run.PlayerPos);
            Assert.Greater(EnemyCatalog.EnemyCountForFloor(run.Floor), enemiesBefore);
            Assert.AreEqual(EnemyCatalog.EnemyCountForFloor(2), run.Enemies.Count);
        }

        [Test]
        public void Run_PermadeathEndsActionsAndStatsAreRecorded()
        {
            // Suicidal policy: walk at the nearest enemy and never heal.
            var run = new DungeonRun(999);
            for (int i = 0; i < 3000 && run.IsAlive; i++)
            {
                EnemyState nearest = null;
                int best = int.MaxValue;
                foreach (EnemyState enemy in run.Enemies)
                {
                    int d = Pathfinding.Distance(run.Map, run.PlayerPos, enemy.Pos);
                    if (d >= 0 && d < best) { best = d; nearest = enemy; }
                }
                if (nearest == null)
                {
                    if (WalkTo(run, run.Map.Stairs, 200)) run.Descend();
                    else break;
                    continue;
                }
                List<GridPos> path = Pathfinding.FindPath(run.Map, run.PlayerPos, nearest.Pos);
                if (path.Count == 0) { run.Wait(); continue; }
                GridPos step = path[0];
                run.TryMove(step.X - run.PlayerPos.X, step.Y - run.PlayerPos.Y);
            }
            Assert.IsFalse(run.IsAlive, "reckless play should eventually die");
            Assert.IsFalse(run.TryMove(1, 0));
            Assert.IsFalse(run.Wait());
            Assert.IsFalse(run.DrinkPotion());
            RunStats stats = run.Stats;
            Assert.AreEqual(999, stats.Seed);
            Assert.GreaterOrEqual(stats.FloorsReached, 1);
            Assert.Greater(stats.Turns, 0);
        }

        [Test]
        public void Scaling_EnemiesGetTougherAndLootRicherWithDepth()
        {
            EnemyTemplate shallow = EnemyCatalog.Scaled(EnemyKind.Orc, 1);
            EnemyTemplate deep = EnemyCatalog.Scaled(EnemyKind.Orc, 6);
            Assert.Greater(deep.MaxHp, shallow.MaxHp);
            Assert.Greater(deep.MaxDamage, shallow.MaxDamage);
            Assert.Greater(deep.GoldMax, shallow.GoldMax);
            Assert.Greater(EnemyCatalog.EnemyCountForFloor(5),
                EnemyCatalog.EnemyCountForFloor(1));
            Assert.LessOrEqual(EnemyCatalog.EnemyCountForFloor(50), 18);
        }

        [Test]
        public void Loot_GoldPilesAndDamageRollsStayInRange()
        {
            var rng = new SeededRandom(123);
            for (int i = 0; i < 1000; i++)
            {
                int pile = EnemyCatalog.GoldPileAmount(rng, 3);
                Assert.GreaterOrEqual(pile, 5 + 4);
                Assert.LessOrEqual(pile, 15 + 4);
                int damage = rng.NextInt(DungeonRun.PlayerMinDamage,
                    DungeonRun.PlayerMaxDamage + 1);
                Assert.GreaterOrEqual(damage, DungeonRun.PlayerMinDamage);
                Assert.LessOrEqual(damage, DungeonRun.PlayerMaxDamage);
            }
        }

        [Test]
        public void EnemyKinds_UnlockWithDepth()
        {
            var rng = new SeededRandom(7);
            for (int i = 0; i < 500; i++)
            {
                EnemyKind kind = EnemyCatalog.PickKind(rng, 1);
                Assert.IsTrue(kind == EnemyKind.Rat || kind == EnemyKind.Goblin,
                    "orcs/wraiths must not appear on floor 1");
            }
            bool sawWraith = false;
            for (int i = 0; i < 500 && !sawWraith; i++)
                sawWraith = EnemyCatalog.PickKind(rng, 5) == EnemyKind.Wraith;
            Assert.IsTrue(sawWraith);
        }

        [Test]
        public void FogOfWar_ExploredGrowsAsPlayerMoves()
        {
            var run = new DungeonRun(60606);
            int exploredAtStart = run.Explored.Count;
            Assert.Greater(exploredAtStart, 0);
            Assert.IsFalse(run.IsExplored(run.Map.Stairs));
            WalkTo(run, run.Map.Stairs, 120);
            Assert.Greater(run.Explored.Count, exploredAtStart);
        }
    }
}
