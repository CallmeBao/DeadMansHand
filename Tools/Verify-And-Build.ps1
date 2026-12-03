param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $project 'Assets'))) { throw 'Run this script from the project Tools directory.' }
New-Item -ItemType Directory -Path (Join-Path $project 'QA\FullGame') -Force | Out-Null
$log = Join-Path $project 'QA\FullGame\build.log'
$process = Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"' + $project + '"'),'-executeMethod','DeadMansHand.Full.FullBuild.Windows','-logFile',('"' + $log + '"')) -WindowStyle Hidden -PassThru
 $process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Unity build failed. See $log" }
$game = Join-Path $project 'Build\DeadMansHand\DeadMansHand.exe'
$smoke = Start-Process -FilePath $game -ArgumentList @('-fullSmoke','-force-d3d11','-screen-fullscreen','0','-screen-width','1600','-screen-height','900','-logFile',('"' + (Join-Path $project 'QA\FullGame\player.log') + '"')) -WindowStyle Hidden -PassThru
 $smoke.WaitForExit()
if ($smoke.ExitCode -ne 0) { throw 'Game smoke failed. See player.log and Build/DeadMansHand/QA.' }
Write-Host 'PASS: Build, rules, presentation checks and player smoke.'

