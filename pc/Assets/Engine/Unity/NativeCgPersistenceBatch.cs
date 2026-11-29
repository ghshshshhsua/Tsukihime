using System;
namespace Moonlit.Unity
{
 // Coalesce only contiguous STCG instructions inside one ordinary Run batch.
 // Explicit saves and calls outside Run retain synchronous persistence.
 public sealed class NativeCgPersistenceBatch
 {
  bool running,registrationCommand;Action pending;
  public void Begin(){Flush();running=true;registrationCommand=false;}
  public void BeforeCommand(string opcode){registrationCommand=running&&opcode=="STCG";if(!registrationCommand)Flush();}
  public void Changed(Action persist){if(running&&registrationCommand){if(pending==null)pending=persist;}else persist();}
  public void Flush(){if(pending==null)return;pending();pending=null;}
  public void End(){try{Flush();}finally{running=registrationCommand=false;}}
 }
}
