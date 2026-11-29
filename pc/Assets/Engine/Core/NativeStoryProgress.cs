using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        static void AddNativeFlag(List<int> flags,int id){if(!flags.Contains(id))flags.Add(id);}
        static int NativeSceneNode(int[] map,int scene)=>map!=null&&(uint)scene<(uint)map.Length?map[scene]:-1;
        void InitializeNativeProgress(){State.currentNode=System.Math.Max(0,NativeSceneNode(chapter.progress?.sceneNodes,State.scene));}
        void RestoreNativeProgress()
        {
            if(State.readNodeFlags==null)State.readNodeFlags=new List<int>();if(State.secondaryNodeFlags==null)State.secondaryNodeFlags=new List<int>();
            if(State.globalSecondaryFlags==null)State.globalSecondaryFlags=new List<int>();if(State.globalEnteredNodeFlags==null)State.globalEnteredNodeFlags=new List<int>();if(State.globalCompletedNodeFlags==null)State.globalCompletedNodeFlags=new List<int>();
        }
        void ReadNativeNode(int id)
        {
            if((uint)id>=576)return;AddNativeFlag(State.readNodeFlags,id);
            if(id>=533&&id<=557||State.nodeReplay)State.currentNode=id;
        }
        void MarkNativeSpecialNode(int id)
        {
            ReadNativeNode(id);AddNativeFlag(State.globalEnteredNodeFlags,id);AddNativeFlag(State.globalCompletedNodeFlags,id);
        }
        // Original 0x954b0: independent global/runtime choice bitmaps, then current node.
        void NativeNodeTransition(int from,int to)
        {
            var edge=chapter.progress?.transitions?.FirstOrDefault(e=>e.fromNode==from&&e.toNode==to);
            if(edge!=null){foreach(int id in edge.globalFlags)AddNativeFlag(State.globalSecondaryFlags,id);foreach(int id in edge.runtimeFlags)AddNativeFlag(State.secondaryNodeFlags,id);}
            State.currentNode=(short)to;
        }
        bool NativeProgressVia(int from,int via,int to)
        {MarkNativeSpecialNode(via);NativeNodeTransition(from,via);NativeNodeTransition(via,to);return true;}
        bool NativeProgressReadVia(int to,int target,int read)
        {if(to!=target||!State.readNodeFlags.Contains(read))return false;NativeNodeTransition(read,to);return true;}
        bool NativeProgressFlag(int to,int target,int flag)
        {if(to==target)AddNativeFlag(State.globalSecondaryFlags,flag);return false;}
        // Original 0x93d10, including both routes, their shared-script returns and ending nodes.
        // Shared-script return jumps preserve the active node; read flags choose outgoing edges.
        bool NativeSpecialJump(int from,int to)
        {
            switch(from)
            {
                case 24:return to==371;
                case 51:
                    if(to!=69)return false;MarkNativeSpecialNode(519);AddNativeFlag(State.globalSecondaryFlags,959);NativeNodeTransition(51,519);NativeNodeTransition(519,69);return true;
                case 52:if(to!=312)return false;NativeNodeTransition(66,312);return true;
                case 55:if(to!=58||!State.readNodeFlags.Contains(57))return false;NativeNodeTransition(57,58);return true;
                case 57:return to==55;
                case 66:
                    if(to==53){MarkNativeSpecialNode(530);NativeNodeTransition(66,530);NativeNodeTransition(530,53);return true;}
                    return to==52&&(short)(int)Get("F050")!=0;
                case 67:
                    if(to!=66)return false;
                    if(State.readNodeFlags.Contains(68)){NativeNodeTransition(68,66);return true;}
                    if(State.readNodeFlags.Contains(311)){NativeNodeTransition(311,66);return true;}
                    return false;
                case 68:case 311:return to==67;
                case 69:if(to!=311)return false;NativeNodeTransition(519,311);return true;
                case 87:case 168:case 252:case 253:case 271:case 272:case 325:case 326:case 515:return false;
                case 98:if(to!=203)return false;NativeNodeTransition(202,to);return true;
                case 101:if(to!=102)return false;return NativeProgressVia(from,State.nativeLastChoice==0?501:State.nativeLastChoice==1?502:503,to);
                case 104:return NativeProgressReadVia(to,107,105);
                case 105:return to==104||to==204;
                case 108:return to==322;
                case 126:return NativeProgressReadVia(to,129,127);
                case 127:return to==126;
                case 136:return NativeProgressFlag(to,137,734);
                case 149:return NativeProgressReadVia(to,341,152);
                case 152:return to==149;
                case 166:if(to!=342)return false;return NativeProgressVia(from,State.nativeLastChoice==0?504:505,to);
                case 169:return NativeProgressReadVia(to,323,168);
                case 172:if(to!=11)return false;return NativeProgressVia(from,506,to);
                case 181:
                    if(to!=184)return false;MarkNativeSpecialNode(520);NativeNodeTransition(from,520);
                    if((short)(int)Get("F054")!=0){AddNativeFlag(State.globalSecondaryFlags,962);NativeNodeTransition(520,to);}return true;
                case 184:if(to!=314)return false;NativeNodeTransition(520,to);return true;
                case 202:return to==98;
                case 204:return NativeProgressReadVia(to,207,205);
                case 205:return to==105;
                case 213:return NativeProgressFlag(to,215,837);
                case 221:if(to!=222)return false;return NativeProgressVia(from,State.nativeLastChoice==0?509:State.nativeLastChoice==1?510:511,to);
                case 234:if(to!=235&&to!=236)return false;return NativeProgressVia(from,512,to);
                case 250:return to==257;
                case 251:if(to!=252&&to!=253&&to!=254&&to!=325&&to!=326)return false;return NativeProgressVia(from,513,to);
                case 256:return NativeProgressReadVia(to,259,258);
                case 258:return to==256;
                case 261:return NativeProgressFlag(to,262,1164);
                case 269:
                    if(to!=270&&to!=483)return false;if(to==270)AddNativeFlag(State.globalSecondaryFlags,905);return NativeProgressVia(from,514,to);
                case 270:case 483:case 905:return to==523;
                case 274:
                    if(to!=275&&to!=276)return false;NativeProgressVia(from,516,to);if(to==275)AddNativeFlag(State.globalSecondaryFlags,1163);return true;
                case 275:case 276:return to==521;
                case 277:case 278:
                    if(to!=279&&to!=280)return false;NativeProgressVia(from,518,to);if(to==279)AddNativeFlag(State.globalSecondaryFlags,1161);return true;
                case 279:case 280:return to==1196;
                case 312:if(to==493)AddNativeFlag(State.globalSecondaryFlags,1190);return false;
                case 322:return NativeProgressReadVia(to,112,108);
                case 324:return to==329&&State.readNodeFlags.Contains(272);
                case 329:
                    if(to!=274)return false;
                    if(State.readNodeFlags.Contains(271)){NativeNodeTransition(271,to);return true;}
                    if(State.readNodeFlags.Contains(272)){NativeNodeTransition(272,to);return true;}return false;
                case 331:
                    if(to!=330)return false;AddNativeFlag(State.globalEnteredNodeFlags,522);AddNativeFlag(State.globalCompletedNodeFlags,522);AddNativeFlag(State.globalSecondaryFlags,1158);return false;
                case 355:return NativeProgressFlag(to,20,799);
                case 369:if(to!=29)return false;return NativeProgressVia(from,State.nativeLastChoice==0?498:State.nativeLastChoice==1?499:500,to);
                case 371:return to==24;
                case 410:if(to!=220)return false;return NativeProgressVia(from,State.nativeLastChoice==0?507:508,to);
                case 439:return NativeProgressFlag(to,327,980);
                case 446:case 447:return to==517;
                case 463:
                    if(to!=300)return false;MarkNativeSpecialNode(525);MarkNativeSpecialNode(526);NativeNodeTransition(from,525);NativeNodeTransition(525,526);NativeNodeTransition(526,to);return true;
                case 478:
                    if(to==331){AddNativeFlag(State.globalSecondaryFlags,1157);return false;}if(to!=330)return false;return NativeProgressVia(from,522,to);
                case 480:
                    if(to!=309)return false;MarkNativeSpecialNode(524);MarkNativeSpecialNode(527);NativeNodeTransition(from,524);NativeNodeTransition(524,527);NativeNodeTransition(527,to);return true;
                case 486:
                    if(to!=1)return false;MarkNativeSpecialNode(529);NativeNodeTransition(486,529);NativeNodeTransition(529,1);return true;
                case 517:
                    if(to!=277&&to!=278)return false;MarkNativeSpecialNode(517);NativeNodeTransition(State.readNodeFlags.Contains(446)?446:447,517);NativeNodeTransition(517,to);return true;
                case 518:return to==279||to==280;
                case 521:
                    if(to!=446&&to!=447)return false;MarkNativeSpecialNode(521);
                    int source=State.readNodeFlags.Contains(275)?275:276;NativeNodeTransition(source,521);
                    if(to==446&&source==275)AddNativeFlag(State.globalSecondaryFlags,1162);NativeNodeTransition(521,to);return true;
                case 523:
                    if(to!=271&&to!=515)return false;MarkNativeSpecialNode(523);if(to==515)MarkNativeSpecialNode(515);
                    int endingSource=State.readNodeFlags.Contains(270)?270:483;NativeNodeTransition(endingSource,523);
                    if(to==515&&endingSource==270)AddNativeFlag(State.globalSecondaryFlags,1166);NativeNodeTransition(523,to);return true;
                case 1196:if(to!=281)return false;NativeNodeTransition(State.readNodeFlags.Contains(279)?279:280,to);return true;
                default:
                    if(to!=486)return false;MarkNativeSpecialNode(528);MarkNativeSpecialNode(485);NativeNodeTransition(485,528);NativeNodeTransition(528,486);return true;
            }
        }
        void AdvanceNativeProgress(int sourceScene,int targetScene)
        {
            if(chapter.progress==null)return;
            int from=NativeSceneNode(chapter.progress.sceneNodes,sourceScene),to=NativeSceneNode(chapter.progress.jumpNodes,targetScene);
            bool special=NativeSpecialJump(from,to);if(!special&&to>0&&(uint)(from-1)<530)NativeNodeTransition(from,to);
        }
    }
}
