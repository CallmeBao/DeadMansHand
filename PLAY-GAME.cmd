@echo off
setlocal
cd /d "%~dp0"
if not exist "Build\DeadMansHand\DeadMansHand.exe" (
  echo Build missing. Read README-2-RUN.md to build in Unity.
  pause
  exit /b 1
)
start "Dead Man's Hand" "Build\DeadMansHand\DeadMansHand.exe"
