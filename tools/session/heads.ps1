# Builds heads, three at a time: heads.ps1 for all, heads.ps1 '21 17' for some. Takes 40 s a head and has no time limit, so run it in the background. Then checks that every
# file is new and whole. The log says "complete" only if they all are: import nothing before that.
param([string]$numbers = ((0..32) -join ' '))
. C:\FixtureGraphics\toolbox\env.ps1
$log='C:\FixtureGraphics\scratch\heads.log'; $began=Get-Date; "started $($began.ToString('HH:mm:ss')): $numbers" | Set-Content $log
$all=$numbers -split ' '; $sets=@('','',''); for($i=0;$i -lt $all.Count;$i++){ $sets[$i % 3]="$($sets[$i % 3]) $($all[$i])".Trim() }
$jobs=foreach($s in ($sets | Where-Object { $_ })){ Start-Job -ArgumentList $s { param($s) . C:\FixtureGraphics\toolbox\env.ps1; $n=$s -split ' '; Invoke-Blender tools\blender\heads.py @n | Where-Object { $_ -match 'vertices|rror|line \d|Exit|first' } } }
$jobs | Wait-Job | Receive-Job | Add-Content $log
$bad=foreach($n in $all){ foreach($f in "godot\textures\head$n.webp","godot\textures\head${n}_relief.webp","godot\models\Head$n.glb"){ $i=Get-Item $f -ErrorAction SilentlyContinue; if(-not $i -or $i.Length -lt 10000 -or $i.LastWriteTime -lt $began){ $f } } }
$unread=& python -c "import sys; from PIL import Image
for f in sys.argv[1:]:
    try: Image.open(f).load()
    except Exception: print(f)" @($all | ForEach-Object { "godot/textures/head$_.webp"; "godot/textures/head${_}_relief.webp" })
$(if($bad -or $unread){ "FAILED: $bad $unread" } else { 'complete' }) + " $(Get-Date -Format HH:mm:ss)" | Add-Content $log
Get-Content $log