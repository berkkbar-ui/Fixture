# Garments to textures and shapes, then all ten bodies, then the import. No time limit: run it in the background. Stops at the first step whose files are not new and whole.
#   people.ps1            bodies and import
#   people.ps1 'shirt long shorts'    those garments first
param([string]$garments = '')
. C:\FixtureGraphics\toolbox\env.ps1
function Test-Fresh($paths, $since) { $bad = $paths | Where-Object { $i = Get-Item $_ -ErrorAction SilentlyContinue; -not $i -or $i.Length -lt 10000 -or $i.LastWriteTime -lt $since }; if ($bad) { "FAILED, old or empty: $($bad -join ' ')"; exit 1 } }
$began = Get-Date
if ($garments) {
    $names = $garments -split ' '
    $names | ForEach-Object { Start-Job -ArgumentList $_ { param($w) . C:\FixtureGraphics\toolbox\env.ps1; Invoke-Blender tools\blender\folds.py $w | Where-Object { $_ -match 'rror|line \d' } } } | Wait-Job | Receive-Job
    Test-Fresh ($names | ForEach-Object { "build\character\$_.npz"; foreach ($n in 'stand', 'run', 'up', 'crouch') { "godot\textures\folds_${_}_$n.png" } }) $began
}
$then = Get-Date
'0 1 2 3', '4 5 6', '7 8 9' | ForEach-Object { Start-Job -ArgumentList $_ { param($w) . C:\FixtureGraphics\toolbox\env.ps1; $n = $w -split ' '; Invoke-Blender tools\blender\footballer.py @n | Where-Object { $_ -match 'rror|line \d' } } } | Wait-Job | Receive-Job
Test-Fresh (0..9 | ForEach-Object { "godot\models\Body$_.glb" }) $then
Invoke-Game --headless --import | Out-File C:\FixtureGraphics\scratch\import.txt -Encoding utf8
Select-String -Path C:\FixtureGraphics\scratch\import.txt -Pattern 'ERROR' | Select-Object -First 6 | ForEach-Object Line
"complete, $([int]((Get-Date) - $began).TotalSeconds) s"