#!/usr/bin/env bash
# ---------------------------------------------------------------
# EjerciciosVR-G6 — one-time Git setup, run once per machine.
#
# Git LFS and merge-tool settings live in .git/config, which is NOT
# shared through the repository. So every teammate runs this once
# after cloning.
#
#   ./setup-git.sh                       (auto-detect Unity)
#   ./setup-git.sh /path/to/UnityYAMLMerge   (if auto-detect fails)
# ---------------------------------------------------------------
set -euo pipefail
cd "$(dirname "$0")"

echo "==> Checking prerequisites"
command -v git >/dev/null 2>&1 || { echo "ERROR: git is not installed."; exit 1; }
if ! git lfs version >/dev/null 2>&1; then
  echo "ERROR: Git LFS is not installed."
  echo "  Ubuntu/Debian : sudo apt install git-lfs"
  echo "  Fedora        : sudo dnf install git-lfs"
  echo "  macOS         : brew install git-lfs"
  echo "  Windows       : https://git-lfs.com"
  exit 1
fi

echo "==> Enabling Git LFS for this clone"
git lfs install --local

echo "==> Locating UnityYAMLMerge"
MERGE_TOOL="${1:-}"
if [ -z "$MERGE_TOOL" ]; then
  MERGE_TOOL="$(
    {
      ls -d "$HOME"/Unity/Hub/Editor/*/Editor/Data/Tools/UnityYAMLMerge
      ls -d /opt/unity/editors/*/Editor/Data/Tools/UnityYAMLMerge
      ls -d /opt/Unity/Editor/Data/Tools/UnityYAMLMerge
      ls -d /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Tools/UnityYAMLMerge
      ls -d "/c/Program Files/Unity/Hub/Editor/"*/Editor/Data/Tools/UnityYAMLMerge.exe
    } 2>/dev/null | sort -V | tail -n 1
  )"
fi

if [ -z "$MERGE_TOOL" ] || [ ! -x "$MERGE_TOOL" ]; then
  echo "!! Could not find UnityYAMLMerge."
  echo "   It ships with the Unity Editor at:"
  echo "     <UnityEditorInstall>/Editor/Data/Tools/UnityYAMLMerge"
  echo "   Re-run this script with that path as the first argument."
  echo "   (LFS is already configured; only scene/prefab merging is missing.)"
  exit 1
fi
echo "    found: $MERGE_TOOL"

echo "==> Configuring Unity SmartMerge"
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'$MERGE_TOOL' merge -p --force --fallback none %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
git config mergetool.unityyamlmerge.trustExitCode false
git config mergetool.unityyamlmerge.cmd "'$MERGE_TOOL' merge -p \"\$BASE\" \"\$REMOTE\" \"\$LOCAL\" \"\$MERGED\""

echo
echo "Done. Scene and prefab conflicts will now be merged by Unity's own tool."
echo "If a merge still conflicts, run:  git mergetool"
