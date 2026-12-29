#!/bin/sh
# Runs every automatic check: physics tests, then a lap inside Godot without a window.
# "sh check.sh shots <folder>" also opens two windows briefly: one saves pictures, one checks the (muted) sound in real time.
cd "$(dirname "$0")" || exit 1
DOTNET="${DOTNET:-/c/Program Files/dotnet/dotnet}"
GODOT="${GODOT:-$(find "$LOCALAPPDATA/Microsoft/WinGet/Packages" -iname 'Godot*console*.exe' 2>/dev/null | head -1)}"
"$DOTNET" build -v q game/RallyGame.sln 2>&1 | grep -E 'error|warning' | sort -u
"$DOTNET" build -v q -c Release tests 2>&1 | grep -E 'error|warning' | sort -u
OUT=$(mktemp -d)
(tests/bin/Release/net10.0/RallyTests.exe > "$OUT/physics.txt" 2>&1; echo $? > "$OUT/a") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --trace > "$OUT/lap.txt" 2>&1; echo $? > "$OUT/b") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --tyres tarmac > "$OUT/lap2.txt" 2>&1; echo $? > "$OUT/d") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check-input > "$OUT/keys.txt" 2>&1; echo $? > "$OUT/c") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --replay --track passo_del_falco > "$OUT/stage.txt" 2>&1; echo $? > "$OUT/e") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --replay --track costa_dei_corvi --hour 22 > "$OUT/coast.txt" 2>&1; echo $? > "$OUT/i") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check-switch > "$OUT/switch.txt" 2>&1; echo $? > "$OUT/f") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check-pad > "$OUT/pad.txt" 2>&1; echo $? > "$OUT/g") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check-ghost --track passo_del_falco > "$OUT/ghost.txt" 2>&1; echo $? > "$OUT/h") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car delta > "$OUT/delta1.txt" 2>&1; echo $? > "$OUT/k") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car delta --track passo_del_falco > "$OUT/delta2.txt" 2>&1; echo $? > "$OUT/l") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car delta --track costa_dei_corvi > "$OUT/delta3.txt" 2>&1; echo $? > "$OUT/m") &
(timeout 110 "$GODOT" --headless --fixed-fps 60 --path game -- --check --replay --track colle_della_ronda > "$OUT/hills.txt" 2>&1; echo $? > "$OUT/n") &
(timeout 110 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car delta --track colle_della_ronda > "$OUT/delta4.txt" 2>&1; echo $? > "$OUT/o") &
(timeout 90 "$GODOT" --headless --fixed-fps 60 --path game -- --check-ghost --track colle_della_ronda > "$OUT/ghost2.txt" 2>&1; echo $? > "$OUT/p") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car impreza > "$OUT/impreza1.txt" 2>&1; echo $? > "$OUT/q") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --replay --car impreza --track passo_del_falco > "$OUT/impreza2.txt" 2>&1; echo $? > "$OUT/r") &
(timeout 60 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car impreza --track costa_dei_corvi > "$OUT/impreza3.txt" 2>&1; echo $? > "$OUT/s") &
(timeout 110 "$GODOT" --headless --fixed-fps 60 --path game -- --check --car impreza --track colle_della_ronda > "$OUT/impreza4.txt" 2>&1; echo $? > "$OUT/t") &
(mkdir "$OUT/saved"; timeout 170 "$GODOT" --headless --fixed-fps 60 --path game -- --check-menu "$(cygpath -m "$OUT/saved")" > "$OUT/menu.txt" 2>&1; echo $? > "$OUT/j") &
[ "$1" = shots ] && (timeout 60 "$GODOT" --fixed-fps 60 --disable-vsync --path game -- --check --shots "$2" > "$OUT/shots.txt" 2>&1) &
[ "$1" = shots ] && (timeout 40 "$GODOT" --path game -- --check-input --realtime > "$OUT/sound.txt" 2>&1) &
wait
grep -E 'FAIL|passed' "$OUT/physics.txt"
grep -E 'CHECK|SWITCH|GHOST|ERROR|Exception' "$OUT/lap.txt" "$OUT/lap2.txt" "$OUT/stage.txt" "$OUT/switch.txt" "$OUT/ghost.txt" "$OUT/ghost2.txt" "$OUT/coast.txt" "$OUT/hills.txt" "$OUT"/delta?.txt "$OUT"/impreza?.txt -h | sort -u | head -99
grep -hE 'INPUT|PAD|ERROR|Exception' "$OUT/keys.txt" "$OUT/pad.txt" | sort -u | head -99
grep -hE 'MENU|ERROR|Exception' "$OUT/menu.txt" | sort -u | head -99
[ -f "$OUT/shots.txt" ] && grep -hE 'gaps in|starts silent' "$OUT/sound.txt"
[ -f "$OUT/shots.txt" ] && grep -E 'ERROR|WARNING|Exception' "$OUT/shots.txt" | sort -u | head
cp "$OUT/lap.txt" "${TMPDIR:-/tmp}/rally_lap.txt"
[ "$(cat "$OUT/a")$(cat "$OUT/b")$(cat "$OUT/c")$(cat "$OUT/d")$(cat "$OUT/e")$(cat "$OUT/f")$(cat "$OUT/g")$(cat "$OUT/h")$(cat "$OUT/i")$(cat "$OUT/j")$(cat "$OUT/k")$(cat "$OUT/l")$(cat "$OUT/m")$(cat "$OUT/n")$(cat "$OUT/o")$(cat "$OUT/p")$(cat "$OUT/q")$(cat "$OUT/r")$(cat "$OUT/s")$(cat "$OUT/t")" = 00000000000000000000 ]
R=$?; rm -rf "$OUT"; exit $R
