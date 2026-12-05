using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string, object>;

internal static class Feed
{
    private const string Site = "https://tieba.baidu.com";
    private const string AppSite = "https://tiebac.baidu.com";
    private static readonly HttpClient Http = new HttpClient(new HttpClientHandler {
        UseCookies = false, AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    }) { Timeout = TimeSpan.FromSeconds(25) };
    private static readonly object UidLock = new object();
    private static readonly Dictionary<string, ulong> UidCache = new Dictionary<string, ulong>(StringComparer.Ordinal);

    internal static string Field(Map data, string name)
    {
        object value;
        return data != null && data.TryGetValue(name, out value)
            ? Convert.ToString(value, CultureInfo.InvariantCulture) : "";
    }
    private static Map Child(Map data, string key)
    {
        object value;
        return data != null && data.TryGetValue(key, out value) ? value as Map : null;
    }
    internal static Map Parse(string json)
    {
        return new JavaScriptSerializer { MaxJsonLength = 16000000 }.Deserialize<Map>(json);
    }
    private static async Task<Map> Read(string url, CancellationToken token)
    {
        using (var response = await Http.GetAsync(url, token)) {
            if ((int)response.StatusCode == 429 || (int)response.StatusCode == 403)
                throw new IOException("贴吧限制了访问（HTTP " + (int)response.StatusCode + "），请稍后再试。");
            response.EnsureSuccessStatusCode();
            var body = (await response.Content.ReadAsStringAsync()).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            if (!body.StartsWith("{")) throw new IOException("贴吧返回了验证页面或其他非数据页面。");
            return Parse(body);
        }
    }
    internal static string[] Target(string input)
    {
        string value = input.Trim(), key = "un";
        if (value.StartsWith("tieba.baidu.com/", StringComparison.OrdinalIgnoreCase)) value = "https://" + value;
        if (value.Contains("://")) {
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Host != "tieba.baidu.com" ||
                (uri.Scheme != "https" && uri.Scheme != "http") ||
                uri.AbsolutePath.TrimEnd('/') != "/home/main")
                throw new ArgumentException("请粘贴贴吧网页版个人主页链接，或输入百度用户名。");
            var query = HttpUtility.ParseQueryString(uri.Query);
            key = String.IsNullOrWhiteSpace(query["id"]) ? "un" : "id";
            value = query[key] ?? "";
        } else if (value.StartsWith("tb.", StringComparison.Ordinal)) key = "id";
        if (String.IsNullOrWhiteSpace(value) || value.Length > 250 || value.Any(Char.IsControl))
            throw new ArgumentException("请输入含 id 或 un 的个人主页链接，或输入百度用户名。");
        return new[] {key, value};
    }
    private static string Portrait(string value) { return value.Split('?')[0]; }
    private static async Task<byte[]> PostProto(string path, int cmd, byte[] payload, CancellationToken token)
    {
        var prefix = Encoding.ASCII.GetBytes("---*endfield-\r\nContent-Disposition: form-data; name=\"data\"; filename=\"file\"\r\n\r\n");
        var suffix = Encoding.ASCII.GetBytes("\r\n---*endfield---\r\n");
        var bodyBytes = prefix.Concat(payload).Concat(suffix).ToArray();
        using (var msg = new HttpRequestMessage(HttpMethod.Post, AppSite + path + "?cmd=" + cmd)) {
            msg.Content = new ByteArrayContent(bodyBytes);
            msg.Content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=-*endfield-");
            msg.Headers.Add("x_bd_data_type", "protobuf");
            using (var res = await Http.SendAsync(msg, token)) {
                int status = (int)res.StatusCode;
                if (status == 429 || status == 403 || status == 401)
                    throw new IOException("贴吧限制了访问（HTTP " + status + "），请稍后再试。");
                res.EnsureSuccessStatusCode();
                byte[] raw = await res.Content.ReadAsByteArrayAsync();
                if (raw.Length == 0) throw new IOException("贴吧未返回数据，请稍后再试。");
                if (raw[0] == '<' || (res.Content.Headers.ContentType != null && res.Content.Headers.ContentType.MediaType == "text/html"))
                    throw new IOException("贴吧返回了验证页面或其他非数据页面。");
                return raw;
            }
        }
    }
    private static async Task<ulong> ResolveUid(string portrait, CancellationToken token)
    {
        lock (UidLock) {
            ulong cached;
            if (UidCache.TryGetValue(portrait, out cached) && cached > 0) return cached;
        }
        byte[] raw = await PostProto("/c/u/user/profile", 303012, ProtoFields.ProfileRequest(portrait), token);
        var root = new ProtoFields(raw);
        var error = root.Child(1);
        if (error.Number(1) != 0)
            throw new IOException("贴吧返回错误 " + error.Number(1) + " " + error.Text(2));
        var user = root.Child(2).Child(1);
        ulong priv = user.Child(45).Number(4);
        if (priv != 0 && priv != 1)
            throw new IOException("该账号的发言列表未公开。");
        ulong uid = user.Number(2);
        if (uid == 0)
            throw new IOException("未能识别账号编号，请确认个人主页链接或用户名是否正确。");
        lock (UidLock) { UidCache[portrait] = uid; }
        return uid;
    }
    internal static async Task<string> Resolve(string[] target, CancellationToken token)
    {
        if (target[0] == "id" && target[1].StartsWith("tb.", StringComparison.Ordinal)) return Portrait(target[1]);
        try {
            var result = await Read(Site + "/home/get/panel?" + target[0] + "=" + Uri.EscapeDataString(target[1]), token);
            string id = Field(Child(result, "data"), "portrait");
            if (Field(result, "no") == "0" && !String.IsNullOrWhiteSpace(id)) return Portrait(id);
        } catch (OperationCanceledException) { throw; }
        catch (IOException) {}
        catch (HttpRequestException) {}
        if (target[0] == "un") {
            var uj = await Read(Site + "/i/sys/user_json?un=" + Uri.EscapeDataString(target[1]) + "&ie=utf-8", token);
            var creator = Child(uj, "creator");
            string p = Portrait(Field(creator, "portrait"));
            if (String.IsNullOrWhiteSpace(p)) p = Portrait(Field(creator, "itieba_portrait"));
            ulong uid;
            if (!String.IsNullOrWhiteSpace(p)) {
                if (UInt64.TryParse(Field(uj, "id"), NumberStyles.None, CultureInfo.InvariantCulture, out uid) && uid > 0) {
                    lock (UidLock) { UidCache[p] = uid; }
                }
                return p;
            }
        }
        throw new IOException("未能识别账号，请复制网页版个人主页中带 id 的链接。");
    }
    internal static async Task<Map> Page(string id, int page, CancellationToken token)
    {
        // Client protobuf userpost feed (cmd=303002), matching aiotieba get_user_posts.
        ulong uid = await ResolveUid(id, token);
        byte[] raw = await PostProto("/c/u/feed/userpost", 303002, ProtoFields.UserPostRequest(uid, page, 20), token);
        var root = new ProtoFields(raw);
        var error = root.Child(1);
        ulong errNo = error.Number(1);
        if (errNo != 0) {
            string errMsg = error.Text(2);
            if (new[] { "隐藏", "隐私", "未公开", "无权限" }.Any(s => errMsg.Contains(s)))
                throw new IOException("该账号的发言列表未公开。");
            return new Map {
                { "error_code", errNo.ToString(CultureInfo.InvariantCulture) },
                { "error_msg", errMsg }
            };
        }
        var dataNode = root.Child(2);
        var list = new List<object>();
        foreach (var item in dataNode.Children(1)) {
            ulong tid = item.Number(2);
            ulong topPid = item.Number(3);
            string fname = item.Text(6);
            string title = item.Text(7);
            if (title.StartsWith("回复：", StringComparison.Ordinal)) title = title.Substring(3);
            string nameShow = item.Text(35);
            if (String.IsNullOrWhiteSpace(nameShow)) nameShow = item.Text(10);
            string portrait = Portrait(item.Text(19));
            if (String.IsNullOrWhiteSpace(portrait) && item.Number(18) == uid) portrait = id;
            foreach (var sub in item.Children(8)) {
                ulong pid = sub.Number(4);
                if (pid == 0) continue;
                ulong subTime = sub.Number(2);
                if (subTime == 0) subTime = item.Number(5);
                bool nested = sub.Number(3) == 1;
                var parts = new List<object>();
                foreach (var ab in sub.Children(1)) {
                    ulong abType = ab.Number(1);
                    string abText = ab.Text(2);
                    string abLink = ab.Text(3);
                    string abSrc = ab.Text(4);
                    string abUn = ab.Text(5);
                    if (!String.IsNullOrEmpty(abSrc)) {
                        parts.Add(new Map { { "type", "3" }, { "origin_src", abSrc } });
                    } else if (abType == 1) {
                        parts.Add(new Map { { "type", "1" }, { "text", abText }, { "link", abLink } });
                    } else if (abType == 2 || abType == 11) {
                        parts.Add(new Map { { "type", "2" }, { "c", abText } });
                    } else if (abType == 5) {
                        parts.Add(new Map { { "type", "5" }, { "link", !String.IsNullOrEmpty(abLink) ? abLink : abText } });
                    } else if (abType == 10) {
                        parts.Add(new Map { { "type", "10" } });
                    } else {
                        parts.Add(new Map { { "type", abType.ToString(CultureInfo.InvariantCulture) }, { "text", !String.IsNullOrEmpty(abText) ? abText : abUn } });
                    }
                }
                ulong quoteId = (nested && topPid > 0 && topPid != pid) ? topPid : 0;
                list.Add(new Map {
                    { "type", nested ? "3" : "2" },
                    { "private", "0" },
                    { "thread_info", new Map {
                        { "tid", tid.ToString(CultureInfo.InvariantCulture) },
                        { "fname", fname },
                        { "title", title },
                        { "is_deleted", "0" }
                    } },
                    { "post_info", new Map {
                        { "id", pid.ToString(CultureInfo.InvariantCulture) },
                        { "time", subTime.ToString(CultureInfo.InvariantCulture) },
                        { "quote_id", quoteId.ToString(CultureInfo.InvariantCulture) },
                        { "content", parts },
                        { "author", new Map {
                            { "portrait", portrait },
                            { "name_show", nameShow },
                            { "level_id", "0" }
                        } }
                    } }
                });
            }
        }
        return new Map {
            { "error_code", "0" },
            { "data", new Map {
                { "has_more", list.Count > 0 ? "1" : "0" },
                { "list", list }
            } }
        };
    }
    private static string Body(Map post)
    {
        var parts = post.ContainsKey("content") ? post["content"] as IList : null;
        if (parts == null) throw new IOException("回复正文格式有变化。");
        var text = new StringBuilder();
        foreach (var item in parts) {
            var part = item as Map;
            var s = Field(part, "text");
            switch (Field(part, "type")) {
                case "2": case "11": s = Field(part, "c"); if (s == "") s = "[表情]"; break;
                case "20": case "3": s = "[图片]" + Field(part,"origin_src"); break;
                case "5": s = "[视频]" + Field(part,"link"); break;
                case "10": s = "[语音]"; break;
                case "1": var link = Field(part,"link"); if (link != "" && link != s) s += " " + link; break;
                default: if (s == "") s = "[内容片段 " + Field(part,"type") + "]"; break;
            }
            text.Append(s);
        }
        return text.ToString();
    }
    private static bool PositiveId(string v) {
        long n; return Int64.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0;
    }
    internal sealed class Batch {
        public bool More;
        public readonly List<string[]> Rows = new List<string[]>();
        public readonly List<string> PageKeys = new List<string>();
    }
    internal static Batch Extract(Map root, string id)
    {
        if (Field(root,"error_code") != "0") throw new IOException("贴吧返回错误 " +
            Field(root,"error_code") + " " + Field(root,"error_msg"));
        var data = Child(root,"data");
        var more = Field(data,"has_more").ToLowerInvariant();
        if (!new[]{"0","1","true","false"}.Contains(more)) throw new IOException("无法识别分页状态。");
        var batch = new Batch { More = more == "1" || more == "true" };
        var observed = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        object list;
        if (!data.TryGetValue("list", out list) || list == null) {
            return batch;
        }
        var items = list as IList;
        if (items == null) throw new IOException("无法识别回复列表。");
        foreach (var item in items) {
            var row = item as Map;
            var thread = Child(row,"thread_info");
            var post = Child(row,"post_info");
            string type = Field(row,"type"), tid = Field(thread,"tid"), pid = Field(post,"id");
            batch.PageKeys.Add(type + "/" + tid + "/" + pid);
            if (type == "1" || Field(thread,"is_deleted") == "1" ||
                new[]{"1","true"}.Contains(Field(row,"private").ToLowerInvariant())) continue;
            if ((type != "2" && type != "3") || !PositiveId(tid) || !PositiveId(pid))
                throw new IOException("遇到无法识别的回复类型或编号。");
            var author = Child(post,"author");
            var owner = Portrait(Field(author,"portrait"));
            if (owner == "") throw new IOException("贴吧没有返回回复作者，无法核对账号。");
            if (owner != id) continue;
            string priv = Field(Child(author,"priv_sets"),"post");
            if (priv != "" && priv != "0" && priv != "1") throw new IOException("该账号的发言列表未公开。");
            long seconds;
            string date = Int64.TryParse(Field(post,"time"),out seconds) && seconds > 0
                ? new DateTime(1970,1,1).AddSeconds(seconds).AddHours(8).ToString("yyyy-MM-dd HH:mm:ss") : "";
            string parent = Field(post,"quote_id");
            var url = Site + "/p/" + tid + "?pid=" + pid + "#" + pid;
            if (type == "3" && PositiveId(parent)) url = Site + "/p/" + tid + "?pid=" + parent + "&cid=" + pid + "#" + pid;
            int level;
            var rawLevel = Field(author, "level_id");
            bool hasLevel = Int32.TryParse(rawLevel, NumberStyles.None, CultureInfo.InvariantCulture, out level) && level > 0;
            string levelSource = hasLevel ? "公开回复的作者信息" : "主页未提供有效吧等级";
            batch.Rows.Add(new[]{pid, type == "3" ? "楼中楼" : "楼层回复", date, Field(author,"name_show"),
                Field(thread,"fname"), Field(thread,"title"), Body(post), url,
                hasLevel ? level.ToString(CultureInfo.InvariantCulture) : "", levelSource, observed});
        }
        return batch;
    }
    internal static string Csv(IEnumerable<string> values)
    {
        return String.Join(",", values.Select(s => {
            string trimmed = s.TrimStart();
            if (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"","\"\"") + "\"";
        }));
    }

    internal static async Task<int> Export(string id, TextWriter file,
        Func<string,int,CancellationToken,Task<Map>> fetch, Action<int,int> progress,
        CancellationToken token, int interval = 2000, Func<int,bool> continueEmpty = null,
        bool includeLevel = true, Action<List<string[]>> savedPage = null, PublicGrades grades = null)
    {
        var ids = new HashSet<string>();
        var signatures = new HashSet<string>();
        int empty = 0;
        var columns = new List<string> { "回复ID","类型", includeLevel ? "发言时间（北京时间）" : "时间（北京时间）",
            "作者","贴吧","帖子标题","回复内容","原帖链接" };
        if (includeLevel) columns.AddRange(new[]{"公开回复中的作者等级","等级来源或缺失原因","采集时间（北京时间）"});
        file.WriteLine(Csv(columns));
        file.Flush();
        for (int page = 1; ; page++) {
            token.ThrowIfCancellationRequested();
            progress(page,ids.Count);
            var batch = Extract(await fetch(id, page, token),id);
            empty = batch.PageKeys.Count == 0 ? empty + 1 : 0;
            if (empty >= 20 && batch.More) {
                if (continueEmpty == null || !continueEmpty(page))
                    throw new IOException("贴吧连续返回 20 个空页，仍提示还有数据，无法确认末页。");
                empty = 0;
            }
            if (batch.PageKeys.Count > 0 && !signatures.Add(String.Join(",",batch.PageKeys.OrderBy(k => k))) && batch.More)
                throw new IOException("贴吧重复返回已读取的页面。");
            var added = batch.Rows.Where(row => ids.Add(row[0])).ToList();
            if (includeLevel && grades != null)
                await grades.Fill(added,id,token);
            foreach (var row in added) file.WriteLine(Csv(row.Take(columns.Count)));
            file.Flush();
            progress(page,ids.Count);
            if (savedPage != null && added.Count > 0) savedPage(added);
            token.ThrowIfCancellationRequested();
            if (!batch.More) return ids.Count;
            await Task.Delay(interval,token);
        }
    }
}

