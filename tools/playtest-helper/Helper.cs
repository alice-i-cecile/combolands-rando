using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Entities;
using Entities.BuildingBehaviours;
using Environment;
using GameState;
using Library;
using UI;
using UnityEngine;

namespace Combolands.PlaytestHelper
{
    /// <summary>
    /// Arranges a run through the game's own functions, so that the client's real checks can be tried without
    /// an hour of play. Commands arrive in <c>playtest-commands.txt</c>, one per line, beside the BepInEx log;
    /// answers are appended to <c>playtest-results.txt</c>. Nothing here sends a check itself.
    /// </summary>
    [BepInPlugin("ambrose.combolands.playtesthelper", "Combolands Playtest Helper", "1.0.0")]
    public sealed class Helper : BaseUnityPlugin
    {
        static readonly string Commands = Path.Combine(Paths.BepInExRootPath, "playtest-commands.txt");
        static readonly string Results = Path.Combine(Paths.BepInExRootPath, "playtest-results.txt");
        float _next;

        static BuildingController Buildings { get { return MonoSingleton<BuildingController>.Instance; } }
        static MapController Map { get { return SerializedMonoSingleton<MapController>.Instance; } }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            if (!File.Exists(Commands)) return;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(Commands);
                File.Delete(Commands);
            }
            catch (IOException) { return; } // still being written
            foreach (var line in lines)
            {
                string answer;
                try { answer = Run(line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
                catch (Exception e) { answer = "FAILED " + e; }
                File.AppendAllText(Results, "> " + line + "\n" + answer + "\n");
            }
        }

        static T Parse<T>(string text) { return (T)Enum.Parse(typeof(T), text); }

        static string Run(string[] w)
        {
            if (w.Length == 0) return "";
            switch (w[0])
            {
                case "map": return Describe();
                case "put": return Put(Parse<GameTag>(w[1]), int.Parse(w[2]));
                case "ring": return Ring(Parse<GameTag>(w[1]), int.Parse(w[2]));
                case "beside": return Beside(Parse<GameTag>(w[1]), Parse<GameTag>(w[2]), int.Parse(w[3]));
                case "remove": return Remove(w[1], w.Length > 2 ? int.Parse(w[2]) : int.MaxValue);
                case "fill": return Fill(w.Length > 1 ? int.Parse(w[1]) : 0);
                case "build": // as the player would: placed, then the week ends
                    var built = new List<Building>();
                    foreach (var tag in w.Skip(1).Select(Parse<GameTag>))
                    {
                        var spot = Buildable.First(t => t.IsEmpty && Fits(tag, t));
                        Place(tag, spot);
                        built.Add(spot.Building);
                    }
                    EndWeek(built);
                    return "built " + Count(built.Select(b => b.Tag));
                case "dismiss": return Dismiss(int.Parse(w[1]));
                case "week":
                    EndWeek(new List<Building>());
                    return "a week was ended";
                case "enchant": MonoSingleton<ScoreController>.Instance.ChangeEnchantment(float.Parse(w[1])); return "enchantment " + MonoSingleton<ScoreController>.Instance.Enchant;
                case "score": MonoSingleton<ScoreController>.Instance.ChangeScore(long.Parse(w[1])); return "score " + MonoSingleton<ScoreController>.Instance.Score;
                case "heirloom":
                    MonoSingleton<HeirloomsPanel>.Instance.AddSlot();
                    MonoSingleton<HeirloomsPanel>.Instance.AddHeirloom(Parse<GameTag>(w[1]));
                    return "added";
                case "blueprint": MonoSingleton<ConsumablesPanel>.Instance.AddConsumable(Parse<GameTag>(w[1]), int.Parse(w[2])); return "added";
                case "vote":
                    for (var i = 0; i < int.Parse(w[2]); i++) SerializedMonoSingleton<CouncilFavour>.Instance.AddVoteFor(Parse<CouncilCharacter>(w[1]));
                    return "voted";
                case "range":
                    foreach (var b in Buildings.Buildings.Where(b => b.Categories.Contains(GamePieceCategory.Hazard)))
                        b.Values.AddLocalStatChange(GameTag.BsStatModRange, int.Parse(w[1]));
                    return string.Join(", ", Buildings.Buildings.Where(b => b.Categories.Contains(GamePieceCategory.Hazard)).Select(b => b.Tag + " range " + b.Range).ToArray());
                default: return "unknown command";
            }
        }

        /// <summary>As the Skip button does it: the game comes back to the draft once the triggers have run.</summary>
        static void EndWeek(List<Building> built)
        {
            var interaction = SerializedMonoSingleton<Interaction.InteractionController>.Instance;
            interaction.ChangeToState(interaction.InputDisabled);
            MonoSingleton<GameController>.Instance.EndTurn(built);
        }

        /// <summary>Dismiss draftable buildings, one roll at a time, until <paramref name="leave"/> can still be offered.</summary>
        static string Dismiss(int leave)
        {
            var pool = SerializedMonoSingleton<BuildingPool>.Instance;
            var dismissed = new List<string>();
            while (true)
            {
                var offered = pool.GetRoll(999, false, false, new GameTag[0]);
                if (offered.Length <= leave) return "dismissed " + dismissed.Count + "; still on offer: " + string.Join(", ", offered.Select(t => t.ToString()).ToArray());
                pool.DismissTag(offered[0]);
                dismissed.Add(offered[0].ToString());
            }
        }

        static IEnumerable<Tile> Buildable { get { return Map.Grid.Where(t => !Map.IsTileInCantBuildArea(t)); } }

        static string Count<T>(IEnumerable<T> things)
        {
            return string.Join(", ", things.GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count()).ToArray());
        }

