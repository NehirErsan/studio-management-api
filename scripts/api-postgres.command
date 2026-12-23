#!/bin/zsh
# Bağlantı daha önce supabase-baglan.command ile kaydedildiyse API'yi Postgres modunda başlatır.
cd "$(dirname "$0")/.." || exit 1
DOTNET=$(command -v dotnet || ls /usr/local/share/dotnet/dotnet $HOME/.dotnet/dotnet 2>/dev/null | head -1)
Storage__Provider=Postgres "$DOTNET" run --launch-profile http 2>&1 | tee .claude-api-postgres.log
