using System;
using System.Globalization;
namespace Moonlit.Core
{
    internal sealed class Expression
    {
        private readonly string text; private readonly Func<string,double> variable; private int pos;
        private Expression(string text,Func<string,double> variable) { this.text=text; this.variable=variable; }
        public static double Evaluate(string text,Func<string,double> variable) { if(string.IsNullOrWhiteSpace(text)) return 0; var e=new Expression(text,variable); var value=e.Sum(); e.Space(); if(e.pos!=text.Length) throw new FormatException("Invalid numeric expression: "+text); return value; }
        private void Space() { while(pos<text.Length && char.IsWhiteSpace(text[pos])) pos++; }
        private bool Take(char c) { Space(); if(pos>=text.Length || text[pos]!=c) return false; pos++; return true; }
        private double Sum() { var value=Product(); while(true) { if(Take('+')) value+=Product(); else if(Take('-')) value-=Product(); else return value; } }
        private double Product() { var value=Atom(); while(true) { if(Take('*')) value*=Atom(); else if(Take('/')) { var d=Atom(); if(d==0) throw new DivideByZeroException(); value/=d; } else if(Take('%')) value%=Atom(); else return value; } }
        private double Atom()
        {
            Space(); if(Take('-')) return -Atom(); if(Take('+')) return Atom();
            if(Take('(')) { var v=Sum(); if(!Take(')')) throw new FormatException("Unclosed expression"); return v; }
            int start=pos;
            if(pos+1<text.Length && text[pos]=='0' && (text[pos+1]=='x'||text[pos+1]=='X')) { pos+=2; start=pos; while(pos<text.Length && Uri.IsHexDigit(text[pos])) pos++; return long.Parse(text.Substring(start,pos-start),NumberStyles.HexNumber,CultureInfo.InvariantCulture); }
            if(pos<text.Length && (char.IsLetter(text[pos]) || text[pos]=='_')) { while(pos<text.Length && (char.IsLetterOrDigit(text[pos]) || text[pos]=='_')) pos++; return variable(text.Substring(start,pos-start)); }
            while(pos<text.Length && (char.IsDigit(text[pos]) || text[pos]=='.')) pos++;
            if(start==pos) throw new FormatException("Expected a number: "+text);
            return double.Parse(text.Substring(start,pos-start),CultureInfo.InvariantCulture);
        }
    }
}
