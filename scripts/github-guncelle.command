#!/bin/zsh
# developer dalını GitHub'a gönderir; gh kuruluysa developer → main PR açıp birleştirir.
cd "$(dirname "$0")/.." || exit 1
export PATH="/opt/homebrew/bin:/usr/local/bin:$PATH"
{
echo "=== push $(date +%H:%M:%S) ==="
git push origin developer 2>&1 && echo "PUSH_OK" || echo "PUSH_FAIL"
if command -v gh >/dev/null; then
  gh pr create --base main --head developer --title "fix(auth): oturum kontrolü istek sınırının dışında" --body "Oturum kontrolü (me), kurulum durumu ve çıkış artık dakikada 10 istek sınırına takılmıyor; birkaç sayfa yenilemesinde giriş kilitleniyordu. Sınır yalnızca şifre denenen uçlarda (giriş, kurulum, şifre sıfırlama)." 2>&1
  gh pr merge developer --merge 2>&1 && echo "MERGE_OK" || echo "MERGE_FAIL"
else echo "GH_YOK"; fi
} > .claude-github.log 2>&1
cat .claude-github.log
