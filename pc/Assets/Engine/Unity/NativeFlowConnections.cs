using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Unity
{
    // Original primary connector decisions 0x14824, 0x14d10..0x15218 and 0x16078.
    public sealed class NativeFlowConnections
    {
        readonly int[][][] rows;readonly HashSet<int> completed,secondary,entered,read,readSecondary;readonly bool galleryMode;
        public NativeFlowConnections(int[][][] rows,IEnumerable<int> completed,IEnumerable<int> secondary,IEnumerable<int> entered,IEnumerable<int> read=null,IEnumerable<int> readSecondary=null,bool galleryMode=false)
        {this.galleryMode=galleryMode;this.rows=rows.Select(r=>r.Select(v=>(int[])v.Clone()).ToArray()).ToArray();this.completed=new HashSet<int>(completed);this.secondary=new HashSet<int>(secondary);this.entered=new HashSet<int>(entered);this.read=new HashSet<int>(read??Array.Empty<int>());this.readSecondary=new HashSet<int>(readSecondary??Array.Empty<int>());}
        int[] Node(int row,int column)=>row>=0&&row<rows.Length&&column>=0&&column<rows[row].Length?rows[row][column]:null;
        bool NeighborReady(int row,int column)
        {var v=Node(row,column);return v!=null&&(v[15]<0||v[0]>0&&completed.Contains(v[0])||v[2]>0&&secondary.Contains(v[2]));}
        bool PriorCompleted(int row,int column)
        {var v=Node(row-1,column);return v!=null&&v[0]!=0&&completed.Contains(Math.Abs(v[0]));}
        bool CurrentReady(int row,int column)
        {
            var v=Node(row,column);if(v==null||v[0]==0)return false;
            if(completed.Contains(Math.Abs(v[0])))return true;
            if(v[0]<0)return row==rows.Length-1;
            return v[2]>0&&secondary.Contains(v[2]);
        }
        public int Shape(int row,int column)
        {
            var v=Node(row,column);if(v==null)return -1;
            if(v[15]>=0&&!(v[2]>0&&secondary.Contains(v[2])))return -1;
            int shape=v[1];bool left=NeighborReady(row,column-1),right=NeighborReady(row,column+1),prior=PriorCompleted(row,column),current=CurrentReady(row,column);
            switch(shape)
            {
                case 3:
                    if(v[0]<0){var p=Node(row-1,column);if(p==null||p[15]>=0||p[0]==0||!(p[0]<0?entered.Contains(-p[0]):completed.Contains(p[0])))return -1;}
                    return 3;
                case 5:return prior?(right?(current?5:2):(current?3:5)):4;
                case 8:return prior?(left?(right?8:6):(right?2:8)):7;
                case 10:return prior?(left?(current?10:6):(current?3:10)):9;
                case 11:return !current?7:left?(right?11:9):(right?4:11);
                default:return shape<0?-1:shape;
            }
        }
        bool ReadNeighborReady(int row,int column)
        {var v=Node(row,column);return v!=null&&((v[15]&0x40000000)!=0||v[0]>0&&read.Contains(v[0])||v[2]>0&&readSecondary.Contains(v[2]));}
        public bool ReadEligible(int row,int column)
        {var v=Node(row,column);return !galleryMode&&v!=null&&((v[15]&0x40000000)!=0||v[2]>0&&readSecondary.Contains(v[2]));}
        // Original 0x149b4 returns success even when a predecessor/suppression rule emits no art.
        // Its caller must still propagate bit30 to later nodes in that case.
        public int ReadShape(int row,int column)
        {
            var v=Node(row,column);if(!ReadEligible(row,column)||(v[15]&0x20000000)!=0)return -1;
            int shape=v[1];bool left=ReadNeighborReady(row,column-1),right=ReadNeighborReady(row,column+1);
            var p=Node(row-1,column);bool prior=p!=null&&p[0]!=0&&read.Contains(Math.Abs(p[0]));bool current=v[0]!=0&&read.Contains(Math.Abs(v[0]));
            switch(shape)
            {
                case 3:if(v[0]<0&&(p==null||(p[15]&0x40000000)==0||p[0]==0||!read.Contains(Math.Abs(p[0]))))return -1;return 3;
                case 5:return prior?(right?(current?5:2):(current?3:5)):4;
                case 8:return prior?(left?(right?8:6):(right?2:8)):7;
                case 10:return prior?(left?(current?10:6):(current?3:10)):9;
                case 11:return !current?7:left?(right?11:9):(right?4:11);
                default:return shape<0?-1:shape;
            }
        }
        public void MarkRead(int row,int column){var v=Node(row,column);if(v!=null)v[15]|=0x40000000;}
        // Original 0x13fd4 in normal gallery mode. Runtime reads do not unlock the global tile.
        public int Tile(int row,int column)
        {
            var v=Node(row,column);if(v==null||v[0]==0)return 0;
            bool done=v[0]>0&&completed.Contains(v[0]),transition=v[2]>0&&secondary.Contains(v[2]);
            if(v[0]<0&&(completed.Contains(-v[0])||entered.Contains(-v[0])||!galleryMode&&read.Contains(-v[0])||v[1]==3))return 0;
            if(!done&&!transition)return 0;
            if(!galleryMode&&v[0]>0&&read.Contains(v[0]))MarkRead(row,column);
            return done&&v[5]>=0?520:519;
        }
        public bool ReadTail(int row,int column,int shape)
        {var v=Node(row,column);return v!=null&&v[0]<0&&(entered.Contains(-v[0])||read.Contains(-v[0]))&&shape>=0&&shape<=11&&((1<<shape)&0xe30)!=0;}
        public void MarkDrawn(int row,int column){var v=Node(row,column);if(v!=null)v[15]|=unchecked((int)0x80000000);}
        public bool Tail(int row,int column,int shape)
        {var v=Node(row,column);return v!=null&&v[0]<0&&entered.Contains(-v[0])&&shape>=0&&shape<=11&&((1<<shape)&0xe30)!=0;}
    }
}
