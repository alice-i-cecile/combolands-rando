using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Every Archipelago slot plays on its own, brand-new game profile.
    ///
    /// All of the game's save I/O (<c>Unlocks.save</c>: wins, highest rank, guild XP, stats, tutorial;
    /// <c>GameState.save</c>: the run in progress) goes through one private property,
    /// <c>IO.StateSaver.PATH</c>. While a slot is configured, that property points at
    /// <c>&lt;save dir&gt;/archipelago/&lt;slot&gt;/</c> instead, so:
    ///
    ///  - an AP campaign starts from a fresh vanilla profile, not from the player's own history;
    ///  - the player's real profile is never read or written while AP is on;
    ///  - each slot name keeps its own profile, so seeds never bleed into each other.
    ///
    /// The slot is read from the config, not from the login, so the redirect is in place before the
    /// game loads its profile. An empty slot leaves the path untouched: the game is vanilla.
    ///
    /// A fresh profile is also a first-time player, which would mean the tutorial map and tutorial
    /// prompts on every new seed. The tutorial is therefore marked done when a slot's profile is
    /// first created, using the same two calls as the game's own debug setup. The run counter also
    /// starts at 5, so the full map landmark pool and random skip rewards apply from the first run.
    /// </summary>
    internal static class Profile
    {
        const string ProfileFolder = "archipelago";
        const int FreshProfileRunsStarted = 5;

        static string _slotFolder;
        static bool _loggedPath;

        internal static void Install(Harmony harmony, string configuredSlot)
        {
            _slotFolder = SafeFolderName(configuredSlot);
            if (_slotFolder == null) return;

            GameApi.PatchGroup(harmony, typeof(Patch_SavePath), "profile: per-slot save folder");
            GameApi.PatchGroup(harmony, typeof(Patch_FreshProfile), "profile: skip the tutorial on a new slot");
        }

        /// <summary>The slot name as a folder name, or null when no slot is configured.</summary>
        static string SafeFolderName(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            var chars = slot.Trim().ToCharArray();
            var invalid = Path.GetInvalidFileNameChars();
            for (var i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0 || chars[i] == '.') chars[i] = '_';
            }
            var name = new string(chars);
            return name.Length == 0 ? null : name;
        }

        static string Redirect(string vanillaPath)
        {
            if (_slotFolder == null || string.IsNullOrEmpty(vanillaPath)) return vanillaPath;

            var path = Path.Combine(Path.Combine(vanillaPath, ProfileFolder), _slotFolder);
            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception e)
            {
                // Never fall back to the real profile: that is the one outcome this class exists to stop.
                Log.Once("profile:mkdir", "could not create the AP profile folder '" + path + "': " + e.Message);
            }

            if (!_loggedPath)
            {
                _loggedPath = true;
                Log.Info("AP profile: " + path);
            }
            return path;
        }

        [HarmonyPatch]
        static class Patch_SavePath
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.StateSaver, Symbols.GetSavePath);
            }

            [HarmonyPostfix]
            static void Postfix(ref string __result)
            {
                __result = Redirect(__result);
            }
        }

        [HarmonyPatch]
        static class Patch_FreshProfile
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.StateSaver, Symbols.LoadSavedUnlockState);
            }

            // The game passes in a blank state and returns it unchanged when no Unlocks.save exists:
            // that is the "brand-new slot" case. Idempotent, so it is harmless if it runs again
            // before the game first saves.
            [HarmonyPrefix]
            static void Prefix(out bool __state)
            {
                __state = false;
                try
                {
                    __state = !GameApi.HasSavedUnlockState();
                }
                catch (Exception e)
                {
                    Log.Once("profile:probe", "could not check for an existing AP profile: " + e.Message);
                }
            }

            [HarmonyPostfix]
            static void Postfix(object __result, bool __state)
            {
                if (!__state || __result == null) return;
                try
                {
                    var state = Traverse.Create(__result);
                    state.Property(Symbols.TutorialState).Method(Symbols.DebugUnlockAll).GetValue();
                    var stats = state.Property(Symbols.OverallStatsTracker);
                    stats.Method(Symbols.SetHasPlayedAtLeastOnce).GetValue();

                    // RunsStarted gates map landmarks (>= 1, 3, 5) and scripts the first run's skip
                    // rewards (== 1). Starting past both gives the full landmark pool and random skip
                    // rewards from the first run.
                    stats.Property(Symbols.RunsStarted).SetValue(FreshProfileRunsStarted);
                    Log.Info("AP profile is new: tutorial marked as done, runs started set to " + FreshProfileRunsStarted + ".");
                }
                catch (Exception e)
                {
                    Log.Once("profile:tutorial", "could not mark the tutorial done on the new AP profile: " + e.Message);
                }
            }
        }
    }
}
