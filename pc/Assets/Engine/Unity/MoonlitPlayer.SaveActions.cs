using System.IO;
using System;
using Moonlit.Core;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void RequestSlotLoad(string path)
        {
            // 0x50fc0 requests dialog index 0 before loading an occupied slot;
            // original 0x9a860 maps it to SYSMES 179 (load).
            if(File.Exists(path))ConfirmNativeAction(179,()=>LoadFrom(path));
            else Toast("空のスロットです");
        }
        void RequestSlotSave(string path)
        {
            if(machine==null||busy){Toast("保存できません");return;}
            // 0x50fc0: an occupied manual slot requests dialog index 2;
            // original 0x9a860 maps index 2 to SYSMES 180 (overwrite).
            if(File.Exists(path))ConfirmNativeAction(180,()=>CommitSlotSave(path));
            else CommitSlotSave(path);
        }
        void CommitSlotSave(string path)
        {
            if(machine==null||busy){Toast("保存できません");return;}
            SaveTo(path);OpenNativeSaveBrowser(false,true);int selected=Array.FindIndex(saveOrder,s=>string.Equals(SlotPath(s+1),path,System.StringComparison.OrdinalIgnoreCase));if(selected>=0){saveSelection=selected;saveTop=NativeSaveBrowser.ClampTop(selected>0&&saveOrder.Length>=5?selected:0,saveOrder.Length);RebuildSaveRows();}
        }
    }
}
