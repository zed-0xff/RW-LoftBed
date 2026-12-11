using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection;
using Verse;
using Verse.AI;

namespace zed_0xff.LoftBed {
    internal static class LoftBedOccupantUtility
    {
        private static readonly Func<Pawn, Pawn, bool> RespectsReservationsOfDelegate =
            CreateRespectsReservationsOfDelegate();

        private static Func<Pawn, Pawn, bool> CreateRespectsReservationsOfDelegate()
        {
            MethodInfo mi = AccessTools.Method(
                typeof(ReservationManager),
                "RespectsReservationsOf",
                new[] { typeof(Pawn), typeof(Pawn) });
            return mi != null
                ? (Func<Pawn, Pawn, bool>)Delegate.CreateDelegate(typeof(Func<Pawn, Pawn, bool>), mi)
                : null;
        }

        internal static bool TryGetSleepingSlot(Building_Bed bed, IntVec3 pos, out int slotIndex)
        {
            if (bed != null)
            {
                for (int i = 0; i < bed.SleepingSlotsCount; i++)
                {
                    if (bed.GetSleepingSlotPos(i) == pos)
                    {
                        slotIndex = i;
                        return true;
                    }
                }
            }
            slotIndex = -1;
            return false;
        }

        private static bool MatchesSleepingSlotOrUnspawned(Building_Bed bed, Pawn pawn)
        {
            if (bed == null)
                return false;
            if (!bed.Spawned)
                return true;
            return bed.Map == pawn.Map && TryGetSleepingSlot(bed, pawn.Position, out _);
        }

        internal static Building_Bed CurrentJobBed(Pawn pawn)
        {
            Job curJob = pawn?.CurJob;
            if (curJob == null || !pawn.Spawned)
                return null;

            if (curJob.def == JobDefOf.Lovin || curJob.def == JobDefOf.Meditate)
            {
                if (curJob.targetB.Thing is Building_Bed bedB && MatchesSleepingSlotOrUnspawned(bedB, pawn))
                    return bedB;
            }

            if (!curJob.targetB.HasThing
                && curJob.targetC.Thing is Building_Bed watchBedC
                && MatchesSleepingSlotOrUnspawned(watchBedC, pawn))
            {
                return watchBedC;
            }

            if (curJob.targetA.Thing is Building_Bed bedA && MatchesSleepingSlotOrUnspawned(bedA, pawn))
                return bedA;
            if (curJob.targetB.Thing is Building_Bed fallbackB && MatchesSleepingSlotOrUnspawned(fallbackB, pawn))
                return fallbackB;
            if (curJob.targetC.Thing is Building_Bed fallbackC && MatchesSleepingSlotOrUnspawned(fallbackC, pawn))
                return fallbackC;

            return null;
        }

