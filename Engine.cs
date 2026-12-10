using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Akis {
class Arithmetic {
    readonly Dictionary<string,decimal> variables;
    readonly string text;
    int pos,depth;
    Arithmetic(string text,Dictionary<string,decimal> variables){this.text=text;this.variables=variables;}
    public static decimal Value(string text,Dictionary<string,decimal> variables){
        if(text.Length>512)throw new FormatException("İfade en fazla 512 karakter olabilir.");
        var reader=new Arithmetic(text,variables);var value=reader.Sum();reader.Space();
        if(reader.pos!=text.Length)throw new FormatException("İfade okunamadı: "+text.Substring(reader.pos));return value;
    }
    void Space(){while(pos<text.Length && char.IsWhiteSpace(text[pos]))pos++;}
    bool Take(char c){Space();if(pos>=text.Length || text[pos]!=c)return false;pos++;return true;}
    decimal Sum(){decimal value=Product();while(true){if(Take('+'))value+=Product();else if(Take('-'))value-=Product();else return value;}}
    decimal Product(){decimal value=Atom();while(true){
        if(Take('*'))value*=Atom();
        else if(Take('/')){decimal d=Atom();if(d==0)throw new FormatException("Sıfıra bölme yok.");value/=d;}
        else if(Take('%')){decimal d=Atom();if(d==0)throw new FormatException("Sıfıra bölme yok.");value%=d;}
        else return value;}}
    decimal Atom(){
        if(++depth>48)throw new FormatException("İfade çok derin.");Space();decimal value;
        if(Take('-'))value=-Atom();
        else if(Take('+'))value=Atom();
        else if(Take('(')){value=Sum();if(!Take(')'))throw new FormatException("Kapanış parantezi eksik.");}
        else{
            int start=pos;
            if(pos<text.Length && (char.IsLetter(text[pos])||text[pos]=='_')){
                while(pos<text.Length && (char.IsLetterOrDigit(text[pos])||text[pos]=='_'))pos++;
                string name=text.Substring(start,pos-start);if(!variables.TryGetValue(name,out value))throw new FormatException("Tanımsız değişken: "+name);
            }else{
                while(pos<text.Length && (char.IsDigit(text[pos])||text[pos]=='.'||text[pos]==','))pos++;
                if(!decimal.TryParse(text.Substring(start,pos-start).Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value))throw new FormatException("Sayı veya değişken bekleniyor.");
            }
        }
        depth--;return value;
    }
    static int FindOperator(string text,string token){
        int depth=0;char quote='\0';
        for(int i=0;i<text.Length;i++){char c=text[i];if((c=='"'||c=='\'') && (quote=='\0'||quote==c)){quote=quote=='\0'?c:'\0';continue;}
            if(quote!='\0')continue;if(c=='(')depth++;if(c==')')depth--;
            if(depth==0 && String.CompareOrdinal(text,i,token,0,token.Length)==0 && text.Length-i>=token.Length)return i;}
        return -1;
    }
    static string Unwrap(string text){
        if(text.Length<2||text[0]!='('||text[text.Length-1]!=')')return text;
        int depth=0;char quote='\0';for(int i=0;i<text.Length;i++){char c=text[i];if((c=='"'||c=='\'') && (quote=='\0'||quote==c)){quote=quote=='\0'?c:'\0';continue;}if(quote!='\0')continue;if(c=='(')depth++;if(c==')' && --depth==0)return i==text.Length-1?text.Substring(1,i-1):text;}return text;
    }
    static readonly Regex ParityCall=new Regex(@"^(?<name>tekmi|ciftmi)\((?<value>.*)\)$",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex OldParity=new Regex(@"^(?<value>[\p{L}_][\p{L}\p{Nd}_]*|[-+]?\d+(?:[.,]\d+)?)\s*%\s*2\s*(?<op>==|=|!=|<>)\s*(?<remainder>[01])$");
    public static string UpdatedParity(string rule){
        var match=OldParity.Match(rule.Trim());
        if(!match.Success)return rule;
        bool odd=match.Groups["remainder"].Value=="1";
        var op=match.Groups["op"].Value;
        if(op=="!="||op=="<>")odd=!odd;
        return (odd?"tekmi(":"ciftmi(")+match.Groups["value"].Value+")";
    }
    public static bool Compare(string condition,Dictionary<string,decimal> variables,Dictionary<string,string> strings=null){
        if(condition.Length>512)throw new FormatException("Koşul en fazla 512 karakter olabilir.");
        return Condition(condition,variables,strings,0);
    }
    static bool TryText(string operand,Dictionary<string,string> strings,out string text){
        if(operand.Length>=2 && (operand[0]=='"'||operand[0]=='\'') && operand[operand.Length-1]==operand[0]){text=operand.Substring(1,operand.Length-2);return true;}
        text=null;return strings!=null && strings.TryGetValue(operand,out text);
    }
    static bool Condition(string test,Dictionary<string,decimal> vars,Dictionary<string,string> strings,int depth){
        if(depth>64)throw new FormatException("Koşul çok derin.");test=test.Trim();
        string inner=Unwrap(test);if(inner!=test)return Condition(inner,vars,strings,depth+1);
        foreach(var op in new[]{"||","&&","^"}){
            int n=FindOperator(test,op);if(n<0)continue;
            bool a=Condition(test.Substring(0,n),vars,strings,depth+1);string b=test.Substring(n+op.Length);
            if(op=="||")return a||Condition(b,vars,strings,depth+1);if(op=="&&")return a&&Condition(b,vars,strings,depth+1);
            return a^Condition(b,vars,strings,depth+1);
        }
        if(test.StartsWith("!") && !test.StartsWith("!="))return !Condition(test.Substring(1),vars,strings,depth+1);
        if(String.Equals(test,"true",StringComparison.OrdinalIgnoreCase)||test=="doğru")return true;if(String.Equals(test,"false",StringComparison.OrdinalIgnoreCase)||test=="yanlış")return false;
        var parity=ParityCall.Match(UpdatedParity(test));
        if(parity.Success){
            decimal value=Value(parity.Groups["value"].Value,vars);
            if(decimal.Truncate(value)!=value)throw new FormatException("Tek veya çift kontrolü için tam sayı gerekir.");
            bool even=value%2==0;
            return String.Equals(parity.Groups["name"].Value,"ciftmi",StringComparison.OrdinalIgnoreCase)==even;
        }
        int at=-1;string comparison=null;foreach(var candidate in new[]{"==","!=","<>",">=","<=",">","<","="}){
            int n=FindOperator(test,candidate);if(n>=0 && (at<0||n<at)){at=n;comparison=candidate;}}
        if(at<0)throw new FormatException("Koşul örneği: sayi % 2 == 0");
        string left=test.Substring(0,at).Trim(),right=test.Substring(at+comparison.Length).Trim(),l,r;
        bool lt=TryText(left,strings,out l),rt=TryText(right,strings,out r);int cmp;
        if(lt||rt){if(!lt||!rt)throw new FormatException("Metni bir metinle, sayıyı bir sayıyla karşılaştır.");cmp=String.CompareOrdinal(l,r);}
        else cmp=Value(left,vars).CompareTo(Value(right,vars));
        switch(comparison){case ">=":return cmp>=0;case "<=":return cmp<=0;case ">":return cmp>0;case "<":return cmp<0;case "!=":case "<>":return cmp!=0;default:return cmp==0;}
    }
}
class Engine {
    static readonly Regex Assignment = new Regex(@"^\s*(?<name>[\p{L}_][\p{L}\p{Nd}_]*)\s*(?<op><<=|>>=|&=|\|=|\^=|\+=|-=|\*=|/=|%=|=)\s*(?<expr>.+?)\s*$");
    static readonly Regex Increment = new Regex(@"^\s*(?:(?<pre>\+\+|--)\s*(?<first>[\p{L}_][\p{L}\p{Nd}_]*)|(?<second>[\p{L}_][\p{L}\p{Nd}_]*)\s*(?<post>\+\+|--))\s*$");
    static long Whole(decimal value){if(value!=decimal.Truncate(value)||value<long.MinValue||value>long.MaxValue)throw new FormatException("Bit işlemleri için 64 bit aralığında tam sayı gerekir.");return (long)value;}
    static string ApplyAssignments(string rule,Dictionary<string,decimal> numbers,Dictionary<string,string> texts){
        var staged=new Dictionary<string,decimal>(numbers,StringComparer.OrdinalIgnoreCase);
        var changed=new List<string>();
        var statements=rule.Split(new[]{';','\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        if(statements.Length==0)throw new FormatException("Bir işlem yaz. Örnek: sayi += 5");
        foreach(var raw in statements){
            string statement=raw.Trim();if(statement.Length==0)continue;
            var inc=Increment.Match(statement);string name,op,expression;
            if(inc.Success){name=inc.Groups["first"].Success?inc.Groups["first"].Value:inc.Groups["second"].Value;op=(inc.Groups["pre"].Success?inc.Groups["pre"].Value:inc.Groups["post"].Value)=="++"?"+=":"-=";expression="1";}
            else{var match=Assignment.Match(statement);if(!match.Success)throw new FormatException("İşlem anlaşılamadı: "+statement+". Örnek: sayi = 3 veya sayi += 5");name=match.Groups["name"].Value;op=match.Groups["op"].Value;expression=match.Groups["expr"].Value;}
            CheckName(name);decimal value=Arithmetic.Value(expression,staged), old;
            if(op!="="){
                if(!staged.TryGetValue(name,out old))throw new FormatException("Tanımsız değişken: "+name);
                switch(op){case "+=":value=old+value;break;case "-=":value=old-value;break;case "*=":value=old*value;break;case "/=":if(value==0)throw new DivideByZeroException();value=old/value;break;case "%=":if(value==0)throw new DivideByZeroException();value=old%value;break;
                    case "&=":value=Whole(old)&Whole(value);break;case "|=":value=Whole(old)|Whole(value);break;case "^=":value=Whole(old)^Whole(value);break;
                    case "<<=":case ">>=":long bits=Whole(old),count=Whole(value);if(count<0||count>63)throw new FormatException("Kaydırma miktarı 0 ile 63 arasında olmalı.");value=op=="<<="?bits<<(int)count:bits>>(int)count;break;}
            }
            staged[name]=value;if(!changed.Contains(name,StringComparer.OrdinalIgnoreCase))changed.Add(name);
        }
        foreach(string name in changed){numbers[name]=staged[name];texts.Remove(name);}
        return String.Join(", ",changed.Select(name=>name+" = "+Number(staged[name])).ToArray());
    }
    public readonly Chart Model;
    public Box Current;
    public Edge Last;
    public bool Finished;
    public int Steps;
    public string LatestOutput="";
    public readonly Dictionary<string,decimal> Variables=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string,string> TextValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly CultureInfo Turkish=CultureInfo.GetCultureInfo("tr-TR");
    public static string Number(decimal value){return value.ToString("0.############################",Turkish);}
    public Engine(Chart model){
        Model=model;
        var explicitStarts=model.Boxes.Where(b=>b.Kind==Shape.Start).ToList();
        if(explicitStarts.Count>1)throw new FormatException("Şemada tek bir Başlangıç şekli olmalı.");
        if(explicitStarts.Count==1){Current=explicitStarts[0];return;}
        var roots=model.Boxes.Where(b=>!model.Edges.Any(e=>e.To==b.Id)).ToList();
        var starts=roots.Where(b=>b.Kind==Shape.Terminal).ToList();
        if(starts.Count==1)Current=starts[0];else if(roots.Count==1)Current=roots[0];
        else throw new FormatException("Başlangıç için tek bir giriş şekli belirle. Başlangıç şekline gelen ok olmamalı.");
    }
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
    public static void CheckName(string name){if(!Regex.IsMatch(name,@"^[\p{L}_][\p{L}\p{Nd}_]*$"))throw new FormatException("Değişken adı harf veya alt çizgi ile başlamalı, boşluk içermemeli.");}

    // ---- pre-flight validation -----------------------------------------
    // The runner can only explain one failure at a time, and only after the
    // user has already pressed Run. Problems() walks the chart up front so the
    // editor can point at every broken shape before the run starts.
    public class Issue {
        public readonly Box Box;
        public readonly string Text;
        public Issue(Box box,string text){Box=box;Text=text;}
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
    static readonly Regex NumberOnly=new Regex(@"^[-+]?[0-9][0-9.,]*$");
    public static List<Issue> Problems(Chart model){
        var list=new List<Issue>();
        if(model==null || model.Boxes.Count==0){list.Add(new Issue(null,"Şema boş. En az bir Başlangıç ve bir Bitiş ekle."));return list;}
        var starts=model.Boxes.Where(b=>b.Kind==Shape.Start).ToList();
        if(starts.Count>1)list.Add(new Issue(starts[1],"Birden fazla Başlangıç var. Şemada tek Başlangıç kalmalı."));
        if(starts.Count==0){
            var roots=model.Boxes.Where(b=>!model.Edges.Any(e=>e.To==b.Id)).ToList();
            if(roots.Count==0)list.Add(new Issue(null,"Hiçbir şekil başlangıç olamıyor. Başlangıç şekline gelen oku kaldır."));
            else if(roots.Count>1)list.Add(new Issue(roots[1],"Birden fazla giriş şekli var. Başlangıç için tek giriş bırak."));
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
                if(rule.Length>0 && !Regex.IsMatch(rule,@"(==|!=|>=|<=|>|<|=|true|false|doğru|yanlış|tekmi\s*\(|ciftmi\s*\()",RegexOptions.IgnoreCase))list.Add(new Issue(b,"Karar koşulunda karşılaştırma yok. Örnek: sayı % 2 == 0"));
            }else if(exits.Count>1)list.Add(new Issue(b,"Bu şekilden birden fazla ok çıkıyor. Dallanma için Karar ekle."));
            if((b.Kind==Shape.Process||b.Kind==Shape.Preparation) && rule.Length>0 && rule.IndexOf('=')<1){
                list.Add(new Issue(b,NumberOnly.IsMatch(rule)
                    ? "'"+rule+"' tek başına hesaplama değil. 'sonuç = "+rule+"' yaz. Sayı çalıştırıcıda girilecekse şekli Girdi/Çıktı yap."
                    : "Hesaplamada '=' yok. Örnek: sonuç = sayı * 2"));
            }
            if((b.Kind==Shape.Data||b.Kind==Shape.ManualInput) && !b.DataOutput && rule.Length>0 && !Regex.IsMatch(rule,@"^[\p{L}_][\p{L}\p{Nd}_]*$"))
                list.Add(new Issue(b,"Değişken adı harf ya da alt çizgiyle başlamalı, boşluk içermemeli."));
        }
        return list;
    }
    public static bool ReadsText(Box b){return b.ActionId=="text";}
    public static bool ReadNumber(string s,out decimal n){return decimal.TryParse((s??"").Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n);}

    // ---- ready-made rules ----------------------------------------------
    // The editor offers these instead of a blank formula box: pick a sentence,
    // change the number, done. {v} is the variable, {n} the number, {L} the
    // shape's own text (used by output shapes).
    // Name is what the picker shows, Sentence is the same idea in plain words
    // that a child can read back, Format is the rule that gets stored.
    public class Preset {
        public readonly string Name, Format, Sentence;
        public readonly decimal Default;
        public readonly bool UsesNumber;
        public Preset(string name,string format,decimal def,bool usesNumber,string sentence){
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
    public static string Sentence(Preset p,decimal number){return p.Sentence.Replace("{n}",Number(number));}
    // One worked example so the person sees what the rule does before applying
    // it: "Örnek: 7 girilirse sonuç 14."
    public static string Preview(Shape kind,string rule,decimal sample){
        try{
            var vars=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase);
            string v=GuessVariable(kind,rule);vars[v]=sample;
            if(IsBranch(kind)){
                bool yes=Arithmetic.Compare(rule,vars);
                return "Örnek: "+Number(sample)+" girilirse cevap "+(yes?"Evet":"Hayır")+" olur.";
            }
            string expr=Regex.Replace(rule??"","\\{([^{}]+)\\}","$1");
            int cut=expr.LastIndexOf('=');if(cut>=0)expr=expr.Substring(cut+1);
            decimal result=Arithmetic.Value(expr,vars);
            return "Örnek: "+Number(sample)+" girilirse sonuç "+Number(result)+" olur.";
        }catch(Exception){return "";}
    }
    static string FirstLine(string text){
        string s=(text??"").Replace("\r","").Split('\n')[0].Trim();
        return s.Length==0?"Sonuç":s;
    }
    public static string Generate(Preset p,string variable,decimal number,string label){
        string v=String.IsNullOrWhiteSpace(variable)?"sonuç":variable.Trim();
        string format=p.Format;
        decimal literal;
        if(ReadNumber(v,out literal) && format.StartsWith("{v} = ",StringComparison.Ordinal))format="sayi = "+format.Substring(6);
        return format.Replace("{v}",v).Replace("{n}",Number(number)).Replace("{L}",FirstLine(label));
    }
    public static string GuessVariable(Shape kind,string rule){
        string r=(rule??"").Trim();Match m;
        if(IsBranch(kind)){
            m=Regex.Match(Arithmetic.UpdatedParity(r),@"^(?:tekmi|ciftmi)\((?<value>[^()]*)\)$",RegexOptions.IgnoreCase);
            if(m.Success)return m.Groups["value"].Value.Trim();
        }
        if(kind==Shape.Display){m=Regex.Match(r,@"\{\s*([\p{L}_][\p{L}\p{Nd}_]*)");if(m.Success)return m.Groups[1].Value;}
        m=Regex.Match(r,@"^(?:sayi\s*=\s*)?([-+]?\d+(?:[.,]\d+)?)\s*(?:[+*/%<>-]|==)");if(m.Success)return m.Groups[1].Value;
        m=Regex.Match(r,@"^([\p{L}_][\p{L}\p{Nd}_]*)\s*=");if(m.Success)return m.Groups[1].Value;
        m=Regex.Match(r,@"([\p{L}_][\p{L}\p{Nd}_]*)");if(m.Success)return m.Groups[1].Value;
        return "sayi";
    }
    public static bool MatchPreset(Shape kind,string rule,string label,out int index,out decimal number,out string variable){
        index=-1;number=0;variable=GuessVariable(kind,rule);
        string target=(rule??"").Trim();if(target.Length==0)return false;
        if(IsBranch(kind))target=Arithmetic.UpdatedParity(target);
        var list=Presets(kind);
        for(int i=0;i<list.Length;i++){
            if(list[i].UsesNumber){
                foreach(Match token in Regex.Matches(target,@"[-+]?\d+(?:[.,]\d+)?")){decimal n;if(ReadNumber(token.Value,out n) && Generate(list[i],variable,n,label)==target){index=i;number=n;return true;}}
            }else if(Generate(list[i],variable,0,label)==target){index=i;number=0;return true;}
        }
        return false;
    }
    // "Sonuç = {sayi} * 2" becomes "Sonuç = 14": the label before '=' stays as
    // typed, the rest is evaluated when it parses. Text that does not parse is
    // left untouched, so plain sentences still print as written.
    static string EvaluateTail(string text,Dictionary<string,decimal> variables){
        int cut=text.LastIndexOf('=');
        if(cut<0)return text;
        string head=text.Substring(0,cut+1),tail=text.Substring(cut+1);
        string pad=tail.Substring(0,tail.Length-tail.TrimStart().Length);
        try{return head+pad+Number(Arithmetic.Value(tail,variables));}
        catch(FormatException){return text;}
        catch(OverflowException){return text;}
    }
    public string Step(string input){
        if(Finished)return "";if(Steps>=1000)throw new FormatException("1.000 adım sınırına ulaşıldı. Döngünün bitiş koşulunu kontrol et.");
        Box node=Current;var exits=Model.Edges.Where(e=>e.From==node.Id).ToList();string log=node.Label;
        if(node.Kind==Shape.End && exits.Count>0)throw new FormatException(Name(node)+": Bitiş şeklinden çıkan oku kaldır.");
        if(node.ActionId=="message"){LatestOutput=node.Label;log="Çıktı → "+LatestOutput;}
        if(node.ActionId=="zero"){Variables["sayi"]=0;log+=" → sayi = 0";}
        if(node.ActionId=="store"){decimal v;if(!Variables.TryGetValue("sayi",out v))throw new FormatException("Önce sayi değişkenine bir değer ver.");Variables["kayit"]=v;log+=" → kayit = "+Number(v);}
        if(node.ActionId=="read"){decimal v;if(!Variables.TryGetValue("kayit",out v))throw new FormatException("Önce bu çalıştırmada bir değer sakla.");Variables["sayi"]=v;log+=" → sayi = "+Number(v);}
        if(node.ActionId=="log")log="Not → "+node.Label;
        string rule=(node.Rule??"").Trim();Edge next=null;
        try{
        if(node.ActionId=="customMessage" || node.ActionId=="customLog"){
            string message=node.Rule??"";
            message=Regex.Replace(message,@"\{([^{}]+)\}",m=>{string value;return TextValues.TryGetValue(m.Groups[1].Value.Trim(),out value)?value:Number(Arithmetic.Value(m.Groups[1].Value,Variables));});
            if(node.ActionId=="customMessage"){LatestOutput=message;log="Çıktı → "+message;}else log="Not → "+message;
        }
        if(node.ActionId=="customRule"){
            if(rule.Length==0)throw new FormatException("Özel işlem boş. Örnek: sayi += 5");
            log+=" → "+ApplyAssignments(rule,Variables,TextValues);
        }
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
                string settings=node.Settings;
                if(settings.IndexOf('=')<0 && settings.IndexOf(';')<0 && settings.IndexOf('\n')<0)settings=settings.Replace(',',';');
                foreach(string item in settings.Split(new[]{';','\n'},StringSplitOptions.RemoveEmptyEntries)){
                    var kv=item.Split(new[]{'='},2);string name=kv[0].Trim();CheckName(name);
                    if(kv.Length==1){Variables[name]=0;continue;}
                    string initial=kv[1].Trim();if(initial.Length>=2 && (initial[0]=='"'||initial[0]=='\'') && initial[initial.Length-1]==initial[0])TextValues[name]=initial.Substring(1,initial.Length-2);
                    else Variables[name]=Arithmetic.Value(initial,Variables);
                }
            }
            if(node.Kind==Shape.Function){log+=" → "+LessonExamples.Function(node,Variables,TextValues);}
            else if(Input && ReadsText(node)){string name=rule.Length==0?"metin":rule;CheckName(name);TextValues[name]=input??"";Variables.Remove(name);log+=" → "+name+" = "+TextValues[name];}
            else if(Input){decimal number;if(!ReadNumber(input,out number))throw new FormatException("Geçerli bir sayı gir.");
                if(node.ActionId=="integer" && decimal.Truncate(number)!=number)throw new FormatException("Geçerli bir tam sayı gir.");
                string name=rule.Length==0?"sayi":rule;CheckName(name);Variables[name]=number;TextValues.Remove(name);log+=" → "+name+" = "+Number(number);}
            else if(node.Kind==Shape.Delay){log+=" → "+Number(node.DelaySeconds)+" saniye";}
            else if(node.Kind==Shape.Display || (node.Kind==Shape.Data && node.DataOutput)){string text=rule.Length==0?node.Label:rule;
                LatestOutput=Regex.Replace(text,@"\{([^{}]+)\}",m=>{string v;return TextValues.TryGetValue(m.Groups[1].Value.Trim(),out v)?v:Number(Arithmetic.Value(m.Groups[1].Value,Variables));});
                if(TextValues.Count==0)LatestOutput=EvaluateTail(LatestOutput,Variables);log="Çıktı → "+LatestOutput;}
            else if((node.Kind==Shape.Process||node.Kind==Shape.Preparation||node.Kind==Shape.Subprocess||node.Kind==Shape.ManualWork) && rule.Length>0){
                log+=" → "+ApplyAssignments(rule,Variables,TextValues);}
        }
        }catch(Exception ex){
            if(!(ex is FormatException) && !(ex is OverflowException) && !(ex is DivideByZeroException))throw;
            string detail=ex is FormatException?ex.Message:(ex is OverflowException?"Sonuç bu şema için çok büyük.":"Sıfıra bölme yok.");
            string prefix=Name(node)+": ";
            if(detail.StartsWith(prefix,StringComparison.Ordinal))throw;
            throw new FormatException(prefix+detail);
        }
        Steps++;if(next==null)Finished=true;else{Last=next;Current=Model.Boxes.First(b=>b.Id==next.To);}return log;
    }
}
}
