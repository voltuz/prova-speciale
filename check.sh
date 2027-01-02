#!/bin/sh
# Runs every automatic check: physics tests, then a lap inside Godot without a window.
# "sh check.sh shots <folder>" also opens two windows briefly: one saves pictures, one checks the (muted) sound in real time.
cd "$(dirname "$0")" || exit 1
DOTNET="${DOTNET:-/c/Program Files/dotnet/dotnet}"
GODOT="${GODOT:-$(find "$LOCALAPPDATA/Microsoft/WinGet/Packages" -iname 'Godot*console*.exe' 2>/dev/null | head -1)}"
OUT=$(mktemp -d); trap 'rm -rf "$OUT"' EXIT
"$DOTNET" build -v q game/RallyGame.sln > "$OUT/build.txt" 2>&1; BUILT=$?
grep -E 'error|warning' "$OUT/build.txt" | sort -u; [ $BUILT = 0 ] || { echo "The game doesn't build, nothing was checked."; exit 1; }

# Every check is a program of its own. As many run at a time as the processor has cores, the longest first. More at once are no faster.
CORES=${JOBS:-$(($(nproc) / 2))}; [ "$CORES" -gt 1 ] || CORES=2; RUNNING=0
job() { # name, seconds it may take, command
    if [ $RUNNING -ge $CORES ]; then wait -n; else RUNNING=$((RUNNING + 1)); fi
    { NAME=$1; LIMIT=$2; shift 2; timeout "$LIMIT" "$@" > "$OUT/$NAME.txt" 2>&1 || echo "$NAME" >> "$OUT/failed"; } &
}
# With a data folder of their own, so that nothing a check does can reach the settings and times of the player.
mkdir "$OUT/player"; PLAYER=$(cygpath -w "$OUT/player")
game() { NAME=$1; LIMIT=$2; shift 2; job "$NAME" "$LIMIT" env APPDATA="$PLAYER" "$GODOT" --headless --fixed-fps 60 --path game -- "$@"; }
physics() { "$DOTNET" build -v q -c Release tests | grep -E 'error|warning' | sort -u; tests/bin/Release/net10.0/RallyTests.exe; }

