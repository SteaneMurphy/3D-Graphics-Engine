#!/bin/bash
# Runs the game with Windows' dotnet from WSL, so mouse grab works.
cd "$(dirname "$0")"
"/mnt/c/Program Files/dotnet/dotnet.exe" run --project "$(wslpath -w GPR202_A3.csproj)"
