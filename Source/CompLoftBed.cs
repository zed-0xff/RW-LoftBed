using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace zed_0xff.LoftBed
{
    public class CompLoftBed : ThingComp
    {
        // called on game load, struture build, structure move
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            BedCache.Add(parent);
            foreach(Thing t in parent.Position.GetThingList(parent.Map)){
                if( t == parent ) continue;
                if( BedCache.isLoftBed(t) ){
                    Log.Message("[d] CompLoftBed: destroying " + t + " at " + t.Position);
                    t.Destroy();
                    break; // otherwise we get "Collection was modified; enumeration operation may not execute."
                }
            }
        }

#if RW16
        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
#else
        public override void PostDeSpawn(Map map)
#endif
        {
            BedCache.Remove(parent, map);
#if RW16
            base.PostDeSpawn(map, mode);
#else
            base.PostDeSpawn(map);
#endif
        }
    }
}