        static string Describe()
        {
            var nature = Buildings.Buildings.Where(b => b.Categories.Contains(GamePieceCategory.Nature)).ToList();
            return "size " + Map.Grid.Width + "x" + Map.Grid.Height + ", buildable " + Buildable.Count() + " (" + Count(Buildable.Select(t => t.Type)) + ")\n" +
                   "marked unbuildable but in the buildable area: " + Buildable.Count(t => t.CantBuildOn) +
                   "; outside it but unmarked: " + Map.Grid.Count(t => Map.IsTileInCantBuildArea(t) && !t.CantBuildOn) + "\n" +
                   "empty and buildable " + Buildable.Count(t => t.IsEmpty) + " (" + Count(Buildable.Where(t => t.IsEmpty).Select(t => t.Type)) + ")\n" +
                   "empty flag and building disagree on " + Map.Grid.Count(t => t.IsEmpty != (t.Building == null)) + " tile(s)\n" +
                   "buildings " + Buildings.Buildings.Count + ": " + Count(Buildings.Buildings.Select(b => b.Tag)) + "\n" +
                   "nature " + nature.Count + ": " + Count(nature.Select(b => b.Tag)) + "\n" +
                   "  in the border, where nothing can be built: " + Count(nature.Where(b => Map.IsTileInCantBuildArea(b.Tile)).Select(b => b.Tag)) + "\n" +
                   "  cannot be built over: " + Count(nature.Where(b => !b.Data.CanBeBuiltOver).Select(b => b.Tag)) + "\n" +
                   "  cannot be removed: " + Count(nature.Where(b => !b.Behaviour.CanRemove(b)).Select(b => b.Tag));
        }

        static bool Fits(GameTag tag, Tile tile)
        {
            return BuildingBehaviours.Instance.GetBehaviourFor(tag).GetTileTypesCanBePlacedOn(tag).Contains(tile.Type) &&
                   (tile.IsEmpty || tile.Building.Data.CanBeBuiltOver);
        }

        static void Place(GameTag tag, Tile tile)
        {
            Buildings.InstantiateAndBuildBuildingAt(tag, tile, false, false, null);
        }

