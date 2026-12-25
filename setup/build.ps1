# Local, offline Windows x64 build. Run in Windows PowerShell 5.1 or PowerShell 7.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$src=Join-Path $root 'src'
$cc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf=Join-Path (Split-Path $cc) 'WPF'
if(!(Test-Path -LiteralPath $cc)){throw 'Install .NET Framework 4.8 on 64-bit Windows first.'}
$opts=@('/nologo','/codepage:65001','/platform:x64','/nowarn:0649','/optimize+','/reference:System.Web.Extensions.dll')
$refs=@("/reference:$wpf\PresentationCore.dll","/reference:$wpf\PresentationFramework.dll","/reference:$wpf\WindowsBase.dll",'/reference:System.Xaml.dll','/reference:System.Windows.Forms.dll',"/resource:$src\Main.xaml,Main.xaml","/win32icon:$root\assets\app.ico","/resource:$root\assets\app.ico,App.ico")
& $cc @opts /target:exe /reference:System.Net.Http.dll "/out:$root\engine\download.exe" "$src\Command.cs" "$src\Downloader.cs"
if($LASTEXITCODE){throw 'Download helper build failed.'}
& $cc @opts /target:exe "/out:$root\engine\doctor.exe" "$src\Runtime.cs" "$src\Doctor.cs"
if($LASTEXITCODE){throw 'Environment helper build failed.'}
& $cc @opts @refs /target:winexe "/out:$root\VideoExtractor.Open.exe" "$src\Desktop.cs" "$src\Worker.cs" "$src\Appearance.cs" "$src\Messages.cs" "$src\Runtime.cs" "$src\EnvironmentPage.cs"
if($LASTEXITCODE){throw 'App build failed.'}
Write-Output "Built $root\VideoExtractor.Open.exe"
