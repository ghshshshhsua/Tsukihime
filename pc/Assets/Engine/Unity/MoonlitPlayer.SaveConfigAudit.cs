using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditSaveConfigConfirmations()
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Save confirmation audit requires isolated saves");
            string restorePath=Path.Combine(SaveRoot,"confirmation-restore-"+Guid.NewGuid().ToString("N")+".json");SaveTo(restorePath);
            OpenConfig();TickConfigPresentation(43);PutSetting(4,17);StoreNativeSettings();
            configScroll.verticalNormalizedPosition=.4f;float beforeScroll=configScroll.verticalNormalizedPosition;string previous=JsonUtility.ToJson(settings);
            nativeButtons[54].Click();
            AuditCheckResult("RESET asks original confirmation before mutation",ConfirmationOpen&&JsonUtility.ToJson(settings)==previous&&confirmationRoot.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text==nativeUi.Data.messages[160].Replace("^","\n")),"0x2b930 -> dialog 27 -> SYSMES 160");
            CloseNativeConfirmation(false);
            AuditCheckResult("Cancelled RESET preserves settings and page position",JsonUtility.ToJson(settings)==previous&&auxiliaryPage=="config"&&Mathf.Abs(configScroll.verticalNormalizedPosition-beforeScroll)<.001f,"cancel has no side effects");
            nativeButtons[54].Click();CloseNativeConfirmation(true);
            AuditCheckResult("Accepted RESET writes original recommended settings",settings.values.SequenceEqual(nativeUi.Data.defaults)&&JsonUtility.FromJson<NativeSettings>(File.ReadAllText(SettingsPath)).values.SequenceEqual(nativeUi.Data.defaults),"production callback and persisted bytes");
            AuditCheckResult("Accepted RESET retains current settings page position",configPage==0&&Mathf.Abs(configScroll.verticalNormalizedPosition-beforeScroll)<.001f,"rebuild preserves current scroll");
            string path=Path.Combine(SaveRoot,"overwrite-audit-"+Guid.NewGuid().ToString("N")+".json");
            RequestSlotSave(path);
            AuditCheckResult("Empty manual slot saves without overwrite prompt",File.Exists(path)&&!ConfirmationOpen,"0x50fc0 empty-slot branch");
            string saved=File.ReadAllText(path);int previousPage=machine.State.page;machine.State.page=previousPage+1;RequestSlotSave(path);
            AuditCheckResult("Occupied manual slot asks original overwrite confirmation",ConfirmationOpen&&File.ReadAllText(path)==saved&&confirmationRoot.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text==nativeUi.Data.messages[180]),"0x50fc0 -> dialog 2 -> SYSMES 180");
            CloseNativeConfirmation(false);AuditCheckResult("Cancelled overwrite leaves original file untouched",File.ReadAllText(path)==saved&&auxiliaryPage=="save","cancel preserves slot bytes");
            RequestSlotSave(path);CloseNativeConfirmation(true);
            AuditCheckResult("Accepted overwrite stores latest runtime state",JsonUtility.FromJson<Moonlit.Core.RuntimeState>(File.ReadAllText(path)).page==previousPage+1&&!ConfirmationOpen,"production SaveTo and slot rebuild");
            machine.State.page=previousPage;
            OpenSlots(true);var beforeLoadMachine=machine;string beforeLoadState=JsonUtility.ToJson(machine.State);RequestSlotLoad(path);
            AuditCheckResult("Occupied manual slot asks original load confirmation",ConfirmationOpen&&ReferenceEquals(machine,beforeLoadMachine)&&confirmationRoot.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text==nativeUi.Data.messages[179]),"0x50fc0 -> dialog 0 -> SYSMES 179");
            CloseNativeConfirmation(false);
            AuditCheckResult("Cancelled slot load preserves current runtime state",ReferenceEquals(machine,beforeLoadMachine)&&JsonUtility.ToJson(machine.State)==beforeLoadState&&auxiliaryPage=="load","cancel never calls LoadFrom");
            RequestSlotLoad(path);CloseNativeConfirmation(true);float deadline=Time.realtimeSinceStartup+20;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            AuditCheckResult("Accepted slot load restores through production LoadFrom",!busy&&!ReferenceEquals(machine,beforeLoadMachine)&&machine.State.page==previousPage+1&&!menuOpen,"production deserialize, restore and Rebuild");
            LoadFrom(restorePath);deadline=Time.realtimeSinceStartup+20;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            AuditCheckResult("Slot confirmation audit restores its original session",!busy&&machine.State.page==previousPage&&machine.State.awaitingLine,"isolated original session restore");
        }
    }
}
