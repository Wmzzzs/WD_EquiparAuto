using System.Collections.Generic;
using RimWorld;
using TSA_WorldDomination;
using Verse;

namespace WDX_AutoEquip
{
    /// <summary>
    /// Equips outpost occupants from the outpost's own Armory: best ranged weapon and best
    /// armour per body region. Anything it replaces goes back into the Armory, so nothing is lost.
    /// </summary>
    public static class WDX_AutoEquipUtility
    {
        /// <summary>A candidate must beat what the pawn wears by this factor to be worth a swap.</summary>
        private const float ImprovementThreshold = 1.05f;

        /// <summary>Runs one pass over every occupant. Returns how many items were equipped.</summary>
        public static int TryAutoEquip(WorldObject_WD_Outpost outpost, out string failReason)
        {
            failReason = null;
            if (outpost == null) return 0;

            if (!OutpostArmoryUtility.CanMutate(outpost))
            {
                failReason = "TSA_WD_Armory_FailManualDefense".Translate();
                return 0;
            }

            CompOutpostArmory armory = CompOutpostArmory.Get(outpost);
            if (armory == null) return 0;

            List<Pawn> occupants = outpost.Occupants;
            if (occupants == null || occupants.Count == 0) return 0;

            int equipped = 0;
            for (int i = 0; i < occupants.Count; i++)
            {
                Pawn pawn = occupants[i];
                if (!IsEligible(pawn)) continue;

                equipped += TryUpgradeWeapon(outpost, armory, pawn);
                equipped += TryUpgradeArmor(outpost, armory, pawn);
            }
            return equipped;
        }

        private static bool IsEligible(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return false;
            if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return false;
            if (pawn.IsPrisoner) return false;
            if (pawn.WorkTagIsDisabled(WorkTags.Violent)) return false;
            return true;
        }

        // ---------------------------------------------------------------- weapons