game firs 110 --check --replay --car impreza --track aetorachi --crowd 4
game gulf 110 --check --replay --track xeropetra
game hills 110 --check --replay --track colle_della_ronda --crowd 4
mkdir "$OUT/saved"; game menu 170 --check-menu "$(cygpath -m "$OUT/saved")"
game delta4 110 --check --car delta --track colle_della_ronda
game impreza4 110 --check --car impreza --track colle_della_ronda
game peugeot4 110 --check --spectators --car 106 --track colle_della_ronda
game gta4 110 --check --car gta --track colle_della_ronda
game gta5 110 --check --car gta --track aetorachi
game gta6 110 --check --car gta --track xeropetra
game xsara4 110 --check --car xsara --track colle_della_ronda
game xsara5 110 --check --car xsara --track aetorachi
game xsara6 110 --check --car xsara --track xeropetra
game firs2 110 --check --spectators --track aetorachi
game firs3 110 --check --car delta --track aetorachi
game firs4 110 --check --car 106 --track aetorachi
game gulf2 110 --check --car delta --track xeropetra --hour 22
game gulf3 110 --check --spectators --car impreza --track xeropetra
game gulf4 110 --check --car 106 --track xeropetra
game coast 60 --check --replay --track costa_dei_corvi --hour 22 --crowd 4
game stage 60 --check --replay --track passo_del_falco
game impreza2 60 --check --replay --car impreza --track passo_del_falco
game peugeot2 60 --check --replay --car 106 --track passo_del_falco --crowd 4
game gta2 60 --check --replay --car gta --track passo_del_falco
game xsara2 60 --check --replay --car xsara --track passo_del_falco
game ghost2 90 --check-ghost --track colle_della_ronda
game ghost3 110 --check-ghost --track aetorachi
game delta3 110 --check --spectators --car delta --track costa_dei_corvi
game impreza3 60 --check --car impreza --track costa_dei_corvi
game peugeot3 60 --check --car 106 --track costa_dei_corvi
game gta3 60 --check --car gta --track costa_dei_corvi
game xsara3 60 --check --car xsara --track costa_dei_corvi
game delta2 110 --check --spectators --car delta --track passo_del_falco
{ physics > "$OUT/physics.txt" 2>&1 || echo physics >> "$OUT/failed"; } & RUNNING=$((RUNNING + 1))
game walls 90 --check-walls --track colle_della_ronda
game walls2 90 --check-walls --track costa_dei_corvi --car delta
game walls3 90 --check-walls --track aetorachi --car 106
game walls4 90 --check-walls --track passo_del_falco --car impreza
game walls5 90 --check-walls --track xeropetra --car gta
game switch 60 --check-switch
game ghost 60 --check-ghost --track passo_del_falco
game lap 60 --check --trace
game lap2 60 --check --tyres tarmac
game delta1 60 --check --car delta
game impreza1 60 --check --car impreza
game peugeot1 60 --check --car 106
game gta1 60 --check --car gta
game xsara1 60 --check --car xsara
# A driver who really attacks, with automatic gears: every car on another stage. All of them on all stages: see --check-gears in CLAUDE.md.
game gears1 60 --check-gears --car gta --track xeropetra
game gears2 60 --check-gears --car stratos --track aetorachi
game gears3 60 --check-gears --car delta --track passo_del_falco
game gears4 60 --check-gears --car impreza --track colle_della_ronda --keys
game gears5 60 --check-gears --car 106 --track costa_dei_corvi
game gears6 60 --check-gears --car xsara --track costa_dei_corvi
game keys 60 --check-input
game pad 60 --check-pad
[ "$1" = shots ] && (APPDATA="$PLAYER" timeout 60 "$GODOT" --fixed-fps 60 --disable-vsync --path game -- --check --shots "$2" > "$OUT/shots.txt" 2>&1) &
[ "$1" = shots ] && (APPDATA="$PLAYER" timeout 40 "$GODOT" --path game -- --check-input --realtime > "$OUT/sound.txt" 2>&1) &
wait
grep -E 'FAIL|passed|error|warning' "$OUT/physics.txt"
grep -E 'CHECK|WALL|SWITCH|GHOST|ERROR|Exception' "$OUT/lap.txt" "$OUT/lap2.txt" "$OUT/stage.txt" "$OUT/switch.txt" "$OUT/ghost.txt" "$OUT/ghost2.txt" "$OUT/coast.txt" "$OUT/hills.txt" "$OUT/ghost3.txt" "$OUT"/walls*.txt "$OUT"/firs*.txt "$OUT"/gulf*.txt "$OUT"/delta?.txt "$OUT"/impreza?.txt "$OUT"/peugeot?.txt "$OUT"/gta?.txt "$OUT"/xsara?.txt -h | sort -u | head -99
grep -hE 'GEARS|ERROR:|Exception' "$OUT"/gears?.txt | grep -v leaked
grep -hE 'INPUT|PAD|ERROR|Exception' "$OUT/keys.txt" "$OUT/pad.txt" | sort -u | head -99
grep -hE 'MENU|ERROR|Exception' "$OUT/menu.txt" | sort -u | head -99
[ -f "$OUT/shots.txt" ] && grep -hE 'gaps in|starts silent' "$OUT/sound.txt"
[ -f "$OUT/shots.txt" ] && grep -E 'ERROR|WARNING|Exception' "$OUT/shots.txt" | sort -u | head
cp "$OUT/lap.txt" "${TMPDIR:-/tmp}/rally_lap.txt"
[ ! -f "$OUT/failed" ] || { echo "FAILED or out of time: $(sort "$OUT/failed" | tr '\n' ' ')"; exit 1; }