// Only the fields needed from the public PbFloor reply schema are decoded.
internal sealed class ProtoFields
{
    readonly Dictionary<int,ulong> numbers = new Dictionary<int,ulong>();
    readonly Dictionary<int,List<byte[]>> bytes = new Dictionary<int,List<byte[]>>();
    static ulong ReadNumber(Stream s) {
        ulong n=0;
        for(int shift=0;shift<64;shift+=7) {
            int b=s.ReadByte();
            if(b<0 || (shift==63 && b>1)) throw new InvalidDataException("原帖数据不完整");
            n |= ((ulong)b & 127) << shift;
            if(b<128) return n;
        }
        throw new InvalidDataException("无效的数字字段");
    }
    public ProtoFields(byte[] raw) {
        using(var s=new MemoryStream(raw,false)) {
            while(s.Position<s.Length) {
                ulong tag=ReadNumber(s);
                int key=checked((int)(tag>>3));
                if(key==0) throw new InvalidDataException("无效的字段编号");
                switch(tag&7) {
                    case 0: numbers[key]=ReadNumber(s); break;
                    case 2:
                        ulong size=ReadNumber(s);
                        if(size>(ulong)(s.Length-s.Position)) throw new InvalidDataException("原帖数据不完整");
                        byte[] block=new byte[(int)size]; s.Read(block,0,block.Length);
                        if(!bytes.ContainsKey(key)) bytes[key]=new List<byte[]>();
                        bytes[key].Add(block); break;
                    case 1: case 5:
                        s.Position += (tag&7)==1 ? 8 : 4;
                        if(s.Position>s.Length) throw new InvalidDataException("原帖数据不完整");
                        break;
                    default: throw new InvalidDataException("无法识别原帖数据格式");
                }
            }
        }
    }
    public ulong Number(int key) { ulong v; return numbers.TryGetValue(key,out v)? v:0; }
    byte[] First(int key) { return bytes.ContainsKey(key)?bytes[key][0]:new byte[0]; }
    public ProtoFields Child(int key) { return new ProtoFields(First(key)); }
    public IEnumerable<ProtoFields> Children(int key) {
        if(bytes.ContainsKey(key)) foreach(var b in bytes[key]) yield return new ProtoFields(b);
    }
    public string Text(int key) { return Encoding.UTF8.GetString(First(key)); }
    static byte[] Varint(ulong n) {
        var result=new List<byte>();
        while(n>=128) { result.Add((byte)((n&127)|128)); n>>=7; }
        result.Add((byte)n); return result.ToArray();
    }
    static byte[] Int(int k,ulong n) { return Varint((ulong)(k*8)).Concat(Varint(n)).ToArray(); }
    static byte[] Block(int k,byte[] b) {
        return Varint((ulong)(k*8+2)).Concat(Varint((ulong)b.Length)).Concat(b).ToArray();
    }
    public static byte[] FloorRequest(ulong tid,ulong pid,bool nested) {
        var common=Int(1,2).Concat(Block(2,Encoding.ASCII.GetBytes("22.15.1.0"))).ToArray();
        return Block(1,Int(1,tid).Concat(Int(nested?3:2,pid)).Concat(Int(4,1)).Concat(Block(9,common)).ToArray());
    }
    public static byte[] ProfileRequest(string portrait) {
        var common=Int(1,2).Concat(Block(2,Encoding.ASCII.GetBytes("22.15.1.0"))).ToArray();
        return Block(1,Int(2,1).Concat(Block(9,common)).Concat(Int(15,1))
            .Concat(Block(16,Encoding.UTF8.GetBytes(portrait))).ToArray());
    }
    public static byte[] UserPostRequest(ulong uid,int page,int count) {
        var common=Int(1,2).Concat(Block(2,Encoding.ASCII.GetBytes("8"))).ToArray();
        return Block(1,Int(1,uid).Concat(Int(2,(ulong)count)).Concat(Int(4,0)).Concat(Int(5,1))
            .Concat(Int(26,(ulong)page)).Concat(Block(27,common)).ToArray());
    }
}

