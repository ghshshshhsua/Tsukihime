using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeEndingEntries()
        {
            // Independently captured ea4c -> 49710/5040 and actual 9a860;
            // Reports/native-gallery-ending-reference-20261024.json.
            int[] scenes={1011,1022,1023,1000,1001,1002,1003,1004,1005,1006,1007,1008,1009,1010,1012,1013,1014,1015,1016,1017,1018,1019,1020,1021,1024};
            int[] nodes={544,555,556,533,534,535,536,537,538,539,540,541,542,543,545,546,547,548,549,550,551,552,553,554,557};
            var saved=JsonUtility.ToJson(galleryProgress);
            try
            {
                for(int i=0;i<25;i++)
                {
                    var e=nativeUi.Data.endingEntries[i];
                    UiCheck("Original ending entry/confirmation "+i,e.scene==scenes[i]&&e.node==nodes[i]&&e.message==1471+scenes[i]-1000);
                    UiCheck("Ending script is packaged "+i,!IsFullStoryContent||chapter.scenes.Any(s=>s.id==e.scene));
                }
                galleryProgress.entered.Clear();galleryProgress.nodes.Clear();
                var entry=nativeUi.Data.endingEntries[0];galleryProgress.entered.Add(entry.node);
                OpenNativeGallery(4);UiCheck("Unlocked ending uses node bit and real script",GalleryEndingAvailable(entry)&&nativeButtons[394].Interactable==chapter.scenes.Any(s=>s.id==entry.scene));
                var reward=nativeUi.Data.endingEntries[24];galleryProgress.entered.AddRange(Enumerable.Range(533,24));
                UiCheck("Reward requires completion rather than entered flags",!GalleryEndingAvailable(reward));
                galleryProgress.nodes.AddRange(Enumerable.Range(533,24));OpenNativeGallery(4);
                UiCheck("All completed endings expose original reward control",GalleryEndingAvailable(reward)&&nativeButtons[418].gameObject.activeInHierarchy&&((RectTransform)nativeButtons[418].transform).anchoredPosition==new Vector2(1700,-892));
                TickGalleryPresentation(31);yield return new WaitForEndOfFrame();
                yield return CaptureFrame(System.IO.Path.Combine(SmokeRoot,"ui-native-ending-reward.png"));
                if(chapter.scenes.Any(s=>s.id==entry.scene))
                {
                    var previous=machine;ReplayNativeEnding(entry);TickNativeConfirmation(25);
                    UiCheck("Ending asks its original Ciel classroom question",ConfirmationOpen&&confirmationRoot.GetComponentsInChildren<Text>().Any(t=>t.text==nativeUi.Data.messages[entry.message].Replace("^","\n"))&&machine==previous);
                    yield return CaptureFrame(System.IO.Path.Combine(SmokeRoot,"ui-native-ending-confirmation.png"));
                    CloseNativeConfirmation(false);UiCheck("Cancelling ending keeps gallery and VM",!ConfirmationOpen&&machine==previous&&auxiliaryPage=="native-gallery"&&galleryTab==4);
                    ReplayNativeEnding(entry);CloseNativeConfirmation(true);
                    UiCheck("Accepted ending starts correct replay script",machine.State.scene==entry.scene&&machine.State.nodeReplay&&flowReplayActive&&flowReplayReturnTab==4);
                    StopExecution();UiCheck("Ending RDED does not cut its classroom short",!EndFlowReplay(RuntimeEvent.Of(EventKind.Continue,new Command{op="RDED",args=new[]{entry.node.ToString()}})));
                    EndFlowReplay(RuntimeEvent.Of(EventKind.End));
                    float deadline=Time.realtimeSinceStartup+15;while(flowReplayReturning&&Time.realtimeSinceStartup<deadline)yield return null;
                    UiCheck("Ending completion returns to Ending catalogue",!flowReplayActive&&!flowReplayReturning&&auxiliaryPage=="native-gallery"&&galleryTab==4);
                }
            }
            finally{galleryProgress=JsonUtility.FromJson<GalleryProgress>(saved);StoreGalleryProgress();}
        }
    }
}
