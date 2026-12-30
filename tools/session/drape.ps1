# Drapes everything, three at a time.   drape.ps1
. "$PSScriptRoot\env.ps1"
$log="$FixtureRoot\build\logs\drape.log"; "started $(Get-Date -Format HH:mm:ss)" | Set-Content $log
function Start-Set($which,$poses){
  $wait=[Collections.Queue]::new(@($poses)); $run=@()
  while($wait.Count -or $run.Count){
    while($wait.Count -and $run.Count -lt 3){ $p=$wait.Dequeue(); $run+=Start-Job -ArgumentList $which,$p,$PSScriptRoot { param($w,$p,$here) . "$here\env.ps1"; Invoke-Blender tools\blender\garment.py drape $w $p | Select-Object -Last 6 } }
    $done=Wait-Job -Job $run -Any; Receive-Job $done | Add-Content $log; "  $(Get-Date -Format HH:mm:ss)" | Add-Content $log; $run=@($run | Where-Object { $_.Id -notin @($done).Id })
  } }
$k="$FixtureRoot\build\character"
foreach($set in ($args[0] -split ';')){ $w,$p=$set -split ':'; if($w -eq 'copy'){ Copy-Item "$k\shorts-stand.npz" "$k\shorts-up.npz" -Force } else { Start-Set $w ($p -split '\+') } }
"all done $(Get-Date -Format HH:mm:ss)" | Add-Content $log; Get-Content $log

