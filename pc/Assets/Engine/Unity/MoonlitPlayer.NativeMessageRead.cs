using Moonlit.Core;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  void EnsureNativeMessageReadProgress()
  {
   LoadGalleryProgress();galleryProgress.nativeMessageRead=NativeMessageReadProgress.ValidateOrEmpty(galleryProgress.nativeMessageRead,StoryMachine.Fingerprint(chapter));
  }
  // Run invokes this for each actual Step result before RenderText/checkpoints.
  // A branch resolver may bypass its target label; do not invent a dispatch.
  void ObserveNativeMessageReadProgress(RuntimeEvent ev)
  {
   if(machine==null||ev?.command==null)return;var c=ev.command;
   if(c.op!="ZM"&&c.op!="ZZ"&&c.op!="ZY")return;
   if(c.op=="ZM")currentLineWasRead=false;
   EnsureNativeMessageReadProgress();if(machine.State.nativeReadCursor==null)machine.State.nativeReadCursor=new NativeMessageReadCursor();
   if(!galleryProgress.nativeMessageRead.EnterZ(c.source,machine.State.nativeReadCursor,out bool changed,out bool wasRead))return;
   if(c.op=="ZM")currentLineWasRead=wasRead;
   if(changed)StoreGalleryProgress();
  }
  // Bookmark/rollback load restores only the cursor. The global maximum remains
  // outside RuntimeState; restoring a save is not another native Z dispatch.
  void RestoreNativeMessageReadSnapshot()
  {
   EnsureNativeMessageReadProgress();var cursor=machine?.State.nativeReadCursor;
   currentLineWasRead=cursor!=null&&cursor.valid&&cursor.sourceFingerprint==galleryProgress.nativeMessageRead.sourceFingerprint&&galleryProgress.nativeMessageRead.IsRead(cursor.group,cursor.part);
  }
 }
}
