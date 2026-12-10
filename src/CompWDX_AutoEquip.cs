using RimWorld;
using RimWorld.Planet;
using TSA_WorldDomination;
using Verse;

namespace WDX_AutoEquip
{
    public class CompProperties_WDX_AutoEquip : WorldObjectCompProperties
    {
        public CompProperties_WDX_AutoEquip() => compClass = typeof(CompWDX_AutoEquip);
    }

    /// <summary>
    /// Per-outpost switch for automatic equipping, plus the timer that runs it.
    /// The switch is saved with the game, so it survives reloads.
    /// </summary>
    public class CompWDX_AutoEquip : WorldObjectComp
    {
        /// <summary>Ticks between passes: one in-game day.</summary>
        private const int IntervalTicks = 60000;

        private bool enabled;
        private int ticksToNext = IntervalTicks;

        public bool Enabled
        {
            get => enabled;
            set
            {
                enabled = value;
                if (enabled) ticksToNext = 0; // run on the next tick so the player sees it work
            }
        }

        private WorldObject_WD_Outpost Outpost => parent as WorldObject_WD_Outpost;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref enabled, "WDX_autoEquipEnabled", false);
            Scribe_Values.Look(ref ticksToNext, "WDX_autoEquipTicksToNext", IntervalTicks);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!enabled) return;
            if (Outpost == null) return;

            ticksToNext--;
            if (ticksToNext > 0) return;
            ticksToNext = IntervalTicks;

            RunNow(silent: true);
        }

        /// <summary>Runs one pass. When not silent, reports the result to the player.</summary>
        public int RunNow(bool silent)
        {
            WorldObject_WD_Outpost outpost = Outpost;
            if (outpost == null) return 0;

            int equipped = WDX_AutoEquipUtility.TryAutoEquip(outpost, out string failReason);

            if (silent)
            {
                if (equipped > 0)
                {
                    Messages.Message(
                        "WDX_AutoEquip_MsgDone".Translate(outpost.LabelCap, equipped),
                        outpost, MessageTypeDefOf.PositiveEvent, false);
                }
                return equipped;
            }

            if (equipped > 0)
            {
                Messages.Message(
                    "WDX_AutoEquip_MsgDone".Translate(outpost.LabelCap, equipped),
                    outpost, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message(
                    string.IsNullOrEmpty(failReason)
                        ? "WDX_AutoEquip_MsgNothing".Translate()
                        : failReason,
                    outpost, MessageTypeDefOf.RejectInput, false);
            }
            return equipped;
        }

        public static CompWDX_AutoEquip Get(WorldObject outpost) =>
            outpost?.GetComponent<CompWDX_AutoEquip>();
    }
}
