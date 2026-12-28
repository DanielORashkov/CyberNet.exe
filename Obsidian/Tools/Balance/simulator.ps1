# Puts the project and the fight simulator into a copy and builds Builds\Sim\Sim.exe there. -Remove takes the simulator out again:
# always do that before a web build from the same copy. Never run it on the project itself.
param([string]$Project = (Resolve-Path "$PSScriptRoot\..\..\..").Path, [string]$Copy = 'C:\cntest',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', [switch]$Remove)
if ((Resolve-Path $Copy).Path -eq $Project) { throw 'That is the project, not a copy' }
$sim = "$Copy\Assets\Scripts\Sim"
if ($Remove) {
    foreach ($f in $sim, "$sim.meta", "$Copy\Assets\Editor\SimBuild.cs", "$Copy\Assets\Editor\SimBuild.cs.meta") { if (Test-Path $f) { Remove-Item $f -Recurse -Confirm:$false } }
    'The simulator is out of the copy'; return
}
robocopy "$Project\Assets" "$Copy\Assets" /MIR /MT:16 /NFL /NDL /NJH /NJS /NP /XD $sim /XF SimBuild.cs SimBuild.cs.meta Sim.meta | Out-Null
New-Item -ItemType Directory -Force $sim | Out-Null
Copy-Item "$PSScriptRoot\BalanceSim.cs", "$PSScriptRoot\SimPlayer.cs" $sim
Copy-Item "$PSScriptRoot\SimBuild.cs" "$Copy\Assets\Editor"
$p = Start-Process $Unity -ArgumentList '-batchmode', '-nographics', '-quit', '-projectPath', "`"$Copy`"", '-buildTarget', 'Win64', '-executeMethod', 'SimBuild.Build', '-logFile', "`"$Copy\simbuild.log`"" -PassThru -WindowStyle Hidden
$p.WaitForExit()
"exit $($p.ExitCode)"
Select-String -Path "$Copy\simbuild.log" -Pattern 'error CS|\[SimBuild\]' | Select-Object -First 20 -ExpandProperty Line
