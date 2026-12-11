using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using Verse;

namespace zed_0xff.LoftBed {
    [HarmonyPatch(typeof(RestUtility), "CurrentBed")]
	[HarmonyPatch(new Type[] { typeof(Pawn), typeof(int?) }, new ArgumentType[] { ArgumentType.Normal, ArgumentType.Out })]
    static class Patch_CurrentBed
    {
        static void Postfix(ref Building_Bed __result, Pawn p, ref int? sleepingSlot, bool __runOriginal)
        {
            if ( !__runOriginal )
                return;

            if ( p == null || !p.Spawned || p.CurJob == null || !p.GetPosture().InBed() )
                return;

            List<Thing> things = p.Position.GetThingList(p.Map);
            int bedCount = 0;
            for (int i = 0; i < things.Count; i++){
                if( things[i] is Building_Bed ){
                    bedCount++;
                }
            }

            if( bedCount < 2 )
                return;

            for (int i = 0; i < things.Count; i++){
                if( things[i] is Building_Bed bed ){
                    for (int slot = 0; slot < bed.SleepingSlotsCount; slot++){
                        if( bed.GetSleepingSlotPos(slot) == p.Position && bed.GetCurOccupant(slot) == p ){
                            __result = bed;
                            sleepingSlot = slot;
                            return;
                        }
                    }
                }
            }

            __result = null;
            sleepingSlot = null;
        }
    }

    [HarmonyPatch(typeof(RestUtility), "IsValidBedFor")]
    static class Patch_IsValidBedFor
    {
        static void Postfix(Thing bedThing, Pawn sleeper, Pawn traveler, bool ignoreOtherReservations, ref bool __result)
        {
            if ( !__result || ignoreOtherReservations || sleeper == null || traveler == null || sleeper == traveler )
                return;

            if ( bedThing is Building_Bed bed
                && (Init.IsHskActive || BedCache.isLoftBed(bed) || LoftBedOccupantUtility.HasOverlappingBed(bed))
                && !LoftBedOccupantUtility.CanSleeperReserveBedAfterDelivery(bed, sleeper, traveler) ){
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(RestUtility), "TuckIntoBed")]
    static class Patch_TuckIntoBed
    {
        static bool Prefix(ref Building_Bed bed, Pawn taker, Pawn takee, bool rescued)
        {
            if ( bed == null || takee == null || taker == takee )
                return true;

            if ( !Init.IsHskActive && !BedCache.isLoftBed(bed) && !LoftBedOccupantUtility.HasOverlappingBed(bed) )
                return true;

            if ( LoftBedOccupantUtility.CanSleeperReserveBedAfterDelivery(bed, takee, taker) )
                return true;

            Building_Bed altBed = LoftBedOccupantUtility.FindReservableOverlappingBed(bed, takee, taker);
            if ( altBed != null ){
                bed = altBed;
                return true;
            }

            if ( taker != null ){
                taker.carryTracker?.TryDropCarriedThing(bed.Position, ThingPlaceMode.Direct, out _);
            }
            if ( takee.IsPrisonerOfColony ){
                LessonAutoActivator.TeachOpportunity(ConceptDefOf.PrisonerTab, takee, OpportunityType.GoodToKnow);
            }
            return false;
        }
    }
}
