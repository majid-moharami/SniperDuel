# Ads and purchases: the plan

Nothing of this is switched on. The game has the places where it plugs in, and shows nothing until something is plugged in.

## Rules we keep
- **No pay to win.** Money buys looks, gems and time, never damage, health or gadgets. Gems cannot buy rifles or upgrades.
- **No paid chance.** The supply crate is only earned, and its shares are written on it. If a random box were ever sold, Google Play requires its odds to be shown before the purchase.
- **No energy.** Nobody is ever told to stop playing.
- **Ads the player chooses come first.** Full-screen ads between duels are the last thing to add, not the first.

## Ads
`IAdService` in `Runtime/App/Shop.cs` is the door: write one class for the ad network and set `Shop.Ads`.

| Place | Kind | When |
|---|---|---|
| Results, "2X COINS" | rewarded | pays the coins of this duel again, once. The button only exists while an ad is loaded |
| Between duels | full screen | `AdRules`: never in the first 8 duels or on the first day, at least 3 duels and 4 minutes apart, any watched ad counts, never for buyers of `no_ads` |

Never at the start of a duel, never when the app opens, never over the game. Those are also Google Play's rules for full-screen ads.

Next good places for rewarded ads: a star for the crate after a loss, a re-roll of one mission.

## Purchases
`IStoreService` and `Products` (starter pack, no ads, four gem packs). Prices come from the store in the player's currency. Goods may only be handed out by the server after it has checked the receipt, which means **online profiles first**: a local save can be edited. The `no_ads` flag that `GameApp.Interlude` passes to `AdRules` is always false until then.

Order to build it: hosted server, accounts, store billing with receipt checks, starter pack and gem packs, no ads.

## Before the first ad or event leaves a phone
1. Consent dialog for ads and analytics (EU, UK), age question if children may play.
2. Data safety form and privacy policy in the store.
3. `Analytics.Sink` set only after consent. Never send names, pictures or device ids of our own.

## What to measure
`Analytics` already writes `session`, `duel` and `rewarded_ad`. With a sink these answer:

| Question | Number to watch | Typical for mobile games |
|---|---|---|
| Do people come back? | day 1, day 7, day 30 retention | about 22%, 4%, 1% in the middle; 30% on day 1 is good |
| How long do they stay? | session length | about 3 minutes in the middle, 5 is good |
| Is the first duel fun? | share that starts a second duel | our own baseline |
| Are rivals fair? | win rate by duel number | aim for 50 to 60%, more in the first five |
| Does it run well? | `fps`, `worstFps` by `graphics` | 60, never below 30 |

The typical numbers are public benchmarks for all genres (GameAnalytics); there are none for this kind of shooter alone.
