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

Card borders are built in code, so their colours are mirrored in
[Theme/Theme_Colors.cs](Fool_WPF/Theme/Theme_Colors.cs). **Keep the two in step.**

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
| [Card.cs](Fool_WPF/Card.cs) | A card **and** its WPF `Border` visual. Holds `index` (0–8 → rank 6..A) and `suit` (0–3). Owns its own hover/scale/border animations. `IComparable` sorts by index only. |
| [Game_Window.xaml.cs](Fool_WPF/Game_Window.xaml.cs) | ~1000 lines. All game state, all rules, the AI, all animations, save/load orchestration. The heart of the project. |
| [GameInfo.cs](Fool_WPF/GameInfo.cs) | Binary save/load of a game session. Takes the live `List<Card>` references by reference and mutates them in place on load. |
| [Settings.cs](Fool_WPF/Settings.cs) | Fullscreen / difficulty / sound / music. Plain-text `Settings.dat`, 4 lines, positional. Auto-creates with defaults. |
| [Game_Paths.cs](Fool_WPF/Game_Paths.cs) | Single place resolving every asset and data path against `AppContext.BaseDirectory`. |
| [Card_Images.cs](Fool_WPF/Card_Images.cs) | Decode-once cache of the card face/back PNGs; frozen `BitmapImage`s. |
| [Records_list.cs](Fool_WPF/Records_list.cs) | High scores. Plain-text `Records.dat`, one int per line, sorted descending. |
| [Saves.cs](Fool_WPF/Saves.cs) / [Save.cs](Fool_WPF/Save.cs) | `Saves : List<SaveInfo>` enumerates `Saves/*.dat`; `SaveInfo` reads just the name + turn header for the load list. |

### Game state (all fields on `Game_Window`)

| Field | Meaning |
| --- | --- |
| `deck` | draw pile |
| `hand` / `Enem_hand` | player / AI hands |
| `table` | cards **played onto** the table (attacks) |
| `temp_table` | cards involved in a completed beat — both the attacking card and the defending one get added here |
| `temp_enemyHand` | AI's defending cards staged mid-animation, flushed to `Table` on animation completion |
| `hang` | discard pile ("бита") |
| `curCards` | currently selected card(s) awaiting placement |
| `turn` | `true` = player is attacking, `false` = AI is attacking |
| `tempturn` | animation lock — blocks input while a card is in flight |
| `take` | the defender will be picking the table up |
| `throwsUp` | the "throw in extra cards" phase is open |
| `activeCards` | count of unbeaten attacking cards |
| `score` | +10×index per card played, +101 per successful beat, +10×turns at game end |

### Rules as implemented

- Deck is **36 cards**: 9 ranks × 4 suits (`init_Deck()` loops `i<9`, `j<4`).
- Trump is picked at random from the deck and set aside; when the deck empties it is drawn last
  (`CheckForDeck()` handles the two-stage deck→trump visual hide).
- Hands refill to 6 (`Player_GetCards`), attacker first.
- Table caps at 6 attack slots (`table.Count < 7` guards, `Table` grid has 6 columns).
- `Can_Beat(strike, beaten)`: trump beats non-trump; same-suit higher index beats; trump-vs-trump
  by index.
- End conditions in `End_Game()`: deck empty + both hands empty → draw (3); deck + AI hand
  empty → **loss** (2); deck + player hand empty → **win** (1).
- AI (`AI_React`, `Can_Beat(list, card)`, `AI_ThrowsUp`, `Min`): always plays its **lowest**
  legal card, prefers same-suit over trump, throws in any matching rank that is not a trump.
  A `DispatcherTimer` with a 1–3 s random delay simulates "thinking" (`Init_AI_React`).

> The `Difficulty` setting is stored, displayed and persisted but **never read by the game
> logic**. There is exactly one AI behaviour.

### Save format (`Saves/{name}.dat`, `BinaryWriter`)

Strictly positional — reader and writer must stay in lockstep:

```
string  name
int     curTurn
int     table.Count      → per card: int index, int suit, int gridColumn
int     temp_table.Count → per card: int index, int suit, int gridColumn, double marginLeft, double marginBottom
deck, hand, Enem_hand, temp_enemyHand, hang   → each: int count, then (int index, int suit) per card
Trump   → int index, int suit
int activeCards; bool throwsUp; bool turn; bool take; string statusText; int score; bool showDeck; bool showTrump
```

Changing anything in `SaveGame` requires the mirrored change in `LoadGame` and invalidates
existing `.dat` files. There is no version field.

---

## Landmines — read before editing

1. **`Card` mixes model and view.** Every card owns a `Border`. Reparenting bugs (`Children.Add`
   on a card already in another panel) throw at runtime, not compile time. `SystemField` is the
   scratch canvas used during flight animations; it gets `.Children.Clear()`-ed on completion.
2. **Animation callbacks drive game flow.** `Dx_Completed`, `Dxy_Completed`, `Dx_ToCard_Completed`
   are not cosmetic — they advance turns, deal cards and clear the table. Removing or reordering
   an animation stalls the game.
3. **`Start_Animation` recurses through `Dx_Completed`** until `cnt >= 12` to deal the opening
   6+6. Not a loop — a callback chain.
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