        internal static bool HasOverlappingBed(Building_Bed bed)
        {
            if (bed == null || !bed.Spawned || bed.Map == null)
                return false;

            foreach (IntVec3 cell in bed.OccupiedRect())
            {
                List<Thing> things = bed.Map.thingGrid.ThingsListAt(cell);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Building_Bed other && other != bed)
                        return true;
                }
            }
            return false;
        }

        internal static bool CanSleeperReserveBedAfterDelivery(Building_Bed bed, Pawn sleeper, Pawn carrier)
        {
            if (bed == null || sleeper == null || !bed.Spawned || bed.Destroyed || bed.Map?.reservationManager == null)
                return false;

            if (RespectsReservationsOfDelegate == null)
                return !sleeper.Spawned || sleeper.CanReserve(bed, bed.SleepingSlotsCount, 0);

            int maxPawns = bed.SleepingSlotsCount;
            int thingStackCount = bed.stackCount;
            LocalTargetInfo target = bed;
            List<ReservationManager.Reservation> reservations = bed.Map.reservationManager.ReservationsReadOnly;

            int respectedReservers = 0;
            int reservedStackSum = 0;
            List<Pawn> seenClaimants = null;

            for (int i = 0; i < reservations.Count; i++)
            {
                ReservationManager.Reservation r = reservations[i];
                if (r.Target != target || r.Layer != null)
                    continue;

                Pawn claimant = r.Claimant;
                if (claimant == null || claimant == sleeper || claimant == carrier)
                    continue;

                if (seenClaimants != null && seenClaimants.Contains(claimant))
                    continue;

                if (!RespectsReservationsOfDelegate(sleeper, claimant))
                    continue;

                if (r.MaxPawns != maxPawns)
                    return false;

                if (seenClaimants == null)
                    seenClaimants = new List<Pawn>(maxPawns);
                seenClaimants.Add(claimant);

                respectedReservers++;
                reservedStackSum += (r.StackCount == ReservationManager.StackCount_All) ? thingStackCount : r.StackCount;

                if (respectedReservers >= maxPawns || reservedStackSum > thingStackCount)
                    return false;
            }

            return true;
        }

        internal static Building_Bed FindReservableOverlappingBed(Building_Bed bed, Pawn sleeper, Pawn carrier)
        {
            if (bed == null || !bed.Spawned || bed.Map == null)
                return null;

            for (int slot = 0; slot < bed.SleepingSlotsCount; slot++)
            {
                IntVec3 pos = bed.GetSleepingSlotPos(slot);
                List<Thing> things = bed.Map.thingGrid.ThingsListAt(pos);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Building_Bed other
                        && other != bed
                        && RestUtility.CanUseBedNow(other, sleeper, checkSocialProperness: false)
                        && CanSleeperReserveBedAfterDelivery(other, sleeper, carrier))
                    {
                        return other;
                    }
                }
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(Building_Bed), "GetCurOccupant")]
    static class Patch_GetCurOccupant
    {
        static void Postfix(Building_Bed __instance, int slotIndex, ref Pawn __result)
        {
            if ( __result == null )
                return;

            IntVec3 sleepingSlotPos = __instance.GetSleepingSlotPos(slotIndex);
            List<Thing> things = __instance.Map.thingGrid.ThingsListAt(sleepingSlotPos);
            List<Building_Bed> other_beds = new List<Building_Bed>();
            List<Pawn> pawns = new List<Pawn>();
            for (int i = 0; i < things.Count; i++){
                if( things[i] is Building_Bed bed ){
                    if( bed != __instance ){
                        other_beds.Add(bed);
                    }
                } else if (things[i] is Pawn pawn && pawn.CurJob != null && pawn.GetPosture().InBed()) {
                    pawns.Add(pawn);
                }
            }

            if ( other_beds.Count == 0 ){
                // If an overlapping bed just despawned while its occupant's toil is cleaning up,
                // skip outgoing pawns targeting that unspawned bed and still return any genuine
                // occupant remaining in __instance.
                Pawn survivingMatch = null;
                foreach( Pawn pawn in pawns ){
                    Building_Bed jobBed = LoftBedOccupantUtility.CurrentJobBed(pawn);
                    if ( jobBed == __instance ){
                        __result = pawn;
                        return;
                    }
                    if ( jobBed != null && !jobBed.Spawned && jobBed != __instance ){
                        continue;
                    }
                    if ( survivingMatch == null ){
                        survivingMatch = pawn;
                    }
                }
                __result = survivingMatch;
                return;
            }

            if ( pawns.Count == 0 ){
                return;
            }

            List<Pawn> owners = __instance.OwnersForReading;
            Pawn ownerMatch = null;
            Pawn lastBedDefMatch = null;
            Pawn unresolvedMatch = null;

            bool otherHasSameDef = false;
            for (int i = 0; i < other_beds.Count; i++){
                if (LoftBedOccupantUtility.TryGetSleepingSlot(other_beds[i], sleepingSlotPos, out _)
                    && other_beds[i].def == __instance.def){
                    otherHasSameDef = true;
                    break;
                }
            }

            foreach( Pawn pawn in pawns ){
                Building_Bed jobBed = LoftBedOccupantUtility.CurrentJobBed(pawn);
                if (jobBed == __instance){
                    __result = pawn;
                    return;
                }
                if (jobBed != null && (!jobBed.Spawned || other_beds.Contains(jobBed))){
                    continue;
                }

                if (owners.Contains(pawn)){
                    if (ownerMatch == null){
                        ownerMatch = pawn;
                    }
                    continue;
                }

                bool ownedByOther = false;
                for (int i = 0; i < other_beds.Count; i++){
                    if (LoftBedOccupantUtility.TryGetSleepingSlot(other_beds[i], sleepingSlotPos, out _)
                        && other_beds[i].OwnersForReading.Contains(pawn)){
                        ownedByOther = true;
                        break;
                    }
                }
                if (ownedByOther){
                    continue;
                }

                ThingDef lastBedDef = pawn.mindState?.lastBedDefSleptIn;
                if (!otherHasSameDef && lastBedDef != null){
                    if (lastBedDef == __instance.def){
                        if (lastBedDefMatch == null){
                            lastBedDefMatch = pawn;
                        }
                        continue;
                    }

                    bool sleptInOtherDef = false;
                    for (int i = 0; i < other_beds.Count; i++){
                        if (LoftBedOccupantUtility.TryGetSleepingSlot(other_beds[i], sleepingSlotPos, out _)
                            && other_beds[i].def == lastBedDef){
                            sleptInOtherDef = true;
                            break;
                        }
                    }
                    if (sleptInOtherDef){
                        continue;
                    }
                }

                if (unresolvedMatch == null){
                    unresolvedMatch = pawn;
                }
            }

            __result = ownerMatch ?? lastBedDefMatch ?? unresolvedMatch;
        }
    }
}
