#!/bin/bash
# Выпуск версии на GitHub: bash Tools/release.sh 5 описание.md
# Код и готовая игра лежат в открытом Signa-Inc/Full-Lock: релизы может скачать любой.
# До запуска: игра собрана в Builds/Windows, проверки пройдены, всё закоммичено.
set -e
cd "$(dirname "$0")/.."
version="$1"; notes="$2"; gh="/c/Program Files/GitHub CLI/gh.exe"
[ -n "$version" ] && [ -f "$notes" ] || { echo "Нужны номер версии и файл с описанием"; exit 1; }
[ -z "$(git status --porcelain)" ] || { echo "Есть незакоммиченные правки"; exit 1; }
grep -q "^  bundleVersion: $version\r\?$" ProjectSettings/ProjectSettings.asset || { echo "В ProjectSettings другой номер версии (bundleVersion): поправь и пересобери игру"; exit 1; }
git push origin main
zip="Builds/FullLock_v$version.zip"
[ -f "$zip" ] || python -X utf8 - "$zip" <<'P'
import os, sys, zipfile
with zipfile.ZipFile(sys.argv[1], 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for root, dirs, files in os.walk('Builds/Windows'):
        dirs[:] = [d for d in dirs if 'DoNotShip' not in d]
        for name in files:
            if name == 'benchmark.txt': continue
            path = os.path.join(root, name)
            z.write(path, os.path.join('FullLock', os.path.relpath(path, 'Builds/Windows')))
    # Авторы моделей и звуков просят указывать их рядом с игрой, поэтому список и тексты лицензий лежат в архиве.
    z.write('CREDITS.md', 'FullLock/CREDITS.md')
    for path, name in (('Tools/Audio/EngineLab/Responses/LICENSE', 'engine-sim.txt'), ('Tools/Audio/Recordings/LICENSE', 'engine-audio.txt'), ('Tools/Licenses/OFL.txt', 'fonts-OFL.txt')):
        z.write(path, 'FullLock/Licenses/' + name)
P
# Второй вариант той же игры — установщик: ставит, обновляет, делает ярлыки. Архив остаётся для тех, кому он не нужен.
setup="Builds/FullLock_Setup_v$version.exe"
iscc="$LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe"
[ -f "$iscc" ] || { echo "Нет Inno Setup 6: установщик не собрать"; exit 1; }
[ -f "$setup" ] || MSYS_NO_PATHCONV=1 "$iscc" "/DVersion=$version" /Qp 'Tools\Installer\FullLock.iss'
git tag -f "v$version" && git push -f origin "v$version"
"$gh" release create "v$version" "$setup" "$zip" --repo Signa-Inc/Full-Lock --verify-tag --title "Версия $version" --notes-file "$notes"
