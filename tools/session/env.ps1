# Puts Git, Godot, Blender and Python on the path. Use:  . C:\FixtureGraphics\toolbox\env.ps1
$env:Path = "C:\FixtureGraphics\toolbox\godot;C:\Users\berk3\Tools\git\cmd;C:\Users\berk3\Tools\blender-5.3.1\blender-5.3.1-windows-x64;C:\FixtureGraphics\toolbox\py\Scripts;$env:Path"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Set-Location C:\FixtureGraphics\Fixture
# The game with a user folder of its own, so that it never writes over the settings or pictures of another copy.
function Invoke-Game { $old=$env:APPDATA; $env:APPDATA='C:\FixtureGraphics\userdata'; try { & godot.exe --path C:\FixtureGraphics\Fixture\godot @args | Out-String -Stream } finally { $env:APPDATA=$old } }
# A script of tools/blender inside Blender, with the packages of the toolbox. What follows the script goes to it (PowerShell itself eats the two dashes).
function Invoke-Blender { $env:PYTHONPATH='C:\FixtureGraphics\toolbox\pylib'; $script=$args[0]; $rest=@($args | Select-Object -Skip 1); $all=@('-b','--factory-startup','--python-use-system-env','--python-exit-code','1','--python',$script,'--')+$rest; $old=$ErrorActionPreference; $ErrorActionPreference='Continue'; try { & blender.exe @all 2>&1 | ForEach-Object { "$_" } | Where-Object { $_ -notmatch 'Saved:|Fra:|^\s*Time:|DeprecationWarning|User property type|FBX version|^INFO |INFO:|use_nodes|^$|Blender quit|Read blend|hash 6dba' } } finally { Remove-Item Env:PYTHONPATH; $ErrorActionPreference=$old } }

