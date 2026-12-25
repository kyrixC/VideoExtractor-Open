param(
    [ValidateSet('Base','Platforms','Speech','All')][string]$Feature='Base',
    [switch]$Approve,[switch]$Offline,[switch]$Repair
)
. "$PSScriptRoot\common.ps1"
$ids=Get-Selection $Feature
$report=@(Get-RuntimeReport)
$todo=@($Catalog.packages | Where-Object {
    $_.id -in $ids -and ($Repair -or $_.id -notin @($report|Where-Object status -eq 'ready').id)
})
if(!$todo.Count){Write-Host "Already installed: $Feature. No changes.";return}
$cache=Join-Path $Runtime 'cache'
$plan=foreach($p in $todo){
    foreach($item in $p.items){
        $uri=[uri]$item.url
        if($uri.Scheme -ne 'https' -or $uri.UserInfo -or !$uri.IsDefaultPort -or
           $uri.Host -notin @('github.com','www.python.org','nodejs.org','files.pythonhosted.org') -or
           $item.sha256 -cnotmatch '^[0-9a-f]{64}$' -or $item.name -cnotmatch '^[a-z]+$'){throw 'Invalid source.'}
        $local=Join-Path $cache $item.sha256
        Assert-LocalChild $local
        $hit=(Test-Path -LiteralPath $local -PathType Leaf) -and ((Get-LocalHash $local) -eq $item.sha256)
        [pscustomobject]@{package=$p.id;version=$p.version;source=$item.url;cached=$hit;bytes=$item.bytes;sha256=$item.sha256}
    }
}
$plan|Format-List package,version,source,cached,bytes,sha256|Out-Host
$total=($plan|Where-Object {!$_.cached}|Measure-Object bytes -Sum).Sum
Write-Host ("Approx. download {0:N1} MiB. Destination: {1}. Existing replaced packages go to backups." -f ($total/1MB),$Runtime)
if(!$Approve){Write-Host 'Preview only. Confirm packages, sources and location before adding -Approve.';return}
if($Offline -and $total){throw 'Offline cache missing or invalid. No download attempted.'}
$curl=Join-Path $env:WINDIR 'System32\curl.exe'
$tar=Join-Path $env:WINDIR 'System32\tar.exe'
if(!(Test-Path -LiteralPath $tar) -or (!$Offline -and !(Test-Path -LiteralPath $curl))){throw 'Windows tar and curl are required.'}
function Get-Asset($Item){
    $file=Join-Path $cache $Item.sha256
    Assert-LocalChild $file
    if(Test-Path -LiteralPath $file){
        if((Get-LocalHash $file) -eq $Item.sha256){return $file}
        if($Offline){throw 'Invalid cached file.'}
        $bad=$file+'.invalid-'+[guid]::NewGuid().ToString('N')
        Assert-LocalChild $bad
        [IO.File]::Move($file,$bad)
    }
    if($Offline){throw 'Offline cache incomplete.'}
    $temp=$file+'.'+[guid]::NewGuid().ToString('N')+'.partial'
    Assert-LocalChild $temp
    Write-Host "Downloading $($item.name) from $($item.url)"
    & $curl --disable --fail --silent --show-error --location --proto '=https' --proto-redir '=https' --retry 2 --connect-timeout 25 --max-time 1200 --output $temp $Item.url
    if($LASTEXITCODE){throw "Could not download $($Item.name). Retry the same feature later."}
    if((Get-LocalHash $temp) -ne $Item.sha256){throw "SHA256 mismatch for $($Item.name). Stopped before extraction."}
    [IO.File]::Move($temp,$file)
    return $file
}
function Expand-Asset([string]$Archive,[string]$Destination){
    New-LocalDirectory $Destination
    & $tar -xf $Archive -C $Destination
    if($LASTEXITCODE){throw 'Archive extraction failed.'}
    if(Get-ChildItem -LiteralPath $Destination -Recurse -Force -Attributes ReparsePoint){throw 'Unexpected link.'}
}
function Install-PackageFiles($Package,$Folder){
    $files=@{}
    foreach($item in $Package.items){$files[$item.name]=Get-Asset $item}
    $scratch=$Folder+'.extract'
    switch($Package.id){
        node {
            Expand-Asset $files.node $scratch
            $dir=Join-Path $scratch ("node-v"+$Package.version+"-win-x64")
            Copy-Item -LiteralPath "$dir\node.exe","$dir\LICENSE" -Destination $Folder
        }
        ffmpeg {
            Expand-Asset $files.ffmpeg $scratch
            $dir=Join-Path $scratch ("ffmpeg-"+$Package.version+"-essentials_build")
            Copy-Item -LiteralPath "$dir\bin\ffmpeg.exe","$dir\bin\ffprobe.exe" -Destination $Folder
            Get-ChildItem -LiteralPath $dir -File -Filter 'LICENSE*' |Copy-Item -Destination $Folder
        }
        ytdlp {Copy-Item -LiteralPath $files.ytdlp -Destination "$Folder\yt-dlp.exe"}
        speech {
            Expand-Asset $files.python "$Folder\py"
            foreach($id in 'numpy','core','sherpa'){Expand-Asset $files[$id] "$Folder\py\Lib\site-packages"}
            @('python314.zip','.','Lib\site-packages')|Set-Content -Encoding Ascii -LiteralPath "$Folder\py\python314._pth"
            Expand-Asset $files.model $scratch
            $model=Join-Path $scratch 'sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17'
            New-LocalDirectory "$Folder\model"
            Copy-Item -LiteralPath "$model\model.int8.onnx","$model\tokens.txt","$model\README.md" -Destination "$Folder\model"
            Copy-Item -LiteralPath $files.vad -Destination "$Folder\silero_vad.onnx"
        }
    }
    foreach($path in $Package.required){if(!(Test-Path -LiteralPath (Join-Path $Folder $path) -PathType Leaf)){throw "Required file missing: $path"}}
    Test-Package $Package.id $Folder
    $hashes=@{}
    foreach($f in (Get-ChildItem -LiteralPath $Folder -Recurse -File -Force)){
        $key=$f.FullName.Substring($Folder.Length+1).Replace('\','/')
        $hashes[$key]=Get-LocalHash $f.FullName
    }
    $receipt=@{source=($Package.items.sha256 -join ':');files=$hashes}
    $receipt|ConvertTo-Json -Depth 5 -Compress|Set-Content -LiteralPath "$Folder\receipt.json" -Encoding UTF8
    if(Test-Path -LiteralPath $scratch){
        Assert-LocalChild $scratch
        if((Split-Path $scratch -Parent) -ne $Runtime -or (Split-Path $scratch -Leaf) -notmatch '^stage-[0-9a-f]{32}\.extract$'){throw 'Invalid staging path.'}
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
$lock=Enter-SetupLock
try{
    New-LocalDirectory $cache
    foreach($p in $todo){
        $folder=Join-Path $Runtime ('stage-'+[guid]::NewGuid().ToString('N'))
        New-LocalDirectory $folder
        Install-PackageFiles $p $folder
        $target=Join-Path $Runtime $p.id
        Assert-LocalChild $target
        $previous=Move-ToBackup $p.id
        try{[IO.Directory]::Move($folder,$target)}
        catch{
            if($previous -and !(Test-Path -LiteralPath $target)){Assert-LocalChild $previous;[IO.Directory]::Move($previous,$target)}
            throw
        }
        Write-Host "Installed $($p.id) $($p.version)"
    }
}finally{$lock.Dispose()}
& "$PSScriptRoot\verify.ps1" -Feature $Feature
