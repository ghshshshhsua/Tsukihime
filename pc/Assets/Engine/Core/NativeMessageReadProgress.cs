using System;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeMessageReadCursor
 {
  // PC save compatibility: old resource-id-only saves have no trustworthy
  // source cursor. An absent/invalid cursor must never promote a guessed id.
  public bool valid;public int group,part;public string sourceFingerprint;
  public NativeMessageReadCursor Copy()=>new NativeMessageReadCursor{valid=valid,group=group,part=part,sourceFingerprint=sourceFingerprint};
 }
 [Serializable] public sealed class NativeMessageReadProgress
 {
  public const int GroupCount=4020,CurrentFormat=1;
  public int format;public string sourceFingerprint;public byte[] maxPart;
  public static NativeMessageReadProgress Empty(string fingerprint)=>new NativeMessageReadProgress{format=CurrentFormat,sourceFingerprint=fingerprint,maxPart=new byte[GroupCount]};
  public static NativeMessageReadProgress ValidateOrEmpty(NativeMessageReadProgress stored,string fingerprint)
  {
   // Deliberately no migration from gallery resource ids. A reused resource id
   // cannot establish that the original Z source group/part has been read.
   return stored!=null&&stored.format==CurrentFormat&&stored.sourceFingerprint==fingerprint&&stored.maxPart!=null&&stored.maxPart.Length==GroupCount?stored:Empty(fingerprint);
  }
  public bool IsRead(int group,int part)=>maxPart!=null&&maxPart.Length==GroupCount&&(uint)group<GroupCount&&(uint)part<256&&maxPart[group]!=0&&part<=maxPart[group];
  static int Hex(char c)=>c>='0'&&c<='9'?c-'0':c>='a'&&c<='f'?c-'a'+10:-1;
  public static bool TrySource(string source,out int group,out int part)
  {
   group=part=0;if(source==null||source.Length!=7||source[0]!='Z'||(source[1]!='M'&&source[1]!='Y'&&source[1]!='Z'))return false;
   for(int i=2;i<7;i++){int value=Hex(source[i]);if(value<0){group=part=0;return false;}if(i<5)group=group*16+value;else part=part*16+value;}
   return true;
  }
  // Called at native Z dispatch, before scan/read gating and before message
  // construction. It must also run for actually executed ZZ/ZY label commands.
  // Text reveal completion, save and load do not call this method.
  public bool EnterZ(string source,NativeMessageReadCursor cursor,out bool changed,out bool wasRead)
  {
   changed=wasRead=false;if(cursor==null||maxPart==null||maxPart.Length!=GroupCount||!TrySource(source,out int group,out int part))return false;
   if(cursor.valid&&cursor.sourceFingerprint==sourceFingerprint&&(uint)cursor.group<GroupCount&&(uint)cursor.part<256&&maxPart[cursor.group]<cursor.part){maxPart[cursor.group]=(byte)cursor.part;changed=true;}
   cursor.valid=true;cursor.sourceFingerprint=sourceFingerprint;cursor.group=group;cursor.part=part;wasRead=IsRead(group,part);return true;
  }
  public bool Merge(NativeMessageReadProgress other)
  {
   if(other==null||other.format!=CurrentFormat||format!=CurrentFormat||other.sourceFingerprint!=sourceFingerprint||other.maxPart==null||other.maxPart.Length!=GroupCount||maxPart==null||maxPart.Length!=GroupCount)return false;
   bool changed=false;for(int i=0;i<GroupCount;i++)if(maxPart[i]<other.maxPart[i]){maxPart[i]=other.maxPart[i];changed=true;}return changed;
  }
 }
}
