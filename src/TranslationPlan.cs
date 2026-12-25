using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace QingJie {
// Keep the original line numbers so that a bilingual selection can be translated
// in two model batches without breaking copy, selection or the picture overlay.
internal sealed class TranslationPlan {
    const string Han=@"[\u3400-\u9fff]";
    const string Latin=@"[A-Za-z]";
    const string Number=@"[0-9]+(?:[,\.][0-9]+)*";
    // Never substitute marker strings: the model can translate or drop a marker.
    // Try the whole sentence first. If a literal is lost, only translate the gaps.
    static readonly Regex Literal=new Regex(
        @"(?:https?://|www\.)[a-z0-9:/?#@!$&'()*+,;=%._~-]*[a-z0-9/#=_~%-]"+
        @"|(?<![a-z0-9_.+-])[a-z0-9_.+-]+@[a-z0-9.-]+\.[a-z]{2,}"+
        @"|[a-z]:\\[^\s，。！？；""<>|]+"+
        @"|(?:(?:ctrl|shift|alt|win)\s*\+\s*)+[a-z0-9]+"+
        @"|(?<![a-z0-9])[a-z][a-z0-9]*[-_][a-z0-9_-]*[0-9][a-z0-9_-]*"+
        @"|(?<![a-z0-9])v?[0-9]+(?:[.:-][0-9]+){2,}"+
        @"|(?<![a-z0-9])(?=[a-z0-9]*[0-9])[a-z][a-z0-9]*"+
        @"|[0-9]{1,2}:[0-9]{2}"+
        @"|(?:[$€£¥￥]\s*"+Number+@"|"+Number+@"\s*元(?=$|[\s.,:;!/?，。：；！？、）]))"+
        @"|[0-9]+(?:[,.][0-9]+)+|[0-9]{3,}",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly Regex OutputLiteral=new Regex(Number+@"\s+yuan\b|"+Literal.ToString(),
        Literal.Options,Literal.MatchTimeout);
    static readonly Regex Status=new Regex(@"^(Download|Upload|Installation|Update|Backup|Sync) complete(?=$|[.!])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    readonly List<Row> work=new List<Row>();
    readonly string[] output;
    readonly IList<Rectangle> boxes;
    readonly bool englishDefault;
    sealed class Row {
        internal int Index,Count;
        internal bool English;
        internal string Text;
    }
    internal static bool IsEnglish(string text){
        string prose=Literal.Replace(text," ");
        int zh=Regex.Matches(prose,Han).Count;
        if(zh==0)return Regex.IsMatch(prose,Latin);
        // A product name or shortcut inside a Chinese sentence isn't a sentence.
        MatchCollection words=Regex.Matches(prose,@"[A-Za-z]{2,}");
        return words.Count>=2&&Regex.Matches(prose,Latin).Count>zh*2;
    }
    static string Preserve(string token,bool english){
        if(!english&&char.IsDigit(token[0])&&token.EndsWith("元",StringComparison.Ordinal))
            return token.Substring(0,token.Length-1).TrimEnd()+" yuan";
        return token;
    }
    static string Prepare(string text,bool english){
        if(english)return Status.Replace(text,"$1 completed");
        return Literal.Replace(text,m=>Preserve(m.Value,english));
    }
    static bool Intact(string text,string result,bool english){
        // Compare whole tokens. A URL, order ID or amount may survive verbatim
        // as the prefix of a different value, e.g. 09:30 versus 09:30:59.
        MatchCollection expected=Literal.Matches(text);
        if(expected.Count==0)return true;
        MatchCollection actual=OutputLiteral.Matches(result);
        if(expected.Count!=actual.Count)return false;
        for(int i=0;i<expected.Count;i++)
            if(Preserve(expected[i].Value,english)!=actual[i].Value)return false;
        return true;
    }
    static bool CanTranslate(string text,bool english){
        return Regex.IsMatch(Literal.Replace(text," "),english?Latin:Han);
    }
    internal TranslationPlan(IList<string> lines,bool? direction=null,IList<Rectangle> layout=null){
        output=new string[lines.Count];
        englishDefault=direction??false;
        boxes=layout!=null&&layout.Count==lines.Count?layout:null;
        for(int i=0;i<lines.Count;i++)output[i]=lines[i].TrimEnd('\r','\n');
        for(int i=0;i<output.Length;i++){
            string line=output[i].Trim();
            if(line.Length==0)continue;
            bool en=direction??IsEnglish(line);
            // "Save as" is a menu action, not the start of a longer sentence.
            if(en&&Regex.IsMatch(line,@"^save as(?:\.\.\.|…)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
                englishDefault=true;
                output[i]=output[i].Replace(line,line.Length>7?"另存为…":"另存为");continue;
            }
            if(!CanTranslate(line,en)){
                if(!en)output[i]=Prepare(output[i],false);
                continue;
            }
            var item=new Row{English=en,Index=i,Count=1,Text=line};
            while(boxes!=null&&i+1<output.Length&&item.Count<4&&item.Text.Length<320&&Wrap(i,en)){
                string next=output[++i].Trim();
                if(en&&item.Text.EndsWith("-",StringComparison.Ordinal))item.Text=item.Text.Substring(0,item.Text.Length-1);
                else if(en)item.Text+=" ";
                item.Text+=next;
                item.Count++;
            }
            work.Add(item);
        }
    }
    // Only join confident soft wraps in an image. Lists, headers, independent
    // text selections and rows with a terminal punctuation mark stay separate.
    bool Wrap(int index,bool english){
        Rectangle a=boxes[index],b=boxes[index+1];
        int h=Math.Max(a.Height,b.Height);
        if(h<5||Math.Min(a.Height,b.Height)<h*.72||Math.Abs(a.Left-b.Left)>h*.85||
            b.Top<a.Bottom-h*.1||b.Top>a.Bottom+h*.9||a.Width<h*9||b.Width>a.Width*1.2)return false;
        string before=output[index].Trim(),after=output[index+1].Trim();
        if(before.Length<10||after.Length==0||Regex.IsMatch(before,@"[.!?。！？：:；;…]$")||
            IsEnglish(after)!=english||Literal.IsMatch(before)||Literal.IsMatch(after))return false;
        if(!english)return Regex.IsMatch(before,@"[，、]$")&&Regex.IsMatch(after,"^"+Han);
        return Regex.IsMatch(after,@"^[a-z]")&&Regex.IsMatch(before,@"[a-zA-Z,\-]$");
    }
    bool Put(Row row,string result){
        if(row.Count==1){
            int prefix=output[row.Index].Length-output[row.Index].TrimStart().Length;
            int end=output[row.Index].TrimEnd().Length;
            output[row.Index]=output[row.Index].Substring(0,prefix)+result+output[row.Index].Substring(end);
            return true;
        }
        // Redistribute by available width. Avoid splitting words, surrogate pairs
        // or punctuation from the preceding Chinese phrase.
        int total=0;
        for(int i=0;i<row.Count;i++)total+=boxes[row.Index+i].Width;
        var parts=new string[row.Count];
        for(int i=0;i<row.Count-1;i++){
            int w=boxes[row.Index+i].Width;
            float target=(float)result.Length*w/Math.Max(1,total);
            int best=-1;float cost=float.MaxValue;
            foreach(int k in StringInfo.ParseCombiningCharacters(result)){
                if(k==0||"。，！？、；：,.:;!?)]）".IndexOf(result[k])>=0)continue;
                if(!char.IsWhiteSpace(result[k])&&result[k]<0x2e80&&result[k-1]<0x2e80)continue;
                float delta=Math.Abs(k-target);
                if("，、：；".IndexOf(result[k-1])>=0)delta-=2;
                if(delta<cost){best=k;cost=delta;}
            }
            if(best<1)return false;
            parts[i]=result.Substring(0,best).Trim();
            result=result.Substring(best).Trim();
            total-=w;
        }
        parts[row.Count-1]=result;
        if(Array.Exists(parts,string.IsNullOrWhiteSpace))return false;
        Array.Copy(parts,0,output,row.Index,parts.Length);
        return true;
    }
    static string JoinFragments(string source,bool english,Dictionary<string,string> pieces){
        var result=new StringBuilder();
        int start=0;
        foreach(Match m in Literal.Matches(source)){
            AppendGap(result,source.Substring(start,m.Index-start),pieces);
            string literal=Preserve(m.Value,english);
            if(!english&&result.Length>0&&char.IsLetterOrDigit(result[result.Length-1]))result.Append(' ');
            result.Append(literal);
            start=m.Index+m.Length;
        }
        AppendGap(result,source.Substring(start),pieces);
        return result.ToString().Trim();
    }
    static void AppendGap(StringBuilder output,string gap,Dictionary<string,string> pieces){
        string key=gap.Trim(),translated;
        if(key.Length==0||!pieces.TryGetValue(key,out translated)){output.Append(gap);return;}
        if(output.Length>0&&(char.IsWhiteSpace(gap[0])||char.IsLetterOrDigit(translated[0])&&translated[0]<128))output.Append(' ');
        output.Append(translated);
        if(char.IsWhiteSpace(gap[gap.Length-1]))output.Append(' ');
    }
    internal async Task<Translation> Execute(Func<bool,List<string>,Task<string[]>> translate){
        int count=0;
        foreach(bool english in new[]{true,false}){
            List<Row> rows=work.FindAll(r=>r.English==english);
            if(rows.Count==0)continue;
            if(english)count+=rows.Count;
            var input=rows.ConvertAll(r=>Prepare(r.Text,english));
            string[] results=await translate(english,input);
            var retry=new List<Row>();
            var pieces=new Dictionary<string,string>();
            for(int i=0;i<rows.Count;i++){
                string value=results[i];
                if(string.IsNullOrWhiteSpace(value))continue;
                if(Intact(rows[i].Text,value,english)&&Put(rows[i],value))continue;
                retry.Add(rows[i]);
                if(rows[i].Count>1){
                    for(int j=0;j<rows[i].Count;j++){
                        string key=output[rows[i].Index+j].Trim();
                        pieces[key]=key;
                    }
                    continue;
                }
                foreach(string gap in Literal.Split(rows[i].Text)){
                    string key=gap.Trim();
                    if(key.Length>0&&CanTranslate(key,english))pieces[key]=key;
                }
            }
            if(pieces.Count>0){
                var keys=new List<string>(pieces.Keys);
                string[] fragments=await translate(english,keys);
                for(int i=0;i<keys.Count;i++)if(!string.IsNullOrWhiteSpace(fragments[i]))pieces[keys[i]]=fragments[i];
            }
            foreach(Row row in retry){
                if(row.Count==1)Put(row,JoinFragments(row.Text,english,pieces));
                else for(int j=row.Index;j<row.Index+row.Count;j++)output[j]=pieces[output[j].Trim()];
            }
        }
        bool fromEnglish=work.Count>0?count*2>=work.Count:englishDefault;
        return new Translation{Lines=output,FromEnglish=fromEnglish};
    }
}
}
