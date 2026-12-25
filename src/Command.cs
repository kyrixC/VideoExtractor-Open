using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class ExistingVideo : Exception {
    public readonly string Location;
    public ExistingVideo(string path) { Location = path; }
}

internal static class Command {
    static int Output(object value, int code) {
        Console.WriteLine(new JavaScriptSerializer().Serialize(value));
        return code;
    }
    static int Result(string status, string path) {
        return Output(new { status, path, bytes = new FileInfo(path).Length }, 0);
    }
    static int Main(string[] args) {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 1 && args[0] == "--help")
            return Output(new { usage = "download.exe <单条抖音分享文字或链接> [本地保存目录的绝对路径]" }, 0);
        if (args.Length < 1 || args.Length > 2)
            return Output(new {status="error", message="请提供单条抖音视频链接，可另指定本地保存目录。"}, 2);
        try {
            string dir = args.Length == 2 ? args[1] : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"VideoExtractorOpen");
            if (!System.Text.RegularExpressions.Regex.IsMatch(dir,@"^[A-Za-z]:[\\/]") ||
                new DriveInfo(Path.GetPathRoot(dir)).DriveType == DriveType.Network)
                return Output(new {status="error", message="请使用本地磁盘绝对目录。"}, 2);
            using (var stop = new CancellationTokenSource(TimeSpan.FromMinutes(30))) {
                Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) {
                    e.Cancel=true;
                    stop.Cancel();
                };
                try {
                    string file=Downloader.Save(args[0],Path.GetFullPath(dir),(s,n)=>{},stop.Token).GetAwaiter().GetResult();
                    return Result("downloaded",file);
                } catch (ExistingVideo existing) {
                    return Result("exists",existing.Location);
                } catch (Exception ex) {
                    return Output(new {status="error", message=stop.IsCancellationRequested ?
                        "下载已取消或超时。" : Downloader.Message(ex)},1);
                }
            }
        } catch (Exception) {
            return Output(new {status="error", message="无法访问目标路径，请检查本地目录。"},2);
        }
    }
}
