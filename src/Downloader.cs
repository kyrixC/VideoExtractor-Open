using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

internal static class Downloader {
    const string Agent = "Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1";
    const int PageLimit = 4 * 1024 * 1024;
    static readonly HttpClient Client = CreateClient();

    static HttpClient CreateClient() {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var h = new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        var client = new HttpClient(h) { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Agent);
        return client;
    }
    static bool Domain(string host, string name) {
        return host == name || host.EndsWith("." + name, StringComparison.Ordinal);
    }
    internal static bool Allowed(Uri u, bool media) {
        if (!u.IsAbsoluteUri || u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo != "") return false;
        var host = u.IdnHost.ToLowerInvariant();
        return Domain(host,"douyin.com") || Domain(host,"iesdouyin.com") ||
            (media && (host == "aweme.snssdk.com" || Domain(host,"douyinvod.com") ||
            Domain(host,"bytecdn.cn") || Domain(host,"douyinvideo.net") || Domain(host,"bytevcloud.com")));
    }
    internal static Uri Parse(string input) {
        if (input.Length > 16000) throw new InvalidDataException("分享文字过长，请只粘贴一条链接。");
        var links = Regex.Matches(input, @"https?://[a-z0-9._~:/?#\[\]@!$&'()*+,;=%-]+", RegexOptions.IgnoreCase);
        Uri source = null;
        foreach (Match m in links) {
            Uri u;
            if (!Uri.TryCreate(m.Value.TrimEnd('.',',',')',']',';','\''), UriKind.Absolute, out u)) continue;
            if (u.Scheme == "http" && u.IsDefaultPort) u = new UriBuilder(u){ Scheme="https", Port=-1 }.Uri;
            if (!Allowed(u,false)) continue;
            if (source != null) throw new InvalidDataException("一次只能下载一个视频，请只保留一条链接。");
            source = u;
        }
        if (source == null) throw new InvalidDataException("没有找到抖音链接，请复制视频的分享链接再试。");
        return source;
    }
    internal static string VideoId(Uri u) {
        if (!Allowed(u,false)) throw new InvalidDataException("链接跳到了抖音以外的网站，已停止。");
        var m = Regex.Match(u.AbsolutePath, @"^/(?:share/)?video/(\d{15,22})/?$");
        if (m.Success) return m.Groups[1].Value;
        if (Regex.IsMatch(u.AbsolutePath, @"^/(?:share/)?(?:note|slides)/"))
            throw new InvalidDataException("这是图文作品，请使用单条视频的分享链接。");
        m = Regex.Match(u.Query, @"(?:^\?|&)modal_id=(\d{15,22})(?:&|$)");
        return m.Success ? m.Groups[1].Value : null;
    }
    static async Task<HttpResponseMessage> Get(Uri u, bool media, CancellationToken ct) {
        if (!Allowed(u,media)) throw new InvalidDataException("无法确认下载地址属于抖音，已停止。");
        return await Client.GetAsync(u, HttpCompletionOption.ResponseHeadersRead, ct);
    }
    static Uri Redirect(HttpResponseMessage res, Uri u) {
        var loc = res.Headers.Location;
        if ((int)res.StatusCode < 300 || (int)res.StatusCode > 399 || loc == null) return null;
        return new Uri(u,loc);
    }
    static async Task<string> Resolve(Uri u, CancellationToken ct) {
        for (int i=0; i<5; i++) {
            var id = VideoId(u);
            if (id != null) return id;
            if (u.Host != "v.douyin.com" || !Regex.IsMatch(u.AbsolutePath, @"^/[-a-zA-Z0-9_]{3,80}/?$")) break;
            u = new Uri(u.GetLeftPart(UriPartial.Path));
            using (var res = await Get(u,false,ct)) {
                u = Redirect(res,u);
                if (u == null) break;
            }
        }
        throw new InvalidDataException("短链接已失效或不是单条视频，请重新复制作品链接。");
    }
    static object Field(object x,string key) {
        object v;
        var d = x as Map;
        return d != null && d.TryGetValue(key,out v) ? v : null;
    }
    internal static Map Extract(string html, string id) {
        var match = Regex.Match(html, @"_ROUTER_DATA\s*=\s*(\{.*?\})\s*;?\s*</script>", RegexOptions.Singleline, TimeSpan.FromSeconds(2));
        if (!match.Success) throw new InvalidDataException("公开分享页没有提供视频信息，请检查链接或稍后重试。");
        var json = new JavaScriptSerializer { MaxJsonLength = PageLimit };
        var loader = Field(json.DeserializeObject(match.Groups[1].Value),"loaderData") as Map;
        if (loader != null) foreach (var page in loader.Values) {
            var items = Field(Field(page,"videoInfoRes"),"item_list") as object[];
            if (items == null) continue;
            foreach (var v in items)
                if (Convert.ToString(Field(v,"aweme_id")) == id && Field(v,"video") != null) return (Map)v;
        }
        throw new InvalidDataException("分享页没有返回这条视频，可能已删除、受限或暂时不可用。");
    }
    static async Task<Map> ReadPage(string id, CancellationToken ct) {
        var url = new Uri("https://www.iesdouyin.com/share/video/"+id+"/");
        using (var res = await Get(url,false,ct)) {
            if (!res.IsSuccessStatusCode) throw new InvalidDataException("抖音未返回公开分享页，HTTP " + (int)res.StatusCode);
            using (var stream = await res.Content.ReadAsStreamAsync())
            using (var buf = new MemoryStream())
            using (ct.Register(stream.Dispose)) {
                var block = new byte[32768];
                int n;
                while ((n=await stream.ReadAsync(block,0,block.Length,ct))>0) {
                    if (buf.Length+n > PageLimit) throw new InvalidDataException("分享页过大，已停止。");
                    buf.Write(block,0,n);
                }
                return Extract(Encoding.UTF8.GetString(buf.ToArray()),id);
            }
        }
    }
    internal static string FileName(string title,string id) {
        title = Regex.Replace(title.Split('#')[0], @"[\\/:*?""<>|\p{C}\s]+", " ").Trim(' ','.');
        if (title.Length>34) title = title.Substring(0,34).Trim();
        return (title.Length==0 ? "抖音视频" : title) + "_" + id + ".mp4";
    }
    static async Task Receive(Uri u,string temp, Action<string,int> report,CancellationToken ct) {
        for(int i=0;i<6;i++) using(var res=await Get(u,true,ct)) {
            var next=Redirect(res,u);
            if(next!=null) { u=next; continue; }
            if(res.StatusCode!=HttpStatusCode.OK)
                throw new InvalidDataException("视频服务器未提供完整文件，HTTP "+(int)res.StatusCode+"。请稍后重试。");
            var len=res.Content.Headers.ContentLength;
            using(var input=await res.Content.ReadAsStreamAsync())
            using(ct.Register(input.Dispose))
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true)) {
                var block=new byte[131072];
                var header=new byte[8];
                long total=0;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(true) {
                    int n=await input.ReadAsync(block,0,block.Length,ct);
                    if(n==0) break;
                    if(total<header.Length) {
                        Buffer.BlockCopy(block,0,header,(int)total,Math.Min(n,header.Length-(int)total));
                        if(total+n>=8 && Encoding.ASCII.GetString(header,4,4)!="ftyp")
                            throw new InvalidDataException("返回的内容不是 MP4 视频，已停止。");
                    }
                    await output.WriteAsync(block,0,n,ct);
                    total+=n;
                    if(watch.ElapsedMilliseconds>120) {
                        report("已下载 "+(total/1048576.0).ToString("0.0")+" MiB"+(len>0?" / "+(len.Value/1048576.0).ToString("0.0")+" MiB":""),len>0?(int)Math.Min(99,total*100/len.Value):-1);
                        watch.Restart();
                    }
                }
                if(total<1024 || (len.HasValue && len!=total)) throw new InvalidDataException("视频没有下载完整，请重试。");
            }
            return;
        }
        throw new InvalidDataException("下载地址跳转次数过多，请重新复制分享链接。");
    }
    // Check the top-level ISO media boxes, including files without Content-Length.
    internal static void Validate(Stream s) {
        var h=new byte[16];
        bool moov=false,mdat=false;
        while(s.Position<s.Length) {
            long start=s.Position;
            if(s.Read(h,0,8)!=8) break;
            long size=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(h,0)) & 0xffffffffL;
            string type=Encoding.ASCII.GetString(h,4,4);
            if(size==1) {
                if(s.Read(h,8,8)!=8) break;
                size=IPAddress.NetworkToHostOrder(BitConverter.ToInt64(h,8));
            } else if(size==0) size=s.Length-start;
            if(size<s.Position-start || size>s.Length-start) break;
            if(type=="moov" && size>8) moov=true;
            if(type=="mdat" && size>8) mdat=true;
            s.Position=start+size;
            if(s.Position==s.Length && moov && mdat) return;
        }
        throw new InvalidDataException("MP4 文件结构不完整，请重新下载。");
    }
    public static async Task<string> Save(string input,string folder,Action<string,int> report,CancellationToken ct) {
        report("正在解析分享链接…",-1);
        var id=await Resolve(Parse(input),ct);
        report("正在读取公开视频…",-1);
        var item=await ReadPage(id,ct);
        var urls=Field(Field(Field(item,"video"),"play_addr"),"url_list") as object[];
        if(urls==null || urls.Length==0) throw new InvalidDataException("这条作品没有可用的视频地址。");
        string path=Path.Combine(folder, FileName(Convert.ToString(Field(item,"desc")),id));
        Directory.CreateDirectory(folder);
        if(File.Exists(path)) {
            using(var file=File.OpenRead(path)) {
                var header = new byte[8];
                if(file.Length<1024 || file.Read(header,0,8)!=8 || Encoding.ASCII.GetString(header,4,4)!="ftyp")
                    throw new InvalidDataException("同名文件不是有效 MP4，已保留原文件。请更换保存目录。");
                file.Position=0;
                try { Validate(file); }
                catch(InvalidDataException) { throw new InvalidDataException("同名文件结构异常，已保留原文件。请更换保存目录。"); }
            }
            throw new ExistingVideo(path);
        }
        string temp=Path.Combine(folder,".dy-"+Guid.NewGuid().ToString("N")+".part");
        try {
            report("开始下载视频…",0);
            await Receive(new Uri((string)urls[0]),temp,report,ct);
            using(var file=File.OpenRead(temp)) Validate(file);
            ct.ThrowIfCancellationRequested();
            File.Move(temp,path);
            report("下载完成",100);
            return path;
        } finally {
            try { if(File.Exists(temp)) File.Delete(temp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
    public static string Message(Exception e) {
        if(e is InvalidDataException) return e.Message;
        if(e is UnauthorizedAccessException) return "无法写入此目录，请更换保存位置。";
        if(e is PathTooLongException) return "路径过长，请选择层级更浅的目录。";
        if(e is IOException) return "读写中断，请检查网络、磁盘空间和目标文件后重试。";
        if(e is HttpRequestException || e is WebException || e is OperationCanceledException) return "网络超时或连接失败，请检查网络后重试。";
        return "无法读取这条作品，请检查分享链接或稍后重试。";
    }
}
