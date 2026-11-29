using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    // Original 3c970 live+0x20 suppression is a slot-order prefix, not a
    // property of the two reference-group members alone. Keep all 40 types.
    public static class NativeTransitionComposition
    {
        static readonly int[] FirstSlot={1,1,1,1,1,1,1,1,1,1,1,1,0,1,1,1,1,1,0,1,1,1,1,1,1,1,1,0,0,1,1,1,1,1};
        public static int[] SuppressionAtCommit(IReadOnlyList<int> pendingTypes)
        {
            if(pendingTypes==null||pendingTypes.Count!=40)throw new ArgumentException("Original transition requires all 40 slot types");
            var output=new int[40];uint first=unchecked((uint)(pendingTypes[0]-1));int suppressed=first<34?FirstSlot[first]:0;output[0]=suppressed;
            for(int slot=1;slot<40;slot++)
            {uint type=unchecked((uint)(pendingTypes[slot]-1));if(type<34&&((0x3e7fbefffUL>>(int)type)&1)!=0)suppressed=1;output[slot]=suppressed;}
            return output;
        }
        // Verified Switch fresh-game lifecycle: 3c550 initializes these fields
        // to zero; active stage-copy setters preserve them and commit clears
        // pending types. Unknown/imported type provenance must remain null.
        public static bool AllowsPlainTarget(int commandMode,int rawMaskIndex,IReadOnlyList<int> pendingTypes)
            =>NativeTransitionClock.SupportsMode(commandMode)&&(commandMode!=1||rawMaskIndex<=0)&&pendingTypes!=null&&pendingTypes.Count==40&&pendingTypes.All(type=>type==0);
        public static bool TryBuildPlainTarget(IReadOnlyList<Layer> layers,Func<string,Media> info,int commandMode,int rawMaskIndex,IReadOnlyList<int> pendingTypes,out NativeCompositionPlan plan)
        {
            plan=null;if(!AllowsPlainTarget(commandMode,rawMaskIndex,pendingTypes))return false;
            return NativeCompositionPlan.TryBuildStableLayers(layers,info,true,out plan);
        }
    }
}
