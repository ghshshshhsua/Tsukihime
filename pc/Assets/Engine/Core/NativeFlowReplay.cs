using System;
using System.Linq;
using System.Collections.Generic;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeReplayGroup {public int index,phase;public int[][] nodes;}
    public sealed partial class StoryMachine
    {
        public bool CanStartNativeNodeReplay(int scene,int node)
        {
            if(node<=0||node>=576||!scenes.TryGetValue(scene,out var source)||!labels[scene].ContainsKey("START"))return false;
            var first=source.commands.FirstOrDefault(c=>c.op=="RDST");
            if(first!=null&&first.args.Length>0&&first.args[0]==node.ToString(System.Globalization.CultureInfo.InvariantCulture))return true;
            // Original 2000..2007 entries set F069 then jump to a shared ending script.
            // They deliberately have no RDST of their own; native 92d30 provides their node.
            if(scene<2000||scene>2007||NativeSceneNode(chapter.progress?.jumpNodes,scene)!=node)return false;
            var body=source.commands.Where(c=>c.op!="ZZ"&&c.op!="ZY").ToArray();
            return body.Length==2&&body[0].op=="WKST"&&body[0].args.Length==3&&body[0].args[0]=="F069"&&body[0].args[1]=="eq"&&
                (body[0].args[2]=="0"||body[0].args[2]=="1")&&body[1].op=="JUMP"&&body[1].args.Length>0&&int.TryParse(body[1].args[0],out int target)&&scenes.ContainsKey(target);
        }
        // 0x11a58 clears local flags in later visible groups, then 0x95800 resets later choices.
        public void StartNativeNodeReplay(int scene,int node,int group,NativeReplayGroup[] groups,bool replay)
        {
            if(!CanStartNativeNodeReplay(scene,node))throw new ArgumentException("Replay node does not match an imported native entry");
            int entry=labels[scene]["START"];
            var old=State;
            var next=new RuntimeState{nativeSceneIds=old.nativeSceneIds,contentHash=old.contentHash,scene=scene,pc=entry,language="ja",currentNode=node,nodeReplay=replay,
                nativeSdkRandState=old.nativeSdkRandState,nativeShakeRandomState=old.nativeShakeRandomState,nativeShakeTinyMt=old.nativeShakeTinyMt==null?null:new NativeTinyMtState{initialized=old.nativeShakeTinyMt.initialized,seed=old.nativeShakeTinyMt.seed,a=old.nativeShakeTinyMt.a,b=old.nativeShakeTinyMt.b,c=old.nativeShakeTinyMt.c,d=old.nativeShakeTinyMt.d},
                variables=old.variables.Select(v=>new Variable{name=v.name,value=v.value}).ToList(),readNodeFlags=new List<int>(old.readNodeFlags),secondaryNodeFlags=new List<int>(old.secondaryNodeFlags),
                globalSecondaryFlags=new List<int>(old.globalSecondaryFlags),globalEnteredNodeFlags=new List<int>(old.globalEnteredNodeFlags),globalCompletedNodeFlags=new List<int>(old.globalCompletedNodeFlags)};
            var rows=groups??Array.Empty<NativeReplayGroup>();
            for(int i=rows.Length-1;i>=0&&rows[i].phase>0&&rows[i].index>group;i--)
                foreach(var values in rows[i].nodes??Array.Empty<int[]>())
                {
                    if(values.Length>0&&values[0]!=0&&Math.Abs((long)values[0])<576)next.readNodeFlags.Remove(Math.Abs(values[0]));
                    if(values.Length>2&&values[2]>=564&&values[2]<1268)next.secondaryNodeFlags.Remove(values[2]);
                }
            var thresholds=new[]{new[]{69,204},new[]{65,185},new[]{66,185},new[]{67,185},new[]{68,185},new[]{64,177},new[]{63,162},new[]{62,161},new[]{61,157},new[]{60,147},new[]{73,143},new[]{72,132},new[]{74,125},new[]{59,122},new[]{58,56},new[]{57,48},new[]{56,31},new[]{55,17},new[]{54,11}};
            foreach(var pair in thresholds)if(group<pair[1]){string name="F"+pair[0].ToString("D3");var variable=next.variables.Find(v=>v.name==name);if(variable!=null)variable.value=0;}
            State=next;Reindex();
        }
    }
}
