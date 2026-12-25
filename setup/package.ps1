# Build release archives from an explicit list. Never archive the working tree.
. "$PSScriptRoot\common.ps1"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source=@(
    '.gitignore','AGENTS.md','CHANGELOG.md','DISCLAIMER.md','LICENSE','README_EN.md','README.md','THIRD_PARTY_NOTICES.md',
    '使用说明.html','USER_GUIDE.md','USER_GUIDE.html','assets/app.ico','docs/INSTALL.md',
    'docs/screenshots/overview.png','docs/screenshots/transcript.png','docs/screenshots/runtime.png','docs/screenshots/images.png',
    'engine/download.mjs','engine/recognize.py','engine/share.mjs','engine/speech.mjs','engine/test_model.py',
    'setup/build.ps1','setup/check-env.ps1','setup/common.ps1','setup/dependencies.json','setup/install.ps1','setup/package.ps1','setup/uninstall.ps1','setup/verify.ps1',
    'src/Appearance.cs','src/Command.cs','src/Desktop.cs','src/Doctor.cs','src/Downloader.cs','src/EnvironmentPage.cs','src/Main.xaml','src/Messages.cs','src/Runtime.cs','src/Worker.cs',
    'tests/links.mjs','tests/offline.ps1','tests/README.md'
)
$binary=@('VideoExtractor.Open.exe','engine/doctor.exe','engine/download.exe')
$dist=Join-Path $Root 'dist'
New-LocalDirectory $dist
$stem='VideoExtractor-Open-1.0.0'
$lines=foreach($target in 'source','windows-x64'){
    $names=$source
    if($target -eq 'windows-x64'){$names+=$binary}
    $file=Join-Path $dist "$stem-$target.zip"
    Assert-LocalChild $file
    if(Test-Path -LiteralPath $file){throw "Already exists. Preserve or move the previous archive: $file"}
    $zip=[IO.Compression.ZipFile]::Open($file,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($name in $names){
            $src=Join-Path $Root $name
            Assert-LocalChild $src
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$src,"$stem/$name")
        }
    }finally{$zip.Dispose()}
    "$(Get-LocalHash $file)  $([IO.Path]::GetFileName($file))"
}
$sums=Join-Path $dist 'SHA256SUMS'
Assert-LocalChild $sums
if(Test-Path -LiteralPath $sums){throw 'Previous SHA256SUMS exists.'}
$lines|Set-Content -LiteralPath $sums -Encoding Ascii
$lines
