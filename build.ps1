$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet msbuild src/ChessPresence.csproj -nologo -t:ValidateDiscordId
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    npm.cmd ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet publish src/ChessPresence.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o dist/windows
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host 'Build concluido: dist/windows/Chess.com.exe'
} finally {
    Pop-Location
}
