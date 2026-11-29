using System.Collections;
using Moonlit.Core;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeHistoryProduction()
  {
   PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ZM","ZM00101","$000001"),ScanAuditCommand("ATSV",null,"0"),ScanAuditCommand("WKAD",null,"F056","1"),ScanAuditCommand("ZM","ZM00201","$000002")});
   PutSetting(94,0);execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine(1);
   Advance();yield return WaitNativeAutoScanFixtureLine();
   var mark=nativeHistory.FromNewest(1);
   AuditCheckResult("normal ATSV shares body ring and retains both PCs",nativeHistory.count==3&&mark.kind==6&&mark.sourcePc==4&&mark.nextPc==5&&machine.Get("F056")==1,"normal Run; body/ATSV/body in original order");
   Rollback();yield return WaitNativeAutoScanFixtureLine(1);
   AuditCheckResult("production R traverses ATSV and restores prior body",nativeHistory.count==1&&machine.Get("F056")==0&&machine.State.pc==4,"actual Rollback and Rebuild use ring; source command does not repeat");
   Advance();yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("replaying after R replaces future history once",nativeHistory.count==3&&machine.Get("F056")==1,"abandoned branch is discarded; ordinary ATSV saves once");
   RestoreNativeHistoryEntry(1);yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("ATSV restore reexecutes source PC before next command",machine.Get("F056")==1&&nativeHistory.FromNewest(0).kind==0&&nativeHistory.FromNewest(1).kind==6,"5baf0 kind6 first PC; WKAD executes exactly once");
   PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ATSV",null,"8"),ScanAuditCommand("ATSV",null,"1"),ScanAuditCommand("ZM","ZM00201","$000002")});PutSetting(94,0);execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("ordinary ATSV bit8 skips save and bit1 selects kind7",nativeHistory.count==2&&nativeHistory.FromNewest(1).kind==7&&nativeHistory.FromNewest(1).sourcePc==4,"actual normal Run input dispatch, no scan adapter");
   nativeAutoScanAuditManual=false;nativeAutoScanOperationKind=0;nativeNoticeDevice.alpha=0;nativeNoticeDevice.rotation=0;
   TickNativeAutoScanNoticeAndMode(2,false,false,false,true,1);
   bool forward=nativeAutoScanOperationKind==3&&nativeAutoScanOperationAlpha==.1f;
   nativeSkip=true;TickNativeAutoScanNoticeAndMode(1,false,false,false,false,1);
   bool persistent=nativeAutoScanOperationKind==5&&nativeAutoScanOperationAlpha==.05f;
   nativeSkip=false;auto=true;TickNativeAutoScanNoticeAndMode(2,false,false,true,false,3,true);
   bool reverse=nativeAutoScanOperationKind==2&&nativeNoticeDevice.rotation==-360&&nativeAutoScanOperationAlpha==.55f;
   TickNativeAutoScanNoticeAndMode(2,false,false,true,false,3,true,16);
   bool inhibited=nativeNoticeDevice.rotation==-360&&nativeAutoScanOperationAlpha<.051f;
   TickNativeAutoScanNoticeAndMode(1,true,false,false,false);
   AuditCheckResult("production notice adapter maps frame quantum and device gates",forward&&persistent&&reverse&&inhibited&&nativeAutoScanOperationAlpha==0,"forward3/persistent5/reverse2; two-frame .1/accelerated .5; original flag16 gate and suppression");
   auto=false;nativeAutoScanAuditManual=true;
  }
 }
}
