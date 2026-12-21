#!/bin/zsh
# Çalışan API'ye (http://localhost:5050) karşı 27 kontrollük uçtan uca testi çalıştırır.
# Önce API'yi başlatın (api-postgres.command veya dotnet run). Test kendi kayıtlarını sonunda siler.
cd "$(dirname "$0")/.." || exit 1
NODE=$(command -v node || ls /usr/local/bin/node /opt/homebrew/bin/node 2>/dev/null | head -1)
"$NODE" scripts/smoke-test.mjs http://localhost:5050 2>&1 | tee .claude-smoke.log
echo; echo "Pencereyi kapatabilirsiniz."
