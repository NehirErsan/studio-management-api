#!/bin/zsh
# (EKLENDİ) API'yi derler, bellek modunda 5077 portunda geçici olarak açar, uçtan uca testi çalıştırır ve kapatır.
# Çalışan Supabase API'si (5050) etkilenmez.
cd "$(dirname "$0")/.." || exit 1
export PATH="/usr/local/share/dotnet:/opt/homebrew/bin:/usr/local/bin:$PATH"
LOG=".claude-derle.log"
{
  echo "== build =="
  dotnet build -tl:off -nologo -v q 2>&1 | grep -E "error|warning CS|Warn|Hata|hata" | sort -u | head -60
  echo "BUILD_EXIT=${pipestatus[1]}"
} > "$LOG" 2>&1
if grep -q "BUILD_EXIT=0" "$LOG"; then
  ASPNETCORE_ENVIRONMENT=Development Storage__Provider=Memory dotnet run --no-build --urls http://localhost:5077 > .claude-api-memory.log 2>&1 &
  API=$!
  for i in {1..40}; do curl -s -o /dev/null http://localhost:5077/api/auth/getSetupStatus && break; sleep 1; done
  echo "== smoke (memory) ==" >> "$LOG"
  node scripts/smoke-test.mjs http://localhost:5077 >> "$LOG" 2>&1
  echo "SMOKE_EXIT=$?" >> "$LOG"
  kill $API 2>/dev/null
  echo "== api log (son satırlar) ==" >> "$LOG"; tail -25 .claude-api-memory.log >> "$LOG"
fi
echo DONE >> "$LOG"
echo "Bitti. Pencereyi kapatabilirsiniz."
