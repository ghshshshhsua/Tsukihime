using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        string saveSlotAuditRoot;
        IEnumerator AuditNativeSaveBrowser()
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Save browser audit requires isolated files");
            saveSlotAuditRoot=Path.Combine(SaveRoot,"save-browser-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(saveSlotAuditRoot);
            byte[] png=stage.CapturePreviewPng(320,180);DateTime timestamp=new DateTime(2025,1,2,3,4,5);
            for(int i=1;i<=6;i++){NativeSaveSlotStore.Write(SlotPath(i),machine.State,png,"検証用保存プレビュー");File.SetLastWriteTime(SlotPath(i),timestamp.AddSeconds(i));}
            OpenSlots(true);TickNativeSaveBrowser(42);
            TickSystemPresentation(18);int livePhase=(int)machine.Get("F023");var phaseSprite=pauseRoot.Find("Original phase title").GetComponent<UnityEngine.UI.Image>();AuditCheckResult("System header uses the current original phase",phaseSprite.sprite==originalUi.Slice("menu/04",nativeUi.Data.phaseRects[livePhase].Rect),"0x4cba0 F023 snapshot / 0x4c370 atlas");
            AuditCheckResult("Save opened from active story returns to system menu",!pageReturnsToTitle&&pauseRoot.gameObject.activeInHierarchy,"hidden title child is not the active caller");
            AuditCheckResult("Save browser uses four original rows",saveRows.GetComponentsInChildren<UnityEngine.UI.Button>().Count()==4,"0x4f240 draws exactly four rows");
            AuditCheckResult("Save browser sorts newest first",saveOrder.Take(6).SequenceEqual(new[]{5,4,3,2,1,0}),string.Join(",",saveOrder));
            AuditCheckResult("Save rows use original physical coordinates",Vector2.Distance(((RectTransform)saveRows.Find("Original save row 0")).anchoredPosition,new Vector2(401,-89))<.01f,"0x4f240: 133.6667 x 36.918518 at viewport640x448");
            AuditCheckResult("Stored stage preview appears in production rows",saveRows.GetComponentsInChildren<UnityEngine.UI.RawImage>().Count(im=>im.name=="Saved stage thumbnail")==4,"hash-bound PNG sidecars");
            AuditCheckResult("Stored phase is read from original F023",SavePhase(machine.State)==(int)machine.Get("F023"),"original getter0x53f90 id23");
            MoveSaveSelection(5);AuditCheckResult("Save keyboard scrolling keeps selected item visible",saveSelection==5&&saveTop==2&&saveRows.GetComponentsInChildren<UnityEngine.UI.Button>().Length==4,"0x50fc0 visible rows=4");
            yield return CaptureFrame(Path.Combine(SmokeRoot,"native-save-browser.png"));
            OpenSlots(false);TickNativeSaveBrowser(42);AuditCheckResult("Save list prepends first free manual slot",saveOrder[0]==6&&saveOrder[1]==5,"0x50790 saves prepend free index");
            int pageBefore=machine.State.page;ActivateSaveRow(0);
            AuditCheckResult("New save row writes real state and thumbnail",File.Exists(SlotPath(7))&&NativeSaveSlotStore.Read(SlotPath(7),6).preview!=null&&machine.State.page==pageBefore,"production save callback");
            string path=SlotPath(1),state=File.ReadAllText(path),preview=File.ReadAllText(path+".preview.json");
            File.WriteAllText(path,state+"\n");AuditCheckResult("Mismatched preview never shows another state's image",NativeSaveSlotStore.Read(path,0).state!=null&&NativeSaveSlotStore.Read(path,0).preview==null,"state hash controls optional preview");File.WriteAllText(path,state);
            File.WriteAllText(path+".preview.json","broken");AuditCheckResult("Damaged optional preview preserves loadable save",NativeSaveSlotStore.Read(path,0).state!=null&&NativeSaveSlotStore.Read(path,0).preview==null,"state data remains authoritative");File.WriteAllText(path+".preview.json",preview);
            string legacy=Path.Combine(SaveRoot,"native-browser-legacy.json");File.WriteAllText(legacy,state);AuditCheckResult("Legacy saves remain readable without sidecars",NativeSaveSlotStore.Read(legacy,0).state!=null&&NativeSaveSlotStore.Read(legacy,0).preview==null,"no rewritten migration or invented thumbnail");
            string invalid=Path.Combine(SaveRoot,"native-browser-invalid.json");File.WriteAllText(invalid,"{}");AuditCheckResult("Invalid slot is distinguishable from an empty slot",NativeSaveSlotStore.Read(invalid,0).Occupied&&NativeSaveSlotStore.Read(invalid,0).state==null&&NativeSaveSlotStore.Read(invalid,0).error!=null,"invalid slot bytes are preserved");
            OpenSlots(true);TickNativeSaveBrowser(42);HandlePcInput(new PcInput{down=true});AuditCheckResult("PC down key navigates save selection",saveSelection==1,"production input handler");HandlePcInput(new PcInput{up=true});AuditCheckResult("PC up key navigates save selection",saveSelection==0,"production input handler");
            HandlePcInput(new PcInput{enter=true});AuditCheckResult("PC Enter requests native load confirmation",ConfirmationOpen,"original message179, no implicit load");CloseNativeConfirmation(false);CloseNativeSaveBrowser();TickNativeSaveBrowser(21);AuditCheckResult("Save exit follows native fade and returns",!auxiliaryRoot.gameObject.activeSelf,"0x50fc0 -.048 per tick");saveSlotAuditRoot=null;
        }
    }
}
