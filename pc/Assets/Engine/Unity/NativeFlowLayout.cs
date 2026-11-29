using System;
using System.Collections.Generic;
namespace Moonlit.Unity
{
    public sealed class NativeFlowLabel
    {public int index,phase;public float x=208,y;}
    // Original 0xfffc: independent row and label cursors, maximum three labels per phase.
    public sealed class NativeFlowLayout
    {
        public readonly float[] rowY;public readonly List<NativeFlowLabel> labels=new List<NativeFlowLabel>();public readonly float end,scrollExtent;public readonly Dictionary<int,float> phaseEnds=new Dictionary<int,float>();
        // Original0x11eb4 pins a phase heading at8, then pushes it up with the next phase border.
        public static float LabelOffset(float scroll,float firstY,float lastY,float? borderY)
        {
            float offset=scroll;if(firstY+offset<8)offset=8-firstY;
            if(borderY.HasValue&&borderY.Value+scroll<lastY+offset+32)offset=borderY.Value+scroll-lastY-32;
            return offset;
        }
        public NativeFlowLayout(int[] phases,int[][][] rows,IEnumerable<int> secondary,int lastIndex=-1)
        {
            var flags=new HashSet<int>(secondary);rowY=new float[rows.Length];float y=0,labelY=0;int phase=0,last=-1,count=0;
            for(int r=0;r<rows.Length;r++)
            {
                if(phases[r]!=phase){phaseEnds[phase]=y+16;y+=13;labelY=y;phase=phases[r];last=-1;count=0;}
                rowY[r]=y+4;
                foreach(var v in rows[r])
                {
                    if(v[4]<0||count>=3||v[4]<=last||v[2]<1||!flags.Contains(v[2]))continue;
                    last=v[4];labels.Add(new NativeFlowLabel{index=last,phase=phase,y=labelY+8});count++;labelY+=32;
                    if(last==0){labels.Add(new NativeFlowLabel{index=28,phase=phase,y=labelY+8});count++;labelY+=32;}
                }
                y+=56;
            }
            end=Math.Max(y,labelY)+8;
            float extent=end+60-1022;if(extent-28<=1022)extent-=28;if(lastIndex==276)extent-=56;scrollExtent=Math.Max(0,extent);
        }
    }
}
