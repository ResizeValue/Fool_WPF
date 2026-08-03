# Fool_WPF — project guide for agents

Student coursework: a WPF desktop implementation of the Russian card game **Durak ("Fool")**,
human player vs. a rule-based AI opponent. Single project, no tests, no external NuGet packages.

Origin: https://github.com/ResizeValue/Fool_WPF — initial commit 2025-11-30.

Written ~2019–2020; the repo holds **version 1.0** (the main menu prints `Version: 1.0`) and was
pushed years later. A later AI rework of this code was never pushed and is not available here.

---

## Build & run

```powershell
dotnet build Fool_WPF.sln          # clean: 0 warnings, 0 errors
dotnet run --project Fool_WPF      # launches and plays
```

- `TargetFramework` is **`net10.0-windows`** on `Microsoft.NET.Sdk` with `UseWPF`. Windows-only.
- Output: `Fool_WPF/bin/Debug/net10.0-windows/`.
- On `v1-original` the TFM is `netcoreapp3.1`; that branch **builds but cannot launch** here,
  because no .NET Core 3.1 runtime is installed (only 8, 9 and 10).

### Runtime assets

These are loaded by **path at runtime**, not embedded, and are deployed next to the executable
by the `Content` / `CopyToOutputDirectory` items in the csproj:

| Path (relative to the exe) | Loaded via |
| --- | --- |
| `Resources/Cards/{suit 0-3}/{index 0-8}.png` (36 files) | `Card_Images.Face` |
| `Resources/Cards/Back.png` | `Card_Images.Back` |
| `Sounds/Main.mp3`, `Sounds/MM_music.mp3`, `Sounds/Card_Placed.mp3` | `Game_Paths.Sound` |

They were recovered from a 2020 build archive at `D:\Archive\Projects\Fool`, which also holds
usable save files under `Saves/`. **On `v1-original` none of these exist**, so `init_Deck()`
throws on the first card PNG and New Game dies immediately.

Missing audio fails silently (`MediaPlayer` swallows it); a missing card image now throws a
`FileNotFoundException` naming the file and the expected location.

The loose `.jpg`/`.wav`/`.mp3` files at project root and under `Resources/` are a separate set,
embedded as `<Resource>` and referenced from XAML by pack URI. Several of them
(`mm_music.wav` at 28 MB, `Table_Texture.jpg`, `Hand_Texture*.jpg`) are **not referenced
anywhere** and are the reason the output assembly is ~33 MB.

---

## Theme (v2)

The interface follows the Blacksmith Forge / Arknights-Endfield look from
`C:\test\BForge-Site` (`src/index.css`, `src/styles/effects.css`). Everything visual lives in
[Theme/Endfield.xaml](Fool_WPF/Theme/Endfield.xaml), merged in [App.xaml](Fool_WPF/App.xaml).

| Token | Value |
| --- | --- |
| ground / panel | `#000000`, `#111111` → `#0A0A0A` gradient |
| accent | `#FF8C00` → `#FF6B00` |
| status | `#00FF66` ok, `#FF3B30` bad, `#00FFFF` cyan |
| corner radius | **always zero** — the style is chamfers, not rounding |
| chamfer | 10px TL+BR on buttons, 20–26px TR+BL on panels and cards |
| textures | 50px tech grid, 3px scanlines, 28px diagonal stripes, vignette |
| motion | 3px lift + glow on hover, sheen sweep across primary buttons, 0.18–0.2s |

**Fonts are bundled** in [Fonts/](Fool_WPF/Fonts/) and referenced as
`pack://application:,,,/Fonts/#Orbitron` — Orbitron (headings), Rajdhani (labels/UI),
Exo 2 (body). All three are SIL OFL 1.1 with licences alongside. They are *not* installed on
Windows by default, which is why they ship with the app. Google only publishes variable TTFs
for Orbitron and Exo 2 and WPF ignores variable axes, so these are static instances pulled from
the gstatic CDN.

**Chamfered shapes** come from [Chamfer_Converter.cs](Fool_WPF/Theme/Chamfer_Converter.cs), an
`IMultiValueConverter` fed `ActualWidth`/`ActualHeight` with a `"size;corners;inset"` parameter.
Bind it to `Path.Data` for a shape that strokes correctly, or to `Clip` to mask a fill. A plain
`Border` cannot do this — clipping a Border leaves no diagonal stroke.

