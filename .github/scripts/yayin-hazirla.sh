#!/usr/bin/env bash
# Kolay Tik yayin dosyalarini hazirlar (GitHub Actions bunu her calismada kullanir):
#   1. kaynak/AssemblyInfo.cs icindeki surum numarasini okur (1.4.0.0 -> 1.4)
#   2. programi derler
#   3. KolayTik.exe, KolayTik.zip (program + KULLANIM.txt) ve SHA256.txt olusturur
#   4. DEGISIKLIKLER.md icindeki "## <surum>" bolumunden surum notlarini (surum-notlari.md) yazar
#
# Kullanim: bash .github/scripts/yayin-hazirla.sh [cikti-klasoru]   (varsayilan: yayin)
# GITHUB_OUTPUT tanimliysa "version" ve "tag" degerlerini oraya da yazar.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="${1:-yayin}"
case "$out" in /*) ;; *) out="$PWD/$out" ;; esac

warn() {
    if [ -n "${GITHUB_ACTIONS:-}" ]; then echo "::warning::$1"; else echo "UYARI: $1" >&2; fi
}

# --- surum numarasi
full=$(sed -n 's/.*AssemblyVersion("\([0-9.]*\)").*/\1/p' "$root/kaynak/AssemblyInfo.cs" | head -n 1)
if [ -z "$full" ]; then
    echo "kaynak/AssemblyInfo.cs icinde AssemblyVersion bulunamadi." >&2
    exit 1
fi
ver="$full"
# Sondaki gereksiz ".0"lari at, en az "ana.alt" kalsin: 1.4.0.0 -> 1.4, 1.4.1.0 -> 1.4.1
while [[ "$ver" == *.*.* && "$ver" == *.0 ]]; do ver="${ver%.0}"; done
tag="v$ver"
echo "Surum: $ver (etiket: $tag)"

grep -q "(sürüm $ver)" "$root/KolayTik/KULLANIM.txt" ||
    warn "KolayTik/KULLANIM.txt basligi 'sürüm $ver' demiyor."
grep -q "Kolay Tık $ver\"" "$root/kaynak/MainForm.cs" ||
    warn "Ayarlar ekranindaki yardim metni (MainForm.cs) 'Kolay Tık $ver' demiyor."

# --- derleme
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
dotnet build "$root/kaynak/KolayTik.csproj" -c Release -o "$tmp/bin" --nologo

# --- paket
rm -rf "$out"
mkdir -p "$out/KolayTik"
cp "$tmp/bin/KolayTik.exe" "$out/KolayTik/KolayTik.exe"
cp "$root/KolayTik/KULLANIM.txt" "$out/KolayTik/KULLANIM.txt"
(
    cd "$out"
    zip -q -X -r KolayTik.zip KolayTik
    cp KolayTik/KolayTik.exe KolayTik.exe
    rm -rf KolayTik
    # Windows'ta acilacak dosya: satir sonlari CRLF
    sha256sum KolayTik.exe KolayTik.zip | sed 's/$/\r/' > SHA256.txt
)

# --- surum notlari
changes="$(awk -v v="$ver" '
    /^## / { if (found) exit; if ($2 == v) { found = 1; next } }
    found { print }
' "$root/DEGISIKLIKLER.md" 2>/dev/null | sed -e '/./,$!d' | tac | sed -e '/./,$!d' | tac || true)"
if [ -z "$changes" ]; then
    warn "DEGISIKLIKLER.md icinde '## $ver' bolumu yok; surum notlarina genel bir metin yazildi."
    changes="- Bu sürümdeki değişiklikler için depodaki kod geçmişine bakın."
fi
repo="${GITHUB_REPOSITORY:-kursatkaankara/KolayTik}"
{
    echo "## İndir"
    echo
    echo "- **[KolayTik.exe](https://github.com/$repo/releases/latest/download/KolayTik.exe)**: programın kendisi. Başka dosya gerekmez, çift tıklayıp çalıştırın."
    echo "- **[KolayTik.zip](https://github.com/$repo/releases/latest/download/KolayTik.zip)**: program + kullanım kılavuzu (KULLANIM.txt). Önce \"Tümünü ayıkla\" deyin."
    echo "- **SHA256.txt**: dosyaların doğruluk kontrolü için."
    echo
    echo "## Yenilikler"
    echo
    echo "$changes"
    echo
    echo "Güncellemek için yeni KolayTik.exe'yi eskisinin üzerine kopyalamanız yeterli; kayıtlı hareketler (KolayTik.ini) olduğu gibi kalır."
} > "$out/surum-notlari.md"

if [ -n "${GITHUB_OUTPUT:-}" ]; then
    echo "version=$ver" >> "$GITHUB_OUTPUT"
    echo "tag=$tag" >> "$GITHUB_OUTPUT"
fi
echo "Hazir: $out"
ls -l "$out"
