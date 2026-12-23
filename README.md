# Pairabox

**Couch co-op for Patrick's Parabox: two players, one screen, one or two controllers.**

> **Pairabox is a free, fan-made mod, not a game.** It does nothing on its own: you need your own
> copy of the full game [Patrick's Parabox](https://store.steampowered.com/app/1260520/Patricks_Parabox/)
> by Patrick Traynor. Pairabox is not affiliated with, endorsed by or supported by the developer.
> Please do not contact the developer about problems with this mod: open an issue here instead.

## What it does

- In levels with several players, every controller steers only **its own** player instead of all
  players moving together. Nobody can solve the included levels alone.
- **Two controllers**, or **one controller for two** (left stick / d-pad and right stick, the left
  shoulder button swaps sides), or the **keyboard** (arrow keys and WASD).
- Works with Xbox, PlayStation, Switch Pro, 8BitDo and other common gamepads.
- Small badges and a HUD show who steers which player.
- **Zoom** onto the box a player stands in (press the right trigger or L twice).
- Shows your moves, your best and par once you have solved a level (can be switched off).
- Texts and level titles in the ten languages of the game.
- **30 co-op levels**, from easy to tricky ([list with par](levels/README.md)).
  Stuck? Our best known solutions are in [solutions/SPOILERS.md](solutions/SPOILERS.md).
- The main game and all other custom levels play exactly as before.

## Screenshots

| | |
|---|---|
| ![Eaters First: player 1 stands inside player 2](screenshots/5-eaters-first.png) | ![Hall of Mirrors: moves, best and par at the bottom left](screenshots/3-hall-of-mirrors.png) |
| ![Box Carousel: each badge shows who steers which player](screenshots/4-box-carousel.png) | ![Caravan: take over other blocks](screenshots/2-caravan.png) |
| ![One controller for two: left stick and right stick](screenshots/7-one-controller.png) | ![Zoom onto the box a player stands in](screenshots/6-zoom.png) |
| ![The co-op levels in the custom level menu](screenshots/1-level-list.png) | |

## Download and install

Get `pairabox-<version>.zip` from the [Releases](../../releases) page and follow `README.txt` inside:
it explains every step for Windows, Linux and Steam Deck, for people who have never installed a mod.

## Build from source

The mod is a [BepInEx 5](https://github.com/BepInEx/BepInEx) plugin (Unity Mono, .NET Framework 4.7.2)
using Harmony. The game's DLLs are not in this repository: take them from your own installation
(see `Dockerfile`), then `docker build -t pairabox-build . && docker run --rm --network none -v /path/to/refs:/refs:ro -v "$PWD/out:/out" pairabox-build`,
or with a local .NET SDK: `dotnet build src/CouchCoop.csproj -c Release -p:GameRefs=/path/to/refs`.

## Licence

- Mod source code: [MIT](LICENSE)
- Levels in `levels/`: [CC BY 4.0](LICENSE-levels.txt), credit "Parablox"

Patrick's Parabox is a trademark of its respective owner and is used here only to say which game this mod is for.
