param([switch]$Json)
. "$PSScriptRoot\common.ps1"
$report=@(Get-RuntimeReport)
if($Json){ConvertTo-Json -InputObject $report -Depth 4 -Compress}
else{$report|Select-Object id,name,version,status,@{Name='ApproxMiB';Expression={[math]::Round($_.bytes/1MB,1)}}|Format-Table -AutoSize}
