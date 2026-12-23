#!/bin/zsh
# Çalışan API'yi (5050) durdurur, derler ve Supabase (Postgres) modunda arka planda yeniden başlatır.
cd "$(dirname "$0")/.." || exit 1
DOTNET=$(command -v dotnet || ls /usr/local/share/dotnet/dotnet $HOME/.dotnet/dotnet 2>/dev/null | head -1)
lsof -ti tcp:5050 | xargs kill 2>/dev/null; sleep 2
"$DOTNET" build -c Debug 2>&1 | tail -3 > .claude-build.log
Storage__Provider=Postgres nohup "$DOTNET" run --no-build --launch-profile http > .claude-api-postgres.log 2>&1 &
sleep 8
echo "API durumu:"; curl -s http://localhost:5050/api/auth/getSetupStatus; echo
echo "Bu pencereyi kapatabilirsin."