**Cards have no `Border` outline.** `BorderThickness` is 0 everywhere; the chamfered frame is
painted into the card art itself. Re-adding an outline puts a rectangle around a chamfered
shape and reads as a second, wrong edge. Card state is shown with `Card.Set_Glow` instead.

**One hue per suit** — ♦ amber, ♣ mint, ♥ rose, ♠ ice, joker violet. Two colours across four
suits made a hand read as a wall of orange, and suit matters constantly in this game. The values
live in both [tools/CardGen](tools/CardGen/Program.cs) (the art) and
[Theme/Theme_Colors.cs](Fool_WPF/Theme/Theme_Colors.cs) (the glows) — **keep the two in step.**

### Card art

The 36 faces and the back are **generated**, not hand-drawn — see
[tools/CardGen](tools/CardGen/Program.cs). To change the art, edit that and re-run:

```powershell
cd tools\CardGen ; dotnet run     # writes Fool_WPF\Resources\Cards\
```

It is deliberately **not** in `Fool_WPF.sln` so it never builds with the game. Faces are
300×450; amber for diamonds/hearts, pale for clubs/spades; 6–10 use a classic two-column pip
layout, J/Q/K a chamfered portrait plate with an Orbitron monogram, A a ringed emblem.

`Resources/Cards/Back.png` (runtime, loaded by `Card_Images`) and `Resources/Back.png`
(build-embedded, used by the XAML deck and discard slots) are the **same image in two places**
and must be updated together — `CardGen` writes the first, so copy it over the second.

> After replacing a `<Resource>` image, build with `--no-incremental`. MSBuild will happily keep
> the previously embedded copy and the app shows stale art.

## Multiplayer

Peer-to-peer with an **authoritative host**: the lobby host runs the only simulation, clients
send intents and render snapshots. There is no shared simulation, so nothing can desync, and a
snapshot is built per recipient — **a client is never sent another player's hand**, so there is
nothing on the wire to cheat with.

| File | Role |
| --- | --- |
| [Net/Net_Protocol.cs](Fool_WPF/Net/Net_Protocol.cs) | Framing (4-byte length + UTF-8 JSON), message and DTO types |
| [Net/Game_Host.cs](Fool_WPF/Net/Game_Host.cs) | `TcpListener`, peer list, seat assignment, UDP discovery beacon |
| [Net/Game_Client.cs](Fool_WPF/Net/Game_Client.cs) | `TcpClient`, receive loop, `Discover()` LAN broadcast |
| [Lobby_Window.xaml](Fool_WPF/Lobby_Window.xaml) | Host / join, settings, roster |
| [Game_Window.Net.cs](Fool_WPF/Game_Window.Net.cs) | `Push()` snapshots, `Net_Input` validation, `Net_State` apply |

- TCP **24700** for the game, UDP **24701** for discovery.
- **LAN only.** Discovery is a subnet broadcast, and there is no NAT traversal — internet play
  needs port forwarding or a relay, neither of which exists.
- Seats nobody joins are filled by bots at the host's chosen difficulty.
- The host **validates every intent** against real state (`Net_Input`) before applying it — turn
  ownership, rank match, table room, and that the card actually beats its target. Never trust a
  client message.
- Clients hold **no rules**. `Net_State` rebuilds `players` / `table` from the DTO and renders;
  other seats get face-down filler cards so counts and layout still work.
- `Seat_Layout()` puts `localSeat` at the bottom, so a client in seat 2 still sees itself in the
  hand position. Anything comparing against seat 0 is a bug — use `Is_Local(seat)`.

### Guest-side rules — every one of these was a shipped bug

The host is seat 0 and plays single-player-shaped code, so anything guest-specific goes untested
until someone actually joins. All five of these looked identical from the guest's chair: clicks
that did nothing.

- **Cards travel as `rank*8 + suit`, never as hand positions.** `Render_Hand` sorts the local
  hand for display, so index *n* means a different card at each end and the host plays something
  the guest never picked. `Cards_From` resolves by key; two jokers share a key, so it consumes
  matches rather than testing a set.
