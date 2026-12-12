using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Akis {
// A calculation that is written right but cannot be done (division by zero, square root of a negative number).
class MathError:FormatException{public MathError(string message):base(message){}}
class Arithmetic {
    readonly Dictionary<string,double> variables;
    readonly Dictionary<string,string> strings;
    readonly string text;
    int pos,depth,fnDepth;
    internal static Random Dice=new Random();
    Arithmetic(string text,Dictionary<string,double> variables,Dictionary<string,string> strings){this.text=text;this.variables=variables;this.strings=strings;}
    public static double Value(string text,Dictionary<string,double> variables){return Value(text,variables,null);}
    public static double Value(string text,Dictionary<string,double> variables,Dictionary<string,string> strings){
        Nest();try{
        var reader=new Arithmetic(text,variables,strings);var value=reader.Sum();reader.Space();
        if(reader.pos!=text.Length)throw new FormatException("İfade okunamadı: "+text.Substring(reader.pos));
        return value;
        }finally{nesting--;}
    }
    // Each reader has its own depth, so len(ToString(len(...))) and ToString(ToString(...)) count here too: an error, not a stack overflow.
    [ThreadStatic] internal static int nesting;
    internal static void Nest(){if(++nesting>32){nesting--;throw new FormatException("İfade çok derin.");}
    }
    void Space(){while(pos<text.Length && char.IsWhiteSpace(text[pos]))pos++;}
    bool Take(char c){Space();if(pos>=text.Length || text[pos]!=c)return false;pos++;return true;}
    // Flowgorithm keeps 15 significant digits of every number it makes (a literal, a result, a function value) and compares
    // them exactly: 0.1 + 0.2 - 0.3 is 0 and 1 / 3 * 3 == 1 is false there, and so here (tried in Flowgorithm 4.5).
    internal static double R(double v){if(v==0||double.IsInfinity(v)||double.IsNaN(v))return v;return double.Parse(v.ToString("G15",CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture);} // inside an expression too, as Flowgorithm stops // ∞ and tanımsız are values, as in JavaScript
    double Sum(){double value=Product();while(true){if(Take('+'))value=R(value+Product());else if(Take('-'))value=R(value-Product());else return value;}}
    double Product(){double value=Power();while(true){
        if(Take('*'))value=R(value*Power());
        else if(Take('/')){double d=Power();value=R(value/d);} // as JavaScript: 5 / 0 is ∞, 0 / 0 is tanımsız
        else if(Take('%')){double d=Power();value=R(value%d);} // 5 % 0 is tanımsız
        else return value;}}
    // Flowgorithm writes powers as a ^ b.
    // 2^2^2... nests: an expression has no length limit, so the depth is what stops it
    double Power(){double value=Atom();if(Take('^')){if(++depth>48)throw new FormatException("İfade çok derin.");double e=Power();depth--;double r=Math.Pow((double)value,(double)e);value=R(r);}return value;} // 10 ^ 400 is ∞
    public static string ElementKey(string name,double at){
        at=Math.Truncate(at); // a[2.5] is a[2], as in Flowgorithm
        if(at<0)throw new FormatException(name+"[ ] için sıfır veya pozitif tam sayı konumu gerekir.");
        return name+"["+Engine.Number(at)+"]";
    }
    static double ElementValue(string name,double at,Dictionary<string,double> variables){
        double v;if(!variables.TryGetValue(ElementKey(name,at),out v))throw new FormatException(name+"["+Engine.Number(at)+"]: dizide böyle bir konum yok ya da değer verilmemiş.");return v;
    }
    // Through decimal, which keeps the 15 digits the value is shown with: round(1,005; 2) is 1,01 as written (and in Flowgorithm),
    // not the 1 that the binary 1,00499999999999989... gives. A value too large for decimal has no such digits anyway.
    // round(x, d) and ToFixed(x, d): d is cut to a whole number from -15 to 20; round(15, -1) is 20, as in Excel and Python
    internal static double Round(double v,int digits){return RoundTo(v,digits);}
    internal static int Places(double d){if(double.IsNaN(d))return 0;d=Math.Truncate(d);return (int)Math.Max(-15,Math.Min(20,d));}
    static double RoundTo(double v,int digits){
        if(double.IsInfinity(v))return v;
        if(digits<0){double f=Math.Pow(10,-digits);return R(Math.Round(v/f,MidpointRounding.AwayFromZero)*f);}
        try{return (double)Math.Round((decimal)v,digits,MidpointRounding.AwayFromZero);}catch(OverflowException){return v;}
    }
    static double Fn(string name,double v){
        double d=(double)v;
        switch(name.ToLowerInvariant()){
            case "sqrt":case "karekok":return (double)Math.Sqrt(d);
            case "abs":return Math.Abs(v);
            case "tekmi":return NumberCompare(Math.Abs(R(v%2)),1)==0?1:0; // ciftmi(a) == ciftmi(b): as the decision reads them
            case "ciftmi":return NumberCompare(R(v%2),0)==0?1:0;
            case "int":case "toint":case "tointeger":return Math.Truncate(v);
            case "floor":return Math.Floor(v);
            case "ceiling":case "ceil":return Math.Ceiling(v);
            case "round":return RoundTo(v,0);
            case "sign":case "sgn":return v>0?1:(v<0?-1:0);
            case "arcsin":case "asin":return Math.Asin(d);
            case "arccos":case "acos":return Math.Acos(d);
            case "arctan":case "atan":return Math.Atan(d);
            case "toreal":case "tofixed":return v;
            case "sin":return (double)Math.Sin(d);
            case "cos":return (double)Math.Cos(d);
            case "tan":return (double)Math.Tan(d);
            case "log":case "ln":return (double)Math.Log(d);
            case "log10":return Math.Log10(d);
            case "exp":return Math.Pow(2.71828182845905,d); // e with Flowgorithm's 15 digits: it has no Exp, so the file writes e ^ x
            case "random":if(!(v>=1))return 0;return Dice.Next((int)Math.Min(v,int.MaxValue));
            default:throw new FormatException("Tanımsız fonksiyon: "+name+"()");
        }
    }
    static bool IsConversion(string name){string n=name.ToLowerInvariant();return n=="tointeger"||n=="toint"||n=="toreal";}
    // With a text argument ToInteger/ToReal read the number written in it (Flowgorithm); a number argument goes the usual way.
    bool TextArgument(string fn,out double value){
        value=0;int save=pos;fn=fn.ToLowerInvariant();
        int a=pos,level=1;char qq='\0';while(pos<text.Length){char ch=text[pos];if((ch=='"'||ch=='\'')&&(qq=='\0'||qq==ch))qq=qq=='\0'?ch:'\0';else if(qq=='\0'){if(ch=='(')level++;else if(ch==')'&&--level==0)break;}pos++;}
        string arg=text.Substring(a,Math.Max(0,pos-a)).Trim(),t=null;
        if(Engine.IsQuoted(arg))t=arg.Substring(1,arg.Length-2);
        else if(Engine.IsTextCall(arg))t=Engine.Piece(arg,variables,strings);
        else if(strings!=null && Engine.TextOf(arg,variables,strings,out t)){} // ToInteger(ToString(a) + ToString(b))
        else if(strings!=null && !strings.TryGetValue(arg,out t) && arg.IndexOf('[')>0 && !Engine.TextElement(arg,variables,strings,out t))t=null;
        if(t==null){pos=save;return false;}
        if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");
        if(!Engine.ReadNumber(t,out value))throw new FormatException("\""+t+"\" bir sayıya çevrilemedi.");
        value=R(value);
        if(fn!="toreal")value=Math.Truncate(value); // ToInteger("3.5") is 3, as in Flowgorithm
        return true;
    }
    double Atom(){
        if(++depth>48)throw new FormatException("İfade çok derin.");Space();double value;
        if(Take('-'))value=-Atom();
        else if(Take('+'))value=Atom();
        else if(Take('(')){value=Sum();if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");}
        else{
            int start=pos;
            if(pos<text.Length && (char.IsLetter(text[pos])||text[pos]=='_')){
                while(pos<text.Length && (char.IsLetterOrDigit(text[pos])||text[pos]=='_'))pos++;
                string name=text.Substring(start,pos-start);
                Space();
                if(pos<text.Length && text[pos]=='('){
                    pos++;
                    if(String.Equals(name,"len",StringComparison.OrdinalIgnoreCase)||String.Equals(name,"length",StringComparison.OrdinalIgnoreCase)||String.Equals(name,"tocode",StringComparison.OrdinalIgnoreCase)){
                        bool code=String.Equals(name,"tocode",StringComparison.OrdinalIgnoreCase);
                        Space();int a=pos;int level=1;char qq='\0';while(pos<text.Length){char ch=text[pos];if((ch=='"'||ch=='\'')&&(qq=='\0'||qq==ch))qq=qq=='\0'?ch:'\0';else if(qq=='\0'){if(ch=='(')level++;else if(ch==')'&&--level==0)break;}pos++;}
                        string arg=text.Substring(a,pos-a).Trim();string t;
                        if(Engine.IsQuoted(arg))t=arg.Substring(1,arg.Length-2);
                        else if(Engine.IsTextCall(arg))t=Engine.Piece(arg,variables,strings);
                        else if(strings==null||!(strings.TryGetValue(arg,out t)||Engine.TextElement(arg,variables,strings,out t)||Engine.TextOf(arg,variables,strings,out t)))throw new FormatException((code?"toCode()":"len()")+" için metin gerekir: "+arg);
                        if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");
                        if(code){if(t.Length==0)throw new FormatException("toCode() için boş metin olmaz.");value=t[0];}else value=t.Length;
                    }else if(String.Equals(name,"pi",StringComparison.OrdinalIgnoreCase)){if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");value=R(Math.PI);}
                    else if(String.Equals(name,"size",StringComparison.OrdinalIgnoreCase)){ // Flowgorithm Size(a): number of elements
                        Space();int a=pos;while(pos<text.Length && (char.IsLetterOrDigit(text[pos])||text[pos]=='_'))pos++;
                        string array=text.Substring(a,pos-a);if(!Take(')'))throw new FormatException("Size() bir dizi adı alır. Örnek: Size(liste)");
                        value=Engine.ArraySize(array,variables,strings);
                    }
                    else if(IsConversion(name) && TextArgument(name,out value)){} // ToInteger("42"), ToReal(metin)
                    else{fnDepth++;double arg=Sum(),second=0;bool two=Take(',');if(two)second=Sum();fnDepth--;if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");
                        if(two){if(!String.Equals(name,"tofixed",StringComparison.OrdinalIgnoreCase)&&!String.Equals(name,"round",StringComparison.OrdinalIgnoreCase))throw new FormatException(name+"() tek değer alır.");
                            value=RoundTo(arg,Places(second));}
                        else value=R(Fn(name,arg));} // 5 / exp(1000): R stops an infinite result
                }
                else if(pos<text.Length && text[pos]=='['){
                    pos++;fnDepth++;double at=Sum();fnDepth--;if(!Take(']'))throw new FormatException("Kapanış köşeli parantezi eksik.");
                    value=ElementValue(name,at,variables);
                }
                else if(variables.TryGetValue(name,out value)){}
                else if(String.Equals(name,"true",StringComparison.OrdinalIgnoreCase)||IsWord(name,"doğru"))value=1;
                else if(String.Equals(name,"false",StringComparison.OrdinalIgnoreCase)||IsWord(name,"yanlış"))value=0;
                else if(String.Equals(name,"pi",StringComparison.OrdinalIgnoreCase))value=R(Math.PI);
                else if(strings!=null && strings.ContainsKey(name))throw new FormatException(name+" bir metin değişkeni; sayı gereken yerde kullanılamaz.");
                else throw new FormatException("Tanımsız değişken: "+name);
            }else{
                // a comma is a double mark (3,5) except between function arguments (ToFixed(x, 2))
                while(pos<text.Length && (char.IsDigit(text[pos])||text[pos]=='.'||(text[pos]==',' && fnDepth==0 && pos+1<text.Length && char.IsDigit(text[pos+1]))))pos++;
                if(!double.TryParse(text.Substring(start,pos-start).Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value))throw new FormatException("Sayı veya değişken bekleniyor.");
                value=R(value); // 1.0000000000000001 is 1, as Flowgorithm reads it
            }
        }
        depth--;return value;
    }
    internal static int FindOperator(string text,string token){
        int depth=0;char quote='\0';
        for(int i=0;i<text.Length;i++){char c=text[i];if((c=='"'||c=='\'') && (quote=='\0'||quote==c)){quote=quote=='\0'?c:'\0';continue;}
            if(quote!='\0')continue;if(c=='(')depth++;if(c==')')depth--;
            if(depth==0 && String.CompareOrdinal(text,i,token,0,token.Length)==0 && text.Length-i>=token.Length)return i;}
        return -1;
    }
    internal static string Unwrap(string text){
        if(text.Length<2||text[0]!='('||text[text.Length-1]!=')')return text;
        int depth=0;char quote='\0';for(int i=0;i<text.Length;i++){char c=text[i];if((c=='"'||c=='\'') && (quote=='\0'||quote==c)){quote=quote=='\0'?c:'\0';continue;}if(quote!='\0')continue;if(c=='(')depth++;if(c==')' && --depth==0)return i==text.Length-1?text.Substring(1,i-1):text;}return text;
    }
    static readonly Regex ParityCall=new Regex(@"^(?<name>tekmi|ciftmi)\((?<value>.*)\)$",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex OldParity=new Regex(@"^(?<value>[\p{L}_][\p{L}\p{Nd}_]*|[-+]?\d+(?:[.,]\d+)?)\s*%\s*2\s*(?<op>==|=|!=|<>)\s*(?<remainder>[01])$");
    public static string UpdatedParity(string rule){
        var match=OldParity.Match(rule.Trim());
        // only "x % 2 == 0" is exactly ciftmi(x) for every number. "-3 % 2" is -1 and "1,5 % 2" is 1,5,
        // so "% 2 == 1" and "% 2 != 0" are not tekmi() and must be evaluated as written (as in Flowgorithm).
        if(!match.Success || match.Groups["remainder"].Value!="0")return rule;
        var op=match.Groups["op"].Value;
        if(op!="=="&&op!="=")return rule;
        return "ciftmi("+match.Groups["value"].Value+")";
    }
    public static bool Compare(string condition,Dictionary<string,double> variables,Dictionary<string,string> strings=null){
        return Condition(condition,variables,strings,0);
    }
    static bool TryText(string operand,Dictionary<string,double> vars,Dictionary<string,string> strings,out string text){
        for(string inner=Unwrap(operand);inner!=operand;inner=Unwrap(operand))operand=inner.Trim(); // s == ("a")
        if(Engine.IsTextCall(operand)){text=Engine.Piece(operand,vars,strings);return true;}
        if(operand.IndexOf('[')>0 && Engine.TextElement(operand,vars,strings,out text))return true;
        if(Engine.IsQuoted(operand)){text=operand.Substring(1,operand.Length-2);return true;}
        if(strings!=null && (operand.IndexOf('+')>=0||operand.IndexOf('&')>=0) && Engine.TextOf(operand,vars,strings,out text))return true; // a + "d" == "abcd"
        text=null;return strings!=null && strings.TryGetValue(operand,out text);
    }
    static readonly Regex Logical=new Regex(@"==|!=|<>|>=|<=|>|<|=|&&|\|\||^\s*!|^\s*(true|false|doğru|yanlış)\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool IsLogical(string part){return Logical.IsMatch(part);}
    static string Bare(string part){part=part.Trim();for(string u=Unwrap(part);u!=part;u=Unwrap(part))part=u.Trim();return part;}
    // a condition at its own level, as Condition reads it: (x > 1), !f, true; not abs(a<b), whose comparison is inside a call
    static bool IsConditionText(string part){part=Bare(part);
        if(Regex.IsMatch(part,@"^!(?!=)")||Regex.IsMatch(part,@"^(true|false|doğru|yanlış)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return true;
        foreach(var op in new[]{"==","!=","<>",">=","<=",">","<","=","&&","||"})if(FindOperator(part,op)>=0)return true;return false;}
    // a ?? b, a && b, !a ... on the right of "=" gives 1 or 0 (Flowgorithm Boolean variables)
    public static bool IsBoolean(string expression){
        string e=expression.Trim();
        for(string inner=Unwrap(e);inner!=e;inner=Unwrap(e))e=inner.Trim(); // x = (4 > 3)
        if(Engine.WholeCall(e) && ParityCall.IsMatch(UpdatedParity(e)))return true; // f = tekmi(a)
        e=Regex.Replace(e,"\"[^\"]*\"|'[^']*'","\"\""); // an '=' or '<' inside quoted text is not a comparison: len("a=b")
        return FindOperator(e,"&&")>=0||FindOperator(e,"||")>=0||FindOperator(e,"==")>=0||FindOperator(e,"!=")>=0||FindOperator(e,"<>")>=0||FindOperator(e,">=")>=0||FindOperator(e,"<=")>=0||FindOperator(e,">")>=0||FindOperator(e,"<")>=0||(e.StartsWith("!")&&!e.StartsWith("!="))||Regex.IsMatch(e,@"(?<![=!<>])=(?!=)");
    }
    static bool Condition(string test,Dictionary<string,double> vars,Dictionary<string,string> strings,int depth){
        if(depth>64)throw new FormatException("Koşul çok derin.");test=test.Trim();
        string inner=Unwrap(test);if(inner!=test)return Condition(inner,vars,strings,depth+1);
        foreach(var op in new[]{"||","&&","^"}){
            int n=FindOperator(test,op);if(n<0)continue;
            if(op=="^" && !(IsLogical(test.Substring(0,n)) && IsLogical(test.Substring(n+1))))continue; // otherwise ^ is a power inside a number
            if(op=="||"||op=="&&"){ // a || b || c ... one part after another, so a long chain is not a deep one
                string rest=test;
                for(int m=n;m>=0;m=FindOperator(rest,op)){
                    bool part=Condition(rest.Substring(0,m),vars,strings,depth+1);
                    if(op=="||"?part:!part)return part; // decided: the runner stops here
                    rest=rest.Substring(m+op.Length);
                }
                return Condition(rest,vars,strings,depth+1);
            }
            bool a=Condition(test.Substring(0,n),vars,strings,depth+1);
            return a^Condition(test.Substring(n+op.Length),vars,strings,depth+1);
        }
        if(test.StartsWith("!") && !test.StartsWith("!="))return !Condition(test.Substring(1),vars,strings,depth+1);
        if(String.Equals(test,"true",StringComparison.OrdinalIgnoreCase)||IsWord(test,"doğru"))return true;if(String.Equals(test,"false",StringComparison.OrdinalIgnoreCase)||IsWord(test,"yanlış"))return false;
        string parityText=UpdatedParity(test);var parity=Engine.WholeCall(parityText)?ParityCall.Match(parityText):Match.Empty; // tekmi(a) == tekmi(b) is a comparison
        if(parity.Success){
            double value=Value(parity.Groups["value"].Value,vars,strings);
            // x % 2 == 0 / == 1 on a fraction is simply false, as in Flowgorithm
            bool isEven=String.Equals(parity.Groups["name"].Value,"ciftmi",StringComparison.OrdinalIgnoreCase);
            double rest=R(value%2); // the same 15 digits as x % 2 == 0 written out
            return isEven?NumberCompare(rest,0)==0:NumberCompare(Math.Abs(rest),1)==0;
        }
        int at=-1;string comparison=null;foreach(var candidate in new[]{"==","!=","<>",">=","<=",">","<","="}){
            int n=FindOperator(test,candidate);if(n>=0 && (at<0||n<at)){at=n;comparison=candidate;}}
        if(at<0){
            // a bare true/false variable (Flowgorithm Boolean) or a number: zero is false
            double flag;if(Regex.IsMatch(test,@"^[\p{L}_][\p{L}\p{Nd}_]*$") && vars.TryGetValue(test,out flag))return flag!=0;
            if(Regex.IsMatch(test,@"^[\p{L}_][\p{L}\p{Nd}_]*\s*\[.+\]$"))return Value(test,vars,strings)!=0; // a Boolean array element: durum[0]
            throw new FormatException("Koşul örneği: sayi % 2 == 0");
        }
        string left=test.Substring(0,at).Trim(),right=test.Substring(at+comparison.Length).Trim(),l,r;
        bool lc=IsConditionText(left),rc=IsConditionText(right); // (a > 1) == (b > 2), f != (x > 3): two conditions, as Flowgorithm compares them
        if(comparison!=">="&&comparison!="<="&&comparison!=">"&&comparison!="<" && (lc||rc) && (lc||Engine.IsBooleanVar(Bare(left))) && (rc||Engine.IsBooleanVar(Bare(right)))){
            bool x=Condition(left,vars,strings,depth+1),y=Condition(right,vars,strings,depth+1);return comparison=="!="||comparison=="<>"?x!=y:x==y;}
        bool lt=TryText(left,vars,strings,out l),rt=TryText(right,vars,strings,out r);int cmp;
        if(lt||rt){if(!lt||!rt)throw new FormatException("Metni bir metinle, sayıyı bir sayıyla karşılaştır.");cmp=String.CompareOrdinal(l,r); // == and != stay exact; < and > follow the Turkish alphabet (Ç after C, not after Z)
            if(cmp!=0){int alpha=String.Compare(l,r,Engine.Turkish,CompareOptions.None);if(alpha!=0)cmp=alpha;}}
        else{double a=Value(left,vars,strings),b=Value(right,vars,strings);if(double.IsNaN(a)||double.IsNaN(b))return comparison=="!="||comparison=="<>";cmp=NumberCompare(a,b);} // tanımsız equals nothing, as NaN in JavaScript
        switch(comparison){case ">=":return cmp>=0;case "<=":return cmp<=0;case ">":return cmp>0;case "<":return cmp<0;case "!=":case "<>":return cmp!=0;default:return cmp==0;}
    }
    // doğru, Doğru, DOĞRU: Turkish casing, so DOĞRU is not missed by an English culture
    internal static bool IsWord(string s,string word){return String.Compare(s,word,true,new CultureInfo("tr-TR"))==0;}
    static int NumberCompare(double a,double b){return a.CompareTo(b);} // exactly, as Flowgorithm: the 15 digits (R) already make 0.1 + 0.2 equal 0.3
}
class Engine {
    static readonly Regex Assignment = new Regex(@"^\s*(?<name>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)\s*(?<op><<=|>>=|&=|\|=|\^=|\+=|-=|\*=|/=|%=|=)\s*(?<expr>.+?)\s*$");
    static readonly Regex Increment = new Regex(@"^\s*(?:(?<pre>\+\+|--)\s*(?<first>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)|(?<second>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)\s*(?<post>\+\+|--))\s*$");
    static long Whole(double value){if(double.IsNaN(value))return 0;value=Math.Truncate(value);if(value<=long.MinValue)return long.MinValue;if(value>=long.MaxValue)return long.MaxValue;return (long)value;} // as JavaScript: 5.7 & 3 uses 5, tanımsız is 0
    static string ApplyAssignments(string rule,Dictionary<string,double> numbers,Dictionary<string,string> texts){return ApplyAssignments(rule,numbers,texts,null);}
    internal static string ApplyCurrent(string rule,Dictionary<string,double> numbers,Dictionary<string,string> texts){return ApplyAssignments(rule,numbers,texts,current);} // with the running chart's types
    static string ApplyAssignments(string rule,Dictionary<string,double> numbers,Dictionary<string,string> texts,Dictionary<string,string> types){
        var staged=new Dictionary<string,double>(numbers,StringComparer.OrdinalIgnoreCase);
        var stagedText=new Dictionary<string,string>(texts,StringComparer.OrdinalIgnoreCase);
        var changed=new List<string>();
        var statements=Statements(rule);
        if(statements.Count==0)throw new FormatException("Bir işlem yaz. Örnek: sayi += 5");
        foreach(var raw in statements){
            string statement=raw.Trim();if(statement.Length==0)continue;
            var inc=Increment.Match(statement);string name,op,expression;
            if(inc.Success){name=inc.Groups["first"].Success?inc.Groups["first"].Value:inc.Groups["second"].Value;op=(inc.Groups["pre"].Success?inc.Groups["pre"].Value:inc.Groups["post"].Value)=="++"?"+=":"-=";expression="1";}
            else{var match=Assignment.Match(statement);if(!match.Success)throw new FormatException("İşlem anlaşılamadı: "+statement+". Örnek: sayi = 3 veya sayi += 5");name=match.Groups["name"].Value;op=match.Groups["op"].Value;expression=match.Groups["expr"].Value;}
            if(op=="=" && expression.StartsWith("="))throw new FormatException("'"+statement+"' bir karşılaştırma. Değer vermek için tek = kullan. Örnek: "+EqualsHint(statement));
            name=Target(name,staged,stagedText);
            if(stagedText.ContainsKey(name) && (inc.Success || (op!="=" && op!="+=")))
                throw new FormatException(name+" bir metin değişkeni. "+(inc.Success?"++ ve --":op)+" yalnızca sayılarla çalışır.");
            string textResult;
            if(op=="=" && !Arithmetic.IsBoolean(expression) && TextExpression(expression,staged,stagedText,out textResult)){ // ok = s + "x" == "hix" is a comparison
                stagedText[name]=Capped(textResult);staged.Remove(name);if(!changed.Contains(name,StringComparer.OrdinalIgnoreCase))changed.Add(name);continue;
            }
            string oldText;
            if(op=="+=" && stagedText.TryGetValue(name,out oldText)){ // ad += "Can" appends to text
                if(!TextExpression(expression,staged,stagedText,out textResult))textResult=Piece(expression,staged,stagedText);
                if((long)oldText.Length+textResult.Length>MaxText)Capped(new string(' ',MaxText+1));
                stagedText[name]=oldText+textResult;if(!changed.Contains(name,StringComparer.OrdinalIgnoreCase))changed.Add(name);continue;
            }
            double value, old;
            if(op=="=" && Arithmetic.IsBoolean(expression))value=Arithmetic.Compare(expression,staged,stagedText)?1:0;
            else value=Arithmetic.Value(expression,staged,stagedText);
            if(op!="="){
                if(!staged.TryGetValue(name,out old))throw new FormatException("Tanımsız değişken: "+name);
                switch(op){case "+=":value=old+value;break;case "-=":value=old-value;break;case "*=":value=old*value;break;case "/=":value=old/value;break;case "%=":value=old%value;break;
                    case "&=":value=Whole(old)&Whole(value);break;case "|=":value=Whole(old)|Whole(value);break;case "^=":value=Whole(old)^Whole(value);break;
                    case "<<=":value=old*Math.Pow(2,value);break;case ">>=":value=Math.Floor(old/Math.Pow(2,value));break;} // x << n is x * 2 ^ n, as the file writes it: no 64-bit wrap
            }
            value=Arithmetic.R(value); // x += 0.1: the 15 digits Flowgorithm keeps
            value=Fit(name,value,types);
            staged[name]=value;stagedText.Remove(name);if(!changed.Contains(name,StringComparer.OrdinalIgnoreCase))changed.Add(name);
        }
        foreach(string name in changed){
            string t;if(stagedText.TryGetValue(name,out t)){texts[name]=t;numbers.Remove(name);}else{numbers[name]=staged[name];texts.Remove(name);}
        }
        return String.Join(", ",changed.Select(name=>{string t;return stagedText.TryGetValue(name,out t)?name+" = \""+t+"\"":name+" = "+Number(staged[name]);}).ToArray());
    }
    // Start shape settings: "a; b", "a=1, b=2", lines, and ad="Ali;Can" (a ';' or ',' inside quotes stays). A comma splits
    // only when a new name follows it, so x = 3,5 keeps its decimal comma.
    static readonly Regex NextSetting=new Regex(@"^\s*[\p{L}_][\p{L}\p{Nd}_]*\s*(\[[^\]]*\])?\s*(:\s*[\p{L}]+)?\s*(=|,|;|$)");
    internal static List<string> SettingItems(string settings){
        var list=new List<string>();var cur=new System.Text.StringBuilder();char quote='\0';string s=settings??"";
        for(int i=0;i<s.Length;i++){char c=s[i];
            if(c=='\n'||c=='\r'){quote='\0';Flush(list,cur);continue;}
            if((c=='"'||c=='\'') && (quote=='\0'||quote==c))quote=quote=='\0'?c:'\0';
            else if(quote=='\0' && (c==';' || (c==',' && NextSetting.IsMatch(s.Substring(i+1))))){Flush(list,cur);continue;}
            cur.Append(c);
        }
        Flush(list,cur);return list;
    }
    static string EqualsHint(string statement){int i=statement.IndexOf("==",StringComparison.Ordinal);return i<0?statement:statement.Substring(0,i).TrimEnd()+" = "+statement.Substring(i+2).TrimStart();}
    // Splits a rule at ';' and line breaks, but not at a ';' inside quoted text: msg = "a;b".
    internal static List<string> Statements(string rule){
        var list=new List<string>();var cur=new System.Text.StringBuilder();char quote='\0';
        foreach(char c in rule??""){
            if(c=='\n'||c=='\r'){quote='\0';Flush(list,cur);continue;} // an unclosed quote ends with its line
            if((c=='"'||c=='\'') && (quote=='\0'||quote==c))quote=quote=='\0'?c:'\0';
            else if(c==';' && quote=='\0'){Flush(list,cur);continue;}
            cur.Append(c);
        }
        Flush(list,cur);return list;
    }
    static void Flush(List<string> list,System.Text.StringBuilder cur){string s=cur.ToString().Trim();if(s.Length>0)list.Add(s);cur.Clear();}
    static readonly Regex ToStringCall=new Regex(@"^tostring\s*\((?<v>.*)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex CharCall=new Regex(@"^char\s*\((?<a>.*,.*)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // one quoted text, "a" or 'a': not "a" == "b", which starts and ends with a quote too
    // a Start value that is only quoted text: "Ali", and "a""b" as before; "a"+"b" or "a" == "a" is an expression
    internal static bool StartText(string v){return v.Length>=2 && (v[0]=='"'||v[0]=='\'') && v[v.Length-1]==v[0] && Regex.Replace(v,"\"[^\"]*\"|'[^']*'","").Trim().Length==0;}
    internal static bool IsQuoted(string p){return p!=null && p.Length>=2 && (p[0]=='"'||p[0]=='\'') && p.IndexOf(p[0],1)==p.Length-1;}
    static string TextOf(string p,Dictionary<string,string> texts){
        string t;if(Engine.IsQuoted(p))return p.Substring(1,p.Length-2);
        if(texts!=null && texts.TryGetValue(p,out t))return t;return null;
    }
    // One piece of text or number for output and text assignments: text variables, quoted text, ToString(x), Char(text,i) or a number.
    internal static string Piece(string p,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        Arithmetic.Nest();try{return PieceOf(p,numbers,texts);}finally{Arithmetic.nesting--;}
    }
    static string PieceOf(string p,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        p=p.Trim();string t=TextOf(p,texts);if(t!=null)return t;
        string unwrapped=Arithmetic.Unwrap(p);if(unwrapped!=p)return Piece(unwrapped,numbers,texts); // ("a"), (s), (f)
        bool whole=WholeCall(p);
        var m=whole?ToStringCall.Match(p):Match.Empty;if(m.Success)return Piece(m.Groups["v"].Value,numbers,texts);
        m=whole?CharCall.Match(p):Match.Empty;
        if(m.Success){string args=m.Groups["a"].Value;int comma=TopComma(args);if(comma<0)throw new FormatException("Char(metin, konum) iki girdi ister.");
            string from=args.Substring(0,comma).Trim(),src;if(texts==null||!TextOf(from,numbers,texts,out src))throw new FormatException("Char() için metin gerekir: "+from); // t[i], s + "x" too
            double at=Math.Truncate(Arithmetic.Value(args.Substring(comma+1),numbers,texts));if(at<0||at>=src.Length||at!=Math.Truncate(at))throw new FormatException("Char(): konum metnin dışında ("+Number(at)+").");return src[(int)at].ToString();} // Char(s, 0.25) is Char(s, 0), as in Flowgorithm
        m=whole?ToCharCall.Match(p):Match.Empty;if(m.Success){double code=Arithmetic.Value(m.Groups["v"].Value,numbers,texts);if(code<0||code>65535||code!=Math.Truncate(code))throw new FormatException("ToChar(): geçersiz karakter kodu.");return ((char)(int)code).ToString();}
        m=whole?ToFixedCall.Match(p):Match.Empty;if(m.Success)return FixedText(Arithmetic.Value(m.Groups["v"].Value,numbers,texts),Arithmetic.Value(m.Groups["d"].Value,numbers,texts)); // ToFixed(2.5, 2) shows "2,50"
        string elementText=ElementText(p,numbers,texts);if(elementText!=null)return elementText;
        if(String.Equals(p,"true",StringComparison.OrdinalIgnoreCase)||String.Equals(p,"false",StringComparison.OrdinalIgnoreCase))return p.ToLowerInvariant();
        if(Arithmetic.IsBoolean(p))return Arithmetic.Compare(p,numbers,texts)?"true":"false";
        string joined;if(texts!=null && (p.IndexOf('+')>=0||p.IndexOf('&')>=0) && TextExpression(p,numbers,texts,out joined))return joined; // {ad + "!"} shows the joined text, as Flowgorithm does
        if(IsBooleanVar(p) && Regex.IsMatch(p,@"^[\p{L}_][\p{L}\p{Nd}_]*(\[.*\])?$"))return Arithmetic.Value(p,numbers,texts)!=0?"true":"false";
        return Number(Arithmetic.Value(p,numbers,texts));
    }
    // In output and joined text ToFixed(x, d) is text with exactly d decimals, as in Flowgorithm; on its own in a calculation it stays a rounded number.
    static readonly Regex ToFixedCall=new Regex(@"^tofixed\s*\((?<v>.+),(?<d>[^,()]+)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static string FixedText(double v,double digits){
        int d=Arithmetic.Places(digits);if(d<0){v=Arithmetic.Round(v,d);d=0;}string format="F"+d;
        if(double.IsInfinity(v))return Number(v);
        if(Math.Abs(v)<7.9e27)return Math.Round((decimal)v,d,MidpointRounding.AwayFromZero).ToString(format,Turkish);
        return v.ToString(format,Turkish);
    }
    static readonly Regex ToCharCall=new Regex(@"^tochar\s*\((?<v>.*)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool TextElement(string p,Dictionary<string,double> numbers,Dictionary<string,string> texts,out string text){text=ElementText(p,numbers,texts);return text!=null;}
    // text array element: names[i]
    static string ElementText(string p,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        if(texts==null||p.IndexOf('[')<0||!Regex.IsMatch(p,@"^[\p{L}_][\p{L}\p{Nd}_]*\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\]$"))return null;
        string key=Target(p,numbers,texts),t;return texts.TryGetValue(key,out t)?t:null;
    }
    internal static bool IsTextCall(string p){p=p.Trim();return WholeCall(p) && (ToStringCall.IsMatch(p)||CharCall.IsMatch(p)||ToCharCall.IsMatch(p)||ToFixedCall.IsMatch(p));} // ToFixed gives text, as in Flowgorithm
    // f(...) whose first ( closes at the very end: ToString(a) + ToString(b) is two calls, not one
    internal static bool WholeCall(string p){
        int open=p.IndexOf('(');if(open<0||!p.EndsWith(")"))return false;int level=0;char q='\0';
        for(int k=open;k<p.Length;k++){char c=p[k];if((c=='"'||c=='\'')&&(q=='\0'||q==c)){q=q=='\0'?c:'\0';continue;}if(q!='\0')continue;
            if(c=='(')level++;else if(c==')'&&--level==0)return k==p.Length-1;}
        return false;
    }
    // the first comma outside quotes and brackets: Char(s, round(1.4,0))
    static int TopComma(string s){int level=0;char q='\0';for(int k=0;k<s.Length;k++){char c=s[k];if((c=='"'||c=='\'')&&(q=='\0'||q==c)){q=q=='\0'?c:'\0';continue;}if(q!='\0')continue;if(c=='('||c=='[')level++;else if(c==')'||c==']')level--;else if(c==','&&level==0)return k;}return -1;}
    const int MaxText=10000000;
    internal static string Capped(string s){if(s.Length>MaxText)throw new FormatException("Metin çok uzun: en fazla 10.000.000 karakter olabilir.");return s;}
    // Text on the right of "=": quoted pieces and text variables joined with & (Flowgorithm) or +.
    internal static bool TextOf(string expression,Dictionary<string,double> numbers,Dictionary<string,string> texts,out string result){return TextExpression(expression,numbers,texts,out result);}
    static bool TextExpression(string expression,Dictionary<string,double> numbers,Dictionary<string,string> texts,out string result){
        result=null;var parts=new List<string>();var current=new System.Text.StringBuilder();char quote='\0';bool any=false;int level=0;
        bool ampersand=Regex.IsMatch(Regex.Replace(expression,"\"[^\"]*\"|'[^']*'",""),"&"); // an & inside quoted text ("A&B") does not count
        foreach(char c in expression){
            if((c=='"'||c=='\'') && (quote=='\0'||quote==c)){quote=quote=='\0'?c:'\0';current.Append(c);any=any||quote=='\0';continue;}
            if(quote=='\0'){if(c=='('||c=='[')level++;else if(c==')'||c==']')level--;} // t[i+1] + "x": the + in the index is not a join
            if(quote=='\0' && level==0 && (c=='&'||(c=='+' && !ampersand))){parts.Add(current.ToString().Trim());current.Clear();continue;}
            current.Append(c);
        }
        if(quote!='\0')return false;parts.Add(current.ToString().Trim());
        bool text=false;var sb=new System.Text.StringBuilder();
        foreach(string p in parts){
            string t,inner=Arithmetic.Unwrap(p);
            if(inner!=p){bool wrapped;Arithmetic.Nest();try{wrapped=TextExpression(inner.Trim(),numbers,texts,out t);}finally{Arithmetic.nesting--;}if(wrapped){sb.Append(t);text=true;continue;}} // ("a" & 1) & "b"
            if(Engine.IsQuoted(p)){sb.Append(p.Substring(1,p.Length-2));text=true;}
            else if(texts.TryGetValue(p,out t)){sb.Append(t);text=true;}
            else if(ElementText(p,numbers,texts)!=null){sb.Append(ElementText(p,numbers,texts));text=true;}
            else if(IsTextCall(p)){sb.Append(Piece(p,numbers,texts));text=true;}
            else if(parts.Count>1 && p.Length>0){try{sb.Append(Piece(p,numbers,texts));}catch(FormatException){return false;}}
            else return false;
        }
        if(!text)return false;result=Capped(sb.ToString());return true;
    }
    public readonly Chart Model;
    public Box Current;
    public Edge Last;
    public bool Finished;
    public int Steps;
    public const int MaxSteps=100000; // guards against endless loops; real programs (e.g. 1..1000 sums) stay well under it
    public string LatestOutput="";
    public readonly Dictionary<string,double> Variables=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string,string> TextValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    // Declared types (Integer, Boolean) from a Flowgorithm file: an Integer keeps only the whole part, as in Flowgorithm (5 / 3 -> 1).
    public readonly Dictionary<string,string> Types=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    [ThreadStatic] static Dictionary<string,string> current;
    // Sizes of fixed arrays from the Start shape ("a[5]"): writing a[5] or beyond is an error, as in Flowgorithm.
    public readonly Dictionary<string,int> Sizes=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    [ThreadStatic] static Dictionary<string,int> sizes;
    static string BaseName(string key){int b=key.IndexOf('[');return b<0?key:key.Substring(0,b);}
    internal static double Fit(string key,double v,Dictionary<string,string> types){
        string t;if(types==null || !types.TryGetValue(BaseName(key),out t))return v;
        if(String.Equals(t,"Integer",StringComparison.OrdinalIgnoreCase))return Math.Truncate(v); // 2 ^ 100 is kept, not an error
        if(String.Equals(t,"Boolean",StringComparison.OrdinalIgnoreCase))return v!=0 && !double.IsNaN(v)?1:0;
        return v;
    }
    // Flowgorithm Size(a): a fixed array (a[5]) has its declared size; an array that grows while running counts up to its last element.
    internal static double ArraySize(string name,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        CheckName(name);int size;if(sizes!=null && sizes.TryGetValue(name,out size))return size;
        int last=-1;string prefix=name+"[";
        foreach(string key in numbers.Keys.Concat(texts!=null?texts.Keys:Enumerable.Empty<string>())){
            int at;if(key.Length>prefix.Length+1 && key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && key.EndsWith("]") && int.TryParse(key.Substring(prefix.Length,key.Length-prefix.Length-1),NumberStyles.None,CultureInfo.InvariantCulture,out at))last=Math.Max(last,at);
        }
        if(last<0)throw new FormatException("Size("+name+"): "+name+" bir dizi değil ya da henüz elemanı yok.");
        return last+1;
    }
    // A function result written into a declared Integer/Boolean keeps that type, as an assignment would.
    internal static double FitCurrent(string name,double v){return Fit(name,v,current);}
    internal static bool IsBooleanVar(string name){string t;return current!=null && current.TryGetValue(BaseName(name.Trim()),out t) && String.Equals(t,"Boolean",StringComparison.OrdinalIgnoreCase);}
    public string Show(string name,double v){return IsBooleanVarIn(Types,name)?(v!=0?"true":"false"):Number(v);}
    static bool IsBooleanVarIn(Dictionary<string,string> types,string name){string t;return types.TryGetValue(BaseName(name),out t) && String.Equals(t,"Boolean",StringComparison.OrdinalIgnoreCase);}
    internal static readonly CultureInfo Turkish=CultureInfo.GetCultureInfo("tr-TR");
    public static string Number(decimal value){return Number((double)value);}
    public static string Number(double value){
        if(double.IsNaN(value))return "tanımsız";if(double.IsInfinity(value))return value>0?"∞":"-∞";
        if(value==0)return "0"; // also -0
        // 15 digits, as Flowgorithm prints a Real: 20! is 2,43290200817664E+18 there (a whole number below 1E+15 prints in full anyway)
        if(value==Math.Truncate(value) && Math.Abs(value)<1e15)return ((long)value).ToString(CultureInfo.InvariantCulture);
        return value.ToString("G15",Turkish);
    }
    public Engine(Chart model){
        Model=model;
        var explicitStarts=model.Boxes.Where(b=>b.Kind==Shape.Start).ToList();
        if(explicitStarts.Count>1)throw new FormatException("Şemada tek bir Başlangıç şekli olmalı.");
        Current=Entry(model);
        if(Current==null)throw new FormatException("Başlangıç için tek bir giriş şekli belirle. Başlangıç şekline gelen ok olmamalı.");
    }
    // The shape a run starts from: the only Start shape, else the only Terminal entry, else the only entry; null when unclear.
    internal static Box Entry(Chart model){
        var explicitStarts=model.Boxes.Where(b=>b.Kind==Shape.Start).ToList();
        if(explicitStarts.Count>0)return explicitStarts.Count==1?explicitStarts[0]:null;
        var roots=Roots(model);
        var starts=roots.Where(b=>b.Kind==Shape.Terminal).ToList();
        if(starts.Count==1)return starts[0];
        return roots.Count==1?roots[0]:null;
    }
    // Entry candidates: nothing points at them. Notes are annotations, and when the chart has any
    // arrows at all a shape with no arrows is a stray (a title or legend from an imported drawing), not an entry.
    internal static List<Box> Roots(Chart model){
        bool connected=model.Edges.Count>0;
        return model.Boxes.Where(b=>b.Kind!=Shape.Note && !model.Edges.Any(e=>e.To==b.Id) && !(connected && !model.Edges.Any(e=>e.From==b.Id))).ToList();
    }
    // The input goes into a Boolean variable (Flowgorithm): only true or false is accepted.
    public bool ReadsBoolean {get{if(!Input||ReadsText(Current))return false;string r=(Current.Rule??"").Trim();return r.Length>0 && IsBooleanVarIn(Types,r);}}
    public static bool ReadBoolean(string s,out bool value){s=(s??"").Trim();value=String.Equals(s,"true",StringComparison.OrdinalIgnoreCase)||Arithmetic.IsWord(s,"doğru");return value||String.Equals(s,"false",StringComparison.OrdinalIgnoreCase)||Arithmetic.IsWord(s,"yanlış");}
    public bool Input {get{return Current.Kind==Shape.Window || Current.Kind==Shape.ManualInput || (Current.Kind==Shape.Data && !Current.DataOutput);}}
    public static bool IsBranch(Shape k){return k==Shape.Decision || k==Shape.Loop;}
    public static bool HasRule(Shape k){return k==Shape.Subprocess||k==Shape.ManualWork||IsBranch(k)||k==Shape.Process||k==Shape.Preparation||k==Shape.Data||k==Shape.ManualInput||k==Shape.Display;}
    public static string RuleTitle(Shape k){
        if(IsBranch(k))return "Karar koşulu";
        if(k==Shape.Data||k==Shape.ManualInput)return "Girdinin kaydedileceği değişken";
        if(k==Shape.Display)return "Çıktı metni";
        return "Hesaplama";
    }
    public static string Help(Shape k){
        if(IsBranch(k))return "Örnek: sayi % 2 == 0. Okları Evet ve Hayır olarak etiketle. Program koşulu hesaplayıp doğru oku seçer.";
        if(k==Shape.Data||k==Shape.ManualInput)return "Örnek: puan. Boş bırakırsan girilen sayı, sayi değişkenine kaydedilir.";
        if(k==Shape.Display)return "Örnek: Sonuç = {toplam} ya da Sonuç = {sayi} * 2. Boş bırakırsan şeklin üzerindeki metin gösterilir.";
        return "Örnek: sayi += 5; sayi *= 2 veya sayi++. Birden fazla işlemi ; ile ayır.";
    }
    // "a[i+1]" -> "a[3]": array elements are stored as ordinary variables under their resolved name.
    internal static string Target(string raw,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        raw=raw.Trim();int b=raw.IndexOf('[');
        if(b<0){CheckName(raw);return raw;}
        string name=raw.Substring(0,b).Trim();CheckName(name);
        if(!raw.EndsWith("]"))throw new FormatException("Kapanış köşeli parantezi eksik.");
        double at=Arithmetic.Value(raw.Substring(b+1,raw.Length-b-2),numbers,texts);
        string key=Arithmetic.ElementKey(name,at);int size;
        if(sizes!=null && sizes.TryGetValue(name,out size) && at>=size)
            throw new FormatException(name+"["+Number(at)+"]: dizinin dışında. Dizi "+size+" elemanlı (0–"+(size-1)+").");
        return key;
    }
    public static void CheckName(string name){if(!Regex.IsMatch(name,@"^[\p{L}_][\p{L}\p{Nd}_]*$"))throw new FormatException("Değişken adı harf veya alt çizgi ile başlamalı, boşluk içermemeli.");}

    // ---- pre-flight validation -----------------------------------------
    // The runner can only explain one failure at a time, and only after the
    // user has already pressed Run. Problems() walks the chart up front so the
    // editor can point at every broken shape before the run starts.
    public class Issue {
        public readonly Box Box;
        public readonly string Text;
        // A warning does not stop the run (a dead end or a shape the run never reaches); only errors block running and EXE export.
        public readonly bool Warning;
        public Issue(Box box,string text,bool warning=false){Box=box;Text=text;Warning=warning;}
    }
    public static string KindName(Shape k){return Style.Names[(int)k];}
    public static string Name(Box b){
        if(b==null)return "Şema";
        string label=(b.Label??"").Replace("\r"," ").Replace("\n"," ").Trim();
        if(label.Length>28)label=label.Substring(0,28)+"…";
        return label.Length==0?KindName(b.Kind):KindName(b.Kind)+" · "+label;
    }
    internal static bool IsYes(string s){s=(s??"").Trim();return String.Equals(s,"Evet",StringComparison.OrdinalIgnoreCase)||String.Equals(s,"Yes",StringComparison.OrdinalIgnoreCase);}
    internal static bool IsNo(string s){s=(s??"").Trim();return String.Compare(s,"Hayır",true,Turkish)==0||String.Equals(s,"Hayir",StringComparison.OrdinalIgnoreCase)||String.Equals(s,"No",StringComparison.OrdinalIgnoreCase);}
    // A decision needs a comparison, or true/false values joined with && or ||: "ok", "!ok", "a || b", "durum[0] && !b".
    static readonly Regex Comparison=new Regex(@"(==|!=|>=|<=|>|<|=|\b(?:true|false|doğru|yanlış)\b|tekmi\s*\(|ciftmi\s*\()",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant); // trueSayisi is a name, not true
    static bool LooksLikeCondition(string rule){
        if(Comparison.IsMatch(rule))return true;
        foreach(string piece in Regex.Split(rule,@"&&|\|\|")){
            string p=piece.Trim().TrimStart('!','(',' ','\t').TrimEnd(')',' ','\t');
            if(!Regex.IsMatch(p,@"^[\p{L}_][\p{L}\p{Nd}_]*\s*(\[[^\]]+\])?$"))return false;
        }
        return true;
    }
    static readonly Regex NumberOnly=new Regex(@"^[-+]?[0-9][0-9.,]*$");
    public static List<Issue> Problems(Chart model){
        var list=new List<Issue>();
        if(model==null || model.Boxes.Count==0){list.Add(new Issue(null,"Şema boş. En az bir Başlangıç ve bir Bitiş ekle."));return list;}
        var starts=model.Boxes.Where(b=>b.Kind==Shape.Start).ToList();
        if(starts.Count>1)list.Add(new Issue(starts[1],"Birden fazla Başlangıç var. Şemada tek Başlangıç kalmalı."));
        if(starts.Count==0){
            var roots=Roots(model);
            if(roots.Count==0)list.Add(new Issue(null,"Hiçbir şekil başlangıç olamıyor. Başlangıç şekline gelen oku kaldır."));
            else if(roots.Count>1 && roots.Count(r=>r.Kind==Shape.Terminal)!=1)list.Add(new Issue(roots[1],"Birden fazla giriş şekli var. Başlangıç için tek giriş bırak."));
        }
        foreach(var b in model.Boxes){
            var exits=model.Edges.Where(e=>e.From==b.Id).ToList();
            string rule=(b.Rule??"").Trim();
            if(b.Kind==Shape.End){
                if(exits.Count>0)list.Add(new Issue(b,"Bitiş şeklinden ok çıkıyor. O oku sil."));
                continue;
            }
            if(IsBranch(b.Kind)){
                if(exits.Count!=2)list.Add(new Issue(b,"Karardan tam iki ok çıkmalı. Biri Evet, diğeri Hayır."));
                else if(!exits.Any(e=>IsYes(e.Label))||!exits.Any(e=>IsNo(e.Label)))list.Add(new Issue(b,"Okları 'Evet' ve 'Hayır' olarak etiketle."));
                if(rule.Length==0 && !Regex.IsMatch(b.Label??"", @"[<>=!]|^(?:true|false|doğru|yanlış)$|(?:tekmi|ciftmi)\s*\("))list.Add(new Issue(b,"Karara çift tıklayıp bir koşul seç."));
                if(rule.Length>0 && !LooksLikeCondition(rule))list.Add(new Issue(b,"Karar koşulunda karşılaştırma yok. Örnek: sayı % 2 == 0"));
            }else if(exits.Count>1)list.Add(new Issue(b,"Bu şekilden birden fazla ok çıkıyor. Dallanma için Karar ekle."));
            if((b.Kind==Shape.Process||b.Kind==Shape.Preparation) && rule.Length>0){
                // sayi++ / --sayi are complete statements without '='
                string compare=Statements(rule).FirstOrDefault(s=>s.IndexOf('=')>0 && s.IndexOf("==",StringComparison.Ordinal)==s.IndexOf('='));
                if(compare!=null)list.Add(new Issue(b,"'"+compare+"' bir karşılaştırma. Değer vermek için tek = kullan. Örnek: "+EqualsHint(compare)));
                string bad=Statements(rule).FirstOrDefault(s=>s.IndexOf('=')<1 && !Increment.IsMatch(s));
                if(bad!=null)list.Add(new Issue(b,NumberOnly.IsMatch(bad)
                    ? "'"+bad+"' tek başına hesaplama değil. 'sonuç = "+bad+"' yaz. Sayı çalıştırıcıda girilecekse şekli Girdi/Çıktı yap."
                    : "Hesaplamada '=' yok. Örnek: sonuç = sayı * 2"));
            }
            if((b.Kind==Shape.Data||b.Kind==Shape.ManualInput) && !b.DataOutput && rule.Length>0 && !Regex.IsMatch(rule,@"^[\p{L}_][\p{L}\p{Nd}_]*(\[[^\]]+\])?$"))
                list.Add(new Issue(b,"Değişken adı harf ya da alt çizgiyle başlamalı, boşluk içermemeli."));
        }
        // Walk from the entry: shapes the run never reaches, and shapes where it stops before an End.
        var entry=Entry(model);
        if(entry!=null){
            var byId=new Dictionary<string,Box>();foreach(var b in model.Boxes)byId[b.Id]=b;
            var seen=new HashSet<string>{entry.Id};var queue=new Queue<Box>();queue.Enqueue(entry);
            while(queue.Count>0){var cur=queue.Dequeue();foreach(var e in model.Edges){Box next;if(e.From==cur.Id && seen.Add(e.To) && byId.TryGetValue(e.To,out next))queue.Enqueue(next);}}
            foreach(var b in model.Boxes){
                if(b.Kind==Shape.Note)continue;
                if(!seen.Contains(b.Id)){list.Add(new Issue(b,"Bu şekle Başlangıç'tan ulaşılamıyor. Çalıştırmada atlanır.",true));continue;}
                if(b.Kind!=Shape.End && b.Kind!=Shape.Terminal && !model.Edges.Any(e=>e.From==b.Id))
                    list.Add(new Issue(b,"Bu şekilden ok çıkmıyor. Akış Bitiş'e ulaşmadan burada durur.",true));
            }
        }
        return list.OrderBy(i=>i.Warning).ToList(); // errors first
    }
    public static bool ReadsText(Box b){return b.ActionId=="text";}
    // The first value of every element of a Start array: a number, true/false or quoted text; anything else is an error, not a silent 0.
    internal static void StartFill(string array,string v,bool text,out double number,out string words){
        number=0;words="";if(v.Length==0)return;
        if(text){if(!IsQuoted(v))throw new FormatException(array+"[] dizisinin başlangıç metni tırnak içinde tek bir metin olmalı: "+v);words=v.Substring(1,v.Length-2);return;}
        bool flag;if(ReadBoolean(v,out flag)){number=flag?1:0;return;}
        if(!ReadNumber(v,out number))throw new FormatException(array+"[] dizisinin başlangıç değeri bir sayı, metin ya da true/false olmalı: "+v);
        number=Arithmetic.R(number);
    }
    public static bool ReadNumber(string s,out double n){return double.TryParse((s??"").Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n) && !double.IsNaN(n) && !double.IsInfinity(n);} // not "Infinity" or "NaN", which TryParse also reads

    // ---- ready-made rules ----------------------------------------------
    // The editor offers these instead of a blank formula box: pick a sentence,
    // change the number, done. {v} is the variable, {n} the number, {L} the
    // shape's own text (used by output shapes).
    // Name is what the picker shows, Sentence is the same idea in plain words
    // that a child can read back, Format is the rule that gets stored.
    public class Preset {
        public readonly string Name, Format, Sentence;
        public readonly double Default;
        public readonly bool UsesNumber;
        public Preset(string name,string format,double def,bool usesNumber,string sentence){
            Name=name;Format=format;Default=def;UsesNumber=usesNumber;Sentence=sentence;
        }
    }
    public static Preset[] Presets(Shape kind){
        if(IsBranch(kind))return new[]{
            new Preset("Sayı sınırın altındaysa","{v} < {n}",10,true,"Sayı {n} değerinin altındaysa Evet."),
            new Preset("Sayı sınırın üstündeyse","{v} > {n}",10,true,"Sayı {n} değerinin üstündeyse Evet."),
            new Preset("Sayı sınıra eşitse","{v} == {n}",0,true,"Sayı {n} değerine eşitse Evet."),
            new Preset("Sayı çiftse","ciftmi({v})",0,false,"Sayı çiftse Evet."),
            new Preset("Sayı tekse","tekmi({v})",0,false,"Sayı tekse Evet."),
            new Preset("Sayı sınıra bölünüyorsa","{v} % {n} == 0",3,true,"Sayı {n} değerine kalansız bölünüyorsa Evet.")
        };
        if(kind==Shape.Display)return new[]{
            new Preset("Değeri yaz","{{v}}",0,false,"Değeri olduğu gibi yaz."),
            new Preset("Etiketle birlikte yaz","{L} = {{v}}",0,false,"Etiketi ve değeri birlikte yaz."),
            new Preset("İki katını yaz","{{v} * 2}",0,false,"Değerin iki katını yaz."),
            new Preset("Sayıyla çarpıp yaz","{{v} * {n}}",2,true,"Değeri {n} ile çarpıp yaz.")
        };
        return new[]{
            new Preset("Toplama (+)","{v} = {v} + {n}",1,true,"Sayı {n} kadar artacak."),
            new Preset("Çıkarma (−)","{v} = {v} - {n}",1,true,"Sayı {n} kadar azalacak."),
            new Preset("Çarpma (×)","{v} = {v} * {n}",2,true,"Sayı {n} ile çarpılacak."),
            new Preset("Bölme (÷)","{v} = {v} / {n}",2,true,"Sayı {n} ile bölünecek."),
            new Preset("Sayıya eşitle","{v} = {n}",0,true,"Sayı {n} olacak."),
            new Preset("İkiye katla","{v} = {v} * 2",0,false,"Sayı iki katına çıkacak."),
            new Preset("Karesini al","{v} = {v} * {v}",0,false,"Sayının karesi alınacak."),
            new Preset("Sıfırla","{v} = 0",0,false,"Sayı sıfır olacak.")
        };
    }
    public static string Sentence(Preset p,double number){return p.Sentence.Replace("{n}",Number(number));}
    // One worked example so the person sees what the rule does before applying
    // it: "Örnek: 7 girilirse sonuç 14."
    public static string Preview(Shape kind,string rule,double sample){
        current=null;sizes=null; // the editor's preview: no types or array sizes left from the last run
        try{
            var vars=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            string v=GuessVariable(kind,rule);vars[v]=sample;
            if(IsBranch(kind)){
                bool yes=Arithmetic.Compare(rule,vars);
                return "Örnek: "+Number(sample)+" girilirse cevap "+(yes?"Evet":"Hayır")+" olur.";
            }
            string expr=Regex.Replace(rule??"","\\{([^{}]+)\\}","$1");
            int cut=expr.LastIndexOf('=');if(cut>=0)expr=expr.Substring(cut+1);
            double result=Arithmetic.Value(expr,vars);
            return "Örnek: "+Number(sample)+" girilirse sonuç "+Number(result)+" olur.";
        }catch(Exception){return "";}
    }
    static string FirstLine(string text){
        string s=(text??"").Replace("\r","").Split('\n')[0].Trim();
        return s.Length==0?"Sonuç":s;
    }
    public static string Generate(Preset p,string variable,double number,string label){
        string v=String.IsNullOrWhiteSpace(variable)?"sonuç":variable.Trim();
        string format=p.Format;
        double literal;
        if(ReadNumber(v,out literal) && format.StartsWith("{v} = ",StringComparison.Ordinal))format="sayi = "+format.Substring(6);
        return format.Replace("{v}",v).Replace("{n}",Number(number)).Replace("{L}",FirstLine(label));
    }
    public static string GuessVariable(Shape kind,string rule){
        string r=(rule??"").Trim();Match m;
        if(IsBranch(kind)){
            m=Regex.Match(Arithmetic.UpdatedParity(r),@"^(?:tekmi|ciftmi)\((?<value>[^()]*)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(m.Success)return m.Groups["value"].Value.Trim();
        }
        if(kind==Shape.Display){m=Regex.Match(r,@"\{\s*([\p{L}_][\p{L}\p{Nd}_]*)");if(m.Success)return m.Groups[1].Value;}
        m=Regex.Match(r,@"^(?:sayi\s*=\s*)?([-+]?\d+(?:[.,]\d+)?)\s*(?:[+*/%<>-]|==)");if(m.Success)return m.Groups[1].Value;
        m=Regex.Match(r,@"^([\p{L}_][\p{L}\p{Nd}_]*)\s*=");if(m.Success)return m.Groups[1].Value;
        m=Regex.Match(r,@"([\p{L}_][\p{L}\p{Nd}_]*)");if(m.Success)return m.Groups[1].Value;
        return "sayi";
    }
    public static bool MatchPreset(Shape kind,string rule,string label,out int index,out double number,out string variable){
        index=-1;number=0;variable=GuessVariable(kind,rule);
        string target=(rule??"").Trim();if(target.Length==0)return false;
        if(IsBranch(kind))target=Arithmetic.UpdatedParity(target);
        var list=Presets(kind);
        for(int i=0;i<list.Length;i++){
            if(list[i].UsesNumber){
                foreach(Match token in Regex.Matches(target,@"[-+]?\d+(?:[.,]\d+)?")){double n;if(ReadNumber(token.Value,out n) && Generate(list[i],variable,n,label)==target){index=i;number=n;return true;}}
            }else if(Generate(list[i],variable,0,label)==target){index=i;number=0;return true;}
        }
        return false;
    }
    // Output text "Sonuç = {sayi} * 2" prints "Sonuç = 14": the part after the last '=' is calculated when it is only
    // number placeholders, numbers and operators. "Oran = 3/4" (no placeholder) prints as written, and so does
    // "Tel = {k}\-{n}": a backslash before an operator keeps it text. head is the text up to the calculation, expr the
    // calculation with every {x} as (x). The .fprg writer uses the same rule, so Flowgorithm prints the same.
    static readonly Regex Hole=new Regex(@"(?<!\\)\{([^{}]+)\}");
    internal static bool SplitCalculation(string text,Func<string,bool> isText,out string head,out string expr){
        head=expr=null;int cut=-1,level=0;
        for(int i=0;i<text.Length;i++){char c=text[i];if(c=='\\' && i+1<text.Length){i++;continue;}if(c=='{')level++;else if(c=='}'&&level>0)level--;else if(c=='=' && level==0)cut=i;}
        if(cut<0)return false;
        string tail=text.Substring(cut+1);
        var holes=Hole.Matches(tail).Cast<Match>().ToList();
        if(holes.Count==0 || tail.IndexOf('\\')>=0 || holes.Any(m=>isText(m.Groups[1].Value.Trim())))return false; // a backslash (\- \/) keeps it text
        string outside=Hole.Replace(tail,"0");
        if(Regex.IsMatch(outside,@"[^\d\s.,()+\-*/%^]") || !Regex.IsMatch(outside.Trim().TrimStart('-','+'),@"[-+*/%^]"))return false; // needs an operator, not just a sign
        string pad=tail.Substring(0,tail.Length-tail.TrimStart().Length);
        head=text.Substring(0,cut+1)+pad;expr=Hole.Replace(tail,m=>"("+m.Groups[1].Value.Trim()+")").Trim();
        return true;
    }
    string Render(string text){
        string head,expr;
        if(!SplitCalculation(text,p=>IsTextPiece(p)||IsBooleanVarIn(Types,p),out head,out expr))return Interpolate(text);
        double value;
        try{value=Arithmetic.Value(expr,Variables,TextValues);}
        catch(MathError){throw;} // {a}/{b} with b = 0 stops, as in Flowgorithm, instead of printing the text
        catch(FormatException){return Interpolate(text);} // " = {x} * 2 *" and other text that only looks like a sum stays as written
        catch(OverflowException){return Interpolate(text);}
        return Interpolate(head)+Number(value);
    }
    // A placeholder whose value is text ("ad", "isimler[0]", "Ali", ToString(x)) is never calculated.
    bool IsTextPiece(string p){
        p=p.Trim();
        if(Engine.IsQuoted(p))return true;
        if(TextValues.ContainsKey(p) || IsTextCall(p))return true;
        try{return ElementText(p,Variables,TextValues)!=null;}catch(FormatException){return true;}
    }
    // {x} is replaced by the value of x. A backslash keeps the next brace or operator as plain text: \{ \} \- \/ \+ \* \% \^
    // ("Tel = {k}\-{n}" prints "Tel = 212-555" instead of subtracting).
    internal static string HideEscapes(string text){return Regex.Replace(text,@"\\([{}+\-*/%^])",m=>((char)(0xE100+m.Groups[1].Value[0])).ToString());}
    internal static string ShowEscapes(string text){return Regex.Replace(text,"[\uE100-\uE17F]",m=>((char)(m.Value[0]-0xE100)).ToString());}
    string Interpolate(string text){
        string s=HideEscapes(text);
        s=Regex.Replace(s,@"\{([^{}]+)\}",m=>Piece(m.Groups[1].Value,Variables,TextValues)); // a value is shown as it is: ShowEscapes only touches the marks put in above
        return ShowEscapes(s);
    }
    public string Step(string input){
        if(Finished)return "";if(Steps>=MaxSteps)throw new FormatException("100.000 adım sınırına ulaşıldı. Döngü bitmiyor olabilir; döngünün bitiş koşulunu kontrol et.");
        current=Types;sizes=Sizes;
        Box node=Current;var exits=Model.Edges.Where(e=>e.From==node.Id).ToList();string log=node.Label;
        if(node.Kind==Shape.End && exits.Count>0)throw new FormatException(Name(node)+": Bitiş şeklinden çıkan oku kaldır.");
        string rule=(node.Rule??"").Trim();Edge next=null;
        try{
        // inside the try, so an error here also starts with the shape's name, as every other step error
        if(node.ActionId=="message"){LatestOutput=node.Label;log="Çıktı → "+LatestOutput;}
        if(node.ActionId=="zero"){Variables["sayi"]=0;log+=" → sayi = 0";}
        if(node.ActionId=="store"){double v;if(!Variables.TryGetValue("sayi",out v))throw new FormatException("Önce sayi değişkenine bir değer ver.");Variables["kayit"]=v;log+=" → kayit = "+Number(v);}
        if(node.ActionId=="read"){double v;if(!Variables.TryGetValue("kayit",out v))throw new FormatException("Önce bu çalıştırmada bir değer sakla.");Variables["sayi"]=v;log+=" → sayi = "+Number(v);}
        if(node.ActionId=="log")log="Not → "+node.Label;
        if(node.ActionId=="customMessage" || node.ActionId=="customLog"){
            string message=node.Rule??"";
            message=Interpolate(message);
            if(node.ActionId=="customMessage"){LatestOutput=message;log="Çıktı → "+message;}else log="Not → "+message;
        }
        if(node.ActionId=="customRule"){
            if(rule.Length==0)throw new FormatException("Özel işlem boş. Örnek: sayi += 5");
            log+=" → "+ApplyAssignments(rule,Variables,TextValues,Types);
        }
        // "Kendim yazacağım" on a shape with work of its own (input, window, wait, start): it runs first. A Function uses it as its formula.
        if(!String.IsNullOrWhiteSpace(node.Custom) && node.Kind!=Shape.Function)log+=" → "+ApplyAssignments(node.Custom.Trim(),Variables,TextValues,Types);
        if(node.Kind==Shape.End){Steps++;Finished=true;return log;}
        if(IsBranch(node.Kind)){
            var yes=exits.Where(e=>IsYes(e.Label)).ToList();
            var no=exits.Where(e=>IsNo(e.Label)).ToList();
            if(exits.Count!=2 || yes.Count!=1 || no.Count!=1)throw new FormatException("Karardan iki ok çıkmalı. Birine Evet, diğerine Hayır yaz.");
            if(rule.Length==0)rule=node.Label??"";
            bool result=Arithmetic.Compare(rule,Variables,TextValues);next=result?yes[0]:no[0];log+=" → "+next.Label;
        }else{
            if(exits.Count>1)throw new FormatException("Bu şekilden birden fazla ok çıkıyor. Dallanma için karar şekli ekle.");
            next=exits.FirstOrDefault();
            if(node.Kind==Shape.Start && !String.IsNullOrWhiteSpace(node.Settings)){
                foreach(string item in SettingItems(node.Settings)){
                    var kv=item.Split(new[]{'='},2);string name=kv[0].Trim(),type=null;
                    int colon=name.IndexOf(':');if(colon>0){type=name.Substring(colon+1).Trim();name=name.Substring(0,colon).Trim();} // "n:Integer", "ok:Boolean" (from Flowgorithm)
                    var arr=Regex.Match(name,@"^([\p{L}_][\p{L}\p{Nd}_]*)\[(\d{1,5})\]$");
                    var dyn=Regex.Match(name,@"^([\p{L}_][\p{L}\p{Nd}_]*)\[\]$");
                    if(dyn.Success){if(type!=null)Types[dyn.Groups[1].Value]=type;continue;} // size known only while running
                    if(type!=null)Types[arr.Success?arr.Groups[1].Value:name]=type;
                    if(arr.Success){int size=int.Parse(arr.Groups[2].Value);if(size>10000)throw new FormatException("Dizi en fazla 10.000 eleman olabilir.");Sizes[arr.Groups[1].Value]=size;
                        // a[2]='x' and a[2]:String are text arrays too
                        bool textArray=(kv.Length==2 && (kv[1].Trim().StartsWith("\"")||kv[1].Trim().StartsWith("'")))||String.Equals(type,"String",StringComparison.OrdinalIgnoreCase);double fill;string fillText;StartFill(arr.Groups[1].Value,kv.Length==2?kv[1].Trim():"",textArray,out fill,out fillText);fill=Fit(arr.Groups[1].Value,fill,Types); // a[3]=7: every element starts at 7
                        for(int k=0;k<size;k++){string key=arr.Groups[1].Value+"["+k+"]";if(textArray)TextValues[key]=fillText;else Variables[key]=fill;}continue;}
                    CheckName(name);
                    if(kv.Length==1){if(String.Equals(type,"String",StringComparison.OrdinalIgnoreCase)){TextValues[name]="";Variables.Remove(name);}else{Variables[name]=0;TextValues.Remove(name);}continue;} // ad:String starts as empty text
                    string initial=kv[1].Trim();if(StartText(initial)){TextValues[name]=initial.Substring(1,initial.Length-2);Variables.Remove(name);}
                    else ApplyAssignments(name+" = "+initial,Variables,TextValues,Types); // as a Process shape reads it: s="a"+"b", t=s, b=a>1; x:Integer=5/2 keeps 2
                }
            }
            if(node.Kind==Shape.Function){log+=" → "+LessonExamples.Function(node,Variables,TextValues);}
            else if(Input && ReadsText(node)){string name=Target(rule.Length==0?"metin":rule,Variables,TextValues);TextValues[name]=input??"";Variables.Remove(name);log+=" → "+name+" = "+TextValues[name];}
            else if(ReadsBoolean){bool flag;if(!ReadBoolean(input,out flag))throw new FormatException("true ya da false gir.");string name=Target(rule,Variables,TextValues);Variables[name]=flag?1:0;TextValues.Remove(name);log+=" → "+name+" = "+(flag?"true":"false");}
            else if(Input){double number;if(!ReadNumber(input,out number))throw new FormatException("Geçerli bir sayı gir.");number=Arithmetic.R(number);
                if(node.ActionId=="integer" && Math.Truncate(number)!=number)throw new FormatException("Geçerli bir tam sayı gir.");
                string name=Target(rule.Length==0?"sayi":rule,Variables,TextValues);number=Fit(name,number,Types);Variables[name]=number;TextValues.Remove(name);log+=" → "+name+" = "+Number(number);}
            else if(node.Kind==Shape.Delay){log+=" → "+Number(node.DelaySeconds)+" saniye";}
            else if(node.Kind==Shape.Display || (node.Kind==Shape.Data && node.DataOutput)){string text=rule.Length==0?(String.IsNullOrEmpty(node.Rule)?node.Label:node.Rule):rule; // " " is a real output
                LatestOutput=Render(text);log="Çıktı → "+LatestOutput;}
            else if((node.Kind==Shape.Process||node.Kind==Shape.Preparation||node.Kind==Shape.Subprocess||node.Kind==Shape.ManualWork) && rule.Length>0 && node.ActionId!="customRule"){ // customRule already ran the same rule above
                log+=" → "+ApplyAssignments(rule,Variables,TextValues,Types);}
        }
        }catch(Exception ex){
            // ArgumentException: a .NET limit reached by an unusual value; reported like any other step error instead of escaping
            if(!(ex is FormatException) && !(ex is OverflowException) && !(ex is DivideByZeroException) && !(ex is ArgumentException))throw;
            string detail=ex is FormatException?ex.Message:ex is OverflowException?"Sonuç bu şema için çok büyük.":ex is DivideByZeroException?"Sıfıra bölme yok.":"Hesaplanamadı: "+ex.Message;
            string prefix=Name(node)+": ";
            if(detail.StartsWith(prefix,StringComparison.Ordinal))throw;
            throw new FormatException(prefix+detail);
        }
        Steps++;if(next==null)Finished=true;else{Last=next;Current=Model.Boxes.FirstOrDefault(b=>b.Id==next.To);if(Current==null){Current=node;throw new FormatException(Name(node)+": "+"Bu şekilden çıkan ok var olmayan bir şekle gidiyor.");}}return log;
    }
}
}