internal sealed class PublicGrades
{
    static readonly HttpClient Client=new HttpClient(new HttpClientHandler {UseCookies=false,AllowAutoRedirect=false,
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})
        {Timeout=TimeSpan.FromSeconds(15), MaxResponseContentBufferSize=8*1024*1024};
    readonly Action<int,int> report;
    string paused;
    int checkedRows, found, networkFailures;
    public int Found { get { return found; } }
    public PublicGrades(Action<int,int> progress=null) { report=progress; }
    internal static string Match(byte[] body,ulong tid,ulong pid,bool nested,string[] row,string portrait) {
        var root=new ProtoFields(body);
        var error=root.Child(1);
        if(error.Number(1)!=0) {
            string message=error.Text(2);
            if(new[]{"验证","登录","访问频繁","请求过于频繁","权限"}.Any(s=>message.Contains(s)))
                throw new UnauthorizedAccessException("原帖访问受限（服务代码 "+error.Number(1)+"），本次已停止查询等级");
            return "原帖未提供回复（服务代码 "+error.Number(1)+"）";
        }
        var data=root.Child(2);
        if(data.Child(5).Number(1)!=tid || data.Child(6).Text(2)!=row[4])
            return "未核实到相同的原帖和贴吧";
        foreach(var item in data.Children(nested?4:3)) {
            if(item.Number(1)!=pid) continue;
            var author=item.Child(nested?7:23);
            ulong authorId=item.Number(nested?4:19);
            if(authorId!=0 && author.Number(2)!=0 && author.Number(2)!=authorId)
                return "原帖作者编号不一致";
            bool same = !String.IsNullOrEmpty(portrait) ? author.Text(5).Split('?')[0]==portrait :
                row[3].Length>0 && (row[3]==author.Text(4) || row[3]==author.Text(3));
            if(!same) return "未核实到同一作者";
            ulong grade=author.Number(23);
            if(grade==0 || grade>Int32.MaxValue) return "原帖未提供有效的吧等级";
            row[8]=grade.ToString(CultureInfo.InvariantCulture);
            return "公开原帖作者等级，复核于 " + DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))
                .ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture) + "（北京时间）";
        }
        return "原帖中未找到该回复 ID";
    }
    async Task<string> Lookup(string[] row,string portrait,CancellationToken token) {
        Uri url; ulong tid,pid;
        if(!Uri.TryCreate(row[7],UriKind.Absolute,out url) || url.Host!="tieba.baidu.com" ||
            !url.AbsolutePath.StartsWith("/p/") || !UInt64.TryParse(url.AbsolutePath.Substring(3),out tid) ||
            !UInt64.TryParse(row[0],out pid) || pid==0 || tid==0) return "缺少可核实的帖子或回复编号";
        bool nested=row[1]=="楼中楼";
        using(var msg=new HttpRequestMessage(HttpMethod.Post,"https://tiebac.baidu.com/c/f/pb/floor?cmd=302002")) {
            var prefix=Encoding.ASCII.GetBytes("---*endfield-\r\nContent-Disposition: form-data; name=\"data\"; filename=\"file\"\r\n\r\n");
            var suffix=Encoding.ASCII.GetBytes("\r\n---*endfield---\r\n");
            msg.Content=new ByteArrayContent(prefix.Concat(ProtoFields.FloorRequest(tid,pid,nested)).Concat(suffix).ToArray());
            msg.Content.Headers.TryAddWithoutValidation("Content-Type","multipart/form-data; boundary=-*endfield-");
            msg.Headers.Add("x_bd_data_type","protobuf");
            using(var res=await Client.SendAsync(msg,token)) {
                int status=(int)res.StatusCode;
                if(status==403 || status==429 || status==401 || (status>=300 && status<400)) {
                    paused="原帖访问受限（HTTP "+status+"），本次已停止查询等级";
                    return paused;
                }
                res.EnsureSuccessStatusCode();
                byte[] raw=await res.Content.ReadAsByteArrayAsync();
                if(raw.Length==0) return "原帖未返回数据";
                if(raw[0]=='<' || (res.Content.Headers.ContentType!=null && res.Content.Headers.ContentType.MediaType=="text/html")) {
                    paused="原帖返回验证或跳转页面，本次已停止查询等级"; return paused;
                }
                return Match(raw,tid,pid,nested,row,portrait);
            }
        }
    }
    public async Task Fill(IEnumerable<string[]> rows,string portrait,CancellationToken token) {
        foreach(var row in rows) {
            if(row.Length<11 || row[8]!="") continue;
            if(token.IsCancellationRequested) { row[9]="已停止，尚未核验原帖"; continue; }
            if(paused!=null) { row[9]=paused; continue; }
            try {
                if(checkedRows>0) await Task.Delay(800,token);
                row[9]=await Lookup(row,portrait,token);
                networkFailures=0;
            } catch(OperationCanceledException) {
                row[9]=token.IsCancellationRequested ? "已停止，尚未核验原帖" : "原帖查询超时"; networkFailures++;
            } catch(UnauthorizedAccessException ex) { paused=ex.Message; row[9]=paused;
            } catch(HttpRequestException) { row[9]="访问原帖时发生网络错误"; networkFailures++;
            } catch(InvalidDataException) { row[9]="原帖未返回可识别的回复数据"; networkFailures++; }
            if(networkFailures>=3) paused="原帖查询连续失败，本次已暂停核验";
            checkedRows++;
            if(row[8]!="") found++;
            if(report!=null) report(checkedRows,found);
        }
    }
}