        private static int TryUpgradeWeapon(
            WorldObject_WD_Outpost outpost, CompOutpostArmory armory, Pawn pawn)
        {
            if (pawn.equipment == null) return 0;

            ThingWithComps current = pawn.equipment.Primary;
            float currentScore = current != null ? WeaponScore(current) : 0f;

            Thing best = null;
            float bestScore = 0f;

            ThingOwner<Thing> uniques = armory.Uniques;
            if (uniques == null) return 0;

            for (int i = 0; i < uniques.Count; i++)
            {
                Thing candidate = uniques[i];
                if (!IsUsableWeapon(candidate, pawn)) continue;

                float score = WeaponScore(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best == null) return 0;
            if (bestScore <= currentScore * ImprovementThreshold) return 0;

            // Store the old weapon first, so the slot is free and nothing is dropped on the ground.
            if (current != null
                && !OutpostArmoryUtility.TryStoreFromPawn(outpost, pawn, current, 1, out _))
            {
                return 0;
            }

            Thing taken = uniques.Take(best, 1);
            if (taken == null) return 0;

            if (OutpostArmoryUtility.TryGiveUniqueToPawn(outpost, pawn, taken, out _))
                return 1;

            return 0;
        }

        private static bool IsUsableWeapon(Thing thing, Pawn pawn)
        {
            if (thing == null || thing.def == null) return false;
            if (!thing.def.IsWeapon) return false;
            if (OutpostArmoryUtility.IsAmmoDef(thing.def)) return false;
            if (OutpostArmoryUtility.IsGrenadeWeapon(thing.def)) return false;
            if (OutpostArmoryUtility.IsBiocoded(thing)) return false;
            if (OutpostArmoryUtility.IsIrreplaceable(thing)) return false;
            if (!OutpostArmoryUtility.CanReceiveThing(pawn, thing, out _)) return false;
            return true;
        }

        /// <summary>Market value stands in for weapon quality: it already folds in quality and material.</summary>
        private static float WeaponScore(Thing thing)
        {
            if (thing == null) return 0f;
            float value = thing.MarketValue;
            // Ranged beats melee for outpost defense, which is resolved at range.
            if (thing.def != null && thing.def.IsRangedWeapon) value *= 1.5f;
            return value;
        }

        // ---------------------------------------------------------------- armour

        private static readonly BodyRegion[] Regions =
        {
            BodyRegion.Head,
            BodyRegion.Torso,
            BodyRegion.Legs
        };

        private enum BodyRegion : byte { Head, Torso, Legs }

        private static int TryUpgradeArmor(
            WorldObject_WD_Outpost outpost, CompOutpostArmory armory, Pawn pawn)
        {
            if (pawn.apparel == null) return 0;

            int equipped = 0;
            for (int r = 0; r < Regions.Length; r++)
            {
                if (TryUpgradeRegion(outpost, armory, pawn, Regions[r])) equipped++;
            }
            return equipped;
        }

        private static bool TryUpgradeRegion(
            WorldObject_WD_Outpost outpost, CompOutpostArmory armory, Pawn pawn, BodyRegion region)
        {
            ThingOwner<Thing> uniques = armory.Uniques;
            if (uniques == null) return false;

            float wornScore = BestWornScore(pawn, region);

            Thing best = null;
            float bestScore = 0f;

            for (int i = 0; i < uniques.Count; i++)
            {
                Thing candidate = uniques[i];
                if (!IsUsableArmor(candidate, pawn, region)) continue;

                float score = ArmorScore(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best == null) return false;
            if (bestScore <= wornScore * ImprovementThreshold) return false;

            // Free every layer the incoming piece needs, putting each old piece back in the Armory.
            List<Apparel> conflicting = OutpostArmoryUtility.FindConflictingApparel(pawn, best.def);
            for (int i = 0; i < conflicting.Count; i++)
            {
                if (!OutpostArmoryUtility.TryStoreFromPawn(outpost, pawn, conflicting[i], 1, out _))
                    return false;
            }

            Thing taken = uniques.Take(best, 1);
            if (taken == null) return false;

            return OutpostArmoryUtility.TryGiveUniqueToPawn(outpost, pawn, taken, out _);
        }

        private static bool IsUsableArmor(Thing thing, Pawn pawn, BodyRegion region)
        {
            if (thing == null || thing.def == null) return false;
            if (!thing.def.IsApparel) return false;
            if (!OutpostArmoryUtility.IsArmorApparel(thing.def)) return false;
            if (!CoversRegion(thing.def, region)) return false;
            if (OutpostArmoryUtility.IsBiocoded(thing)) return false;
            if (OutpostArmoryUtility.IsTainted(thing)) return false;
            if (OutpostArmoryUtility.IsIrreplaceable(thing)) return false;
            if (!ApparelUtility.HasPartsToWear(pawn, thing.def)) return false;
            if (!OutpostArmoryUtility.CanReceiveThing(pawn, thing, out _)) return false;
            return true;
        }

        private static bool CoversRegion(ThingDef def, BodyRegion region)
        {
            switch (region)
            {
                case BodyRegion.Head: return OutpostArmoryUtility.CoversHead(def);
                case BodyRegion.Torso: return OutpostArmoryUtility.CoversTorso(def);
                case BodyRegion.Legs: return OutpostArmoryUtility.CoversLegs(def);
                default: return false;
            }
        }

        private static float BestWornScore(Pawn pawn, BodyRegion region)
        {
            float best = 0f;
            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel a = worn[i];
                if (a == null || !CoversRegion(a.def, region)) continue;
                float score = ArmorScore(a);
                if (score > best) best = score;
            }
            return best;
        }

        /// <summary>Sharp counts double: it is what kills outpost occupants in simulated raids.</summary>
        private static float ArmorScore(Thing thing)
        {
            if (thing == null) return 0f;
            float sharp = thing.GetStatValue(StatDefOf.ArmorRating_Sharp);
            float blunt = thing.GetStatValue(StatDefOf.ArmorRating_Blunt);
            float heat = thing.GetStatValue(StatDefOf.ArmorRating_Heat);
            return (sharp * 2f) + blunt + (heat * 0.5f);
        }
    }
}
