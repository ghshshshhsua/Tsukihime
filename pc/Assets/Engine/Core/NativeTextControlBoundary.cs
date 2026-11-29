using System.Text;
namespace Moonlit.Core
{
 // Original bdc2c reads the letter after @. Only a/c read one additional
 // UTF-8 codepoint; r/g/h/b/k/x and the other known letters have no argument.
 // Unknown letters follow the literal-copy branch and remain unqualified.
 public static class NativeTextControlBoundary
 {
  public static bool TryRead(string text,int start,int limit,out char code,out int end,out bool known)
  {
   code='\0';end=start;known=false;
   if(text==null||start<0||limit>text.Length||start+1>=limit||text[start]!='@')return false;
   code=text[start+1];if(!(code>='a'&&code<='z'||code>='A'&&code<='Z'))return false;
   end=start+2;known="abceghikoprtxz".IndexOf(code)>=0;
   // PageText LF separates native message objects; a control cannot consume
   // the first character of the next object through that separator.
   if(known&&(code=='a'||code=='c')&&end<limit&&text[end]!='\n')
   {
    int length=char.IsHighSurrogate(text[end])&&end+1<limit&&char.IsLowSurrogate(text[end+1])?2:1;
    end+=length;
   }
   return true;
  }
  public static string RemoveKnown(string text)
  {
   text=text??"";var result=new StringBuilder();
   for(int i=0;i<text.Length;)
   {
    if(TryRead(text,i,text.Length,out _,out int end,out bool known)&&known){i=end;continue;}
    result.Append(text[i++]);
   }
   return result.ToString();
  }
 }
}
