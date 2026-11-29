using System;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // Original STCH/SCH2 common handler 0x60840: args 12..17, then arg 11 inheritance.
        void ConfigureNativeCrop(Layer layer,Command c)
        {
            if(A(c,11)!="")layer.cropReference=(short)(int)N(c,11);
            if(A(c,12)!="")layer.cropX=(short)(int)N(c,12);
            if(A(c,13)!="")layer.cropY=(short)(int)N(c,13);
            if(A(c,14)!="")layer.cropWidth=(short)(int)N(c,14);
            if(A(c,15)!="")layer.cropHeight=(short)(int)N(c,15);
            if(A(c,16)!="")layer.cropMargin=(short)(int)N(c,16);
            if(A(c,17)!="")layer.cropMode=(sbyte)(int)N(c,17);
            if(A(c,19)!="")layer.deformRotation=NormalizeCropRotation((int)N(c,19));
            if(layer.cropReference>=0)
            {
                var source=State.layers.Find(l=>l.slot==layer.cropReference);
                if(source!=null){layer.cropX=source.cropX;layer.cropY=source.cropY;layer.cropWidth=source.cropWidth;layer.cropHeight=source.cropHeight;layer.cropMargin=source.cropMargin;layer.cropMode=source.cropMode;}
            }
        }
        // Original STRR 0x633d0; -99999 means follow the layer rotation.
        internal static int NormalizeCropRotation(int value)
        {
            if(value==-99999)return -32768;
            value%=36000;if(value < -18000)value+=36000;else if(value>18000)value-=36000;
            return value;
        }
        void RotateNativeCrop(Command c)
        {
            int slot=(int)N(c,0);if((uint)slot<40)GetLayer(slot).deformRotation=NormalizeCropRotation((int)N(c,1));
        }
    }
}