        static IEnumerable<Tile> Next(Tile tile)
        {
            foreach (var step in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
            {
                var next = Map.Grid.GetTile(tile.X + step.x, tile.Y + step.y);
                if (next != null) yield return next;
            }
        }

        /// <summary>Place <paramref name="count"/> in one connected group, on tiles the building may legally use.</summary>
        static string Put(GameTag tag, int count)
        {
            var open = new HashSet<Tile>(Buildable.Where(t => Fits(tag, t)));
            while (open.Count > 0)
            {
                var group = new List<Tile>();
                var queue = new Queue<Tile>();
                queue.Enqueue(open.First());
                open.Remove(queue.Peek());
                while (queue.Count > 0)
                {
                    var tile = queue.Dequeue();
                    group.Add(tile);
                    foreach (var next in Next(tile)) if (open.Remove(next)) queue.Enqueue(next);
                }
                if (group.Count < count) continue;
                foreach (var tile in group.Take(count)) Place(tag, tile);
                return "placed " + count + " " + tag + "; on the map now: " + Buildings.Buildings.Count(b => b.Tag == tag);
            }
            return "no connected area for " + count + " " + tag;
        }

        /// <summary>A square of <paramref name="tag"/> around an inside of <paramref name="inside"/> by <paramref name="inside"/> tiles, corners included.</summary>
        static string Ring(GameTag tag, int inside)
        {
            var area = new HashSet<Tile>(Buildable.Where(t => Fits(tag, t)));
            foreach (var corner in Buildable)
            {
                var ring = new List<Tile>();
                for (var x = 0; x < inside + 2; x++)
                    for (var y = 0; y < inside + 2; y++)
                        if (x == 0 || y == 0 || x == inside + 1 || y == inside + 1) ring.Add(Map.Grid.GetTile(corner.X + x, corner.Y + y));
                if (ring.Any(t => t == null || !area.Contains(t))) continue;
                foreach (var tile in ring) Place(tag, tile);
                return ring.Count + " " + tag + " at " + corner.X + "," + corner.Y + "; walls enclose " + Buildings.InsideWallsCount +
                       ", palisades enclose " + Map.Grid.Count(Buildings.IsTileInsidePalisades);
            }
            return "no room for a ring with " + inside + "x" + inside + " inside";
        }

        static string Beside(GameTag tag, GameTag centre, int count)
        {
            foreach (var tile in Buildable.Where(t => Fits(centre, t)))
            {
                Place(centre, tile);
                var around = tile.Building.GetAdjacentTiles().Where(t => t != tile && !Map.IsTileInCantBuildArea(t) && Fits(tag, t)).ToList();
                if (around.Count < count) { Buildings.RemoveBuilding(tile.Building, null, true, false); continue; }
                foreach (var t in around.Take(count)) Place(tag, t);
                return count + " " + tag + " beside a " + centre + " (it has " + tile.Building.GetAdjacentTiles().Count() + " adjacent tiles)";
            }
            return "no room";
        }

        static string Remove(string what, int leave)
        {
            GamePieceCategory category;
            var byCategory = Enum.TryParse(what, out category);
            var found = Buildings.Buildings.Where(b => byCategory ? b.Categories.Contains(category) : b.Tag.ToString() == what).ToList();
            var keep = leave == int.MaxValue ? 0 : leave;
            foreach (var building in found.Skip(keep)) Buildings.RemoveBuilding(building, null, true, false);
            return "removed " + Math.Max(0, found.Count - keep) + " of " + found.Count + " " + what;
        }

        /// <summary>Build on every empty buildable tile but the last <paramref name="leave"/>, with something that may legally stand there.</summary>
        static string Fill(int leave)
        {
            var tags = new[] { GameTag.Well, GameTag.HousePlot, GameTag.Wall, GameTag.Crane, GameTag.Quay };
            var empty = Buildable.Where(t => t.IsEmpty).ToList();
            var none = new List<Tile>();
            foreach (var tile in empty.Take(Math.Max(0, empty.Count - leave)))
            {
                var fitting = tags.Where(t => Fits(t, tile)).ToList();
                if (fitting.Count == 0) none.Add(tile);
                else Place(fitting[0], tile);
            }
            return "filled " + (empty.Count - leave - none.Count) + "; nothing fits on " + none.Count + " (" + Count(none.Select(t => t.Type)) + "); still empty " + Buildable.Count(t => t.IsEmpty);
        }
    }
}
