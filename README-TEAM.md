# EjerciciosVR-G6 — Team Setup

Unity **6000.5.10f1**. Everyone must use this exact version — install it from
Unity Hub. Different patch versions reserialize assets and produce phantom
changes in every commit.

## First time on a machine

```bash
git clone <repo-url>
cd EjerciciosVR-G6
./setup-git.sh
```

`setup-git.sh` enables Git LFS and wires up Unity's SmartMerge tool. It must be
run once per clone — those settings live in `.git/config` and are not shared
through the repo.

You need Git LFS installed first:

```bash
sudo apt install git-lfs      # Ubuntu/Debian
brew install git-lfs          # macOS
# Windows: https://git-lfs.com
```

Then open the project folder from Unity Hub. The first import takes a while and
regenerates `Library/` locally — that folder is intentionally not in the repo.

## Daily rules

1. **Pull before you start. Push before you stop.** Never leave work uncommitted
   overnight.
2. **One person per scene at a time.** Say it in the group chat before you open
   a `.unity` file. Scene merges are the #1 way to lose work in Unity.
3. **Build features as prefabs, keep scenes thin.** Two people editing separate
   prefabs never conflict. Two people editing one scene always do.
4. **Always commit `.meta` files.** If you see a `.meta` in `git status`, it goes
   in the commit. A missing `.meta` breaks references for everyone else.
5. **Never commit `Library/`, `Temp/`, or `Logs/`.** They're already ignored.
6. **Move and delete assets inside Unity's Project window**, not in the file
   manager or with `rm`. Doing it outside Unity orphans the `.meta` file.

## Branches

```bash
git switch -c feature/nombre-corto     # start work
git add -A && git commit -m "..."      # commit often, small commits
git push -u origin feature/nombre-corto
```

Open a Pull Request on GitHub, have someone else look at it, then merge into
`main`. Keep branches short-lived — a branch that touches scenes and lives for a
week is a guaranteed conflict.

## If a scene or prefab conflicts

```bash
git mergetool          # Unity's SmartMerge handles the YAML
git commit
```

If SmartMerge can't resolve it, the fastest fix is usually to pick one side
(`git checkout --ours <file>` or `--theirs`) and redo the smaller change by hand
in the Editor.

## Large files

Textures, models, audio and video go through Git LFS automatically (see
`.gitattributes`). GitHub's free LFS allowance is 1 GB of storage and 1 GB of
bandwidth per month — plenty for this project, but don't commit multi-gigabyte
asset packs.
