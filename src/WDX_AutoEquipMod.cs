using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using TSA_WorldDomination;
using UnityEngine;
using Verse;

namespace WDX_AutoEquip
{
    public class WDX_AutoEquipMod : Mod
    {
        public WDX_AutoEquipMod(ModContentPack content) : base(content)
        {
            var harmony = new Harmony("gosive.wdequiparauto");
            harmony.PatchAll();
        }
    }

    /// <summary>Adds the two buttons to an outpost's command row.</summary>
    [HarmonyPatch(typeof(WorldObject_WD_Outpost), nameof(WorldObject_WD_Outpost.GetGizmos))]
    public static class Patch_Outpost_GetGizmos
    {
        public static IEnumerable<Gizmo> Postfix(
            IEnumerable<Gizmo> values, WorldObject_WD_Outpost __instance)
        {
            foreach (Gizmo g in values) yield return g;

            CompWDX_AutoEquip comp = CompWDX_AutoEquip.Get(__instance);
            if (comp == null) yield break;
            if (__instance.Faction != Faction.OfPlayer) yield break;

            yield return new Command_Toggle
            {
                defaultLabel = "WDX_AutoEquip_ToggleLabel".Translate(),
                defaultDesc = "WDX_AutoEquip_ToggleDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/ReleaseAnimals", false),
                isActive = () => comp.Enabled,
                toggleAction = () => comp.Enabled = !comp.Enabled
            };

            yield return new Command_Action
            {
                defaultLabel = "WDX_AutoEquip_NowLabel".Translate(),
                defaultDesc = "WDX_AutoEquip_NowDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/ReleaseAnimals", false),
                action = () => comp.RunNow(silent: false)
            };
        }
    }
}
