# towerfall-mod — a Claude Code skill for TowerFall modding

A [Claude Code](https://claude.com/claude-code) skill for writing, debugging and checking
**TowerFall** mods under **FortRise 5** (C#, Harmony, Monocle/FNA).

It was built while writing some sixty mods (the `tf-mod-fortrise-*` repositories on this
account) and holds what they taught: the shape every mod shares, how to build and deploy,
and a long list of traps that compile fine and only show up in the game.

The skill itself is written in French.

## Contents

- `SKILL.md` — the entry point: where things are, how to create, build and deploy a mod,
  the costliest rules, and which reference to read for each kind of mod.
- `references/` — one sheet per domain: Harmony and entity lifecycle, game modes,
  variants, pickups and arrows, sounds, menus, archers, towers, rendering/HD/shaders,
  interop and network, AI and archer physics, in-game verification, the Probe mod,
  installation.
- `assets/template/` — the mod skeleton used by `scripts/New-TowerFallMod.ps1`.
- `assets/probe/` — a snapshot of the Probe mod, which reads and drives the game for
  automated checks.
- `scripts/` — create a mod, restore Probe, drive the game through Probe.

## Install

Copy this folder to `~/.claude/skills/towerfall-mod` (or clone it there):

```
git clone https://github.com/ebe1kenobi/claude-skill-towerfall-mod ~/.claude/skills/towerfall-mod
```

Claude Code picks it up whenever the conversation is about TowerFall, FortRise or a mod.
The paths in the sheets (`D:\__dev\code`, the Steam install) are the author's: adjust
them to your machine.
