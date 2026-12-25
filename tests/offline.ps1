# Run after build.ps1. This check never installs packages.
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\setup\common.ps1"
$before=Test-Path -LiteralPath $Runtime
$report=@(Get-RuntimeReport)
if(($report.id -join ',') -ne 'node,ffmpeg,ytdlp,speech'){throw 'Invalid runtime report'}
if(!$before -and @($report | Where-Object status -ne 'missing').Count){throw 'Unexpected shared packages'}
$assets=@($Catalog.packages|ForEach-Object {$_.items})
if($assets.Count -ne 9){throw 'Unexpected asset count'}
foreach($item in $assets){
    if($item.url -notmatch '^https://' -or $item.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $item.bytes -le 0){throw 'Invalid asset'}
}
[xml]$layout=Get-Content -Raw -Encoding UTF8 -LiteralPath "$Root\src\Main.xaml"
$controls=@($layout.SelectNodes('//*[@Name]')|ForEach-Object {$_.GetAttribute('Name')})
foreach($name in 'RuntimeButton','RuntimePage','Rescan','Instructions','CopyAgent','ComponentRows','Purge','AbortPurge','DeleteRuntime','ConfirmPurge'){
    if($name -notin $controls){throw "Missing control $name"}
}
foreach($feature in 'Base','Platforms','Speech','All'){
    $ids=Get-Selection $feature
    if(('speech' -in $ids) -ne ($feature -in 'Speech','All') -or ('ytdlp' -in $ids) -ne ($feature -in 'Platforms','All')){throw 'Unexpected package selection'}
}
if(!$before){
    & "$Root\setup\install.ps1" -Feature All -Offline
    & "$Root\setup\uninstall.ps1" -Feature All -Purge
    if(Test-Path -LiteralPath $Runtime){throw 'Preview modified runtime'}
}
if(@($report | Where-Object {$_.id -eq 'node' -and $_.status -eq 'ready'}).Count){
    & "$Runtime\node\node.exe" "$PSScriptRoot\links.mjs"
    if($LASTEXITCODE){throw 'Link test failed'}
}else{Write-Host 'SKIP link test until Base is installed.'}
Write-Host 'PASS offline checks'
