using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Councillor heirloom rewards while Heirlooms is locked become 10 gold (DESIGN 13, row 68).
    ///
    /// CouncilFavour.RunCharacterVotesBehaviourOnEquip hands heirlooms straight to
    /// HeirloomsPanel.AddHeirloom (Admiral at 2 votes, Farmer at 4, the Jester Hat at 4, the
    /// Antiquarian's Bookshelf, Jewellery Box, gems and tomes) and queues the Antiquarian's heirloom
    /// pack at 4. The slots exist even while the bar is hidden, so in the first real playtest a Scythe
    /// was equipped and working but invisible. A prefix and finalizer mark the councillor's turn;
    /// inside it, a heirloom or heirloom pack is refused and paid out as gold instead, the way locked
    /// quest and pack rewards are (RerollLock).
    /// </summary>
    internal static class CouncilGifts
    {
        const int Gold = 10;
        static int _depth;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_CouncilTurn), "council: mark a councillor's vote reward");
            GameApi.PatchGroup(harmony, typeof(Patch_AddHeirloom), "council: heirloom rewards -> gold while Heirlooms is locked");
            GameApi.PatchGroup(harmony, typeof(Patch_QueuePack), "council: heirloom pack rewards -> gold while Heirlooms is locked");
        }

        static bool Swapping
        {
            get { return _depth > 0 && ApRuntime.Authoritative && !Grants.MechanicGranted("Heirlooms"); }
        }

        static void PayInstead(string what)
        {
            var scorer = GameApi.FindSingleton(Symbols.ScoreController);
            if (scorer != null) GameApi.InvokeByName(scorer, Symbols.ChangeMoney, Gold, null, false);
            Ui.Notice("Council gift: " + Gold + " gold instead of " + what + " (Heirlooms not found yet)", Ui.RankUpColor);
            Log.Info("council: swapped " + what + " for " + Gold + " gold; Heirlooms is locked.");
        }

        [HarmonyPatch]
        static class Patch_CouncilTurn
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilFavour, Symbols.RunCharacterVotesBehaviourOnEquip);
            }

            [HarmonyPrefix]
            static void Prefix()
            {
                _depth++;
            }

            [HarmonyFinalizer]
            static void Finalizer()
            {
                if (_depth > 0) _depth--;
            }
        }

        [HarmonyPatch]
        static class Patch_AddHeirloom
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.HeirloomsPanel, Symbols.AddHeirloom);
            }

            [HarmonyPrefix]
            static bool Prefix(object[] __args, ref object __result)
            {
                if (!Swapping) return true;
                try
                {
                    var name = __args != null && __args.Length > 0 ? GameApi.NameOf(__args[0]) : null;
                    PayInstead(name ?? "an heirloom");
                    __result = null;
                    return false;
                }
                catch (Exception e)
                {
                    Log.Once("council:heirloom", "could not swap a councillor heirloom for gold: " + e.Message);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_QueuePack
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.PackOpeningQueue, Symbols.AddPackToQueue);
            }

            [HarmonyPrefix]
            static bool Prefix(object[] __args)
            {
                if (!Swapping || __args == null || __args.Length == 0) return true;
                try
                {
                    var pack = __args[0] as Component;
                    var data = GameApi.Member(pack, Symbols.PackDataField);
                    var config = GameApi.Member(data, Symbols.PackConfiguration);
                    var contents = Convert.ToString(GameApi.Member(config, Symbols.PackContentsType));
                    if (contents != "Heirloom") return true;

                    PayInstead("a heirloom pack");
                    if (pack != null) UnityEngine.Object.Destroy(pack.gameObject);
                    return false;
                }
                catch (Exception e)
                {
                    Log.Once("council:pack", "could not swap a councillor heirloom pack for gold: " + e.Message);
                    return true;
                }
            }
        }
    }
}