- **`Phase` travels in the snapshot.** The client must not infer it from the table — inferring
  read the host's `Dealing` and `Resolving` as `Attack`, so the guest could click during the
  host's animations and have every intent silently dropped. Gate input on `YourMove` too, and
  refuse visibly rather than sending an intent that will be discarded.
- **`Card.Useble` defaults to `false`.** The host enables an attack as it plays it; the client
  rebuilds the table from scratch, so it must set `Use = true` itself or the defender clicks an
  attack and nothing whatsoever happens.
- **Every snapshot replaces every `Card` object**, so nothing can be animated or tracked by
  identity. `Net_Animate` diffs incoming rank+suit against what was already on screen and flies
  only the difference; without it a guest sees cards teleport. For the same reason the selection
  has to be re-matched by key after each snapshot, or a bot moving elsewhere wipes the guest's
  half-made choice.
- **`Check_Over` must `Push()`.** The host shows its own result window and returns; without a
  final snapshot the guests sit on a dead board forever.
- **Push on every state change, not at phase boundaries.** `Play_Attack` / `Beat` / `End_Round`
  each push the moment they mutate state. Pushing only from `Begin_Attack` / `Begin_Defend` /
  `Attack_Continue` skips whole states: with nobody able to throw in, a beat runs
  `Begin_Defend → Attack_Continue → Attack_Over → End_Round` without passing through a single
  push, so the guest went from an unbeaten attack to an empty table and never saw the answer.
  These pushes set `phase = Resolving` first, which freezes input at both ends for the flight
  and stops a guest taking a pile that has already been beaten.
- **Anything the host sets up in `Build_Deck` has no client equivalent.** `Card_Fx.Breathe` on
  the trump slot is started there, so a client's trump card sat unlit; `Net_State` starts it on
  the first snapshot instead.

Score is per seat (`Player.Score`) because the host's single `score` field only ever tracked
seat 0. `Snapshot_For` sends each recipient its own score and its own win/loss.

## Architecture

**No MVVM.** Plain code-behind, manual event wiring, `UserControl` swapping for navigation.

### Navigation model

`MainWindow` (the only `Window`) hosts everything by reassigning `Content`:

```
MainWindow ──Content──> Main_Menu ──Content──> Game_Window
                          │                       │
                          │ fl.Children.Add(…)    │ Window_Border.Child = …  (modal overlay)
                          ▼                       ▼
                    Settings_Window         GameMenu_Window (slide-out, left edge hover)
                    Load_Window             Savegame_Window / Load_Window / Settings_Window
                    Recors_Window           GameResult_Window
                                            Warning_Window (nested confirm)
```

