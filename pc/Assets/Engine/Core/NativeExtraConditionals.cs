namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // Switch dispatcher 0x778a8: IFP4 reaches label resolution at 0x59500;
        // IFNX falls through at 0x77814. These are platform guards, not read flags.
        // Keep the Switch branch because this pack contains the Switch originals.
        private RuntimeEvent ExecuteNativeExtraConditional(Command command)
        {
            if(command.op=="IFP4"&&A(command,1)!="")Jump(State.scene,A(command,1));
            return RuntimeEvent.Of(EventKind.Continue,command);
        }
    }
}
