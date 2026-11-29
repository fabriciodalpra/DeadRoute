#!/usr/bin/env bash
# Roda o Unity em batchmode neste projeto (o editor do projeto precisa estar FECHADO).
#
# Uso:
#   tools/unity-batch.sh                      # só abre, importa e compila (checagem de erros)
#   tools/unity-batch.sh <Classe.Metodo>      # roda -executeMethod, ex.:
#   tools/unity-batch.sh DeadRoute.EditorTools.DeadRouteBatch.SetupAndBuildScene
#   tools/unity-batch.sh DeadRoute.EditorTools.DeadRouteBatch.BuildAndroidDev -buildTarget Android
#
# Variável opcional: UNITY_EDITOR=/caminho/para/Unity (senão usa a versão do ProjectVersion.txt no Unity Hub).

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOG_DIR="$ROOT/Logs"
mkdir -p "$LOG_DIR"
LOG="$LOG_DIR/batch-$(date +%Y%m%d-%H%M%S).log"

find_unity() {
  if [[ -n "${UNITY_EDITOR:-}" ]]; then echo "$UNITY_EDITOR"; return; fi
  local version
  version="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt" | tr -d '[:space:]')"
  local hub="/Applications/Unity/Hub/Editor"
  local exact="$hub/$version/Unity.app/Contents/MacOS/Unity"
  if [[ -x "$exact" ]]; then echo "$exact"; return; fi
  # Fallback: Unity 6 mais recente instalada no Hub
  local latest
  latest="$(ls -1 "$hub" 2>/dev/null | grep '^6000\.' | sort -V | tail -n 1 || true)"
  if [[ -n "$latest" && -x "$hub/$latest/Unity.app/Contents/MacOS/Unity" ]]; then
    echo "$hub/$latest/Unity.app/Contents/MacOS/Unity"; return
  fi
  echo ""
}

UNITY="$(find_unity)"
if [[ -z "$UNITY" ]]; then
  echo "Unity não encontrado. Defina UNITY_EDITOR=/Applications/Unity/Hub/Editor/<versão>/Unity.app/Contents/MacOS/Unity" >&2
  exit 2
fi

ARGS=(-batchmode -nographics -projectPath "$ROOT" -logFile "$LOG")
if [[ $# -gt 0 ]]; then
  METHOD="$1"; shift
  ARGS+=(-executeMethod "$METHOD" "$@")
fi
ARGS+=(-quit)

echo "Unity: $UNITY"
echo "Log:   $LOG"
set +e
"$UNITY" "${ARGS[@]}"
CODE=$?
set -e

ERRORS="$(grep -E "error CS[0-9]+|Compilation failed|Scripts have compiler errors|executeMethod.*(failed|could not)" "$LOG" | sort -u || true)"
if [[ -n "$ERRORS" ]]; then
  echo "---- ERROS ----"
  echo "$ERRORS"
  exit 1
fi

grep -E "\[Dead Route\]" "$LOG" | sort -u || true
echo "Unity saiu com código $CODE"
exit "$CODE"
