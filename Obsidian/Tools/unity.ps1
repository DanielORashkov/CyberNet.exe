# Runs the project's own Unity (6000.3.11f1) without a window on the scratch copy, at low priority, and reports the end of its log.
param([Parameter(Mandatory)][string]$Log, [string]$Project = 'W:\g', [string[]]$UnityArgs, [string]$ShotDir = '')
$ErrorActionPreference = 'Stop'
if ($ShotDir) { New-Item -ItemType Directory -Force $ShotDir | Out-Null; $env:CYBERNET_SHOT_DIR = $ShotDir }
$all = @('-batchmode', '-projectPath', $Project, '-logFile', $Log) + $UnityArgs
$t = Get-Date
$p = Start-Process 'F:\Unity\6000.3.11f1\Editor\Unity.exe' -ArgumentList $all -PassThru
$p.PriorityClass = 'BelowNormal'
$p.WaitForExit()
"exit $($p.ExitCode) after $([int]((Get-Date) - $t).TotalSeconds) s"
