# Builds heads, three at a time, then the keepers' long shirts.
. C:\FixtureGraphics\toolbox\env.ps1
$log='C:\FixtureGraphics\scratch\heads.log'; "started $(Get-Date -Format HH:mm:ss)" | Set-Content $log
$sets=@((0..10),(11..21),(22..32)); $jobs=foreach($s in $sets){ Start-Job -ArgumentList (,$s) { param($s) . C:\FixtureGraphics\toolbox\env.ps1; Invoke-Blender tools\blender\heads.py @s | Where-Object { $_ -match 'vertices|rror|line|Exit|first' } } }
$jobs | Wait-Job | Receive-Job | Add-Content $log; "done $(Get-Date -Format HH:mm:ss)" | Add-Content $log
if($args -contains 'long'){ & C:\FixtureGraphics\toolbox\drape.ps1 'long:stand+run+up;long:crouch' }
