#!/usr/bin/env bash
# macOS / Linux setup.   ./setup.sh            -> SQLite (no database server needed)
#                        ./setup.sh --mysql    -> keep MySQL settings (edit config.ini afterwards)
#                        ./setup.sh --no-dlib  -> skip the face engine (everything else still works)
set -euo pipefail
cd "$(dirname "$0")"
USE_MYSQL=0; NO_DLIB=0
for a in "$@"; do case "$a" in --mysql) USE_MYSQL=1;; --no-dlib) NO_DLIB=1;; esac; done

echo "== Criminal Identification System: setup =="
command -v python3 >/dev/null || { echo "Python 3.10+ not found. macOS: brew install python"; exit 1; }
if [ "$NO_DLIB" = 0 ] && ! command -v cmake >/dev/null; then
  echo "dlib needs cmake to build.  macOS: brew install cmake   |   Ubuntu: sudo apt install cmake build-essential"
  echo "Install it and re-run, or run ./setup.sh --no-dlib to continue without face recognition for now."
  exit 1
fi

[ -d .venv ] || python3 -m venv .venv
source .venv/bin/activate
python -m pip install --upgrade pip
pip install -r python/requirements.txt
if [ "$NO_DLIB" = 0 ]; then
  pip install -r python/requirements-dlib.txt || echo "!! dlib failed to install - recognition disabled until it does (see README)"
fi

if [ ! -f config.ini ]; then
  cp config.example.ini config.ini
  if [ "$USE_MYSQL" = 0 ]; then sed -i.bak 's/^backend *= *mysql.*/backend  = sqlite/' config.ini && rm -f config.ini.bak; fi
fi

python python/download_models.py || echo "(model download failed - retry later: python python/download_models.py)"
python python/face_cli.py init-db --seed
echo
echo "Create your administrator login:"
read -r -p "Username [admin]: " U; U=${U:-admin}
python python/face_cli.py create-user --username "$U" --role admin
echo
python python/face_cli.py health || true
echo; echo "Done. Start the app with ./run.sh  (or the VS Code task 'Run web app')."
