using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using Forms=System.Windows.Forms;

[assembly:AssemblyTitle("Video Extractor Open")]
[assembly:AssemblyVersion("1.0.0.0")]
internal sealed partial class Desktop {
    public readonly Window View;
    public bool Busy {get{return stop!=null;}}
    CancellationTokenSource stop;
    TaskCompletionSource<bool> choice;
    bool closing;
    readonly TextBox links;
    readonly TextBlock folder;
    readonly CheckBox group;
    readonly StackPanel queue;
    readonly ProgressBar bar;
    readonly Button start;
    readonly Dictionary<int,Row> rows=new Dictionary<int,Row>();
    readonly List<Reply> pending=new List<Reply>();
    public T Find<T>(string name) where T:class {return (T)View.FindName(name);}
    Button Btn(string n){return Find<Button>(n);}
    TextBlock Label(string n){return Find<TextBlock>(n);}
    static readonly Regex Url=new Regex(@"https?://[a-z0-9_.~:/?#@!$&'()*+,;=%-]+",RegexOptions.IgnoreCase);
    [STAThread] static void Main() {
        var app=new Application();
        try{app.Run(new Desktop().View);}
        catch(Exception ex){MessageBox.Show("无法打开程序。"+ex.GetBaseException().Message,"多平台视频提取器");}
    }
    public Desktop():this(null) {}
    internal Desktop(string settingsFile) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) View=(Window)XamlReader.Load(s);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("App.ico")){
            var icon=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var frame=icon.Frames.OrderByDescending(f=>f.PixelWidth).First();
            View.Icon=frame;
            Find<Image>("AppLogo").Source=frame;
            Find<Image>("RuntimeIcon").Source=frame;
        }
        View.Height=Math.Min(View.Height,SystemParameters.WorkArea.Height-12);
        View.Width=Math.Min(View.Width,SystemParameters.WorkArea.Width-12);
        links=Find<TextBox>("Links"); folder=Label("Folder");group=Find<CheckBox>("Group");
        queue=Find<StackPanel>("Queue");bar=Find<ProgressBar>("Bar");start=Btn("Start");
        folder.Text=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"Downloads");folder.ToolTip=folder.Text;
        InitAppearance(settingsFile);
        InitRuntimePage();
        Btn("Paste").Click+=(o,e)=>{
            try{
                var s=Clipboard.GetText().Trim();
                if(s.Length==0){Notice("剪贴板里没有文字。",true);return;}
                if(links.Text.Length>0) links.AppendText(Environment.NewLine);
                links.AppendText(s);links.CaretIndex=links.Text.Length;links.ScrollToEnd();links.Focus();
            }catch{Notice("无法读取剪贴板，请按 Ctrl + V 粘贴。",true);}
        };
        Btn("Clear").Click+=(o,e)=>{links.Clear();Reset();Notice("仅保存你有权下载的公开作品。",false);links.Focus();};
        links.TextChanged+=(o,e)=>Count();
        Btn("Choose").Click+=(o,e)=>{
            using(var picker=new Forms.FolderBrowserDialog()){
                picker.Description=T("选择保存目录","Choose an output folder");
                if(Directory.Exists(folder.Text))picker.SelectedPath=folder.Text;
                if(picker.ShowDialog()==Forms.DialogResult.OK){folder.Text=picker.SelectedPath;folder.ToolTip=folder.Text;}
            }
        };
        Btn("Open").Click+=(o,e)=>Browse(folder.Text);
        Btn("Local").Click+=async(o,e)=>{
            if(!BasePresent()||!Present("speech","py","python.exe")){OpenRuntime(false,true);return;}
            var picker=new Microsoft.Win32.OpenFileDialog{
                Title=T("选择需要提取口播的本地音视频（可多选）","Choose one or more files to transcribe"),Multiselect=true,
                Filter=T("音视频文件","Audio and video")+"|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.avi;*.flv;*.ts;*.mp3;*.aac;*.m4a;*.wav;*.flac;*.ogg;*.opus;*.wma"};
            if(picker.ShowDialog(View)==true&&!Busy)await Run(picker.FileNames);
        };
        Btn("CloseText").Click+=(o,e)=>HideText();
        Btn("CopyText").Click+=(o,e)=>{
            try{Clipboard.SetText(Find<TextBox>("Transcript").Text);Label("TextInfo").Text =T("已复制全部文案。","Transcript copied.");}
            catch{Label("TextInfo").Text =T("剪贴板暂不可用，请稍后重试。","Clipboard unavailable. Try again.");}
        };
        start.Click+=async(o,e)=>{if(Busy)Cancel();else await Run();};
        Btn("Skip").Click+=(o,e)=>Decide(false);
        Btn("Approve").Click+=(o,e)=>Decide(true);
        View.PreviewKeyDown+=async(o,e)=>{
            if(Find<Grid>("ConfirmPurge").IsVisible){
                if(e.Key==Key.Escape){e.Handled=true;DismissPurge();}
                return;
            }
            if(Find<Grid>("RuntimePage").IsVisible){
                if(e.Key==Key.Escape){e.Handled=true;CloseRuntime();}
                else if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control)e.Handled=true;
                return;
            }
            if(Find<Grid>("Appearance").IsVisible){
                if(e.Key==Key.Escape){e.Handled=true;CloseAppearance();}
                return;
            }
            if(Find<Grid>("Reader").IsVisible){
                if(e.Key==Key.Escape){e.Handled=true;HideText();}
                return;
            }
            if(e.Key==Key.Escape&&choice!=null){e.Handled=true;Decide(false);}
            if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!Busy)await Run();}
        };
        View.Closing+=(o,e)=>{if(removing){e.Cancel=true;return;}if(Busy){e.Cancel=true;closing=true;Cancel();}};
        View.Loaded+=(o,e)=>links.Focus();
        Count();
    }
    void ShowText(Row line){
        try{
            var box=Find<TextBox>("Transcript");
            var doc=File.ReadAllText(line.Markdown);
            // The generated Markdown heading is also visible in the file name above the preview.
            var body=Regex.Replace(doc,@"\A# [^\r\n]+\r?\n\r?\n","");
            box.Text=Regex.Replace(body,@"\\([\\\x60*_\[\]<>#~|])","$1");
            Label("TextName").Text=Path.GetFileName(line.Markdown);Label("TextName").ToolTip=line.Markdown;
            Label("TextInfo").Text =T("已保存 Markdown 文案。请核对人名、地名和同音字。","Markdown saved. Check names, places and spelling.");
            Find<Grid>("Body").IsEnabled=false;Find<Grid>("Reader").Visibility=Visibility.Visible;
            box.Focus();box.CaretIndex=0;box.ScrollToHome();
        }catch{Notice("无法打开文案，请检查文件是否被移动。",true);}
    }
    void HideText(){
        Find<Grid>("Reader").Visibility=Visibility.Collapsed;Find<Grid>("Body").IsEnabled=true;
        Find<TextBox>("Transcript").Clear();links.Focus();
    }
    void Browse(string target){
        try{
            Directory.CreateDirectory(target);
            Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
        }catch{Notice("打开失败，请检查保存目录。",true);}
    }
    void Count(){
        int n=Url.Matches(links.Text).Count;
        Find<TextBlock>("Hint").Visibility=links.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        Label("Counter").Text=n==0?T("可批量粘贴","Multiple links supported"):n+T(" 条链接",n==1?" link":" links");
        if(!Busy)start.Content=T("开始下载","Download")+(n>0?" · "+n:"");
    }
    string notice="仅保存你有权下载的公开作品。";
    bool noticeBad;
    void Notice(string text,bool bad){
        notice=text;noticeBad=bad;ShowNotice();
    }
    void ShowNotice(){
        var x=Label("Info");
        var value=Message(notice);
        x.Foreground=noticeBad?red:gray;x.Text=value;x.ToolTip=value;
    }
    void Reset(){
        rows.Clear();pending.Clear();queue.Children.Clear();bar.Value=0;
        Label("Total").Text="";Find<StackPanel>("Empty").Visibility=Visibility.Visible;
    }
    void Cancel(){
        start.IsEnabled=false;Decide(false);stop.Cancel();Notice("正在取消未完成任务…",false);
    }
    void Decide(bool save){if(choice!=null)choice.TrySetResult(save);}
    async Task<bool> Ask(Reply r) {
        if(Find<Grid>("Appearance").IsVisible)CloseAppearance();
        choice=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Label("AlbumTitle").Text=Message(r.platform)+"  /  "+r.title;
        Label("AlbumInfo").Text=T("共 "+r.count+" 张图片，将按原顺序编号保存。跳过不会下载图片。",r.count==1?"Save this image? Select Skip to ignore it.":"Save all "+r.count+" images in order? Select Skip to ignore them.");
        Label("AlbumPath").Text=r.folder;Label("AlbumPath").ToolTip=r.folder;
        Btn("Approve").Content=T("下载 "+r.count+" 张图片","Download "+r.count+(r.count==1?" image":" images"));
        Find<Grid>("Body").IsEnabled=false;Find<Grid>("Prompt").Visibility=Visibility.Visible;
        Btn("Skip").Focus();
        try{return await choice.Task;}
        finally{choice=null;Find<Grid>("Prompt").Visibility=Visibility.Collapsed;Find<Grid>("Body").IsEnabled=true;}
    }
    class Row {
        public TextBlock Name,Detail,State,Platform;
        public Button Locate,Read;
        public TextBlock Number;
        public Reply Last;
        public string Title,Source;
        public string Folder,Status,Markdown;
        public bool Partial;
        public Border Box;
    }
    TextBlock Field(string text,Brush fg,double size){
        return new TextBlock{Text=text,Foreground=fg,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    Row Make(int index) {
        var r=new Row();
        var panel=new DockPanel();
        var num=Field(index.ToString("00"),gray,12);r.Number=num;num.Width=30;panel.Children.Add(num);
        r.Platform=Field("识别中",gray,13);r.Platform.Width=90;panel.Children.Add(r.Platform);
        r.Locate=new Button{Content="定位",Width=58,Height=29,Padding=new Thickness(6,2,6,2),FontSize=12,Visibility=Visibility.Hidden};
        r.Locate.Click+=(o,e)=>Browse(r.Folder);
        DockPanel.SetDock(r.Locate,Dock.Right);panel.Children.Add(r.Locate);
        r.Read=new Button{Content="文案",Width=58,Height=29,Margin=new Thickness(0,0,6,0),Padding=new Thickness(6,2,6,2),FontSize=12,Visibility=Visibility.Collapsed,Foreground=green};
        r.Read.Click+=(o,e)=>ShowText(r);
        DockPanel.SetDock(r.Read,Dock.Right);panel.Children.Add(r.Read);
        r.State=Field("",green,13);r.State.HorizontalAlignment=HorizontalAlignment.Center;r.State.Width=91;r.State.TextAlignment=TextAlignment.Center;
        DockPanel.SetDock(r.State,Dock.Right);panel.Children.Add(r.State);
        var stack=new StackPanel{Margin=new Thickness(0,0,6,0)};
        r.Name=Field("作品 "+index,ColorOf("Ink"),14);r.Detail=Field("",gray,12);
        r.Detail.Margin=new Thickness(0,3,0,0);
        stack.Children.Add(r.Name);stack.Children.Add(r.Detail);panel.Children.Add(stack);
        r.Box=new Border{Child=panel,BorderThickness=new Thickness(0,0,0,1),BorderBrush=ColorOf("Line"),Padding=new Thickness(0,10,0,10)};
        queue.Children.Add(r.Box);rows.Add(index,r);Find<StackPanel>("Empty").Visibility=Visibility.Collapsed;
        return r;
    }
    void Update(Reply r){
        if(r.status=="queue"){bar.Maximum=r.count;Label("Total").Text="0 / "+r.count;return;}
        Row line;
        if(!rows.TryGetValue(r.index,out line))line=Make(r.index);
        if(!String.IsNullOrEmpty(r.platform))line.Source=r.platform;
        if(r.status=="needs_confirmation"){
            line.Title=r.title;
            pending.Add(r);
        }
        line.Last=r;
        Render(line,r);
        line.Box.BringIntoView();
        bar.Value=rows.Values.Count(x=>x.Status!="progress");
        RenderTotal();
    }
    void RenderTotal(){
        Label("Total").Text=rows.Count==0?"":bar.Value+" / "+bar.Maximum+T(" 条已处理"," processed");
    }
    void Render(Row line,Reply r){
        line.Box.BorderBrush=ColorOf("Line");
        line.Number.Foreground=line.Detail.Foreground=line.Platform.Foreground=gray;
        line.Name.Foreground=ColorOf("Ink");
        line.Read.Foreground=green;
        line.Read.Content=T("文案","Text");line.Locate.Content=T("定位","Folder");
        line.Platform.Text=String.IsNullOrEmpty(line.Source)?(r.status=="progress"?T("识别中","Checking"):"—"):Message(line.Source);
        string name=line.Title??(T("作品 ","Item ")+r.index),desc=Message(r.message),state="处理中";
        var color=green;
        if(r.status=="progress"){if(!String.IsNullOrEmpty(r.platform)) name=Message(r.platform)+T(" · 作品 "," · Item ")+r.index;}
        else if(r.status=="needs_confirmation"){
            name=r.title;state="待确认";desc=r.count+T(" 张图片 · 视频处理完后询问",r.count==1?" image · Review after videos":" images · Review after videos");color=ColorOf("Warn");
        }else if(r.status=="downloaded"||r.status=="exists"){
            state=r.status=="downloaded"?"已保存":"已存在";
            name=Path.GetFileName(r.path);
            desc=r.resolution.Replace("x"," × ")+"   ·   "+r.duration+"   ·   "+(r.bytes/1048576.0).ToString("0.00")+" MiB   ·   "+(r.audio?T("音画已校验","Verified"):T("无音轨","No audio"));
            line.Folder=Path.GetDirectoryName(r.path);
        }else if(r.status=="images_saved"||r.status=="images_incomplete"){
            bool incomplete=r.status=="images_incomplete";
            state=incomplete?"未完整":"已保存";if(incomplete)color=red;
            desc=T("图片 "+r.paths.Length+" / "+r.count+" 张，已存在 "+r.skipped.Length+" 张",r.paths.Length+" / "+r.count+" images · "+r.skipped.Length+" existing");
            if(incomplete)desc+=T("。失败序号 "," · Failed ")+String.Join(", ",r.failed.Select(x=>x.number.ToString()))+" · "+Message(r.failed[0].message);
            if(r.paths.Length>0)line.Folder=r.folder;
        }else if(r.status=="repeat"||r.status=="skipped"||r.status=="cancelled"){
            state=r.status=="cancelled"?"已取消":"已跳过";color=gray;
        }else{state="失败";color=red;}
        if(line.Source=="本地文件"&&!String.IsNullOrEmpty(r.path))name=Path.GetFileName(r.path);
        if(!String.IsNullOrEmpty(r.md)){
            line.Markdown=r.md;line.Folder=Path.GetDirectoryName(r.md);
            line.Read.Visibility=Visibility.Visible;line.Read.IsEnabled=!Busy;line.Read.ToolTip =T("预览并复制文案","Preview and copy text");
            if(r.status=="transcribed"){state="已转写";color=green;desc="";}
            else desc+="   ·   ";
            desc+=(r.reused?T("沿用已有文稿 · ","Reused · "):"")+r.chars+T(" 字 · "," chars · ")+r.seconds.ToString("0.0")+T(" 秒"," s");
            line.Locate.ToolTip=r.md;
        }else if(!String.IsNullOrEmpty(r.speechError)&&line.Folder!=null){
            line.Partial=true;desc=T("视频已保留，","Video saved. ")+Message(r.speechError);state="转写失败";color=red;
        }
        if(line.Folder!=null){line.Locate.Visibility=Visibility.Visible;if(line.Locate.ToolTip==null)line.Locate.ToolTip=line.Folder;}
        line.Status=r.status;line.Name.Text=name;line.Name.ToolTip=name;line.Detail.Text=desc;line.Detail.ToolTip=desc;
        line.State.Text=Message(state);line.State.Foreground=color;
    }
    async Task Run(string[] files=null){
        if(files==null&&Url.Matches(links.Text).Count==0){Notice("没有识别到链接，请粘贴包含 http 或 https 的分享文字。",true);links.Focus();return;}
        bool local=files!=null;
        bool extra=!local&&Regex.IsMatch(links.Text,@"https?://(?:[a-z0-9-]+\.)*(?:youtube\.com|youtu\.be|bilibili\.com|b23\.tv)/",RegexOptions.IgnoreCase);
        if(!BasePresent()||(local&&!Present("speech","py","python.exe"))){
            OpenRuntime(extra,local||Find<CheckBox>("Speech").IsChecked==true);
            return;
        }
        Reset();
        var input=links.Text;var dir=folder.Text;bool grouped=group.IsChecked==true;
        stop=new CancellationTokenSource();
        var token=stop.Token;
        links.IsReadOnly=true;group.IsEnabled=Btn("Clear").IsEnabled=Btn("Paste").IsEnabled=Btn("Choose").IsEnabled=false;
        var speech=Find<CheckBox>("Speech");
        Btn("Local").IsEnabled=speech.IsEnabled=false;
        Btn("RuntimeButton").IsEnabled=false;
        start.Content =T("取消任务","Cancel"); start.Background=red;
        Notice(files==null?"正在按顺序处理。图文作品稍后单独确认。":"正在本机识别人声，Markdown 文案将存入所选目录。",false);
        try {
            await Worker.Execute(input,dir,grouped,null,Update,token,speech.IsChecked==true,files);
            for(int i=0;i<pending.Count;i++){
                token.ThrowIfCancellationRequested();
                var r=pending[i];
                string title=r.title;
                var ok=await Ask(r);token.ThrowIfCancellationRequested();
                if(ok) {
                    Notice("已确认，正在按原顺序保存图片。",false);
                    await Worker.Execute(input,dir,grouped,r,Update,token);
                    if(rows[r.index].Status!="needs_confirmation") rows[r.index].Name.Text=title;
                }
                else Update(new Reply{index=r.index,status="skipped",message="未下载图片"});
            }
            var states=rows.Values.Select(x=>x.Status).ToList();
            int saved=states.Count(x=>x=="downloaded"||x=="images_saved"),bad=states.Count(x=>x=="error"||x=="images_incomplete");
            int transcribed=rows.Values.Count(x=>x.Markdown!=null);
            bad+=rows.Values.Count(x=>x.Partial);
            string summary=files==null?"保存 "+saved+" 条，已存在 "+states.Count(x=>x=="exists")+" 条，跳过 "+states.Count(x=>x=="repeat"||x=="skipped")+" 条，":"";
            if(files!=null||speech.IsChecked==true)summary+="口播 "+transcribed+" 条，";
            Notice("处理完成，"+summary+"异常 "+bad+" 条。",bad>0);
        }catch(Exception ex){
            foreach(var pair in rows.Where(x=>x.Value.Status=="progress"||x.Value.Status=="needs_confirmation").ToArray())
                Update(new Reply{index=pair.Key,status=token.IsCancellationRequested?"cancelled":"error",message="任务未完成"});
            Notice(token.IsCancellationRequested?"已取消，已保存的文件不受影响。":ex is IOException?ex.Message:"任务中断，请检查程序和保存位置。",true);
        }finally{
            stop.Dispose();stop=null;
            Btn("RuntimeButton").IsEnabled=true;
            foreach(var row in rows.Values)row.Read.IsEnabled=true;
            Btn("Local").IsEnabled=speech.IsEnabled=true;
            links.IsReadOnly=false;group.IsEnabled=Btn("Clear").IsEnabled=Btn("Paste").IsEnabled=Btn("Choose").IsEnabled=start.IsEnabled=true;
            start.Background=green;Count();if(closing) View.Close();
        }
    }
}
