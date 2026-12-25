using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class Desktop {
    RuntimeInfo.Report[] reports;
    int scanId;
    bool Present(params string[] relative){
        var path=Path.Combine(RuntimeInfo.Root,".runtime");
        foreach(var item in relative)path=Path.Combine(path,item);
        return File.Exists(path);
    }
    bool BasePresent(){return Present("node","node.exe")&&Present("ffmpeg","ffmpeg.exe");}
    bool removing;
    void DismissPurge(){
        if(removing)return;
        Find<Grid>("ConfirmPurge").Visibility=Visibility.Collapsed;
        Find<Grid>("RuntimePage").IsEnabled=true;
        Btn("Purge").Focus();
    }
    void InitRuntimePage(){
        Btn("Purge").Click+=(o,e)=>{
            Label("PurgePath").Text=Path.Combine(RuntimeInfo.Root,".runtime");
            Find<Grid>("RuntimePage").IsEnabled=false;
            Find<Grid>("ConfirmPurge").Visibility=Visibility.Visible;
            Btn("AbortPurge").Focus();
        };
        Btn("AbortPurge").Click+=(o,e)=>DismissPurge();
        Btn("DeleteRuntime").Click+=async(o,e)=>{
            if(removing||!Find<Grid>("ConfirmPurge").IsVisible)return;
            removing=true;
            Find<Grid>("ConfirmPurge").IsEnabled=false;
            bool success=false;
            try{await Task.Run(()=>RuntimeInfo.Purge());success=true;}
            catch(Exception){success=false;}
            removing=false;
            Find<Grid>("ConfirmPurge").IsEnabled=true;
            DismissPurge();
            Btn("BackHome").Focus();
            int next=scanId+1;
            await ScanPackages();
            if(next==scanId)Label("Estimate").Text=success?
                T("已完整卸载，软件、设置和下载内容已保留。","Runtime removed. App, settings and downloads kept."):
                T("卸载未完成。请关闭占用进程，检查目录中是否有陌生文件或链接。","Removal incomplete. Check for running tasks, unknown files or links.");
        };
        Btn("RuntimeButton").Click+=(o,e)=>OpenRuntime(false,false);
        Btn("BackHome").Click+=(o,e)=>CloseRuntime();
        Btn("Rescan").Click+=async(o,e)=>await ScanPackages();
        foreach(string id in new[]{"PlatformPack","SpeechPack"}){
            var box=Find<CheckBox>(id);
            box.Checked+=(o,e)=>UpdateInstructions();
            box.Unchecked+=(o,e)=>UpdateInstructions();
        }
        Btn("CopyAgent").Click+=(o,e)=>{
            try{
                Clipboard.SetText(Find<TextBox>("Instructions").Text);
                Label("Estimate").Text=T("已复制。请粘贴给能操作本机的 AI Agent。","Copied. Paste into your local AI agent.");
            }catch{Label("Estimate").Text=T("请选中上方文字，按 Ctrl+C 复制。","Select the prompt and press Ctrl+C.");}
        };
    }
    async void OpenRuntime(bool platforms,bool speech){
        if(Busy)return;
        reports=null;
        Find<CheckBox>("PlatformPack").IsChecked=platforms;
        Find<CheckBox>("SpeechPack").IsChecked=speech;
        Find<Grid>("Body").Visibility=Visibility.Collapsed;
        Find<Grid>("RuntimePage").Visibility=Visibility.Visible;
        Btn("BackHome").Focus();
        await ScanPackages();
    }
    void CloseRuntime(){
        ++scanId;
        Find<Grid>("RuntimePage").Visibility=Visibility.Collapsed;
        Find<Grid>("Body").Visibility=Visibility.Visible;
        Btn("RuntimeButton").Focus();
    }
    async Task ScanPackages(){
        int request=++scanId;
        string path=Path.Combine(RuntimeInfo.Root,".runtime");
        Label("RuntimePath").Text=T("安装目录  ·  ","Location  ·  ")+path;
        Label("RuntimePath").ToolTip=path;
        var panel=Find<StackPanel>("ComponentRows");
        panel.Children.Clear();
        Btn("Purge").IsEnabled=Btn("CopyAgent").IsEnabled=Btn("Rescan").IsEnabled=false;
        Label("Health").Text=T("正在校验组件…","Verifying components…");
        Label("Estimate").Text="";
        Find<TextBox>("Instructions").Clear();
        reports=null;
        try{
            var data=await Task.Run(()=>RuntimeInfo.Scan(RuntimeInfo.Root,true));
            if(request!=scanId)return;
            reports=data;
            int ready=reports.Count(r=>r.status=="ready");
            Label("Health").Text=T("组件状态","Components")+"     "+ready+" / "+reports.Length+T(" 已就绪"," ready");
            foreach(var item in reports){
                var line=new DockPanel{Margin=new Thickness(0,8,0,8)};
                string status=item.status=="ready"?T("已就绪","Ready"):item.status=="missing"?T("未安装","Missing"):
                    item.status=="outdated"?T("需更新","Update"):T("需修复","Repair");
                var color=item.status=="ready"?green:item.status=="missing"?gray:red;
                var badge=Field("●  "+status,color,13);badge.Width=90;badge.TextAlignment=TextAlignment.Right;
                DockPanel.SetDock(badge,Dock.Right);line.Children.Add(badge);
                var size=Field((item.bytes/1048576.0).ToString("0.0")+" MiB",gray,12);
                size.ToolTip=T("下载包预计大小","Estimated download size");
                size.TextAlignment=TextAlignment.Right;size.Width=85;
                DockPanel.SetDock(size,Dock.Right);line.Children.Add(size);
                var stack=new StackPanel();
                stack.Children.Add(Field(item.name+"    "+item.version,ColorOf("Ink"),14));
                string use=item.id=="node"?T("运行下载和转写任务","Task runner"):
                    item.id=="ffmpeg"?T("校验视频、合并音画、读取音轨","Verify video, merge streams and decode audio"):
                    item.id=="ytdlp"?"YouTube  /  Bilibili":"NumPy  ·  sherpa-onnx  ·  Silero VAD";
                stack.Children.Add(Field(use,gray,12));
                line.Children.Add(stack);
                panel.Children.Add(new Border{Child=line,BorderBrush=ColorOf("Line"),BorderThickness=new Thickness(0,0,0,1)});
            }
            UpdateInstructions();
            Btn("CopyAgent").IsEnabled=true;
        }catch(Exception){
            if(request==scanId)Label("Health").Text=T("无法读取 setup/dependencies.json，请检查软件完整性。","Check setup/dependencies.json and reinstall if missing.");
        }finally{if(request==scanId){Btn("Rescan").IsEnabled=true;Btn("Purge").IsEnabled=Directory.Exists(path);}}
    }
    void UpdateInstructions(){
        if(reports==null)return;
        bool platforms=Find<CheckBox>("PlatformPack").IsChecked==true;
        bool speech=Find<CheckBox>("SpeechPack").IsChecked==true;
        string feature=platforms?(speech?"All":"Platforms"):(speech?"Speech":"Base");
        long bytes=reports.Where(r=>r.status!="ready"&&(r.id=="node"||r.id=="ffmpeg"||r.id=="ytdlp"&&platforms||r.id=="speech"&&speech)).Sum(r=>r.bytes);
        Label("Estimate").Text=bytes==0?T("所选组件已就绪，可让 Agent 离线验证。","Selection ready. Ask your agent to verify offline."):
            T("预计下载约 ","Estimated download ")+(bytes/1048576.0).ToString("0.0")+" MiB"+T("，可复用已校验的缓存。"," before cache reuse.");
        string root=RuntimeInfo.Root;
        string action=bytes==0?"verify.ps1":"install.ps1";
        string cmd="setup\\"+action+" -Feature "+feature;
        Find<TextBox>("Instructions").Text=T(
            "请在本机目录「"+root+"」检查 AGENTS.md 和安装脚本，执行 "+cmd+"。先只检测和预览。下载或修改前列出来源、体积与路径，等我明确同意后再安装并离线验证。仅用项目 .runtime，不改系统设置。",
            "In the local folder \""+root+"\", review AGENTS.md and setup scripts. Run "+cmd+" for a read-only check first. Explain sources, size and paths. Wait for my approval before downloading or changing files, then verify offline. Use only the project .runtime. No system changes.");
    }
}