Child controls communicate **upward via delegate events** declared globally in
[MainWindow.xaml.cs:23-33](Fool_WPF/MainWindow.xaml.cs#L23-L33) — `BackBtn_Pressed`,
`RetryBtn_Pressed`, `Save_FileName`, `Card_Select`, etc. A child raises the event; the parent's
handler swaps content. There is no shared app state object — every screen constructs its own
`new Settings()` (re-reading `Settings.dat` from disk each time).

### Core types

| File | Role |
| --- | --- |
| [Card.cs](Fool_WPF/Card.cs) | A card **and** its WPF `Border` visual. Holds `index` (rank) and `suit`. `IComparable` sorts by index only. |
| [Game_Setup.cs](Fool_WPF/Game_Setup.cs) | Match config (deck size, seats, difficulty) plus the `Card_Rank` / `Card_Suit` index constants. |
| [Player.cs](Fool_WPF/Player.cs) | One seat, and `Attack` — an attack card paired with the card that answered it. |
| [Fool_Ai.cs](Fool_WPF/Fool_Ai.cs) | Opponent behaviour per difficulty, plus the authoritative `Beats()` rule. |
| [Game_Window.xaml.cs](Fool_WPF/Game_Window.xaml.cs) | Game state, turn flow, card flight, save/load orchestration. The heart of the project. |
| [Game_State.cs](Fool_WPF/Game_State.cs) | Versioned binary save/load, including migration of original-format files. |
| [Theme/Card_Fx.cs](Fool_WPF/Theme/Card_Fx.cs) | Eased/arcing card flight, impact bursts, float text, refuse shake, breathing glow. |
| [Settings.cs](Fool_WPF/Settings.cs) | Fullscreen / difficulty / sound / music. Plain-text `Settings.dat`, 4 lines, positional. Auto-creates with defaults. |
| [Game_Paths.cs](Fool_WPF/Game_Paths.cs) | Single place resolving every asset and data path against `AppContext.BaseDirectory`. |
| [Card_Images.cs](Fool_WPF/Card_Images.cs) | Decode-once cache of the card face/back PNGs; frozen `BitmapImage`s. |
| [Records_list.cs](Fool_WPF/Records_list.cs) | High scores. Plain-text `Records.dat`, one int per line, sorted descending. |
| [Saves.cs](Fool_WPF/Saves.cs) / [Save.cs](Fool_WPF/Save.cs) | `Saves : List<SaveInfo>` enumerates `Saves/*.dat`; `SaveInfo` reads just the name + turn header for the load list. |

### Game state

State lives in `List<Player> players` (**seat 0 is always the human**), with `attackerSeat` /
`defenderSeat` indices and a `List<Attack>` for the table. `phase` (`Dealing`, `Attack`,
`Defend`, `Resolving`, `Over`) drives the turn; **animation is cosmetic and never advances the
game**. That is the key difference from v1, where turn flow ran out of animation `Completed`
callbacks and could not be extended past two hands.

### Rules as implemented

- **Ranks are indexed 0..12 = 2,3,4,5,6,7,8,9,10,J,Q,K,A**, plus 13 for the joker. A 36-card
  deck uses ranks 4..12; a 54-card deck uses everything plus two jokers (suit index 4).
- The trump card is moved to the **bottom** of the deck so it is always drawn last.
- 2–4 seats. Hands refill to 6, attacker first and defender last (`Draw_Order`).
- Attacks cap at 6, or the defender's hand size if smaller (`Attack_Room`).
- Every seat but the defender may throw in a rank already on the table (`Next_Thrower`).
- A successful defender **attacks next**; if they took the pile, play passes over them.
- Players retire once the deck is gone and their hand is empty. The last player still holding
  cards is the fool.
- `Fool_Ai.Beats()` is the single authority on what beats what — a joker beats anything and
  nothing beats a joker. Do not re-implement this comparison anywhere else.
- Difficulty is real: Easy random, Medium lowest-legal, Hard holds trumps and presses a short
  defender, Very Hard also hoards top trumps for the endgame.

### Save format (`Saves/{name}.dat`, `BinaryWriter`)

Positional, but now **versioned**:

```
string name                    ← SaveInfo reads these two for the load list
int    turn
string "FOOL2"                 ← magic; absent in original-build saves
int deckSize, playerCount, difficulty, attacker, defender, score
bool trumpTaken
trump card, deck, discard
table:   per attack → card, column, bool hasAnswer, [answer card]
players: per seat   → hand, bool finished
```

Original-format files are still loadable: `Game_State.ReadLegacy` reads the old layout and
shifts every rank index up by `Card_Rank.Six`, because v1 indexed 0..8 as 6..A.

Changing the format means changing writer, reader **and** bumping the magic.

---

## Landmines — read before editing

1. **`Card` mixes model and view.** Every card owns a `Border`, and a `Border` can only have one
   parent. Adding a card to a panel while it is still in another **throws at runtime**. Every
   render path detaches first — keep it that way when adding new ones.
2. **Card flight re-parents.** `Fly_Card` / `Sweep_To` lift a card into `SystemField`, animate,
   then hand it back at the position layout chose. They call `UpdateLayout()` first so the
   destination is already measured, and clear the `Canvas.Left/Top` animations before restoring
   the final coordinates — without that the held animation value wins over the set value.
3. **Animation no longer drives flow.** Callbacks only chain the *next* animation. Game state
   advances through `phase`. Do not put rules back into a `Completed` handler.
4. **Layout is fixed-pixel throughout** (`Margin="350,170,350,170"` for modals, 700 px hand
   canvases, 150×100 cards). It does not adapt to small screens; `MainWindow` needs ≥1400×800.
5. **Typo in the type name: `Recors_Window`** (missing `d`). It is spelled that way in the file
   name, class name and all call sites. Don't "fix" it piecemeal.
6. **Mixed-language comments** — XML doc headers are Russian (`Логика взаимодействия для …`,
   Visual Studio's Russian template), inline comments are English. Match the surrounding file.
7. **Naming is inconsistent by design of the original author**: `Enem_hand`, `hcount_tb`,
   `endBnt_tb` (sic), `bord_Menu`, `Useble` (sic). Preserve existing names unless renaming is
   the task.
8. **`Difficulty` is still dead** — stored, shown and persisted, never read by the game logic.

### Bugs fixed in v2 (all still present on `v1-original`)

| Bug | Fix |
| --- | --- |
| `rand.Next(0, deck.Count - 1)` in `init_Deck`, `Start_Animation`, `Player_GetCards` — exclusive upper bound meant **the last card of the deck could never be drawn or become trump** | `rand.Next(0, deck.Count)` |
| `Play_Card_Sound` opened the hardcoded absolute path `c:\fool\fromdeck_sound.mp3` | `Sounds/Card_Placed.mp3` via `Game_Paths` |
| Assets resolved against `Environment.CurrentDirectory` — broke whenever the game started from another directory | `Game_Paths` → `AppContext.BaseDirectory` |
| `delAnims()` used `+= null` instead of `-=`, so it detached nothing | proper `-=` on both handlers |
| `Print_Hand` call sites indexed `hand[0]` and threw on an empty hand | `Card_Height` constant |
| `AI_Turn` called `Min(Enem_hand)` on a possibly empty hand | guarded, returns early |
| `Saves` threw `DirectoryNotFoundException` when `Saves/` didn't exist — opening Load before ever saving crashed | `Game_Paths.EnsureSavesDir()` |
| `Settings` used culture-sensitive `Double.Parse`; a comma-decimal `Settings.dat` threw on a period-decimal machine | writes invariant, reads invariant-then-current, falls back to defaults |
| `Records_list` called `File.Create` without disposing, leaving the handle open | `File.WriteAllText`; also `Int32.TryParse` so one bad line doesn't kill the records screen |
| `BinaryReader`/`BinaryWriter` in `GameInfo` and `SaveInfo` leaked on exception paths | `using` declarations |
| `Music_Slider_ValueChanged` dereferenced a null `MediaPlayer` from the parameterless ctor | null-guarded |
| `MainWindow` had `Width=1200` under `MinWidth=1400` | both 1400, `CenterScreen`, title "Fool" |

---

## Branches

| Branch | Contents |
| --- | --- |
| `master` | untouched mirror of `origin/master` |
| `v1-original` | version 1.0 exactly as published — does not run, see below |
| `v2-fixed` | assets restored, retargeted to .NET 10, bugs fixed — runs |

Leave `master` and `v1-original` where they are so the two versions stay comparable. New work
goes on `v2-fixed`.

### What changed in v2

- **Assets restored** from the 2020 build archive: 36 card faces + `Back.png` into
  `Fool_WPF/Resources/Cards/`, and `Main.mp3` / `MM_music.mp3` / `Card_Placed.mp3` into
  `Fool_WPF/Sounds/`. Both are wired in the csproj as `Content` with `CopyToOutputDirectory`.
- **Retargeted `netcoreapp3.1` → `net10.0-windows`.** No 3.1 runtime is installed on this
  machine, so v1 could build but could never launch. SDK attribute moved to `Microsoft.NET.Sdk`.
- **All paths now resolve against `AppContext.BaseDirectory`** via `Game_Paths`, not
  `Environment.CurrentDirectory` — the game works regardless of the working directory it is
  started from.
- **Card bitmaps are decoded once and cached** in `Card_Images`, and a missing file now reports
  which file and where it was expected.
- Bug fixes listed in the next section.

---

## Conventions

- Target the existing style: code-behind, direct field access, no DI, no MVVM, no async.
- Keep `netcoreapp3.1` unless retargeting is explicitly asked for.
- Any change to `SaveGame` must be mirrored in `LoadGame`.
- Prefer adding runtime assets under `Resources/Cards/` and `Sounds/` over changing the load
  paths, unless the task is specifically to make asset loading robust.
