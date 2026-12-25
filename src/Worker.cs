using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed class Reply {
    public string status,platform,message,title,confirmation,path,folder,resolution,duration;
    public int index,count,frames;
    public string md,speechError;
    public int chars;
    public double seconds;
    public bool reused;
    public long bytes;
    public bool audio;
    public string[] paths;
    public int[] skipped;
    public Failure[] failed;
    public sealed class Failure {public int number; public string message;}
}

internal static class Worker {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern SafeFileHandle CreateJobObjectW(IntPtr attr,string name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool TerminateJobObject(SafeFileHandle job,uint code);
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
    public static async Task Execute(string input,string dir,bool group,Reply approval,Action<Reply> update,CancellationToken token,bool speech=false,string[] files=null) {
        var json=new JavaScriptSerializer();
        string req=json.Serialize(new {text=input,root=dir,group=group,speech=speech,files=files,only=approval==null?0:approval.index,approval=approval==null?null:approval.confirmation});
        string engine=Path.Combine(Path.GetDirectoryName(typeof(Worker).Assembly.Location),"engine");
        string node=Path.Combine(Path.GetDirectoryName(engine),".runtime","node","node.exe");
        if(!File.Exists(node)||!File.Exists(Path.Combine(engine,"download.mjs"))) throw new IOException("请在运行环境中安装基础组件。");
        var start=new ProcessStartInfo(node,"download.mjs"){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=engine,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Utf8,StandardErrorEncoding=Utf8
        };
        start.EnvironmentVariables.Remove("NODE_OPTIONS");
        start.EnvironmentVariables.Remove("NODE_PATH");
        start.EnvironmentVariables.Remove("PYTHONPATH");
        start.EnvironmentVariables.Remove("PYTHONHOME");
        token.ThrowIfCancellationRequested();
        FileStream guard;
        try{guard=File.Open(Path.Combine(RuntimeInfo.RuntimePath(),".install.lock"),FileMode.Open,FileAccess.Read,FileShare.Read);}
        catch(IOException){throw new IOException("运行环境正在维护或不完整，请稍后重新检测。");}
        using(guard)
        using(var job=CreateJobObjectW(IntPtr.Zero,null))
        using(var proc=new Process{StartInfo=start}) {
            if(job.IsInvalid || !proc.Start()) throw new IOException("无法启动下载任务。");
            if(!AssignProcessToJobObject(job,proc.Handle)){
                proc.Kill(); throw new IOException("无法管理后台下载进程，已停止。");
            }
            using(token.Register(()=>TerminateJobObject(job,1))) {
                try {
                    var errors=proc.StandardError.ReadToEndAsync();
                    var bytes=Utf8.GetBytes(req);
                    await proc.StandardInput.BaseStream.WriteAsync(bytes,0,bytes.Length,token);
                    proc.StandardInput.Close();
                    string line;
                    int completed=0,expected=approval==null?0:1;
                    while((line=await proc.StandardOutput.ReadLineAsync())!=null) {
                        var info=json.Deserialize<Reply>(line);
                        if(info.status=="fatal") throw new IOException(info.message);
                        if(info.status=="queue") expected=info.count;
                        else if(info.status!="progress") completed++;
                        update(info);
                    }
                    await errors;
                    await Task.Run(()=>proc.WaitForExit());
                    token.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0||completed!=expected||expected<1) throw new IOException("后台任务未完整返回，请检查网络和程序文件。");
                } finally { if(!proc.HasExited) TerminateJobObject(job,1); }
            }
        }
    }
}
