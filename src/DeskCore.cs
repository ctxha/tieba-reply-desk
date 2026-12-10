using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

internal enum SearchChannel { TiebaId, HomeLink, Username }

internal static class Feed
{
    private const string Site = "https://tieba.baidu.com";
    private const string AppSite = "https://tiebac.baidu.com";
    internal const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private static readonly HttpClient Http = CreateHttpClient(25);
    private static readonly object UidLock = new object();
    private static readonly Dictionary<string, ulong> UidCache = new Dictionary<string, ulong>(StringComparer.Ordinal);

    private static HttpClient CreateHttpClient(int timeoutSeconds)
    {
        var client = new HttpClient(new HttpClientHandler {
            UseCookies = false, AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9");
        return client;
    }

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
        int[] retryDelays = { 1500, 3500 };
        for (int attempt = 0; ; attempt++) {
            int delayMs = 0;
            try {
                using (var response = await Http.GetAsync(url, token)) {
                    int status = (int)response.StatusCode;
                    if (status == 429 || status >= 500) {
                        if (attempt < retryDelays.Length) {
                            delayMs = retryDelays[attempt];
                        } else if (status == 429) {
                            throw new IOException("贴吧限制了访问（HTTP 429），请稍后再试。");
                        }
                    }
                    if (delayMs == 0) {
                        if (status == 403)
                            throw new IOException("贴吧限制了访问（HTTP 403），请稍后再试。");
                        response.EnsureSuccessStatusCode();
                        var body = (await response.Content.ReadAsStringAsync()).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
                        if (!body.StartsWith("{")) throw new IOException("贴吧返回了验证页面或其他非数据页面。");
                        return Parse(body);
                    }
                }
            } catch (HttpRequestException) {
                if (attempt >= retryDelays.Length) throw;
                delayMs = retryDelays[attempt];
            } catch (OperationCanceledException) {
                if (token.IsCancellationRequested || attempt >= retryDelays.Length) throw;
                delayMs = retryDelays[attempt];
            }
            if (delayMs > 0) await Task.Delay(delayMs, token);
        }
    }
    private static readonly Regex TiebaUidPrefixRegex = new Regex(
        @"^(?:(?:贴吧\s*id|tieba_?u?id)\s*[:：=]?\s*|id\s*[:：=\s]\s*)(\d{4,15})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PureDigitsRegex = new Regex(@"^\d{4,15}$", RegexOptions.CultureInvariant);
    private static readonly Regex LabeledTiebaIdRegex = new Regex(
        @"(?:贴吧\s*id|tieba_?u?id|\bid)\s*[:：=#]?\s*([0-9][0-9\s\-]{3,22})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex DigitRunsRegex = new Regex(@"\d+", RegexOptions.CultureInvariant);
    private static readonly Regex EmbeddedHomeUrlRegex = new Regex(
        @"(?:https?://)?tieba\.baidu\.com/home/main[^\s""'<>，。；、]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex EmbeddedPortraitRegex = new Regex(
        @"tb\.1\.[A-Za-z0-9._-]+",
        RegexOptions.CultureInvariant);

    internal static string ExtractTiebaIdDigits(string input)
    {
        if (String.IsNullOrWhiteSpace(input)) return "";
        string trimmed = input.Trim();
        if (Regex.IsMatch(trimmed, @"^[\d\s\-]+$")) {
            string joined = Regex.Replace(trimmed, @"\D+", "");
            if (joined.Length >= 4 && joined.Length <= 15) return joined;
        }
        var labeled = LabeledTiebaIdRegex.Match(trimmed);
        if (labeled.Success) {
            string d = Regex.Replace(labeled.Groups[1].Value, @"\D+", "");
            if (d.Length >= 4 && d.Length <= 15) return d;
        }
        string best = "";
        foreach (Match m in DigitRunsRegex.Matches(trimmed)) {
            string run = m.Value;
            if (run.Length >= 4 && run.Length <= 15 && run.Length > best.Length) {
                best = run;
            }
        }
        if (best.Length > 0) return best;
        string allDigits = Regex.Replace(trimmed, @"\D+", "");
        if (allDigits.Length >= 4 && allDigits.Length <= 15) return allDigits;
        return "";
    }

    internal static string[] Target(string input, SearchChannel channel)
    {
        string raw = (input ?? "").Trim();
        if (channel == SearchChannel.TiebaId) {
            if (raw.Length > 50) raw = raw.Substring(0, 50);
            string digits = ExtractTiebaIdDigits(raw);
            if (digits.Length == 0)
                throw new ArgumentException("未能从输入内容中提取到有效的数字贴吧 ID（4～15 位数字）。");
            return new[] { "tieba_uid_strict", digits };
        }
        if (channel == SearchChannel.Username) {
            if (String.IsNullOrWhiteSpace(raw) || raw.Length > 250 || raw.Any(Char.IsControl))
                throw new ArgumentException("请输入有效的百度用户名。");
            return new[] { "un", raw };
        }
        // SearchChannel.HomeLink
        if (String.IsNullOrWhiteSpace(raw))
            throw new ArgumentException("请粘贴贴吧个人主页链接或 tb. 开头 portrait。");
        var urlMatch = EmbeddedHomeUrlRegex.Match(raw);
        if (urlMatch.Success) {
            string found = urlMatch.Value;
            if (!found.Contains("://")) found = "https://" + found;
            return Target(found);
        }
        var pMatch = EmbeddedPortraitRegex.Match(raw);
        if (pMatch.Success) {
            return new[] { "id", Portrait(pMatch.Value) };
        }
        throw new ArgumentException("未识别到贴吧个人主页链接（tieba.baidu.com/home/main...）或 tb. 开头 portrait。");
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
                throw new ArgumentException("请粘贴贴吧网页版个人主页链接，或输入贴吧 ID、百度用户名。");
            var query = HttpUtility.ParseQueryString(uri.Query);
            key = String.IsNullOrWhiteSpace(query["id"]) ? "un" : "id";
            value = query[key] ?? "";
        } else if (value.StartsWith("tb.", StringComparison.Ordinal)) {
            key = "id";
        } else {
            var prefixed = TiebaUidPrefixRegex.Match(value);
            if (prefixed.Success) {
                key = "tieba_uid";
                value = prefixed.Groups[1].Value;
            } else if (PureDigitsRegex.IsMatch(value)) {
                key = "tieba_uid";
            }
        }
        if (String.IsNullOrWhiteSpace(value) || value.Length > 250 || value.Any(Char.IsControl))
            throw new ArgumentException("请输入个人主页链接、贴吧 ID 或百度用户名。");
        return new[] {key, value};
    }
    private static string Portrait(string value) { return value.Split('?')[0]; }
    private static async Task<byte[]> PostProto(string path, int cmd, byte[] payload, CancellationToken token)
    {
        var prefix = Encoding.ASCII.GetBytes("---*endfield-\r\nContent-Disposition: form-data; name=\"data\"; filename=\"file\"\r\n\r\n");
        var suffix = Encoding.ASCII.GetBytes("\r\n---*endfield---\r\n");
        var bodyBytes = prefix.Concat(payload).Concat(suffix).ToArray();
        int[] retryDelays = { 1200, 3000 };
        for (int attempt = 0; ; attempt++) {
            int delayMs = 0;
            try {
                using (var msg = new HttpRequestMessage(HttpMethod.Post, AppSite + path + "?cmd=" + cmd)) {
                    msg.Content = new ByteArrayContent(bodyBytes);
                    msg.Content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=-*endfield-");
                    msg.Headers.Add("x_bd_data_type", "protobuf");
                    using (var res = await Http.SendAsync(msg, token).ConfigureAwait(false)) {
                        int status = (int)res.StatusCode;
                        if (status == 429 || status >= 500) {
                            if (attempt < retryDelays.Length) {
                                delayMs = retryDelays[attempt];
                            } else if (status == 429) {
                                throw new IOException("贴吧限制了访问（HTTP 429），请稍后再试。");
                            }
                        }
                        if (delayMs == 0) {
                            if (status == 403 || status == 401)
                                throw new IOException("贴吧限制了访问（HTTP " + status + "），请稍后再试。");
                            res.EnsureSuccessStatusCode();
                            byte[] raw = await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                            if (raw.Length == 0) throw new IOException("贴吧未返回数据，请稍后再试。");
                            if (raw[0] == '<' || (res.Content.Headers.ContentType != null && res.Content.Headers.ContentType.MediaType == "text/html"))
                                throw new IOException("贴吧返回了验证页面或其他非数据页面。");
                            return raw;
                        }
                    }
                }
            } catch (HttpRequestException) {
                if (attempt >= retryDelays.Length) throw;
                delayMs = retryDelays[attempt];
            } catch (OperationCanceledException) {
                if (token.IsCancellationRequested || attempt >= retryDelays.Length) throw;
                delayMs = retryDelays[attempt];
            }
            if (delayMs > 0) await Task.Delay(delayMs, token).ConfigureAwait(false);
        }
    }
    private static async Task<ulong> ResolveUid(string portrait, CancellationToken token)
    {
        lock (UidLock) {
            ulong cached;
            if (UidCache.TryGetValue(portrait, out cached) && cached > 0) return cached;
        }
        byte[] raw = await PostProto("/c/u/user/profile", 303012, ProtoFields.ProfileRequest(portrait), token).ConfigureAwait(false);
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
        string lookupKey = target[0];
        if (lookupKey == "tieba_uid" || lookupKey == "tieba_uid_strict") {
            bool strictTiebaId = lookupKey == "tieba_uid_strict";
            try {
                byte[] raw = await PostProto("/c/u/user/getUserByTiebaUid", 309702,
                    ProtoFields.TiebaUidRequest(target[1]), token).ConfigureAwait(false);
                var root = new ProtoFields(raw);
                if (root.Child(1).Number(1) == 0) {
                    var user = root.Child(2).Child(1);
                    string p = Portrait(user.Text(5));
                    if (p.StartsWith("tb.", StringComparison.Ordinal)) {
                        ulong priv = user.Child(45).Number(4);
                        if (priv != 0 && priv != 1)
                            throw new IOException("该账号的发言列表未公开。");
                        ulong uid = user.Number(2);
                        if (uid > 0) {
                            lock (UidLock) { UidCache[p] = uid; }
                        }
                        return p;
                    }
                }
            } catch (OperationCanceledException) { throw; }
            catch (IOException ex) {
                if (ex.Message.Contains("未公开")) throw;
            }
            catch (HttpRequestException) {}
            catch (InvalidDataException) {}
            if (strictTiebaId) {
                throw new IOException("未找到贴吧 ID「" + target[1] + "」对应的账号，请核对数字是否正确（如查询纯数字用户名请切换到「用户名」渠道）。");
            }
            // Fall back to Baidu username lookup if the digits were actually a numeric username.
            lookupKey = "un";
        }
        try {
            var result = await Read(Site + "/home/get/panel?" + lookupKey + "=" + Uri.EscapeDataString(target[1]), token);
            string id = Field(Child(result, "data"), "portrait");
            if (Field(result, "no") == "0" && !String.IsNullOrWhiteSpace(id)) return Portrait(id);
        } catch (OperationCanceledException) { throw; }
        catch (IOException) {}
        catch (HttpRequestException) {}
        if (lookupKey == "un") {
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
        throw new IOException("未能识别账号，请确认主页链接、贴吧 ID 或百度用户名是否正确。");
    }
    internal static async Task<Map> Page(string id, int page, CancellationToken token)
    {
        // Use the client protobuf userpost feed (cmd=303002), matching aiotieba get_user_posts.
        ulong uid = await ResolveUid(id, token).ConfigureAwait(false);
        byte[] raw = await PostProto("/c/u/feed/userpost", 303002, ProtoFields.UserPostRequest(uid, page, 50), token).ConfigureAwait(false);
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
                // PostInfoList.post_id is the thread's OP post_id rather than a subpost's parent floor;
                // real parent floor ID is resolved from PbFloor when verifying grades.
                ulong quoteId = 0;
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
        if (post == null) return "";
        var parts = post.ContainsKey("content") ? post["content"] as IList : null;
        if (parts == null) return "";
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
            if ((type != "2" && type != "3") || !PositiveId(tid) || !PositiveId(pid)) continue;
            var author = Child(post,"author");
            var owner = Portrait(Field(author,"portrait"));
            if (owner == "") throw new IOException("贴吧没有返回回复作者，无法核对账号。");
            if (owner != id) continue;
            string priv = Field(Child(author,"priv_sets"),"post");
            if (priv != "" && priv != "0" && priv != "1") throw new IOException("该账号的发言列表未公开。");
            long seconds;
            string date = Int64.TryParse(Field(post,"time"),out seconds) && seconds > 0
                ? new DateTime(1970,1,1).AddSeconds(seconds).AddHours(8).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "";
            string parent = Field(post,"quote_id");
            var url = type == "3"
                ? (PositiveId(parent)
                    ? Site + "/p/" + tid + "?pid=" + parent + "&cid=" + pid + "#" + pid
                    : Site + "/p/" + tid + "?pid=" + pid + "&cid=" + pid + "#" + pid)
                : Site + "/p/" + tid + "?pid=" + pid + "&cid=0#" + pid;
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
        return String.Join(",", values.Select(raw => {
            string s = raw ?? "";
            string trimmed = s.TrimStart();
            if (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"","\"\"") + "\"";
        }));
    }
    internal static string UnescapeCsv(string s)
    {
        if (!String.IsNullOrEmpty(s) && s[0] == '\'') {
            string rest = s.Substring(1).TrimStart();
            if (rest.Length > 0 && "=+-@".IndexOf(rest[0]) >= 0) return s.Substring(1);
        }
        return s ?? "";
    }

    internal static async Task<int> Export(string id, TextWriter file,
        Func<string,int,CancellationToken,Task<Map>> fetch, Action<int,int> progress,
        CancellationToken token, int interval = 600, Func<int,bool> continueEmpty = null,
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
            var afterFetch = Stopwatch.StartNew();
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
            int waitMs = interval - (int)afterFetch.ElapsedMilliseconds;
            if (waitMs > 0) await Task.Delay(waitMs,token);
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
    public static byte[] TiebaUidRequest(string tiebaUid) {
        var common=Int(1,2).Concat(Block(2,Encoding.ASCII.GetBytes("22.15.1.0"))).ToArray();
        return Block(1,Block(1,common).Concat(Block(2,Encoding.UTF8.GetBytes(tiebaUid))).ToArray());
    }
    public static byte[] UserPostRequest(ulong uid,int page,int count) {
        var common=Int(1,2).Concat(Block(2,Encoding.ASCII.GetBytes("8"))).ToArray();
        return Block(1,Int(1,uid).Concat(Int(2,(ulong)count)).Concat(Int(4,0)).Concat(Int(5,1))
            .Concat(Int(26,(ulong)page)).Concat(Block(27,common)).ToArray());
    }
}

internal sealed class PublicGrades
{
    private const int MaxProbesPerForum = 6;
    private const int DispatchSpacingMs = 180;
    sealed class CachedGrade { public string Grade; public string VerifiedAt; }
    static readonly HttpClient Client = CreateClient();
    static HttpClient CreateClient() {
        var client = new HttpClient(new HttpClientHandler {
            UseCookies = false, AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", Feed.BrowserUserAgent);
        return client;
    }
    readonly object sync = new object();
    readonly Action<int,int> report;
    readonly int maxConcurrency;
    readonly Dictionary<string, CachedGrade> forumCache = new Dictionary<string, CachedGrade>(StringComparer.Ordinal);
    readonly Dictionary<string, int> forumMisses = new Dictionary<string, int>(StringComparer.Ordinal);
    readonly Dictionary<string, string> forumMissReason = new Dictionary<string, string>(StringComparer.Ordinal);
    DateTime nextSlotUtc = DateTime.MinValue;
    string paused;
    int checkedRows, found, networkFailures;
    public int Found { get { lock (sync) return found; } }
    public PublicGrades(Action<int,int> progress = null, int concurrency = 3) {
        report = progress;
        maxConcurrency = Math.Max(1, Math.Min(6, concurrency));
    }
    static string NowBeijing() {
        return DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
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
        if(data.Child(5).Number(1)!=tid || data.Child(6).Text(2)!=row[4].Trim())
            return "未核实到相同的原帖和贴吧";
        if (nested) {
            ulong parentFloor = data.Child(3).Number(1);
            if (parentFloor > 0 && parentFloor != pid) {
                row[7] = "https://tieba.baidu.com/p/" + tid + "?pid=" + parentFloor + "&cid=" + pid + "#" + pid;
            }
        }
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
            return "公开原帖作者等级，复核于 " + NowBeijing() + "（北京时间）";
        }
        return "原帖中未找到该回复 ID";
    }
    async Task<string> Lookup(string[] row,string portrait,CancellationToken token) {
        Uri url; ulong tid,pid;
        if(!Uri.TryCreate(row[7],UriKind.Absolute,out url) || url.Host!="tieba.baidu.com" ||
            !url.AbsolutePath.StartsWith("/p/") || !UInt64.TryParse(url.AbsolutePath.Substring(3),out tid) ||
            !UInt64.TryParse(row[0],out pid) || pid==0 || tid==0) return "缺少可核实的帖子或回复编号";
        bool nested=row[1]=="楼中楼";
        var payload = ProtoFields.FloorRequest(tid,pid,nested);
        var prefix=Encoding.ASCII.GetBytes("---*endfield-\r\nContent-Disposition: form-data; name=\"data\"; filename=\"file\"\r\n\r\n");
        var suffix=Encoding.ASCII.GetBytes("\r\n---*endfield---\r\n");
        var bodyBytes = prefix.Concat(payload).Concat(suffix).ToArray();
        for (int attempt = 0; attempt < 2; attempt++) {
            bool retry = false;
            try {
                using(var msg=new HttpRequestMessage(HttpMethod.Post,"https://tiebac.baidu.com/c/f/pb/floor?cmd=302002")) {
                    msg.Content=new ByteArrayContent(bodyBytes);
                    msg.Content.Headers.TryAddWithoutValidation("Content-Type","multipart/form-data; boundary=-*endfield-");
                    msg.Headers.Add("x_bd_data_type","protobuf");
                    using(var res=await Client.SendAsync(msg,token).ConfigureAwait(false)) {
                        int status=(int)res.StatusCode;
                        if(status==403 || status==429 || status==401 || (status>=300 && status<400)) {
                            string msgPaused="原帖访问受限（HTTP "+status+"），本次已停止查询等级";
                            lock (sync) { if (paused == null) paused = msgPaused; return paused; }
                        }
                        if (status >= 500 && attempt == 0) {
                            retry = true;
                        } else {
                            res.EnsureSuccessStatusCode();
                            byte[] raw=await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                            if(raw.Length==0) return "原帖未返回数据";
                            if(raw[0]=='<' || (res.Content.Headers.ContentType!=null && res.Content.Headers.ContentType.MediaType=="text/html")) {
                                string msgPaused="原帖返回验证或跳转页面，本次已停止查询等级";
                                lock (sync) { if (paused == null) paused = msgPaused; return paused; }
                            }
                            return Match(raw,tid,pid,nested,row,portrait);
                        }
                    }
                }
            } catch (HttpRequestException) {
                if (attempt == 0) retry = true; else throw;
            } catch (OperationCanceledException) {
                if (!token.IsCancellationRequested && attempt == 0) retry = true; else throw;
            }
            if (retry) await Task.Delay(600, token).ConfigureAwait(false);
        }
        return "访问原帖时发生网络错误";
    }
    static string CacheKey(string[] row, string portrait) {
        string forum = row[4].Trim();
        if (forum.Length == 0) return null;
        string authorKey = !String.IsNullOrEmpty(portrait) ? portrait : row[3].Trim();
        return authorKey.Length == 0 ? null : authorKey + "\0" + forum;
    }
    void ReportProgress() {
        if (report == null) return;
        int c, f;
        lock (sync) { c = checkedRows; f = found; }
        report(c, f);
    }
    async Task WaitDispatchSlot(CancellationToken token) {
        int delayMs = 0;
        lock (sync) {
            var now = DateTime.UtcNow;
            if (nextSlotUtc > now) delayMs = (int)(nextSlotUtc - now).TotalMilliseconds;
            nextSlotUtc = (nextSlotUtc > now ? nextSlotUtc : now).AddMilliseconds(DispatchSpacingMs);
        }
        if (delayMs > 0) await Task.Delay(delayMs, token).ConfigureAwait(false);
    }
    async Task FillGroup(string cacheKey, List<string[]> groupRows, string portrait, CancellationToken token) {
        foreach (var row in groupRows) {
            if (token.IsCancellationRequested) { row[9] = "已停止，尚未核验原帖"; continue; }
            CachedGrade hit = null;
            string currentPaused = null;
            string skippedReason = null;
            lock (sync) {
                currentPaused = paused;
                if (cacheKey != null) {
                    forumCache.TryGetValue(cacheKey, out hit);
                    int misses;
                    if (hit == null && forumMisses.TryGetValue(cacheKey, out misses) && misses >= MaxProbesPerForum)
                        forumMissReason.TryGetValue(cacheKey, out skippedReason);
                }
            }
            if (hit != null) {
                row[8] = hit.Grade;
                row[9] = "公开原帖作者等级（同吧复用，复核于 " + hit.VerifiedAt + " 北京时间）";
                lock (sync) { checkedRows++; found++; }
                ReportProgress();
                continue;
            }
            if (currentPaused != null) { row[9] = currentPaused; continue; }
            if (skippedReason != null) {
                row[9] = skippedReason + "（同吧已跳过重复核验）";
                lock (sync) { checkedRows++; }
                ReportProgress();
                continue;
            }
            bool countMiss = false;
            try {
                await WaitDispatchSlot(token).ConfigureAwait(false);
                lock (sync) { currentPaused = paused; }
                if (currentPaused != null) { row[9] = currentPaused; continue; }
                string verifiedAt = NowBeijing();
                row[9] = await Lookup(row, portrait, token).ConfigureAwait(false);
                lock (sync) {
                    networkFailures = 0;
                    if (row[8] != "") {
                        if (cacheKey != null) forumCache[cacheKey] = new CachedGrade { Grade = row[8], VerifiedAt = verifiedAt };
                    } else if (paused == null) {
                        countMiss = true;
                    }
                }
            } catch (OperationCanceledException) {
                row[9] = token.IsCancellationRequested ? "已停止，尚未核验原帖" : "原帖查询超时";
                if (!token.IsCancellationRequested) lock (sync) { networkFailures++; }
            } catch (UnauthorizedAccessException ex) {
                lock (sync) { if (paused == null) paused = ex.Message; row[9] = paused; }
            } catch (HttpRequestException) {
                row[9] = "访问原帖时发生网络错误";
                lock (sync) { networkFailures++; }
            } catch (InvalidDataException) {
                row[9] = "原帖未返回可识别的回复数据";
                lock (sync) { networkFailures++; }
            }
            lock (sync) {
                if (networkFailures >= 4 && paused == null) paused = "原帖查询连续失败，本次已暂停核验";
                if (countMiss && cacheKey != null) {
                    int misses;
                    forumMisses.TryGetValue(cacheKey, out misses);
                    forumMisses[cacheKey] = misses + 1;
                    forumMissReason[cacheKey] = row[9];
                }
                if (!token.IsCancellationRequested) {
                    checkedRows++;
                    if (row[8] != "") found++;
                }
            }
            ReportProgress();
        }
    }
    public async Task Fill(IEnumerable<string[]> rows,string portrait,CancellationToken token) {
        var pending = new List<string[]>();
        foreach (var row in rows) {
            if (row.Length < 11 || row[8] != "") continue;
            pending.Add(row);
        }
        if (pending.Count == 0) return;
        var groups = new List<KeyValuePair<string, List<string[]>>>();
        var groupIndex = new Dictionary<string, List<string[]>>(StringComparer.Ordinal);
        foreach (var row in pending) {
            string key = CacheKey(row, portrait);
            if (key == null) {
                groups.Add(new KeyValuePair<string, List<string[]>>(null, new List<string[]> { row }));
                continue;
            }
            List<string[]> bucket;
            if (!groupIndex.TryGetValue(key, out bucket)) {
                bucket = new List<string[]>();
                groupIndex[key] = bucket;
                groups.Add(new KeyValuePair<string, List<string[]>>(key, bucket));
            }
            bucket.Add(row);
        }
        using (var gate = new SemaphoreSlim(maxConcurrency, maxConcurrency)) {
            var tasks = groups.Select(async pair => {
                var ordered = pair.Value.Count > 1
                    ? pair.Value.OrderBy(r => r[1] == "楼中楼" ? 1 : 0).ToList()
                    : pair.Value;
                await gate.WaitAsync().ConfigureAwait(false);
                try {
                    await FillGroup(pair.Key, ordered, portrait, token).ConfigureAwait(false);
                } finally {
                    gate.Release();
                }
            }).ToArray();
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
    }
}

internal sealed class ForumSummary
{
    private readonly string path;
    private readonly bool includeLevel;
    private readonly object stateLock = new object();
    private readonly object fileLock = new object();
    private readonly Dictionary<string,List<string[]>> forums = new Dictionary<string,List<string[]>>(StringComparer.Ordinal);
    public int Count { get { lock (stateLock) return forums.Count - (forums.ContainsKey("") ? 1 : 0); } }
    public ForumSummary(string path, bool includeLevel = true)
    {
        this.path = path;
        this.includeLevel = includeLevel;
        using (var stream = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        using (var writer = new StreamWriter(stream,new UTF8Encoding(true))) Write(writer, Snapshot());
    }
    private List<KeyValuePair<string, List<string[]>>> Snapshot()
    {
        lock (stateLock) {
            return forums
                .OrderByDescending(p => p.Value.Count)
                .ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new KeyValuePair<string, List<string[]>>(p.Key, p.Value.Select(r => (string[])r.Clone()).ToList()))
                .ToList();
        }
    }
    private void Write(TextWriter writer, List<KeyValuePair<string, List<string[]>>> ordered)
    {
        var headings = new List<string>{"发言涉及的吧","该吧回复数（仅首行）","发言内容"};
        if (includeLevel) headings.AddRange(new[]{"公开作者等级","等级说明"});
        headings.AddRange(new[]{"发言时间（北京时间）","原帖链接","回复ID"});
        if (includeLevel) headings.Add("采集时间（北京时间）");
        writer.WriteLine(Feed.Csv(headings));
        foreach (var forum in ordered) {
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
    public void Add(List<string[]> rows, bool save = true)
    {
        lock (stateLock) {
            foreach (var row in rows) {
                string forum = row[4].Trim();
                List<string[]> entries;
                if (!forums.TryGetValue(forum,out entries)) forums[forum] = entries = new List<string[]>();
                entries.Add(row);
            }
        }
        if (save) Save();
    }
    public void Save()
    {
        var ordered = Snapshot();
        lock (fileLock) {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var writer = new StreamWriter(temporary,false,new UTF8Encoding(true))) Write(writer, ordered);
                File.Replace(temporary,path,null);
            } finally {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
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
                var raw = parser.ReadFields();
                if (raw == null || raw.Length != header.Length || String.IsNullOrWhiteSpace(raw[0]))
                    throw new IOException("明细文件存在缺列或缺少回复 ID 的记录。");
                var row = raw.Select(Feed.UnescapeCsv).ToArray();
                if (!ids.Add(row[0])) continue;
                if (!withLevel && grades != null) row = row.Concat(new[]{"","",""}).ToArray();
                if (grades != null && row[8]=="") row[9]="尚未核验原帖";
                rows.Add(row);
            }
        }
        var summary = new ForumSummary(destination,withLevel || grades!=null);
        summary.Add(rows, save: false);
        try {
            if (grades != null) {
                var lastSave = Stopwatch.StartNew();
                for (int start=0; start<rows.Count; start+=50) {
                    await grades.Fill(rows.Skip(start).Take(50),null,token).ConfigureAwait(false);
                    if (lastSave.ElapsedMilliseconds >= 5000) {
                        summary.Save();
                        lastSave.Restart();
                    }
                    if (token.IsCancellationRequested) break;
                }
            }
        } finally {
            summary.Save();
        }
        return rows.Count;
    }
}

