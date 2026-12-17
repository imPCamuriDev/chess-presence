#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "$0")"
dotnet msbuild linux/ChessPresence.Linux.csproj -nologo -t:ValidateDiscordId
npm ci --ignore-scripts --no-audit --no-fund
dotnet publish linux/ChessPresence.Linux.csproj -c Release -r linux-x64 --self-contained false \
  -p:PublishSingleFile=true -p:DebugType=None -o dist/linux
chmod +x dist/linux/ChessPresence
echo 'Build concluído em dist/linux/ChessPresence'
