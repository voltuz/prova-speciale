#!/bin/sh
# Builds the finished game of the current version as a zip, tests it, and with "publish" puts it on GitHub as a release.
#   sh tools/release.sh            build/release/Prova-Speciale-v<version>.zip and its notes
#   sh tools/release.sh publish    the same, then uploads it. Commit, tag and push the version first.
# Needs what play.bat needs, and for publishing GitHub's command line tool (winget install GitHub.cli, then gh auth login).
cd "$(dirname "$0")/.." || exit 1
stop() { echo "RELEASE stopped: $1"; exit 1; }
V=$(sed -n 's/^config\/version="\(.*\)"/\1/p' game/project.godot); TAG="v$V"; OUT=build/release; NAME="Prova-Speciale-$TAG"; DIR="$OUT/$NAME"
GODOT=${GODOT:-$(find "$(cygpath "$LOCALAPPDATA")/Microsoft/WinGet/Packages" -iname 'Godot_v4.8*_mono_win64.exe' 2>/dev/null | head -1)}; [ -n "$GODOT" ] || stop "Godot not found"
GH=$(command -v gh || echo "/c/Program Files/GitHub CLI/gh.exe")

# Exactly the tagged version, or the number on the release would lie.
git rev-parse -q --verify "$TAG" > /dev/null || stop "there is no tag $TAG"
for f in $(git diff --name-only "$TAG" -- game sim 2>/dev/null); do git diff --quiet --ignore-cr-at-eol "$TAG" -- "$f" 2>/dev/null || stop "$f is not as in $TAG"; done
[ -z "$(git ls-files -o --exclude-standard game sim)" ] || stop "new files in game or sim are not in $TAG"

rm -rf "$DIR" "$OUT/$NAME.zip"; mkdir -p "$DIR"
"$GODOT" --headless --path game --export-release Windows "../$DIR/Prova Speciale.exe" > "$OUT/export.log" 2>&1 || stop "the build failed, see $OUT/export.log"
! grep -q "Failed to build project" "$OUT/export.log" || stop "the code does not compile, see $OUT/export.log" # Godot reports success all the same
# A copy of the finished game drives a stage while the zip is made. Nothing is uploaded before it has passed.
TRIAL="$OUT/trial"; rm -rf "$TRIAL"; mkdir -p "$TRIAL"; cp "$DIR/Prova Speciale.exe" "$TRIAL/"
APPDATA="$(cygpath -aw "$TRIAL")" timeout 90 "$TRIAL/Prova Speciale.exe" --headless --fixed-fps 60 -- --check --track passo_del_falco > "$OUT/check.log" 2>&1 & CHECK=$!
cp THIRD-PARTY.txt "$DIR/"
printf 'Prova Speciale %s\r\n\r\nStart "Prova Speciale.exe". Nothing needs to be installed.\r\nThe file is not signed, so Windows may ask the first time: choose "More info", then "Run anyway".\r\nSettings and best times are kept in %%APPDATA%%\\Prova Speciale.\r\n' "$V" > "$DIR/README.txt"
# Windows may hold on to a new exe for some seconds. Compress-Archive then leaves it out and reports success, so look inside.
pack() {
    rm -f "$OUT/$NAME.zip"
    powershell -NoProfile -Command "\$ErrorActionPreference = 'Stop'; Compress-Archive -Path '$DIR/*' -DestinationPath '$OUT/$NAME.zip' -CompressionLevel Optimal" > "$OUT/zip.log" 2>&1 || return 1
    [ "$(unzip -Z1 "$OUT/$NAME.zip" | grep -c '\.exe$')" = 1 ] && unzip -p "$OUT/$NAME.zip" "Prova Speciale.exe" | cmp -s - "$DIR/Prova Speciale.exe"
}
TRY=1; until pack; do [ $TRY -lt 10 ] || { rm -f "$OUT/$NAME.zip"; stop "the zip lacks the game, see $OUT/zip.log"; }; TRY=$((TRY + 1)); sleep 3; done
wait $CHECK || stop "the finished game failed its check, see $OUT/check.log"
rm -rf "$TRIAL"
awk -v v="$V" '/^## /{on = index($0, "## " v " ") == 1; next} on' CHANGELOG.md | sed '/./,$!d' > "$OUT/notes.md"; [ -s "$OUT/notes.md" ] || stop "no changelog entry for $V"
echo "RELEASE $TAG ready: $OUT/$NAME.zip, $(($(stat -c %s "$OUT/$NAME.zip") / 1000000)) MB"

[ "$1" = publish ] || exit 0
[ "$("$GH" repo view --json isPrivate --jq .isPrivate)" = true ] || stop "the repository is not private; names and logos in the game need licensing first"
"$GH" release create "$TAG" "$OUT/$NAME.zip" --verify-tag --title "Prova Speciale $V" --notes-file "$OUT/notes.md" && "$GH" release view "$TAG" --json url,assets --jq '.url, (.assets[] | .name + ", " + .state)'
