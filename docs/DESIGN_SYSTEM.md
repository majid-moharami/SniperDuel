# Design system

One kit for every screen: `Scripts/Runtime/UI/UIFactory.cs`. Build screens only from its pieces and never pick a colour by hand, so that a change there reaches the whole game.

## Principles
1. **One obvious next step.** Each screen has a single yellow button. If two things are yellow, one of them is wrong.
2. **Colour means something.** The same colour has the same job on every screen.
3. **Pressable things look pressable.** Dark outline, a thicker lip at the bottom, and they sink when touched.
4. **One light.** Every shape is lit from above: bright rim, body that darkens downwards, dark lip. Never add a flat coloured box.
5. **Pictures before words.** Show the hero, rifle, outfit or map itself. Icons are large and outlined, so they read on any background.
6. **Thumbs decide the layout.** In a duel the right thumb moves or fires, the left thumb changes stance and uses gadgets, and nothing covers the hero or the target.

## Colour
| Token | Hex | Job |
|---|---|---|
| `Accent` | FFC629 | the main action, and the card that is in use |
| `Sky` | 2FA0FF | choices, tabs, second actions |
| `Friendly` | 43CF56 | buying, upgrading, own health, "you have this" |
| `Danger` | red | leaving, FIRE, the rival, being hurt |
| `Ink` | 0B1322 | outlines and wells |
| `Surface`, `SurfaceHi` | blue | cards and panels |
| `Muted` / `OnAccent` | B9CDEE / 4A2C00 | captions on blue / on yellow (`SetColor` swaps them) |

Tiers (`UIFactory.Tier`): starter grey, common blue, rare green, epic purple, legendary orange. Heroes, outfits and rifle paint all use them.

## Type
- `Text`: Roboto Black Italic with an ink outline, for names, numbers and buttons. Capitals.
- `Note`: Roboto Bold, for sentences and captions. Sentence case, 24 px or larger on the 1080 px canvas.
- `.Fit()` shrinks a text that is too long instead of cutting it.

## Pieces
`Button` (label, optional icon), `RoundButton` (icon), `CardButton` (a card that can be pressed), `Card`, `Pill`, `Ribbon` (announcements), `Window` (clipped picture), `Tabs`, `Meter`, `Slider`, `InputField`, `ScrollGrid`, `Badge` (something waits here), `Amount` (icon and number), `Money`. `AvatarView` and `PlayerCard` show a player with picture and frame wherever players appear.

## Behaviour
- **One tap wears it.** Tapping an owned item puts it on. Tapping one that is not owned tries it on; the button then shows the price. If the money is short, the button says how much is missing.
- **Pages remember** the tab they were on and scroll to what is in use.
- **Back always works:** arrow and Android back button do the same (`MenuShell.Back`). In the lobby, back asks for a second press before leaving; in a duel it opens the leave question.
- **The camera shows what is being chosen:** head, chest, back or feet.

## Layout
The canvas is 1080 wide with 28 px side margins (`Edge`) and 14 px gaps (`Gap`), inside the safe area. Place things in pixels with `Top`, `Bottom`, `Inset` and `Box`. Touch targets are at least 90 px. Cards in one row have the same height and, when they do the same job, the same width. Pages that hide the 3D scene use `Backdrop` (scope-mark wallpaper with a soft light) and fill tall phones by growing their rows.

## Motion
Pages slide in from the side they lie on (`PageMotion`), and the marker of `Tabs` glides. `Reveal` lets cards rise in, one after another. `PressScale` sinks buttons. Ribbons unroll. Menu motion runs in real time and stays under half a second.

## Duel controls
| Hiding | Shooting |
|---|---|
| Right: stick. Dragging anywhere on free screen moves too | Anywhere: drag to aim |
| Left edge: STAND, CROUCH, PRONE | Right: FIRE, the largest button |
| Beside them: medkit, smoke | Around it: ZOOM, grenade. FIRE shoots when the thumb goes down; the same thumb can go on aiming |
| | Left: bullets left this turn |

Health, clock, round and one hint line stay at the top.
