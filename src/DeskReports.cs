using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualBasic.FileIO;

internal enum ForumSortMode { ByLevel, ByCount }

internal sealed class ForumView {
    public string Name;
    public List<string[]> Replies;
    public int Graded;
    public int MaxLevel;
    public string Levels;
    public string Latest;
}
internal static class Reports {
    public static bool HasGrade(string[] r) { int n; return int.TryParse(r[8],out n) && n>0; }
    public static List<ForumView> Groups(IEnumerable<string[]> data, ForumSortMode sort = ForumSortMode.ByLevel) {
        var list = data.GroupBy(r=>r[4].Trim()).Select(g=>{
            var grades = g.Where(HasGrade).Select(r=>int.Parse(r[8], CultureInfo.InvariantCulture)).Distinct().OrderBy(n=>n).ToList();
            return new ForumView {
                Name=g.Key, Replies=g.OrderByDescending(r=>r[2],StringComparer.Ordinal).ThenBy(r=>r[0]).ToList(),
                Graded=g.Count(HasGrade), MaxLevel=grades.Count>0?grades[grades.Count-1]:0,
                Latest=g.Max(r=>r[2]), Levels=String.Join("、",grades)
            };
        });
        if (sort == ForumSortMode.ByCount) {
            return list.OrderByDescending(g=>g.Replies.Count)
                .ThenByDescending(g=>g.MaxLevel)
                .ThenByDescending(g=>g.Latest,StringComparer.Ordinal)
                .ThenBy(g=>g.Name,StringComparer.Ordinal).ToList();
        }
        return list.OrderByDescending(g=>g.MaxLevel)
            .ThenByDescending(g=>g.Replies.Count)
            .ThenByDescending(g=>g.Latest,StringComparer.Ordinal)
            .ThenBy(g=>g.Name,StringComparer.Ordinal).ToList();
    }
    public static List<string[]> Read(string path) {
        using(var p=new TextFieldParser(path,Encoding.UTF8,true)) {
            p.SetDelimiters(","); p.TrimWhiteSpace=false;
            string[] h=p.ReadFields();
            if(h==null) throw new InvalidDataException("文件没有表头。");
            bool grouped=h.Contains("发言内容") && h.Contains("发言涉及的吧");
            if(!grouped && !h.Contains("回复内容")) {
                const string suffix="_发言涉及的吧.csv";
                if(path.EndsWith(suffix) && File.Exists(path.Substring(0,path.Length-suffix.Length)+".csv"))
                    return Read(path.Substring(0,path.Length-suffix.Length)+".csv");
                throw new InvalidDataException("请打开含有发言正文的明细或按吧统计 CSV。");
            }
            string[] keys={"回复ID","类型",h.Contains("发言时间（北京时间）")?"发言时间（北京时间）":"时间（北京时间）","作者",
                grouped?"发言涉及的吧":"贴吧","帖子标题",grouped?"发言内容":"回复内容","原帖链接",
                grouped?"公开作者等级":"公开回复中的作者等级",grouped?"等级说明":"等级来源或缺失原因","采集时间（北京时间）"};
            var indices=keys.Select(key=>Array.IndexOf(h,key)).ToArray();
            if(new[]{0,2,4,6,7}.Any(i=>indices[i]<0)) throw new InvalidDataException("明细缺少回复 ID、吧名、正文、发言时间或原帖链接。");
            var seen=new HashSet<string>(); var rows=new List<string[]>();
            while(!p.EndOfData) {
                var v=p.ReadFields();
                if(v==null || v.Length!=h.Length) throw new InvalidDataException("CSV 行列数与表头不一致。");
                var row=indices.Select(i=>i<0?"":Feed.UnescapeCsv(v[i])).ToArray();
                if(grouped && row[4]=="（吧名缺失）") row[4]="";
                if(String.IsNullOrWhiteSpace(row[0])) throw new InvalidDataException("存在缺少回复 ID 的记录。");
                if(seen.Add(row[0])) rows.Add(row);
            }
            return rows;
        }
    }
    public static bool PublicLink(string url) {
        return ThreadUrl(url) != null;
    }
    public static string ThreadUrl(string url) {
        Uri u; long n;
        if (Uri.TryCreate(url,UriKind.Absolute,out u) && u.Scheme=="https" && u.Host=="tieba.baidu.com" &&
            u.IsDefaultPort && u.UserInfo=="" && u.AbsolutePath.StartsWith("/p/") &&
            long.TryParse(u.AbsolutePath.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n>0) {
            return "https://tieba.baidu.com/p/" + n.ToString(CultureInfo.InvariantCulture);
        }
        return null;
    }
}
internal static class WorkbookReport {
    static readonly XNamespace X="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace Rel="http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    static string Col(int i){return ((char)('B'+i)).ToString();}
    static string SafeText(string s) {
        // Separate replies are never merged into a single Excel cell.
        var clean=new StringBuilder();
        for(int i=0;i<s.Length;i++){
            if(Char.IsHighSurrogate(s[i]) && i+1<s.Length && Char.IsLowSurrogate(s[i+1])) {clean.Append(s,i,2);i++;}
            else if(XmlConvert.IsXmlChar(s[i])) clean.Append(s[i]);
        }
        if(clean.Length>32767) throw new InvalidDataException("一条发言或字段超过 Excel 单元格的 32767 字符限制，请使用原始 CSV 查看完整内容。");
        return clean.ToString();
    }
    static XElement Cell(string address,string style,object value) {
        var c=new XElement(X+"c",new XAttribute("r",address),new XAttribute("s",style));
        if(value is int || value is double) c.Add(new XElement(X+"v",Convert.ToString(value,CI)));
        else if(value!=null) c.Add(new XAttribute("t","inlineStr"),new XElement(X+"is",
            new XElement(X+"t",new XAttribute(XNamespace.Xml+"space","preserve"),SafeText(value.ToString()))));
        return c;
    }
    static object Date(string s) {
        DateTime d;
        if(DateTime.TryParseExact(s,"yyyy-MM-dd HH:mm:ss",CI,DateTimeStyles.None,out d) && d.Year>=1900) return d.ToOADate();
        return String.IsNullOrEmpty(s)?null:s;
    }
    static void Replace(ZipArchive zip,string path,XDocument doc) {
        var old=zip.GetEntry(path); if(old!=null)old.Delete();
        using(var output=zip.CreateEntry(path,CompressionLevel.Optimal).Open()) doc.Save(output);
    }
    static XElement Formula(string address,string style,string formula,int value) {
        return new XElement(X+"c",new XAttribute("r",address),new XAttribute("s",style),
            new XElement(X+"f",formula),new XElement(X+"v",value));
    }
    public static void Save(string path,List<string[]> rows,ForumSortMode sort = ForumSortMode.ByLevel) {
        if(rows.Count>1048571) throw new InvalidDataException("数据超过单个 Excel 工作表的行数上限。");
        var groups=Reports.Groups(rows, sort);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var template=Assembly.GetExecutingAssembly().GetManifestResourceStream("DeskTemplate.xlsx"))
            using(var f=new FileStream(tmp,FileMode.CreateNew)) {
                template.CopyTo(f);
                using(var zip=new ZipArchive(f,ZipArchiveMode.Update,true)){
                    Sheet(zip,1,groups,rows.Count,sort);
                    Sheet(zip,2,groups,rows.Count,sort);
                }
            }
            if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    static void Sheet(ZipArchive zip,int sheet,List<ForumView> groups,int count,ForumSortMode sort) {
        string path="xl/worksheets/sheet"+sheet+".xml"; XDocument doc;
        using(var stream=zip.GetEntry(path).Open()) doc=XDocument.Load(stream);
        var root=doc.Root; var body=root.Element(X+"sheetData"); bool detail=sheet==2;
        var samples=body.Elements(X+"row").Where(r=>(int)r.Attribute("r")>=6).ToList();
        var styles=samples.Select(r=>r.Elements(X+"c").Select(c=>(string)c.Attribute("s")??"0").ToArray()).ToArray();
        samples.Remove();
        int rowNum=6;
        var hyperlinks=new XElement(X+"hyperlinks"); var relationships=new XElement(Rel+"Relationships");
        int nGrade=groups.Sum(g=>g.Graded);
        string sortLabel=sort==ForumSortMode.ByCount?"按发言数排序":"按吧等级排序";
        var subtitle=body.Elements(X+"row").First(r=>(int)r.Attribute("r")==3).Elements(X+"c").First();
        subtitle.ReplaceWith(Cell("B3",(string)subtitle.Attribute("s")??"0",detail?
            "发言明细（"+sortLabel+"）   /   按列筛选可查看单个吧或缺失等级的回复":
            String.Format("按吧汇总（{0}）   /   {1} 条回复     {2} 个吧     {3} 条有等级",sortLabel,count,groups.Count(g=>g.Name!=""),nGrade)));
        foreach(var group in groups) {
            if(!detail) {
                var st=styles[(rowNum-6)%2];
                var r=new XElement(X+"row",new XAttribute("r",rowNum),new XAttribute("ht",21),new XAttribute("customHeight",1));
                string fRange="'发言明细'!$B$6:$B$"+(count+5), levelRange="'发言明细'!$D$6:$D$"+(count+5);
                r.Add(Cell("B"+rowNum,st[0],group.Name),Formula("C"+rowNum,st[1],"SUMPRODUCT(--EXACT("+fRange+",B"+rowNum+"))",group.Replies.Count),
                    Formula("D"+rowNum,st[2],"SUMPRODUCT(--EXACT("+fRange+",B"+rowNum+"),--ISNUMBER("+levelRange+"))",group.Graded),
                    Formula("E"+rowNum,st[3],"C"+rowNum+"-D"+rowNum,group.Replies.Count-group.Graded),
                    Cell("F"+rowNum,st[4],group.Levels),Cell("G"+rowNum,st[5],Date(group.Latest)));
                body.Add(r);rowNum++;continue;
            }
            foreach(var reply in group.Replies){
                var st=styles[(rowNum-6)%2];
                double units=0;int lines=0;
                foreach(string line in reply[6].Replace("\r","").Split('\n')) {
                    units=line.Sum(ch=>ch>255?1.85:1.0);lines+=Math.Max(1,(int)Math.Ceiling(units/72));
                }
                var r=new XElement(X+"row",new XAttribute("r",rowNum),new XAttribute("ht",Math.Min(409,Math.Max(24,lines*16+5))),new XAttribute("customHeight",1));
                object grade=Reports.HasGrade(reply)?(object)Int32.Parse(reply[8]):null;
                bool link=Reports.PublicLink(reply[7]);
                object[] values={reply[4],Date(reply[2]),grade,reply[6],link?"查看原帖":reply[7],reply[1],reply[3],reply[5],reply[9],Date(reply[10]),reply[0]};
                for(int i=0;i<values.Length;i++)r.Add(Cell(Col(i)+rowNum,st[i],values[i]));
                if(link){
                    string id="rId"+rowNum;
                    hyperlinks.Add(new XElement(X+"hyperlink",new XAttribute("ref","F"+rowNum),new XAttribute(R+"id",id)));
                    relationships.Add(new XElement(Rel+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/hyperlink"),
                        new XAttribute("Target",reply[7]),new XAttribute("TargetMode","External")));
                }
                body.Add(r);rowNum++;
            }
        }
        var view=root.Element(X+"sheetViews").Element(X+"sheetView"); view.SetAttributeValue("showGridLines","0");
        view.Elements(X+"pane").Remove(); view.Elements(X+"selection").Remove();
        view.AddFirst(new XElement(X+"pane",new XAttribute("xSplit",2),new XAttribute("ySplit",5),
            new XAttribute("topLeftCell","C6"),new XAttribute("activePane","bottomRight"),new XAttribute("state","frozen")));
        var filter=new XElement(X+"autoFilter",new XAttribute("ref","B5:"+(detail?"L":"G")+(rowNum-1)));
        body.AddAfterSelf(filter);
        if(hyperlinks.HasElements){filter.AddAfterSelf(hyperlinks);Replace(zip,"xl/worksheets/_rels/sheet2.xml.rels",new XDocument(relationships));}
        Replace(zip,path,doc);
    }
}
