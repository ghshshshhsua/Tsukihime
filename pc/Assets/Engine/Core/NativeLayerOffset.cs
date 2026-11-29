using System;
namespace Moonlit.Core
{
    public static class NativeLayerOffset
    {
        // 0x37f50, block0x38594: applied after hierarchy/camera transforms.
        // Retain the native float operations before viewport conversion.
        public static void Native(Layer layer,out float x,out float y)
        {x=(short)layer.nativeOffsetX*.33333334f;y=(short)layer.nativeOffsetY*.4148148f;}
        public static void Physical(Layer layer,out float x,out float y)
        {Native(layer,out x,out y);x=x*3f;y=(y*1080f)/448f;}
        // Shared STCH/SCH2 handler0x60840 copies arg18 source offsets; only
        // an empty final resource name clears them. Nonempty STCH retains them.
        public static void ImageChange(Layer target,string resource,Layer source=null)
        {
            if(source!=null){target.nativeOffsetX=(short)source.nativeOffsetX;target.nativeOffsetY=(short)source.nativeOffsetY;}
            if(string.IsNullOrEmpty(resource))target.nativeOffsetX=target.nativeOffsetY=0;
        }
    }
    public sealed partial class StoryMachine
    {
        RuntimeEvent ConfigureNativeLayerOffset(Command c)
        {
            int slot=(int)N(c,0);if((uint)slot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
            var layer=GetLayer(slot);
            // Original inline dispatch0x7b118 deliberately ignores args1/2.
            layer.nativeOffsetX=(short)(int)N(c,3);layer.nativeOffsetY=(short)(int)N(c,4);
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
        void InitializeNativeLayerOffset(Command c,Layer target)
        {
            Layer source=null;if(A(c,18)!=""){int slot=(int)N(c,18);if((uint)slot<40)source=State.layers.Find(l=>l.slot==slot);}
            NativeLayerOffset.ImageChange(target,A(c,1),source);
        }
    }
}
