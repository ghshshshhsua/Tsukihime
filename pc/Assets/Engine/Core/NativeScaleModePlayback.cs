namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        void InitializeNativeScaleMode(Command c,Layer target)
        {
            int? inherited=null;bool self=false;
            if(A(c,18)!="")
            {
                int sourceSlot=(int)N(c,18);
                if((uint)sourceSlot<40){self=sourceSlot==target.slot;inherited=State.layers.Find(l=>l.slot==sourceSlot)?.nativeScaleMode??0;}
            }
            target.nativeScaleMode=NativeScaleMode.ImageChange(inherited,self);
        }
    }
}
