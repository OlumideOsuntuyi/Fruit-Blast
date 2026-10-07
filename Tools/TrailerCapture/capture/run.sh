#!/bin/bash
# usage: run.sh <mode> <outdir> [shot prefixes, comma separated]
# Set WORK to the folder holding sandbox/ (made by prepare_sandbox.py) and this capture/ folder's
# outputs. FFMPEG is the path to ffmpeg.exe (default: ffmpeg on PATH).
WORK="${WORK:?set WORK to the capture work folder}"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe}"
W="$(cygpath -w "$WORK")"
FF="$(cygpath -w "$(command -v "${FFMPEG:-ffmpeg}")")"
OUT="$W\capture\$2"
# never resume a level a previous run quit in the middle of
rm -f "/c/Users/$USERNAME/AppData/LocalLow/Capture Sandbox/Fruit Blast Capture/local/game.save"
MSYS_NO_PATHCONV=1 "$UNITY" -batchmode -projectPath "$W\sandbox" -executeMethod TrailerRunner.Run \
  -trailerMode "$1" -trailerOut "$OUT" -trailerOnly "${3:-none}" -trailerAssets "$W\capture\cursor" \
  -trailerFfmpeg "$FF" -logFile "$OUT.log"
echo "unity exit $?"
