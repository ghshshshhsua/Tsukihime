using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // SACL/SBAS dispatcher writes pending stage fields; FADS commits them.
        private RuntimeEvent ExecuteNativeRemainingLayer(Command c)
        {
            int slot=(int)N(c,0);if((uint)slot>=40)throw new InvalidOperationException(c.op+" layer slot outside native 0..39: "+slot);
            var layer=GetLayer(slot);
            if(c.op=="SBAS")layer.parentSlot=(short)(int)N(c,1,-1);
            else layer.cropIndependent=N(c,1)!=0;
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
        void RestoreNativeMessages()
        {
            bool exactCurrentSource=!string.IsNullOrEmpty(State.nativeMessageTokens);
            bool missingCurrentSource=State.pageMessageSources==null||State.pageMessageSources.Count<State.pageLines.Count;
            if(State.pageTextOverrides==null)State.pageTextOverrides=new List<string>();
            if(State.pageReadLineIds==null)State.pageReadLineIds=new List<int>();
            if(State.nativeMessageTokens==null)State.nativeMessageTokens="";
            // Saves made before MSAD support contain only the last base text ID.
            if(State.nativeMessageTokens==""&&State.pageLines.Count>0&&State.pageTextOverrides.Count==0)
            {
                int id=State.pageLines[State.pageLines.Count-1];
                if(id>=0)
                {
                    string raw="$"+id.ToString("D6",CultureInfo.InvariantCulture);
                    var commands=scenes[State.scene].commands;
                    for(int i=Math.Min(State.pc,commands.Length)-1;i>=0;i--)
                        if(commands[i].op=="ZM"&&NativeMessageTokens.LineIds(A(commands[i],0)).Contains(id)){raw=A(commands[i],0);break;}
                    State.nativeMessageTokens=NativeMessageTokens.Append("",raw).tokens;
                }
            }
            if(State.pageMessageSources==null)State.pageMessageSources=new List<NativeMessageSource>();
            while(State.pageMessageSources.Count<State.pageLines.Count)State.pageMessageSources.Add(default);
            if(State.pageMessageSources.Count>State.pageLines.Count)State.pageMessageSources.RemoveRange(State.pageLines.Count,State.pageMessageSources.Count-State.pageLines.Count);
            // Old snapshots retain exact raw provenance for the current paragraph.
            // Earlier cached paragraphs and reconstructed pre-MSAD tokens remain untrusted.
            // An explicit unknown record must also survive repeated save/load cycles.
            int last=State.pageLines.Count-1;
            if(last>=0&&missingCurrentSource&&exactCurrentSource)
                State.pageMessageSources[last]=new NativeMessageSource{known=true,tokens=State.nativeMessageTokens};
        }
        void ClearNativeMessages()
        {
            RestoreNativeMessages();State.pageLines.Clear();State.pageTextOverrides.Clear();State.pageMessageSources.Clear();State.pageReadLineIds.Clear();State.nativeMessageTokens="";State.nativeTextAutoContinue=false;State.nativeTextNoBookmark=false;State.clearNext=false;
        }
        public string MessageAt(int index)
        {
            if(State.pageMessageSources!=null&&index<State.pageMessageSources.Count&&State.pageMessageSources[index].known)
                return NativeMessageTokens.Expand(State.pageMessageSources[index].tokens,Text);
            return index<State.pageTextOverrides.Count&&State.pageTextOverrides[index]!=null?State.pageTextOverrides[index]:State.pageLines[index]>=0?Text(State.pageLines[index]):"";
        }
        public IEnumerable<string> PageMessages(){for(int i=0;i<State.pageLines.Count;i++)yield return MessageAt(i);}
        private string NativePageText()=>string.Join("\n",PageMessages());
        private RuntimeEvent ExecuteNativeMessage(Command c,bool append=false)
        {
            RestoreNativeMessages();string argument=A(c,0);
            if(!append)
            {
                if(State.clearNext)ClearNativeMessages();
                State.nativeMessageTokens="";
            }
            var message=NativeMessageTokens.Append(append?State.nativeMessageTokens:"",argument);
            State.nativeMessageTokens=message.tokens;
            var ids=NativeMessageTokens.LineIds(argument).ToArray();
            foreach(int id in ids){if(!State.pageReadLineIds.Contains(id))State.pageReadLineIds.Add(id);State.lineId=id;}
            while(State.pageTextOverrides.Count<State.pageLines.Count)State.pageTextOverrides.Add(null);
            if(!append||State.pageLines.Count==0)
            {
                State.pageLines.Add(ids.Length>0?ids[0]:-1);State.pageTextOverrides.Add(NativeMessageTokens.Expand(message.tokens,Text));
                State.pageMessageSources.Add(new NativeMessageSource{known=true,tokens=message.tokens});
            }
            else
            {
                State.pageTextOverrides[State.pageLines.Count-1]=NativeMessageTokens.Expand(message.tokens,Text);
                State.pageMessageSources[State.pageLines.Count-1]=new NativeMessageSource{known=true,tokens=message.tokens};
            }
            State.nativeTextAutoContinue=message.mode!=0;State.nativeTextNoBookmark=message.mode==1;
            State.awaitingLine=true;var ev=RuntimeEvent.Of(EventKind.Dialogue,c,PageText());ev.nativeTextAutoContinue=State.nativeTextAutoContinue;return ev;
        }
    }
    // Native raw buffer contains $ tokens, then the resource expansion occurs.
    // @n and @e terminate the raw append and resume after reveal; @n additionally
    // suppresses bookmark creation. Internal @k survives; only a trailing @k is removed.
    public static class NativeMessageTokens
    {
        static readonly Regex Id=new Regex(@"\$(\d+)",RegexOptions.CultureInvariant);
        public readonly struct Result
        {
            public readonly string tokens;public readonly int mode;
            public Result(string tokens,int mode){this.tokens=tokens;this.mode=mode;}
        }
        public static Result Append(string previous,string argument,int windowType=1,bool mouseHeld=false)
        {
            previous=previous??"";argument=argument??"";
            if(previous.EndsWith("@k",StringComparison.Ordinal))previous=previous.Substring(0,previous.Length-2);
            int mode=windowType!=1&&mouseHeld?2:0;int stop=Math.Min(argument.Length,Math.Max(0,768-previous.Length));
            for(int i=0;i<stop;i++)
            {
                if(argument[i]==')'){stop=i;break;}
                if(i+1<argument.Length&&argument[i]=='@'&&(argument[i+1]=='n'||argument[i+1]=='e')){stop=i;mode=argument[i+1]=='n'?1:2;break;}
            }
            string buffer=previous+argument.Substring(0,stop);
            return new Result(buffer,mode);
        }
        public static IEnumerable<int> LineIds(string argument)
        {
            var input=Append("",argument).tokens;foreach(Match match in Id.Matches(input))yield return int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
        }
        public static string Expand(string tokens,Func<int,string> line)
        {
            return Id.Replace(tokens??"",m=>line(int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)));
        }
    }
    public static class NativeLayerHierarchy
    {
        // Actual native live readers 0x38730/0x388d0/0x38a70/0x38bc0/0x32db0.
        // Uniform scale and alpha are local. Position uses native x=.5*scriptX,
        // y=2/3*scriptY; parent centers retain original logical resource units.
        public static Layer Resolve(Layer layer,IReadOnlyList<Layer> layers,IReadOnlyList<Media> media)
        {
            return Resolve(layer,layers,key=>media.FirstOrDefault(m=>m.kind=="image"&&string.Equals(m.key,key,StringComparison.OrdinalIgnoreCase)),new HashSet<int>());
        }
        public static Layer Resolve(Layer layer,IReadOnlyList<Layer> layers,Func<string,Media> info)=>Resolve(layer,layers,info,new HashSet<int>());
        static Layer Resolve(Layer layer,IReadOnlyList<Layer> layers,Func<string,Media> info,HashSet<int> seen)
        {
            if(!seen.Add(layer.slot))throw new InvalidOperationException("Cyclic native SBAS parent chain at layer "+layer.slot);
            var result=layer.Copy();int parentSlot=layer.parentSlot;
            if(parentSlot>=0&&parentSlot<40)
            {
                var parent=layers.FirstOrDefault(l=>l.slot==parentSlot);
                if(parent!=null&&!string.IsNullOrEmpty(parent.asset)&&parent.priority!=0)
                {
                    var resolved=Resolve(parent,layers,info,seen);var resource=info(parent.asset);
                    int q=resource?.nativeQuality??0;float quality=q==1?.5f:q==2?.25f:q==3?.125f:1;
                    float px=(float)resolved.x*.5f,py=(float)resolved.y*(2f/3f),cx=(float)layer.x*.5f*quality,cy=(float)layer.y*(2f/3f)*quality;
                    float sx=(float)resolved.scaleX,sy=(float)resolved.scaleY;
                    float angle=(((float)resolved.rotation*100f*3.1415927f)/180f)/-100f;
                    float cosine=(float)Math.Cos(angle),sine=(float)Math.Sin(angle);
                    float dx=cx-parent.centerX*.375f,dy=parent.centerY*.5f-cy;
                    result.x=(px+(cosine*sx*dx-sy*dy*sine))*2f;
                    result.y=(py+(-(sine*sx*dx)-sy*dy*cosine))*1.5f;
                    result.scaleX=(float)layer.scaleX*sx*quality;result.scaleY=(float)layer.scaleY*sy*quality;
                    result.rotation=(float)layer.rotation+(float)resolved.rotation;
                }
            }
            seen.Remove(layer.slot);return result;
        }
    }
}
