$ErrorActionPreference='Stop'
$Root=Split-Path -Parent $PSScriptRoot
$Runtime=Join-Path $Root '.runtime'
$Catalog=Get-Content -LiteralPath "$PSScriptRoot\dependencies.json" -Encoding UTF8 -Raw | ConvertFrom-Json
if($Catalog.schema -ne 1 -or $Catalog.arch -ne 'win-x64' -or ($Catalog.packages.id -join ',') -cne 'node,ffmpeg,ytdlp,speech'){throw 'Invalid dependency catalog.'}
function Get-RuntimeReport {
    $doctor=Join-Path $Root 'engine\doctor.exe'
    if(!(Test-Path -LiteralPath $doctor)){throw 'Run setup\build.ps1 first.'}
    $raw=& $doctor
    if($LASTEXITCODE -ne 0){throw 'Integrity check failed.'}
    foreach($entry in ($raw|ConvertFrom-Json)){$entry}
}
function Get-Selection([string]$Feature){
    switch($Feature){
        'Base'      { 'node','ffmpeg' }
        'Platforms' { 'node','ffmpeg','ytdlp' }
        'Speech'    { 'node','ffmpeg','speech' }
        'All'       { 'node','ffmpeg','ytdlp','speech' }
        default {throw 'Unknown feature.'}
    }
}
function Assert-LocalChild([string]$Path){
    $full=[IO.Path]::GetFullPath($Path)
    if(!$full.StartsWith($Root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Operation outside project.'}
    $parent=$full
    while($parent -and $parent -ne $Root){
        if([IO.File]::Exists($parent) -or [IO.Directory]::Exists($parent)){
            if([IO.File]::GetAttributes($parent) -band [IO.FileAttributes]::ReparsePoint){throw "Refusing linked path: $parent"}
        }
        $parent=[IO.Path]::GetDirectoryName($parent)
    }
}
function New-LocalDirectory([string]$Path){
    Assert-LocalChild $Path
    [void][IO.Directory]::CreateDirectory($Path)
    Assert-LocalChild $Path
}
function Get-LocalHash([string]$Path){
    $s=[IO.File]::OpenRead($Path)
    $sha=[Security.Cryptography.SHA256]::Create()
    try{[BitConverter]::ToString($sha.ComputeHash($s)).Replace('-','').ToLowerInvariant()}
    finally{$s.Dispose();$sha.Dispose()}
}
function Enter-SetupLock {
    New-LocalDirectory $Runtime
    $lockFile=Join-Path $Runtime '.install.lock'
    Assert-LocalChild $lockFile
    [IO.File]::Open($lockFile,'OpenOrCreate','ReadWrite','None')
}
function Move-ToBackup([string]$Id){
    if($Id -notin $Catalog.packages.id){throw 'Bad package id.'}
    $src=Join-Path $Runtime $Id
    Assert-LocalChild $src
    if(!(Test-Path -LiteralPath $src -PathType Container)){return}
    $archive=Join-Path $Runtime 'backups'
    New-LocalDirectory $archive
    $dst=Join-Path $archive ($Id+'-'+[guid]::NewGuid().ToString('N'))
    Assert-LocalChild $dst
    [IO.Directory]::Move($src,$dst)
    $dst
}
function Test-Package([string]$Id,[string]$Folder){
    $exe=''; $argv=@()
    switch($Id){
        node {$exe='node.exe';$argv=@('--version')}
        ffmpeg {$exe='ffmpeg.exe';$argv=@('-version')}
        ytdlp {$exe='yt-dlp.exe';$argv=@('--ignore-config','--no-plugin-dirs','--version')}
        speech {
            $exe='py\python.exe'
            $argv=@('-I','-B','-X','utf8',"$Root\engine\test_model.py",$Folder)
        }
        default {throw 'Unknown component.'}
    }
    $program=Join-Path $Folder $exe
    $result=& $program @argv
    if($LASTEXITCODE -ne 0){throw "Self-test failed: $Id (exit $LASTEXITCODE)"}
    Write-Host ("PASS "+$Id+"  "+($result|Select-Object -First 1))
    if($Id -eq 'ffmpeg'){
        & "$Folder\ffprobe.exe" -version | Out-Null
        if($LASTEXITCODE -ne 0){throw 'ffprobe unavailable.'}
    }
}

