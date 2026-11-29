using System;
using System.Globalization;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // 92800/92930 decode the same work address used by SELD/GOTS: the
        // pointer spelling _Dddd denotes Fddd; other _?ddd denotes Gddd.
        // Sharing it prevents an earlier three-way choice from leaking value2
        // into QACALL's subsequent two-way SELS/GOTS(_D000,...).
        static string NativeWorkVariable(string name)
        {
            if(name!=null&&name.Length==5&&name[0]=='_'&&char.IsDigit(name[2])&&char.IsDigit(name[3])&&char.IsDigit(name[4]))
                return (name[1]=='D'?"F":"G")+name.Substring(2);
            // Native work addressing parses the numeric bank index: actual
            // scene741 spells G70, and it must share G070's system-save word.
            if(name!=null&&name.Length>1&&(name[0]=='F'||name[0]=='G'))
            {
                bool digits=true;for(int i=1;i<name.Length;i++)digits&=name[i]>='0'&&name[i]<='9';
                if(digits&&int.TryParse(name.Substring(1),NumberStyles.None,CultureInfo.InvariantCulture,out int index))return name[0]+index.ToString("D3",CultureInfo.InvariantCulture);
            }
            return name;
        }
        // Original job type 1 has no draw callback: it protects scripted movie/effect sections.
        public bool NativeScriptInputLocked=>State.nativeScriptInputLock&&(short)(int)Get("F036")!=0;
        RuntimeEvent ExecuteNativeFullStoryControl(Command c)
        {
            switch(c.op)
            {
                case "IFSC":
                    // 77790 -> 47b00: original scene-selection launch latch (b34af0).
                    if(!State.nativeSceneSelectActive&&A(c,1)!="")Jump(State.scene,A(c,1));
                    return RuntimeEvent.Of(EventKind.Continue,c);
                case "IFUR":
                    // 77790 always queries 926f0(1), irrespective of argument zero.
                    // That query is false only when completed bits 533..556 are all set.
                    bool complete=true;for(int i=533;i<=556;i++)complete&=State.globalCompletedNodeFlags.Contains(i);
                    if(complete&&A(c,1)!="")Jump(State.scene,A(c,1));
                    return RuntimeEvent.Of(EventKind.Continue,c);
                case "SELA":case "SELS":
                    if(c.op=="SELA"&&Get("F1118")!=0)return RuntimeEvent.Of(EventKind.Continue,c);
                    State.nativeChoiceMode=c.op=="SELA"?3:2;State.nativeChoiceHistoryId=-1;State.nativeChoiceWasRead=false;
                    string variable=NativeWorkVariable(A(c,0));
                    State.choiceVariable=variable;State.choices.Clear();
                    Set("F823",0);Set("F1103",1); // 83b20 system-choice window state.
                    State.choices.Add(new Choice{slot=0,lineId=-1,text=""});State.choices.Add(new Choice{slot=1,lineId=-1,text=""});
                    State.awaitingChoice=true;
                    if(c.op=="SELA")Set("F1118",1); // 92930 calls 85be0(1).
                    return RuntimeEvent.Of(EventKind.Choices,c);
                case "NOP_":
                    // Original dispatcher yields its current execution slice at NOP_.
                    return RuntimeEvent.Of(EventKind.Wait,c,seconds:0);
                case "XSTP":
                    // 77790 -> 3f600(job1,type1,F036); 40b70 enables the input mask.
                    State.nativeScriptInputLock=true;Set("F036",1);
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "XRSM":
                    // 3f9b0 requests exit; 40c10/40c60 restore input and clear F036.
                    State.nativeScriptInputLock=false;Set("F036",0);
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "TRPY":
                    // Switch T dispatch implements TOMP/TOMW only. Trophy calls are inert on this platform.
                    return RuntimeEvent.Of(EventKind.Continue,c);
            }
            throw new InvalidOperationException("Unknown full-story control "+c.op);
        }
    }
}
