using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        readonly NativeTextHistory textHistory=new NativeTextHistory();Moonlit.Core.StoryMachine textHistoryMachine;
        bool currentLineWasRead;float textVisible,textRate,textFade,textRevealEnd;
        bool TextRevealing=>!smoke&&ruby!=null&&textVisible<textRevealEnd;
        bool CanSkipCurrentText=>smoke||Setting(30)==0||currentLineWasRead;
        void TickRuntimeAudio()
        {
            TickNativeAudioDeviceState();
            ApplyNativeAudioSettings();
            foreach(var pair in channels)if(!machine.State.audio.Any(a=>a.channel==pair.Key)){pair.Value.Stop();playing.Remove(pair.Key);}
        }
        void AttachConfigExample(UnityEngine.UI.Text label,bool read){var preview=label.gameObject.AddComponent<NativeTextExample>();preview.Speed=()=>Setting(read?16:14);preview.Instant=()=>settings.values[read?91:90]!=0;preview.Fade=()=>settings.values[97]==0;preview.Wait=()=>Setting(28);}
        void BeginTextReveal(bool continuation=false,int previousLength=0)
        {
            int speed=Setting(currentLineWasRead?16:14);
            textRate=speed==0?0:1000f/speed;
            textFade=speed==0?0:Mathf.Min(speed*.1f/35,.5f);
            if(textHistoryMachine!=machine){textHistory.Reset();textHistoryMachine=machine;}
            var ids=machine.State.pageLines.ToArray();
            textHistory.SetPage(ids,machine.PageMessages().Select(text=>Plain(text).Length).ToArray(),speed,settings.values[currentLineWasRead?91:90]!=0,continuation);
            textHistory.Tick(0,true,settings.values[98]!=0);ruby.SetHistory(textHistory);
            // Older NVL messages remain on the page with the original speed-dependent dimming.
            string prefix=string.Join("\n",machine.PageMessages().Take(Mathf.Max(0,machine.State.pageLines.Count-1)));
            if(continuation){textVisible=Mathf.Min(textVisible,Moonlit.Core.NativePackedText.RevealIndex(body.text,previousLength)+1);ruby.PreservePrefix(Mathf.Min(previousLength,Moonlit.Core.NativePackedText.SourceIndex(body.text,(int)textVisible)));}
            else {int sourcePrefix=prefix.Length==0?0:Plain(prefix).Length+1;textVisible=Moonlit.Core.NativePackedText.RevealIndex(body.text,sourcePrefix);ruby.PreservePrefix(sourcePrefix);}
            // Original bd7ec counts the initial font-selector0 as a terminal
            // reveal unit as well as actual drawable glyphs.
            textRevealEnd=Moonlit.Core.NativePackedText.RevealLength(body.text)+1+(settings.values[97]==0?textRate*textFade:0);
            if(smoke||Fast||speed==0||textHistory.Instant)CompleteTextReveal();
            else ruby.Reveal(textVisible,settings.values[97]==0?textRate*textFade:0);
        }
        void TickTextReveal()
        {
            if(machine==null||textHidden)return;
            textHistory.Tick(Time.unscaledDeltaTime,true,settings.values[98]!=0);
            ruby.Reveal(TextRevealing?textVisible:float.PositiveInfinity,settings.values[97]==0?textRate*textFade:0);
            if(!machine.State.awaitingLine||!TextRevealing)return;
            if(Fast){CompleteTextReveal();return;}
            textVisible=Mathf.Min(textRevealEnd,textVisible+Time.unscaledDeltaTime*textRate);
            ruby.Reveal(textVisible,settings.values[97]==0?textRate*textFade:0);
            if(!TextRevealing)CompleteTextReveal(false);
        }
        void CompleteTextReveal(bool settleHistory=true)
        {
            if(settleHistory)textHistory.Complete();textVisible=textRevealEnd;ruby.Reveal(float.PositiveInfinity,0);revealedAt=Time.unscaledTime;
            if(machine==null||!machine.State.awaitingLine)return;
            // Compatibility resource-id history; original Z read maxima advance
            // exclusively on actual source-command dispatch, not on reveal.
            LoadGalleryProgress();bool changed=false;
            foreach(int id in machine.State.pageReadLineIds)if(!galleryProgress.lines.Contains(id)){galleryProgress.lines.Add(id);changed=true;}
            if(!galleryProgress.lines.Contains(machine.State.lineId)){galleryProgress.lines.Add(machine.State.lineId);changed=true;}
            if(changed)StoreGalleryProgress();
        }
    }
}
