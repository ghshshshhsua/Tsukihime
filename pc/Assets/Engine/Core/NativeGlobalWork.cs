using System;
using System.Collections.Generic;
using System.Globalization;
namespace Moonlit.Core
{
    // Original 571b0 owns 2000 G shorts. 4ec60/4ea30 persist only the
    // first 500 at system-save +0x6c; 57200 and rollback reset F, never G.
    public static class NativeGlobalWork
    {
        public const int PersistentWords=500,SessionWords=2000;
        public static int Word(double value)=>unchecked((short)(int)value);
        public static int[] Persistent(int[] session)
        {
            var result=new int[PersistentWords];
            if(session!=null)for(int i=0;i<Math.Min(result.Length,session.Length);i++)result[i]=Word(session[i]);
            return result;
        }
        public static int[] Session(int[] persistent)
        {
            var result=new int[SessionWords];
            if(persistent!=null)for(int i=0;i<Math.Min(PersistentWords,persistent.Length);i++)result[i]=Word(persistent[i]);
            return result;
        }
        public static bool MergeFlags(List<int> destination,IEnumerable<int> source)
        {
            bool changed=false;if(source!=null)foreach(int flag in source)if(!destination.Contains(flag)){destination.Add(flag);changed=true;}return changed;
        }
    }
    public sealed partial class StoryMachine
    {
        public long NativeGlobalWorkRevision {get;private set;}
        void ObserveNativeGlobalWorkWrite(string name,double value)
        {
            if(name!=null&&name.Length>0&&name[0]=='G'&&NativeGlobalWorkIndex(name,out _)&&Get(name)!=NativeGlobalWork.Word(value))NativeGlobalWorkRevision++;
        }
        static bool NativeGlobalWorkIndex(string name,out int index)
        {
            name=NativeWorkVariable(name);index=-1;
            if(string.IsNullOrEmpty(name)||name[0]!='G'||name.Length<2)return false;
            for(int i=1;i<name.Length;i++)if(name[i]<'0'||name[i]>'9')return false;
            return int.TryParse(name.Substring(1),NumberStyles.None,CultureInfo.InvariantCulture,out index)&&(uint)index<NativeGlobalWork.SessionWords;
        }
        // Only written entries are visited. An explicit zero is a write, not an
        // absent value; bitwise OR would incorrectly resurrect cleared locks.
        public bool CaptureNativeGlobalWork(int[] target)
        {
            if(target==null||target.Length!=NativeGlobalWork.SessionWords)throw new ArgumentException("Expected 2000 native G words",nameof(target));
            bool changed=false;
            foreach(var v in State.variables)if(NativeGlobalWorkIndex(v.name,out int index))
            {
                int value=NativeGlobalWork.Word(Get("G"+index.ToString("D3",CultureInfo.InvariantCulture)));
                if(target[index]!=value){target[index]=value;changed=true;}
            }
            return changed;
        }
        public int[] ExportNativeGlobalWork(){var result=new int[NativeGlobalWork.SessionWords];CaptureNativeGlobalWork(result);return result;}
        public void ImportNativeGlobalWork(int[] source)
        {
            if(source==null||source.Length!=NativeGlobalWork.SessionWords)throw new ArgumentException("Expected 2000 native G words",nameof(source));
            State.variables.RemoveAll(v=>NativeGlobalWorkIndex(v.name,out _));Reindex();
            for(int i=0;i<source.Length;i++){int value=NativeGlobalWork.Word(source[i]);if(value!=0)Set("G"+i.ToString("D3",CultureInfo.InvariantCulture),value);}
        }
        public void ImportNativeGlobalNodeProgress(IEnumerable<int> entered,IEnumerable<int> completed,IEnumerable<int> secondary)
        {
            NativeGlobalWork.MergeFlags(State.globalEnteredNodeFlags,entered);
            NativeGlobalWork.MergeFlags(State.globalCompletedNodeFlags,completed);
            NativeGlobalWork.MergeFlags(State.globalSecondaryFlags,secondary);
        }
    }
}
