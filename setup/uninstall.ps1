param([Parameter(Mandatory=$true)][ValidateSet('Platforms','Speech','All')][string]$Feature,[switch]$Approve,[switch]$Purge)
. "$PSScriptRoot\common.ps1"
if($Purge){
    if($Feature -ne 'All'){throw 'Use -Purge only with -Feature All.'}
    Assert-LocalChild $Runtime
    Write-Host "Permanently remove $Runtime including all components, models, backups, staging files and cache. Keep app, Downloads and preferences."
    if(!$Approve){Write-Host 'Preview only. Explicit approval required before permanent removal.';return}
    if(!(Test-Path -LiteralPath $Runtime)){Write-Host 'Already removed.';return}
    & "$Root\engine\doctor.exe" --purge-approved
    if($LASTEXITCODE -ne 0 -or (Test-Path -LiteralPath $Runtime)){throw 'Removal incomplete. Check .runtime for unknown files, links or running tasks.'}
    Write-Host 'Runtime removed.'
    return
}
if(!(Test-Path -LiteralPath $Runtime)){Write-Host 'No runtime installed.';return}
$ids=switch($Feature){Platforms{'ytdlp'} Speech{'speech'} All{$Catalog.packages.id}}
Write-Host "Detach $ids from $Runtime into .runtime\backups. No media or settings are removed."
if(!$Approve){Write-Host 'Preview only. Ask for approval before using -Approve.';return}
$lock=Enter-SetupLock
try{foreach($id in $ids){Move-ToBackup $id}}finally{$lock.Dispose()}
