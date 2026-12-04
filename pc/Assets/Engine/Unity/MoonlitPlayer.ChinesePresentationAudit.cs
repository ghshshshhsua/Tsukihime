using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator ChinesePresentationAudit()
        {
            pcInputAuditRunning=true;
            Directory.CreateDirectory(SmokeRoot);
            void Check(string description,bool pass)
            {
                if(!pass)throw new InvalidOperationException(description);
                Debug.Log("ZH_UI_CHECK "+description);
            }
            bool Contains(Transform root,string text)=>root.GetComponentsInChildren<Text>(true).Any(label=>label.text==text);
            ShowTitle();
            if(GameFiles.ActiveModLanguage!="zh-Hans")
            {
                Check("Japanese UI keeps original assets",!ChinesePresentation&&!Contains(titleRoot,"开始游戏"));
                File.WriteAllText(Path.Combine(SmokeRoot,"result.txt"),"Japanese presentation passed");
                Application.Quit(0);
                yield break;
            }
            Check("Chinese presentation opens with the existing official dialogue mod",ChinesePresentation&&SaveRoot.Contains("temporary-save-data"));
            bool requireData=Environment.GetCommandLineArgs().Contains("--moonlit-zh-require-data");
            if(requireData)
                Check("Official settings and save prompt strings loaded by ID",nativeUi.Data.messages[3]=="调整背景音乐音量"&&nativeUi.Data.messages[237]=="是否保存？");
            Check("Chinese title buttons created",Contains(titleRoot,"开始游戏")&&Contains(titleRoot,"环境设置"));
            float deadline=Time.realtimeSinceStartup+20;
            while((!TitlePresentationReady||titleProgress<1)&&Time.realtimeSinceStartup<deadline)yield return null;
            yield return CaptureFrame(Path.Combine(SmokeRoot,"title.png"));
            OpenConfig();
            yield return new WaitForSecondsRealtime(1.15f);
            Check("Chinese settings controls created",Contains(auxiliaryRoot,"文本设置")&&Contains(auxiliaryRoot,"未读文本速度")&&Contains(auxiliaryRoot,"返回"));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"settings.png"));
            SwitchConfigPage(1);yield return new WaitForSecondsRealtime(.8f);
            Check("Localized sound settings created",Contains(auxiliaryRoot,"背景音乐音量")&&Contains(auxiliaryRoot,"翻页时的语音"));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"audio.png"));
            CloseConfig();yield return new WaitForSecondsRealtime(1);

            yield return PlayNativeMovie("MOVIE:4");
            deadline=Time.realtimeSinceStartup+20;
            while(video.isPrepared&&video.time<1.5&&Time.realtimeSinceStartup<deadline)yield return null;
            Check("Prologue video plays",video.isPlaying);
            if(requireData)
                Check("Original prologue shows the synchronized Chinese subtitle",storyChineseCaption!=null&&storyChineseCaption.gameObject.activeInHierarchy&&storyChineseCaption.text=="我忽然醒了。");
            else
                Check("Without a subtitle file the prologue still plays",storyChineseCaption==null);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"prologue.png"));
            StopNativeMovie();
            Check("Closing the movie removes its subtitle",storyChineseCaption==null);
            File.WriteAllText(Path.Combine(SmokeRoot,"result.txt"),requireData?"Chinese UI and real prologue subtitle passed":"Chinese UI and prologue without local data passed");
            Application.Quit(0);
        }
    }
}
