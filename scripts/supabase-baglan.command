#!/bin/zsh
# Supabase bağlantısını user-secrets'a kaydeder ve API'yi Postgres (kalıcı veri) modunda başlatır.
# Parola yalnızca bu bilgisayarın user-secrets deposuna yazılır; proje dosyalarına ve Git'e girmez.
cd "$(dirname "$0")/.." || exit 1
DOTNET=$(command -v dotnet || ls /usr/local/share/dotnet/dotnet $HOME/.dotnet/dotnet 2>/dev/null | head -1)
# Supabase > Connect > Session pooler bilgileri (başka projede bu üç satırı değiştirin)
REF=vcvqqnzdhpqvkatxfgnq
HOST=aws-1-eu-west-1.pooler.supabase.com
PORT=5432
echo "=== Studio Management · Supabase bağlantısı ==="
echo "Proje: $REF   Sunucu: $HOST:$PORT"
echo
PASS=""
while [ -z "$PASS" ]; do
  echo "👉 Supabase SQL Editor'da studio_backend için belirlediğiniz parolayı yazın."
  echo "   (Yazarken ekranda hiçbir şey görünmez, bu normal.) Sonra Enter'a basın:"
  read -s PASS; echo
  [ -z "$PASS" ] && echo "⚠️  Parola boş geldi. Pencereye bir kez tıklayıp tekrar deneyin." && echo
done
"$DOTNET" user-secrets set "ConnectionStrings:StudioDatabase" \
  "Host=$HOST;Port=$PORT;Database=postgres;Username=studio_backend.$REF;Password=$PASS;SSL Mode=Require;Timeout=15" >/dev/null \
  && echo "✅ Bağlantı kaydedildi." || { echo "❌ Kaydedilemedi."; exit 1; }
echo "API Supabase'e bağlanarak başlatılıyor (Swagger tarayıcıda açılacak). Bu pencereyi kapatmayın."
Storage__Provider=Postgres "$DOTNET" run --launch-profile http 2>&1 | tee .claude-api-postgres.log