internal sealed class ForumSummary
{
    private readonly string path;
    private readonly bool includeLevel;
    private readonly Dictionary<string,List<string[]>> forums = new Dictionary<string,List<string[]>>(StringComparer.Ordinal);
    public int Count { get { return forums.Count - (forums.ContainsKey("") ? 1 : 0); } }
    public ForumSummary(string path, bool includeLevel = true)
    {
        this.path = path;
        this.includeLevel = includeLevel;
        using (var stream = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        using (var writer = new StreamWriter(stream,new UTF8Encoding(true))) Write(writer);
    }
    private void Write(TextWriter writer)
    {
        var headings = new List<string>{"发言涉及的吧","该吧回复数（仅首行）","发言内容"};
        if (includeLevel) headings.AddRange(new[]{"公开作者等级","等级说明"});
        headings.AddRange(new[]{"发言时间（北京时间）","原帖链接","回复ID"});
        if (includeLevel) headings.Add("采集时间（北京时间）");
        writer.WriteLine(Feed.Csv(headings));
        foreach (var forum in forums.OrderByDescending(p => p.Value.Count).ThenBy(p => p.Key,StringComparer.Ordinal)) {
            for (int i = 0; i < forum.Value.Count; i++) {
                var row = forum.Value[i];
                var fields = new List<string>{forum.Key == "" ? "（吧名缺失）" : forum.Key,
                    i == 0 ? forum.Value.Count.ToString(CultureInfo.InvariantCulture) : "", row[6]};
                if (includeLevel) fields.AddRange(new[]{row[8],row[9]});
                fields.AddRange(new[]{row[2],row[7],row[0]});
                if (includeLevel) fields.Add(row[10]);
                writer.WriteLine(Feed.Csv(fields));
            }
        }
    }
    public void Add(List<string[]> rows)
    {
        foreach (var row in rows) {
            string forum = row[4].Trim();
            List<string[]> entries;
            if (!forums.TryGetValue(forum,out entries)) forums[forum] = entries = new List<string[]>();
            entries.Add(row);
        }
        Save();
    }
    public void Save()
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var writer = new StreamWriter(temporary,false,new UTF8Encoding(true))) Write(writer);
            File.Replace(temporary,path,null);
        } finally {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static async Task<int> Rebuild(string source, string destination, PublicGrades grades, CancellationToken token)
    {
        var rows = new List<string[]>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        bool withLevel;
        using (var parser = new Microsoft.VisualBasic.FileIO.TextFieldParser(source,Encoding.UTF8,true)) {
            parser.SetDelimiters(",");
            parser.TrimWhiteSpace = false;
            var header = parser.ReadFields();
            string[] basic = {"回复ID","类型","发言时间（北京时间）","作者","贴吧","帖子标题","回复内容","原帖链接"};
            if (header != null && header.Length >= 3 && header[2] == "时间（北京时间）") basic[2] = header[2];
            string[] extra = {"公开回复中的作者等级","等级来源或缺失原因","采集时间（北京时间）"};
            withLevel = header != null && header.SequenceEqual(basic.Concat(extra));
            if (header == null || (!withLevel && !header.SequenceEqual(basic)))
                throw new IOException("请选择程序导出的回复明细 CSV，其中应包含“回复ID”和“回复内容”。");
            while (!parser.EndOfData) {
                var row = parser.ReadFields();
                if (row == null || row.Length != header.Length || String.IsNullOrWhiteSpace(row[0]))
                    throw new IOException("明细文件存在缺列或缺少回复 ID 的记录。");
                if (!ids.Add(row[0])) continue;
                if (!withLevel && grades != null) row = row.Concat(new[]{"","",""}).ToArray();
                if (grades != null && row[8]=="") row[9]="尚未核验原帖";
                rows.Add(row);
            }
        }
        var summary = new ForumSummary(destination,withLevel || grades!=null);
        summary.Add(rows);
        if (grades != null) {
            for (int start=0; start<rows.Count; start+=10) {
                await grades.Fill(rows.Skip(start).Take(10),null,token);
                summary.Save();
                if (token.IsCancellationRequested) break;
            }
        }
        return rows.Count;
    }
}

