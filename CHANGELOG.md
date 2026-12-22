# Changelog

All notable changes to Pairabox (mod and level pack) are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the version numbers follow [Semantic Versioning](https://semver.org/).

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
