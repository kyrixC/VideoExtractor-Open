using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal sealed partial class Desktop {
    static readonly string[] Roles={"Bg","Paper","Panel","Line","Ink","Sub","Accent","Soft","OnAccent"};
    static readonly string[][] Palettes={
        new[]{"云白钴蓝","Cobalt Blue","#e9effb","#ffffff","#f3f6fe","#d4dff5","#142343","#566789","#2457df","#e6edff","#ffffff"},
        new[]{"午夜冰蓝","Midnight Blue","#0b1120","#131e33","#192842","#2b405e","#f4f8ff","#a2b6d6","#83caff","#173854","#0b2239"},
        new[]{"雾白藤紫","Lavender","#efeafa","#fffeff","#f6f2fe","#e4daf8","#2f214e","#705e89","#7241cf","#f0e6ff","#ffffff"},
        new[]{"黑莓玫粉","Berry Pink","#18131d","#251e2b","#302637","#4b3850","#fff6fc","#cbb5cb","#ff96c4","#502945","#311127"},
        new[]{"奶油陶橙","Terracotta","#f5e9d9","#fffdf7","#faf2e7","#e9d9c4","#422819","#80634d","#af4315","#fce6d8","#ffffff"},
        new[]{"炭黑琥珀","Graphite Gold","#121212","#202020","#2b2b2b","#424242","#fafafa","#bdbdbd","#ffca45","#493b21","#251b08"},
    };
    static readonly string[,] Labels={
        {"AppTitle","视频提取器 · 开源版","Video Extractor Open"},
        {"RuntimeTitle","运行环境","Runtime"},
        {"RuntimeIntro","组件独立保存在软件目录。检测只读取本地文件。","Private app components. Checks run offline."},
        {"BackTitle","返回主页","Back"},
        {"RescanTitle","重新检测","Check again"},
        {"AgentHeading","让 AI Agent 安装或修复","Install or repair with an AI agent"},
        {"BaseLabel","基础下载（必需）","Base (required)"},
        {"PlatformsLabel","YouTube 与 Bilibili","YouTube and Bilibili"},
        {"SpeechLabel","本地转写","Local transcription"},
        {"PurgeTitle","完整卸载","Uninstall all"},
        {"PurgeQuestion","完整卸载运行环境？","Remove the entire runtime?"},
        {"PurgeWarning","将永久删除下方目录内的所有组件、模型、下载缓存、临时文件和旧版备份。保留软件本体、设置、Downloads 中的视频和文案。此操作无法撤销。","This permanently deletes all components, models, cache, temporary files and backups in the folder below. The app, preferences and files in Downloads are kept. This cannot be undone."},
        {"CancelPurge","取消","Cancel"},
        {"PurgeYes","确认永久删除","Permanently delete"},
        {"AgentCopy","复制 Agent 指令","Copy agent prompt"},
        {"LocalTitle","本地转写","Local files"},
        {"LocalTip","可多选，直接转写到下方保存目录，不移动原文件","Select one or more files to transcribe locally. Originals stay in place."},
        {"Heading","视频下载与口播提取","Video & Transcription"},
        {"Platforms","抖音   /   YouTube   /   小红书   /   Bilibili","Douyin   /   YouTube   /   Xiaohongshu   /   Bilibili"},
        {"ClearTitle","清空","Clear"},
        {"PasteTitle","粘贴","Paste"},
        {"LinksTitle","分享链接","Shared links"},
        {"InputHint","粘贴链接或整段分享文字，可一次添加多个平台的作品。","Paste links or full share messages. You can mix multiple platforms."},
        {"OpenTitle","打开目录","Open folder"},
        {"ChangeTitle","更改","Change"},
        {"FolderTitle","保存到","Save to"},
        {"StartTitle","开始下载","Download"},
        {"GroupTitle","按平台分文件夹","Group by platform"},
        {"GroupTip","取消勾选后，所有视频直接保存在指定目录。每组图片仍有单独的文件夹。","Turn off to save all videos in one folder. Image sets still have their own folders."},
        {"SpeechTitle","同时提取口播文案","Save transcript (.md)"},
        {"SpeechTip","下载后在本机识别人声，Markdown 文案与视频保存在一起","Transcribe locally and save the Markdown file next to the video."},
        {"QueueTitle","任务队列","Queue"},
        {"EmptyTitle","还没有任务","No tasks yet"},
        {"EmptyHint","粘贴链接下载视频，或点「本地转写」选择音视频文件。","Paste links to download videos, or choose Local files to transcribe audio or video."},
        {"Shortcut","Ctrl + Enter 开始下载","Ctrl + Enter to download"},
        {"Rights","仅保存你有权下载的公开作品。","Only download public content you have permission to save."},
        {"ThemeTitle","界面配色","Color theme"},
        {"ThemeHint","选择后立即预览，软件会记住你的选择。","Select a theme to preview it. Your choice is saved automatically."},
        {"DoneTitle","完成","Done"},
        {"ReaderTitle","口播文案","Transcript"},
        {"CopyTitle","复制文案","Copy text"},
        {"CloseTitle","关闭","Close"},
        {"PromptTitle","要下载这组图片吗？","Download these images?"},
        {"SkipTitle","跳过","Skip"},
        {"ApproveTitle","下载图片","Download images"},
    };
    int theme;
    bool english;
    string preferences;
    string T(string zh,string en){return english?en:zh;}
    string ThemeTitle(int n){return Palettes[n][english?1:0];}
    Brush ColorOf(string role){return (Brush)View.Resources[role];}
    Brush green{get{return ColorOf("Accent");}}
    Brush gray{get{return ColorOf("Sub");}}
    Brush red{get{return ColorOf("Error");}}
    static Brush Paint(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    void InitAppearance(string settingsFile){
        preferences=settingsFile??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VideoExtractorOpen","appearance.txt");
        try {
            if(File.Exists(preferences)){
                var parts=File.ReadAllText(preferences).Trim().Split('|');
                if(parts.Length==2&&Regex.IsMatch(parts[0],"^[A-F]$")){
                    theme=parts[0][0]-'A';
                    english=parts[1]=="en";
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        Btn("Theme").Click+=(o,e)=>{
            Find<Grid>("Body").IsEnabled=false;
            Find<Grid>("Appearance").Visibility=Visibility.Visible;
            Find<UniformGrid>("Swatches").Children[theme].Focus();
        };
        Btn("Done").Click+=(o,e)=>CloseAppearance();
        Btn("Language").Click+=(o,e)=>{english=!english;RefreshAppearance();SaveAppearance();};
        RefreshAppearance();
    }
    void CloseAppearance(){
        Find<Grid>("Appearance").Visibility=Visibility.Collapsed;
        Find<Grid>("Body").IsEnabled=true;
        Btn("Theme").Focus();
    }
    void SaveAppearance(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(preferences));
            var tmp=preferences+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,((char)('A'+theme))+"|"+(english?"en":"zh"));
                if(File.Exists(preferences)) File.Replace(tmp,preferences,null);
                else File.Move(tmp,preferences);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }catch(Exception){
            Label("ThemeStatus").Text=T("当前设置仅本次有效。","Settings apply to this session only.");
            Notice("设置无法保存，重启后将恢复原设置。",true);
        }
    }
    void RefreshAppearance(){
        for(int i=0;i<Roles.Length;i++)View.Resources[Roles[i]]=Paint(Palettes[theme][i+2]);
        View.Resources["Error"]=Paint(theme%2==0?"#AC2931":"#FF999B");
        View.Resources["Warn"]=Paint(theme%2==0?"#835206":"#FFD58B");
        for(int i=0;i<Labels.GetLength(0);i++)View.Resources[Labels[i,0]]=Labels[i,english?2:1];
        View.FontFamily=new FontFamily(T("Microsoft YaHei UI","Segoe UI, Microsoft YaHei UI"));
        Btn("Language").Content=T("English","简体中文");
        Btn("Language").ToolTip=T("切换到英文界面","Switch to Simplified Chinese");
        Btn("Theme").ToolTip=T("切换配色","Change color theme");
        AutomationProperties.SetName(Btn("Theme"),Btn("Theme").ToolTip+" "+ThemeTitle(theme));
        Label("ThemeName").Text=ThemeTitle(theme);
        Label("ThemeStatus").Text=T("当前配色 · ","Selected · ")+ThemeTitle(theme);
        var panel=Find<UniformGrid>("Swatches");
        panel.Children.Clear();
        for(int i=0;i<Palettes.Length;i++)panel.Children.Add(Swatch(i));
        Count();
        if(Busy) start.Content=T("取消任务","Cancel");
        start.Background=Busy?red:green;
        start.Foreground=ColorOf("OnAccent");
        foreach(var line in rows.Values)Render(line,line.Last);
        RenderTotal();
        ShowNotice();
    }
    Button Swatch(int n){
        var p=Palettes[n];
        var grid=new Grid{Width=208};
        var name=new TextBlock{Text=(char)('A'+n)+"   "+ThemeTitle(n),FontSize=14,
            Foreground=Paint(p[6]),FontWeight=FontWeights.DemiBold};
        grid.Children.Add(name);
        if(n==theme)grid.Children.Add(new TextBlock{Text="✓",FontFamily=new FontFamily("Segoe UI Symbol"),
            HorizontalAlignment=HorizontalAlignment.Right,FontSize=16,Foreground=Paint(p[8])});
        var strip=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,28,0,0)};
        foreach(int k in new[]{2,4,5,7,6,8})strip.Children.Add(new Border{Width=32,Height=15,
            CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,3,0),Background=Paint(p[k])});
        grid.Children.Add(strip);
        var frame=new Border{Background=Paint(p[3]),BorderBrush=n==theme?Paint(p[8]):ColorOf("Line"),
            BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(9),Padding=new Thickness(12,10,12,10),Child=grid};
        var button=new Button{Content=frame,Height=72,Margin=new Thickness(3),Padding=new Thickness(0),
            Background=Brushes.Transparent,ToolTip=ThemeTitle(n)+"  "+p[8].ToUpperInvariant()};
        AutomationProperties.SetName(button,name.Text+(n==theme?T("，已选择",", selected"):""));
        button.Click+=(o,e)=>{
            theme=n;RefreshAppearance();SaveAppearance();
            Find<UniformGrid>("Swatches").Children[n].Focus();
        };
        return button;
    }
}
