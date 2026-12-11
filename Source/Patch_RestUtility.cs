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
        static void Postfix(ref Building_Bed __result, Pawn p, ref int? sleepingSlot)
        {
            if ( p == null || !p.Spawned || p.CurJob == null || !p.GetPosture().InBed() )
                return;

            List<Thing> things = p.Position.GetThingList(p.Map);
            List<Building_Bed> beds = new List<Building_Bed>();
            for (int i = 0; i < things.Count; i++){
                if( things[i] is Building_Bed bed ){
                    beds.Add(bed);
                }
            }

            if( beds.Count < 2 )
                return;

            Building_Bed jobBed = LoftBedOccupantUtility.CurrentJobBed(p);
            if( jobBed != null
                && beds.Contains(jobBed)
                && LoftBedOccupantUtility.TryGetSleepingSlot(jobBed, p.Position, out int jobSlot) ){
                __result = jobBed;
                sleepingSlot = jobSlot;
                return;
            }

            if ( __result != null )
                return;

            foreach( Building_Bed bed in beds ){
                for (int i = 0; i < bed.SleepingSlotsCount; i++){
                    if( bed.GetSleepingSlotPos(i) == p.Position && bed.GetCurOccupant(i) == p ){
                        __result = bed;
                        sleepingSlot = i;
                        return;
                    }
                }
            }
        }
    }
}
