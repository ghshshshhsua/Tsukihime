namespace Moonlit.Core
{
    // Original dda1c, dddc0 and actual JP font configuration: base40, metricC0=41.
    // Coordinates here are writer baselines. A Unity glyph/cursor adapter is required.
    public readonly struct NativeRubyLayout
    {
        public readonly float x,glyphSpacing,baselineUp,requestedSize;
        public NativeRubyLayout(float x,float glyphSpacing,float baselineUp,float requestedSize)
        {this.x=x;this.glyphSpacing=glyphSpacing;this.baselineUp=baselineUp;this.requestedSize=requestedSize;}
        public static NativeRubyLayout FromMeasurements(float bodyRequested,float baseWidth,float rubyWidth,int readingCount,float bodySpacing,float sourceGap,bool spread=true)
        {
            float difference=baseWidth-rubyWidth,addition=difference>0&&spread?difference/(readingCount+1):0;
            return new NativeRubyLayout(difference>0&&spread?addition:difference*.5f,bodySpacing*.52f+addition,bodyRequested/40*41+sourceGap,bodyRequested*.52f);
        }
    }
}
