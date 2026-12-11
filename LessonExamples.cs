using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Akis {
static class LessonExamples {
    static readonly string[] Functions={"Üs al","Karekök al","Logaritma (10 tabanında)","Bugünün tarihini al","Metni büyük harfe çevir","Metnin uzunluğunu bul","Doğrusal arama","İkili arama","Kabarcık sıralama","Seçmeli sıralama","Eklemeli sıralama","Metni sayıya çevir","Hızlı sıralama","Birleştirme sıralaması","Kendim yazacağım"};
    static readonly string[] Arguments={"2;3","25","100","","merhaba","merhaba","7;9;2;7;4","7;2;4;7;9","9;2;7;4","9;2;7;4","9;2;7;4","42","9;2;7;4","9;2;7;4","2;3"};
    static TextBox TextField(Form f,string label,string value,int y){f.Controls.Add(new Label{Text=label,Left=14,Top=y,Width=465});var t=new TextBox{Text=value,Left=14,Top=y+23,Width=465};f.Controls.Add(t);return t;}
    static Button ButtonAt(Form f,string label,int x,int y,DialogResult result){var b=new Button{Text=label,Left=x,Top=y,Width=112,Height=30,DialogResult=result};f.Controls.Add(b);return b;}
    static Form Dialog(string title,int height){return new Form{Text=title,ClientSize=new Size(495,height),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false};}
    public static void EditSpecial(IWin32Window owner,Box box,Action<Action> modify){
        bool function=box.Kind==Shape.Function,window=box.Kind==Shape.Window;
        using(var f=Dialog(Engine.KindName(box.Kind),function?298:window?292:215)){
            var label=TextField(f,"Şekilde ne yazsın?",box.Label,14);
            var pick=new ComboBox{Left=14,Top=92,Width=465,DropDownStyle=ComboBoxStyle.DropDownList};
            f.Controls.Add(new Label{Text="Ne yapsın?",Left=14,Top=69});f.Controls.Add(pick);
            pick.Items.AddRange(function?Functions:window?new[]{"Sayı al ve düğmeyle devam et","Metin al ve düğmeyle devam et","Düğmeye basılınca bir değer ata"}:new[]{"Başlangıç değişkenleri oluştur","Sayıyı sıfırdan başlat","Başlangıç mesajı göster"});
            int idx=0;if(function)int.TryParse(box.ActionId,out idx);else if(window)idx=box.ActionId=="text"?1:box.ActionId=="click"?2:0;else idx=box.ActionId=="zero"?1:box.ActionId=="message"?2:0;
            pick.SelectedIndex=Math.Max(0,Math.Min(idx,pick.Items.Count-1));
            string picture=box.Picture??"";
            var settings=TextField(f,function?"Girdiler (birden fazla değer için ; kullan)":window?"Pencere mesajı":"Değişkenler (ör. sayac=1; toplam=0; ad=\"Ada\")",box.Settings??"",125);
            var variable=function||window?TextField(f,function?"Sonucun kaydedileceği değişken":"Değerin kaydedileceği değişken",String.IsNullOrWhiteSpace(box.Rule)?"sonuc":box.Rule,181):null;
            if(function){if(String.IsNullOrWhiteSpace(settings.Text))settings.Text=Arguments[pick.SelectedIndex];int shown=pick.SelectedIndex;pick.SelectedIndexChanged+=(s,e)=>{if(String.IsNullOrWhiteSpace(settings.Text)||(shown>=0&&shown<Arguments.Length&&settings.Text.Trim()==Arguments[shown]))settings.Text=Arguments[pick.SelectedIndex];shown=pick.SelectedIndex;};} // typed inputs stay; only the sample changes
            if(window){
                var add=ButtonAt(f,"Görsel seç…",14,247,DialogResult.None);
                var remove=ButtonAt(f,"Görseli kaldır",132,247,DialogResult.None);
                add.Click+=(s,e)=>{using(var file=new OpenFileDialog{Filter="PNG ve JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"})if(file.ShowDialog(f)==DialogResult.OK){
                    try{if(new FileInfo(file.FileName).Length>1000000)throw new FormatException("Görsel en fazla 1 MB olabilir.");using(var img=Image.FromFile(file.FileName))picture=Convert.ToBase64String(File.ReadAllBytes(file.FileName));add.Text="Görseli değiştir";}
                    catch(Exception ex){MessageBox.Show(f,ex.Message,"Görsel açılamadı");}
                }};remove.Click+=(s,e)=>{picture="";add.Text="Görsel seç…";};
            }
            if(box.Kind==Shape.Start){Action show=()=>settings.Enabled=pick.SelectedIndex==0;pick.SelectedIndexChanged+=(s,e)=>show();show();}
            int bottom=function?252:window?247:174;
            // "Kendim yazacağım": a Function's own formula, or statements a Start or Window runs before its own work; any length
            var own=new TextBox{Text=Regex.Replace(box.Custom??"","\r?\n","\r\n"),Left=14,Width=465,Height=96,Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,MaxLength=0};
            var ownLabel=new Label{Left=14,Width=465,Height=20,Text=function?"Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)":"Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)"};
            int checkTop=window?bottom+36:bottom;
            var ownCheck=function?null:new CheckBox{Text="Kendim yazacağım",Left=14,Top=checkTop,Width=300,Checked=!String.IsNullOrWhiteSpace(box.Custom)};
            f.Controls.Add(ownLabel);f.Controls.Add(own);if(ownCheck!=null)f.Controls.Add(ownCheck);
            var ok=ButtonAt(f,"Uygula",367,bottom,DialogResult.OK);var cancel=ButtonAt(f,"Vazgeç",249,bottom,DialogResult.Cancel);
            f.AcceptButton=ok;f.CancelButton=cancel;
            Func<bool> ownShown=()=>function?pick.SelectedIndex==OwnFormula:ownCheck.Checked;
            Action layout=()=>{
                bool shown=ownShown();int y=function?bottom:checkTop+28;
                ownLabel.Top=y;own.Top=y+22;ownLabel.Visible=own.Visible=shown;
                ok.Top=cancel.Top=shown?y+128:function?y:y+4;f.ClientSize=new Size(495,ok.Top+46);
            };
            if(function)pick.SelectedIndexChanged+=(s,e)=>layout();else ownCheck.CheckedChanged+=(s,e)=>layout();
            layout();
            if(f.ShowDialog(owner)!=DialogResult.OK)return;
            string action=function?pick.SelectedIndex.ToString():window?new[]{"","text","click"}[pick.SelectedIndex]:new[]{"","zero","message"}[pick.SelectedIndex];
            string custom=ownShown()?own.Text.Trim():"";
            modify(()=>{box.Label=label.Text;box.ActionId=action;if(pick.SelectedIndex==0 || function||window)box.Settings=settings.Text.Trim();else box.Settings="";if(variable!=null)box.Rule=variable.Text.Trim();box.Picture=picture;box.Custom=custom;});
        }
    }
    public static string WindowInput(IWin32Window owner,Box box){
        using(var f=Dialog(String.IsNullOrWhiteSpace(box.Label)?"Veri girişi":box.Label.Replace('\n',' '),String.IsNullOrEmpty(box.Picture)?163:340)){
            string prompt=String.IsNullOrWhiteSpace(box.Settings)?"Devam etmek için değer gir.":box.Settings;
            TextBox field=TextField(f,prompt,"",14);
            if(box.ActionId=="click"){field.Text="1";field.Visible=false;}
            if(!String.IsNullOrEmpty(box.Picture)){
                using(var bytes=new MemoryStream(Convert.FromBase64String(box.Picture)))
                using(var img=Image.FromStream(bytes))
                using(var preview=new Bitmap(img)){
                    f.Controls.Add(new PictureBox{Image=preview,Left=14,Top=70,Width=465,Height=205,SizeMode=PictureBoxSizeMode.Zoom});
                    return ShowWindow(f,owner,field,box,294);
                }
            }
            return ShowWindow(f,owner,field,box,109);
        }
    }
    static string ShowWindow(Form f,IWin32Window owner,TextBox field,Box box,int y){
        var go=ButtonAt(f,"Devam et",367,y,DialogResult.OK);f.AcceptButton=go;
        f.CancelButton=ButtonAt(f,"Vazgeç",249,y,DialogResult.Cancel);
        go.Click+=(s,e)=>{double value;if(!Engine.ReadsText(box) && !Engine.ReadNumber(field.Text,out value)){f.DialogResult=DialogResult.None;MessageBox.Show(f,"Geçerli bir sayı gir.");field.Focus();}};
        return f.ShowDialog(owner)==DialogResult.OK?field.Text:null;
    }
    public const int OwnFormula=14; // "Kendim yazacağım": Box.Custom is the formula, its inputs are a, b, c...
    // The formula with every input written in place of its letter (a the first input, b the second, ...), outside quoted text;
    // a word followed by ( or [ is a function or an array, so it stays. A letter with no input is a variable of the chart.
    // Splits the inputs at ';' but not inside quotes ("x;y";2 is two inputs); an empty input stays, so its number is right.
    internal static string[] Inputs(string s){
        var list=new List<string>();var cur=new StringBuilder();char q='\0';
        foreach(char c in s){if((c=='"'||c=='\'')&&(q=='\0'||q==c))q=q=='\0'?c:'\0';else if(c==';'&&q=='\0'){list.Add(cur.ToString().Trim());cur.Clear();continue;}cur.Append(c);}
        list.Add(cur.ToString().Trim());return list.ToArray();
    }
    internal static string OwnExpression(Box box){
        string formula=(box.Custom??"").Replace("\r"," ").Replace("\n"," ").Trim(); // one expression, however many lines it takes
        if(formula.Length==0)throw new FormatException("Fonksiyonun formülünü yaz. Örnek: a ^ 2 + b * 3");
        string settings=(box.Settings??"").Trim();
        string[] inputs=settings.Length==0?new string[0]:Inputs(settings);
        var sb=new StringBuilder();char q='\0';
        for(int i=0;i<formula.Length;){
            char c=formula[i];
            if((c=='"'||c=='\'')&&(q=='\0'||q==c)){q=q=='\0'?c:'\0';sb.Append(c);i++;continue;}
            if(q!='\0'||!(char.IsLetter(c)||c=='_')||(i>0&&(char.IsLetterOrDigit(formula[i-1])||formula[i-1]=='_'))){sb.Append(c);i++;continue;}
            int j=i;while(j<formula.Length&&(char.IsLetterOrDigit(formula[j])||formula[j]=='_'))j++;
            int k=j;while(k<formula.Length&&char.IsWhiteSpace(formula[k]))k++;
            bool named=k<formula.Length&&(formula[k]=='('||formula[k]=='[');
            int at=j-i==1&&c>='a'&&c<='z'?c-'a':-1;
            if(at>=0&&at<inputs.Length&&!named){
                string input=inputs[at];
                if(input.Length==0)throw new FormatException("Fonksiyonun "+(at+1)+". girdisi boş.");
                if(Regex.IsMatch(input,@"^-?\d+,\d+$"))input=input.Replace(',','.'); // 2,5 is a number here too, not two arguments
                sb.Append(Regex.IsMatch(input,@"^(?:""[^""]*""|'[^']*'|[\p{L}_][\p{L}\p{Nd}_]*|\d+(?:\.\d+)?)$")?input:"("+input+")");
            }
            else sb.Append(formula,i,j-i);
            i=j;
        }
        return sb.ToString();
    }
    public static string Function(Box box,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        int type;if(!int.TryParse(box.ActionId,out type)||type<0||type>=Functions.Length)throw new FormatException("Fonksiyon şeklinden bir işlem seç.");
        string key=String.IsNullOrWhiteSpace(box.Rule)?"sonuc":box.Rule;Engine.CheckName(key);
        if(type==OwnFormula)return Engine.ApplyCurrent(key+" = "+OwnExpression(box),numbers,texts); // as an assignment: numbers, text and true/false alike
        string[] a=Inputs(box.Settings??""); // "a;b" stays one input
        Func<int,double> num=i=>{if(i>=a.Length)throw new FormatException("Fonksiyonun girdileri eksik.");return Arithmetic.Value(a[i],numbers);};
        Func<string> text=()=>TextInput(a[0],numbers,texts); // only the text functions read it
        double result=0;string output=null;
        switch(type){
            case 0:result=Finite(Math.Pow((double)num(0),(double)num(1)));break;
            case 1:result=Finite(Math.Sqrt((double)num(0)));break;
            case 2:result=Finite(Math.Log10((double)num(0)));break;
            case 3:output=DateTime.Today.ToString("dd.MM.yyyy");break;
            case 4:output=text().ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));break;
            case 5:result=text().Length;break;
            case 6:case 7:var target=num(0);var data=a.Skip(1).Select(x=>Arithmetic.Value(x,numbers)).ToArray();result=Search(data,target,type==7);break;
            case 11:if(!Engine.ReadNumber(text(),out result))throw new FormatException("Metin bir sayıya dönüştürülemedi.");result=Arithmetic.R(result);break;
            default:var list=a.Select(x=>Arithmetic.Value(x,numbers)).ToArray();Sort(list,type);output=String.Join("; ",list.Select(Engine.Number));break;
        }
        if(output!=null){texts[key]=output;numbers.Remove(key);}else{result=Engine.FitCurrent(key,result);numbers[key]=result;texts.Remove(key);output=Engine.Number(result);} // an Integer target keeps the whole part
        return key+" = "+output;
    }
    // The text a text function works on: a text variable, quoted text ("a" + "b", 'abc') or the words as typed (merhaba); a number variable is an error.
    // The Flowgorithm export reads it the same way (Formats: case 5).
    static string TextInput(string s,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        string t;if(texts.TryGetValue(s,out t))return t;
        if(s.IndexOf('[')>0 && Engine.TextElement(s,numbers,texts,out t))return t; // t[i]: an element of a text array
        if(s.IndexOf('[')>0){string array=s.Substring(0,s.IndexOf('[')).Trim()+"[";if(numbers.Keys.Any(k=>k.StartsWith(array,StringComparison.OrdinalIgnoreCase)))throw new FormatException(s+" bir sayı dizisinin elemanı. Bu fonksiyon metin ister.");}
        if(s.StartsWith("\"")||s.StartsWith("'")){if(!Engine.TextOf(s,numbers,texts,out t))throw new FormatException("Metin okunamadı: "+s);return t;}
        if(numbers.ContainsKey(s))throw new FormatException(s+" bir sayı. Bu fonksiyon metin ister: \"metin\" ya da bir metin değişkeni yaz.");
        return s.Trim('"');
    }
    static double Finite(double value){if(Double.IsNaN(value)||Double.IsInfinity(value))throw new FormatException("Bu sayı için işlem tanımlı değil.");return Arithmetic.R(value);} // 15 digits, as every number (Arithmetic.R)
    static int Search(double[] items,double target,bool binary){
        if(!binary)return Array.IndexOf(items,target);
        for(int i=1;i<items.Length;i++)if(items[i-1]>items[i])throw new FormatException("İkili arama için liste küçükten büyüğe sıralanmalı.");
        int lo=0,hi=items.Length-1;while(lo<=hi){int mid=lo+(hi-lo)/2;if(items[mid]==target)return mid;if(items[mid]<target)lo=mid+1;else hi=mid-1;}return -1;
    }
    static void Swap(double[] a,int i,int j){double t=a[i];a[i]=a[j];a[j]=t;}
    static void Sort(double[] a,int kind){
        if(a.Length>1000)throw new FormatException("En fazla 1.000 değer sırala.");
        if(kind==12){Quick(a,0,a.Length-1);return;}
        if(kind==13){Merge(a,new double[a.Length],0,a.Length);return;}
        for(int i=0;i<a.Length;i++){
            if(kind==8){for(int j=0;j<a.Length-1-i;j++)if(a[j]>a[j+1])Swap(a,j,j+1);}
            else if(kind==9){int min=i;for(int j=i+1;j<a.Length;j++)if(a[j]<a[min])min=j;Swap(a,i,min);}
            else{for(int j=i;j>0 && a[j-1]>a[j];j--)Swap(a,j-1,j);}
        }
    }
    static void Quick(double[] a,int l,int r){
        if(l>=r)return;int i=l,j=r;double pivot=a[l+(r-l)/2];
        while(i<=j){while(a[i]<pivot)i++;while(a[j]>pivot)j--;if(i<=j)Swap(a,i++,j--);}
        Quick(a,l,j);Quick(a,i,r);
    }
    static void Merge(double[] a,double[] tmp,int l,int r){
        if(r-l<2)return;int mid=l+(r-l)/2;Merge(a,tmp,l,mid);Merge(a,tmp,mid,r);
        int i=l,j=mid;for(int k=l;k<r;k++)tmp[k]=(j>=r || (i<mid&&a[i]<=a[j]))?a[i++]:a[j++];
        Array.Copy(tmp,l,a,l,r-l);
    }
    public static string Test(Chart chart,string supplied,string expected){
        var issues=Engine.Problems(chart).Where(i=>!i.Warning).ToList();if(issues.Count>0)return "Şemayı kontrol et: "+issues[0].Text;
        var engine=new Engine(chart.Copy());var inputs=new Queue<string>(supplied.Length==0?new string[0]:supplied.Replace("\r","").Split('\n'));
        var report=new List<string>();
        try{while(!engine.Finished){
            string value=null;if(engine.Input){if(engine.Current.ActionId=="click")value="1";else if(inputs.Count>0)value=inputs.Dequeue();else if(Engine.ReadsText(engine.Current))value="";else throw new FormatException("Bir girdi daha gerekli: "+engine.Current.Label);}
            report.Add((engine.Steps+1)+". "+engine.Step(value));}
            string actual=engine.LatestOutput??"";return ((actual==(expected??""))?"Geçti":"Çıktı farklı") + Environment.NewLine+"Beklenen: "+expected+Environment.NewLine+"Gerçek: "+actual+Environment.NewLine+Environment.NewLine+String.Join(Environment.NewLine,report);
        }catch(Exception ex){return "Hata: "+ex.Message+Environment.NewLine+String.Join(Environment.NewLine,report);} // never close the app from the test dialog
    }
    public static void TestDialog(IWin32Window owner,Chart chart){
        using(var f=Dialog("Test senaryosu",460)){
            var input=TextField(f,"Girdileri sırayla yaz (her satırda bir girdi)","",12);input.Multiline=true;input.Height=68;
            var expected=TextField(f,"Beklenen son çıktı","",110);
            var report=TextField(f,"Test sonucu ve izlenen adımlar","",207);report.Multiline=true;report.ReadOnly=true;report.Height=205;report.ScrollBars=ScrollBars.Vertical;
            var run=ButtonAt(f,"Test et",367,166,DialogResult.None);run.Click+=(s,e)=>report.Text=Test(chart,input.Text,expected.Text);
            f.ShowDialog(owner);
        }
    }
}
}
