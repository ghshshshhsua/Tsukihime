using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed class NativeSaveEntry
    {
        // Native indices are zero based. The PC filenames retain their existing one based slots.
        public int slot;public long timestamp;public bool occupied;
    }
    public static class NativeSaveBrowser
    {
        public const int Capacity=100,VisibleRows=4;
        // Original 0x50790 sorts ascending stably, then reads the occupied tail backwards.
        // A save list prepends the first free slot; load lists contain occupied slots only.
        public static int[] List(IEnumerable<NativeSaveEntry> entries,bool reading)
        {
            var slots=new NativeSaveEntry[Capacity];
            foreach(var entry in entries){if(entry.slot<0||entry.slot>=Capacity)throw new ArgumentOutOfRangeException(nameof(entries));if(slots[entry.slot]!=null)throw new ArgumentException("Duplicate save slot");slots[entry.slot]=entry;}
            var result=slots.Where(e=>e!=null&&e.occupied).OrderByDescending(e=>e.timestamp).ThenByDescending(e=>e.slot).Select(e=>e.slot).ToList();
            if(!reading&&result.Count<Capacity)result.Insert(0,Array.FindIndex(slots,e=>e==null||!e.occupied));
            return result.ToArray();
        }
        public static int ClampTop(int top,int count)=>Math.Max(0,Math.Min(top,Math.Max(0,count-VisibleRows)));
    }
}
