#!/bin/zsh
# Supabase bağlantısını user-secrets'a kaydeder ve API'yi Postgres (kalıcı veri) modunda başlatır.
# Parola yalnızca bu bilgisayarın user-secrets deposuna yazılır; proje dosyalarına ve Git'e girmez.
cd "$(dirname "$0")/.." || exit 1
DOTNET=$(command -v dotnet || ls /usr/local/share/dotnet/dotnet $HOME/.dotnet/dotnet 2>/dev/null | head -1)
REF=gpfadfymkugwduamoblo
echo "=== Studio Management · Supabase bağlantısı ==="
echo "Supabase > Connect > Session pooler ekranındaki host değerini yapıştırın"
echo "(örnek: aws-0-eu-central-1.pooler.supabase.com) ve Enter'a basın:"
read HOST
read "PORT?Port [Enter = 5432]: "; PORT=${PORT:-5432}
echo "SQL Editor'da studio_backend için belirlediğiniz parolayı yazın (yazarken görünmez), Enter'a basın:"
read -s PASS; echo
"$DOTNET" user-secrets set "ConnectionStrings:StudioDatabase" \
  "Host=$HOST;Port=$PORT;Database=postgres;Username=studio_backend.$REF;Password=$PASS;SSL Mode=Require;Timeout=15" >/dev/null \
  && echo "✅ Bağlantı kaydedildi." || { echo "❌ Kaydedilemedi."; exit 1; }
echo "API Postgres modunda başlatılıyor (Swagger tarayıcıda açılacak). Durdurmak için Ctrl+C."
Storage__Provider=Postgres "$DOTNET" run --launch-profile http
