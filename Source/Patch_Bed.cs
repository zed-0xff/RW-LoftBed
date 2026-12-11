using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace zed_0xff.LoftBed {
    internal static class LoftBedOccupantUtility
    {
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

        internal static Building_Bed CurrentJobBed(Pawn pawn)
        {
            Job curJob = pawn?.CurJob;
            if (curJob == null || !pawn.Spawned)
                return null;

            IntVec3 pos = pawn.Position;
            if (curJob.targetA.Thing is Building_Bed bedA && (!bedA.Spawned || bedA.OccupiedRect().Contains(pos)))
                return bedA;
            if (curJob.targetB.Thing is Building_Bed bedB && (!bedB.Spawned || bedB.OccupiedRect().Contains(pos)))
                return bedB;
            if (curJob.targetC.Thing is Building_Bed bedC && (!bedC.Spawned || bedC.OccupiedRect().Contains(pos)))
                return bedC;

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
                // do not falsely attribute that pawn to the remaining bed on this cell.
                Building_Bed resultJobBed = LoftBedOccupantUtility.CurrentJobBed(__result);
                if ( resultJobBed != null && !resultJobBed.Spawned && resultJobBed != __instance ){
                    __result = null;
                }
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
