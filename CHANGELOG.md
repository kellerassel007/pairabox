# Changelog

All notable changes to Pairabox (mod and level pack) are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the version numbers follow [Semantic Versioning](https://semver.org/).

## [0.11.0] - 2026-12-23

### Added

- New level 27 "Twin Bodies" (hard): a cloned box and changing bodies. "After You" is now
  level 28 and "Never Full" level 29.
- New level 30 "Eaters First" (hard): eating, with its own priority order (enter, push, eat,
  possess).
- Once you have solved a level, the game shows your moves, your best and par (the fewest moves
  we know) at the bottom left. Before that it shows nothing, so par is no spoiler. Levels solved
  with an older version count again after the next win. Settings
  `ShowMoves` and `ShowPar` hide them.
- On GitHub: the par of every level in `levels/README.md`, and our best known solutions in
  `solutions/SPOILERS.md`.

### Changed

- Levels 13 and 14 are new: "About-Face" and "Hall of Mirrors" replace "Headstand" and "Topsy-Turvy". The
  room lies mirrored inside itself, and a box has to be turned over to fit. In the old levels the
  mirrored box was hardly more than an ordinary one.
- Level titles are shown in the language of the game (all ten languages): in the list of custom
  levels and in the pause menu. The files keep their English names.

### Fixed

- Keyboard only: holding W, A, S or D moved player 2 one step and then player 1. It now keeps moving
  player 2.
- The lower ends of letters like "p" and "g" in the line at the top were cut off.
- The whole level was suddenly drawn mirrored when a player walked into or out of a flipped box, and
  the arrow keys of the other player changed sides with it. The room now always stays the way it is;
  only the inside of a flipped box is drawn mirrored.

## [0.10.2] - 2026-12-22

### Fixed

- A player who took over another body from inside a mirrored box moved one step too far: the new
  body took a second step in the same key press.

The levels are unchanged. To update, replace the mod's DLL.

## [0.10.1] - 2026-12-22

### Fixed

- Four levels could also be solved with both players always moving together, without the
  co-op controls: 01 Box Pipe, 03 Switchman, 04 Anchor Throw and 08 Pneumatic Post. They now
  need two separately moving players again. Their shortest solutions keep their length.
- Every level of the pack is now checked for this before a release.

The mod itself is unchanged. To update, replace the folder custom_levels/Pairabox.

## [0.10.0] - 2026-12-21

### Changed

- 20 of the 28 levels cleaned up: walls, boxes and buttons that no solution needs are gone.
  The shortest solution of every level keeps its length.
- Some levels moved in the order (still by mechanic, then difficulty). When updating, delete
  the old folder custom_levels/Pairabox before copying the new one.
- Clearer install steps for Windows and a new section "Updating" in the README.

## [0.9.1] - 2026-12-21

### Fixed

- The right shoulder button (RB, R1, R) restarts the level again, as in the normal game.
  The zoom moved to a double press of the right trigger (RT, R2, ZR; keyboard still L).
  A settings file from 0.9.0 with the old zoom buttons is switched over by itself.

## [0.9.0] - 2026-12-21

First public beta.

### Added

- Mod: in the levels of the "Pairabox" folder every controller steers only its own
  player(s). One controller can play both players (left stick / d-pad and right stick,
  the left shoulder button swaps); keyboard: arrow keys and W A S D.
- Numbered, coloured badges on the players and a status line at the top left.
- Texts in the game's ten languages (English, Deutsch, Français, Español, Italiano,
  Português, Русский, 日本語, 简体中文, 한국어). `Language = auto` (default) follows the
  language chosen in the game; a fixed language is possible (en, de, fr, es, it, pt, ru,
  ja, zh, ko).
- Zoom: a double press of the right shoulder button (RB, R1, R; keyboard: L) zooms onto the
  box of the player who moved last and follows it; double press again for the whole level.
  Settings in the `[Zoom]` section (`Enabled`, `Bindings`, `DoublePressSeconds`).
- Inside a flipped (mirrored) box left and right follow the screen
  (`MirrorFlippedControls = false` brings back the game's own directions).
- Texts keep 4 % of the screen free at every edge for TVs that cut off the edges
  (`SafeMargin`).
- Works with Xbox, PlayStation, Switch Pro, 8BitDo and other gamepads, with Steam Input
  on or off; setting `LogDevices` lists every controller in the BepInEx log.
- 28 co-op levels, ordered by mechanic and difficulty.
