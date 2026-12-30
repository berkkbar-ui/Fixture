# Puts Git, Godot, Blender and Python on the path and works in the checkout that this file belongs to. Use:  . tools\session\env.ps1
$env:Path = "C:\FixtureGraphics\toolbox\godot;C:\Users\berk3\Tools\git\cmd;C:\Users\berk3\Tools\blender-5.3.1\blender-5.3.1-windows-x64;C:\FixtureGraphics\toolbox\py\Scripts;$env:Path"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$FixtureRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
Set-Location $FixtureRoot
New-Item -ItemType Directory -Force "$FixtureRoot\build\logs" | Out-Null
# The game with a user folder of its own, so that it never writes over the settings or pictures of another copy. PowerShell splits a,b into two arguments and swallows the two dashes that
# come before the options of the game: without them the game shows its menu and never ends. Both are put back.
function Invoke-Game {
    $list = @($args | ForEach-Object { if ($_ -is [array]) { $_ -join ',' } else { "$_" } })
    if ($list -notcontains '--') {
        $first = 0
        while ($first -lt $list.Count -and $list[$first] -notmatch '^--([\w-]+=|smoke$)') { $first++ }
        if ($first -lt $list.Count) { $list = @($list | Select-Object -First $first) + '--' + @($list | Select-Object -Skip $first) }
    }
    $old = $env:APPDATA; $env:APPDATA = 'C:\FixtureGraphics\userdata-integration'
    New-Item -ItemType Directory -Force $env:APPDATA | Out-Null
    try { & godot.exe --path "$FixtureRoot\godot" @list | Out-String -Stream } finally { $env:APPDATA = $old }
}
# A script of tools/blender inside Blender, with the packages of the toolbox. What follows the script goes to it (PowerShell itself eats the two dashes).
function Invoke-Blender { $env:PYTHONPATH='C:\FixtureGraphics\toolbox\pylib'; $script=$args[0]; $rest=@($args | Select-Object -Skip 1); $all=@('-b','--factory-startup','--python-use-system-env','--python-exit-code','1','--python',$script,'--')+$rest; $old=$ErrorActionPreference; $ErrorActionPreference='Continue'; try { & blender.exe @all 2>&1 | ForEach-Object { "$_" } | Where-Object { $_ -notmatch 'Saved:|Fra:|^\s*Time:|DeprecationWarning|User property type|FBX version|^INFO |INFO:|use_nodes|^$|Blender quit|Read blend|hash 6dba' } } finally { Remove-Item Env:PYTHONPATH; $ErrorActionPreference=$old } }
