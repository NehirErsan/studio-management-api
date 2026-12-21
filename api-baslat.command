#!/bin/zsh
# Studio Management API'yi http://localhost:5050 adresinde başlatır.
cd "$(dirname "$0")" || exit 1
exec > >(tee api-log.txt) 2>&1
DOTNET=$(command -v dotnet || ls /usr/local/share/dotnet/dotnet $HOME/.dotnet/dotnet 2>/dev/null | head -1)
if [ -z "$DOTNET" ]; then echo "❌ .NET SDK bulunamadı. https://dotnet.microsoft.com/download/dotnet/10.0 adresinden .NET 10 SDK kurun."; exit 1; fi
echo ".NET: $($DOTNET --version)"
echo "--- 5050 portunu kullanan:"; lsof -nP -iTCP:5050 -sTCP:LISTEN; echo "---"
$DOTNET restore --locked-mode && $DOTNET build --no-restore && $DOTNET run --no-build --launch-profile http
