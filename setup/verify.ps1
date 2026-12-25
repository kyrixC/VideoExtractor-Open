param([ValidateSet('Base','Platforms','Speech','All')][string]$Feature='Base')
. "$PSScriptRoot\common.ps1"
$ids=Get-Selection $Feature
$rows=@(Get-RuntimeReport|Where-Object {$_.id -in $ids})
foreach($row in $rows){if($row.status -ne 'ready'){throw "$($row.id) $($row.status) - run install.ps1 -Feature $Feature after approval."}}
foreach($row in $rows){Test-Package $row.id (Join-Path $Runtime $row.id)}
foreach($script in 'download.mjs','share.mjs','speech.mjs'){
    & "$Runtime\node\node.exe" --check "$Root\engine\$script"
    if($LASTEXITCODE){throw "Invalid $script"}
}
if(!(Test-Path -LiteralPath "$Root\VideoExtractor.Open.exe") -or !(Test-Path -LiteralPath "$Root\engine\download.exe")){throw 'Rebuild application.'}
Write-Host "Verified $Feature offline."
