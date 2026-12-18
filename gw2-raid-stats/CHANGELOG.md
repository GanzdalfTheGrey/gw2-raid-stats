# Changelog

All notable changes to GW2 Raid Stats will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- **The Yearly Recap is now "Wrapped".** Starting with 2026, the guild recap is a story told in chapters, with numbers that count up, confetti and a new look for each chapter.
  - **The Grind:** a calendar of every raid night, the biggest night of the year, and how the year compares with the last one.
  - **The Journey:** every boss you killed for the first time ever, the kill that took the most wipes, your nemesis and your longest fight.
  - **Into the Void:** a whole chapter on HTCM prog. See every milestone you reached and when, how much of the boss's health you burned on your best pull each night, the most dedicated raiders, a thank-you to the fills who jumped in to help, what actually killed you most (squad wipes like Magic Discharge count as wipes and don't blame anyone), and the void's menu: how many times Primordus was fed, deaths to the bees and more.
  - **📯 TOOT TOOT 📯:** every record toot of the year, split into DPS, Boon DPS and Healer DPS, and who tooted the most.
  - **The Awards:** an awards ceremony with categories like Ride or Die, Lead Pumper, Jack of All Trades, Most Improved, Floor Inspector, Glass Cannon, Night Owl, Best Duo and more, plus a Hall of Fame (and Shame). Best Duo goes to the squad's favourite quickness and alacrity pair. Most awards are judged on the regular raid bosses only (HTCM has its own chapter), and Lead Pumper compares everyone with the squad's usual DPS on each boss, leaving out fights where you were busy on a mechanic job like pylon or kiting.
  - A final summary card that's made to be screenshotted.
  - Tap the left or right side of the recap to go back or forward.
  - A Fullscreen button (or press F) shows only the recap, for screen sharing.
  - Everyone shows up under their gamer name instead of their account name.
  - **Narration:** turn it on (or press N) and a narrator tells the story of your year, slide by slide, with subtitles, moving on by itself when each line is done.

### Changed
- **HTCM Prog: "First Death" is gone, replaced by "Wipe Cause".** Each pull now shows what actually started the wipe, not whoever typed /gg first. Downs that got rezzed don't count.
  - A new **Wipe Breakdown** section on the Session tab sorts every wipe into: **Player + Mechanic** (who went down, and to what), **Instant Death** (/gg or falling off the edge), **Failed Green**, and **Squad-wide**. Failed greens and squad-wide wipes don't count against anyone.
  - Spread overlaps (Targeted Expulsion) are blamed on whoever stood in a spread without a bait of their own. If everyone hit had a bait, they share the blame.
  - In the Discord session summary, the Wall of Shame's "First Death" is now **Wipe Starter**, and the full breakdown includes the Wipe Breakdown.

### Fixed
- **Yearly Recap:** the newest elite specs now count towards their class in "favourite class" (for example, Paragon counts as Warrior).
- **Yearly Recap:** raids on New Year's Eve now count towards the year they happened in.
- **Downed time** on logs from before August 2026 was 1000 times too high.
- **HTCM Prog and Mechanic Search:** Orb Push and Mordremoth Shockwave counts were far too low when several pulls were counted together. They now add up every pull properly.

## [1.19.2] - 2026-11-30

### Added
- **HTCM Prog: new Champs tab.** See squad and player DPS on the Void champions (Obliterator and Goliath) for every pull, with the same pull toggles and colours as the other phase tabs.
- **HTCM Prog: choose which pulls count in the Timecaster, Giants and Saltspray tabs.** Tick or untick any pull to include it in, or leave it out of, the night's averages.

### Changed
- **HTCM Prog: wiped phases no longer drag the averages down.** If the squad wiped before finishing Timecaster, Giants or Saltspray, that pull is marked "wiped here" and left out of the averages. You can still tick it to count it.

## [1.19.1] - 2026-10-14

### Added
- **HTCM Prog: new Timecaster, Giants and Saltspray tabs.** See how the squad and each player did in these phases on every pull of the night.
  - Each pull shows squad DPS (green when it hit the target) and how long the phase took.
  - Below that, every player's numbers for each pull, next to their average for the night.
  - Switch between **DPS**, **Debilitated** and **Deaths / Downs**.
  - Pick which players to show. Your choice carries across all three tabs.
  - In DPS view, each pull is coloured against that player's own average, so their best and worst pulls stand out. An icon shows when they died or were already dead.
  - Click a pull number to open its full log.

## [1.19.0] - 2026-10-14

### Added
- **Squad Builder: build the squad before randomizing.** The squad grid now shows as soon as the page loads, so you can place players into specific slots first. Placed players are locked, and Randomize fills in everyone else around them.
- **Squad Builder: pick each sub's boons.** Each sub has a Boons picker (Random / Alac heal + Quick DPS / Quick heal + Alac DPS). Randomize, Re-randomize unlocked and "Cut roles here" all follow it. Changing it after a build updates the heal and boon DPS roles in that sub.

### Changed
- **Squad Builder: locked players stay in their sub on re-randomize.** Before, a lock only kept the role, so a locked DPS could move to the other sub.

### Fixed
- **HTCM Prog: Soo-Won pulls no longer show 0% HP left.** Adds like Void Time Caster and Void Saltspray Dragon were wrongly counted as part of the boss HP. HP left now reflects the six dragons only.

## [1.18.0] - 2026-09-28

### Fixed
- **Uploaded logs no longer fail at random.** The processor's 5s poll re-queued every pending file on each tick, and each worker de-duplicated only against itself, so two workers could pick up the same log. The loser then moved the winner's in-flight file into `failed/` — which is why simply moving it back always worked. Files are now queued once across all workers, and a worker only ever moves a file it claimed itself. Uploads and directory scans also write under a temp name and rename into `pending/` when complete, so a half-written file can't be parsed.
- **Failed logs now say why.** When Elite Insights refuses a log it still exits cleanly, and the processor only recorded "No JSON file generated". It now reads EI's own status line, so the error shows the real reason (e.g. `Program: No Targets found`, `Program: Enervators not found`). EI's per-run `.log` file is also cleaned up instead of accumulating in `queue/processing/`.
- **Logs no longer get stuck in "Processing" forever.** If the processor was stopped or killed mid-parse, files were left in `queue/processing/` with nothing to pick them up again (or, on a graceful stop, moved to `failed/`). On startup the processor now moves anything in `processing/` back to `pending/` and clears leftover partial GW2EI output; a shutdown mid-parse leaves the file for that recovery.
- **HTCM prog session dates no longer show a day late.** `encounter_time` is stored as a pure UTC instant and the containers run in UTC, so an evening Central-time raid (8–11pm ≈ 01:00–04:00 UTC) was grouped and labelled under the *next* day's date. All HTCM session dating — the prog page's session list/selector, session detail windows, phase-DPS and mechanic trends, and the Discord HTCM summary's session keys — now goes through a raid-night timezone (`HtcmProgService.SessionTimeZone`, America/Chicago), so a session is a raid night on the guild's calendar. A raid that runs past local midnight also stays one session instead of splitting in two.
- **Mordy Shockwave no longer double-counts.** EI logs the shockwave as a multi-hit — duplicate events land 74–80ms apart for a single wave, while consecutive waves of the same cast are 1.8s+ apart. `ShckWv.H` now gets a 1s ICD (same treatment as Orb Push), so the HTCM prog page's Player Mechanics Breakdown and Mechanic Trends count unique instances of being hit. No rescan needed — the ICD is applied at query time over the raw events.

### Changed
- **Skipped logs are deleted instead of kept as failures.** Late-start recordings and non-boss events (Spirit Race, Twisted Castle, etc.) were moved to `queue/failed/` and made up most of it. They're now discarded after parsing. Existing ones in `failed/` clear themselves out on a **Retry All**.
- **GW2 Elite Insights parser** bumped from v3.23.0.1 to v3.30.1.0, adding parsing support for the Visions of Eternity raid encounters — notably Nexus of Eternity (Vloxx), so its logs can be imported. Same CLI package and .NET 8 runtime; applies to new imports after the processor container is rebuilt. Note EI switches to .NET 10 with its November 2026 release, which will need a Dockerfile runtime change at that point.
- **HTCM prog page reorganised into tabs.** The single ever-growing page is now **Session / Trends / Attendance**: the session view keeps the selector, KPI row, pulls table and insight panels with the Phase DPS comparison and session list alongside; the Phase DPS Trends and Mechanic Trends tables move to the Trends tab.
- **Most Valuable Proggers rescored.** Weights move off the old share-of-100 scale to absolute points: dragon DPS 100, burst damage 100, orb pushes 50, boon rips 10. Rips stay deliberately cheap — squad-wide they're vital, but past the first dedicated ripper the marginal rip is nearly worthless. Deductions scale to match: 5 per first death, 3 per Debilitated stack carried into Giants, 3 per Primo chomp.
- **Debilitated is now an integer, everywhere.** The HTCM prog page's phase chips and Phase Insights drop the fractional average-stacks figure (e.g. `43% (1.3)`) for a clean count of stacks gained (e.g. `43% (4)`), and the MVDPS Debilitated deduction switches from the fuzzy `avg stacks × pulls` product to 3 points per **pull** the player carried the debuff into Giants — the same pass/fail count the Wall of Shame has always named.

### Added
- **Too-short pulls are recorded as failures again.** EI refuses logs under 2.2s ("Log is too short"), so they used to land in `queue/failed/` and never count. The processor now reads the boss and start time straight from the `.zevtc` header and records a failed encounter with EI's reported duration — no report, no player stats, and the log file is discarded. Deduped on the raw log's hash, so re-uploads don't double-count. Only raid bosses known to `WingMapping` are recorded; anything else stays in `failed/` with the reason. EI decides CM from the parsed fight, so a too-short pull inherits CM / legendary CM from the previous log of the same boss (normal mode if there is none).
- **Failed logs on the Upload page.** The Processing Queue card lists every failed log with when and why it failed, with a **Retry** button per log and a **Retry All**. Retrying moves the log back to `pending/` under its original name and deletes its `.error.txt`. Backed by `GET api/logs/queue/failed`, `POST api/logs/queue/failed/retry` and `POST api/logs/queue/failed/retry-all`.
- **Squad Builder: named non-guildies.** Guests can now be added by name (not just as anonymous "Pug DPS") — type a name in the new **Non-guildie name** field and they take a DPS slot like a pug, but keep their name in the squad grid and the Discord post. Guests can also be assigned to any slot manually via the slot picker; removing a guest chip clears them from the grid.
- **Squad Builder: Vloxx.** The Nexus of Eternity raid encounter (Visions of Eternity, EI trigger 28106) joins the boss picker alongside Guardian's Glade, grouped under **Encounters · Visions of Eternity**, and is available in the Mechanic Role Catalog and the Strikes random-roll pool like the other non-wing encounters.
- **Squad Builder: strikes.** All 14 strike missions (Icebrood Saga through Janthir Wilds) are now selectable bosses, with correct Elite Insights trigger IDs, and appear in the Mechanic Role Catalog so mechanic roles can be defined for them like raid bosses. The **Random Bosses** roll gains a **Strikes** entry in the wing filter (an empty filter still means raid wings only). The boss picker is regrouped into per-wing / per-expansion rows with compact chips so the larger roster stays scannable.
- **HTCM attendance.** New **Attendance** tab on the HTCM prog page: per guild member, the number of prog *nights* attended (with % of all nights — nights, not log counts), total pulls, how many of their pulls reached at least **Giants / Saltspray / Soo-Won** (by the pull's furthest phase on the canonical ordering), and their last night. Backed by `GET api/htcmprog/attendance`.
- **Burst target tiles on the HTCM prog page.** The session view now opens with three at-a-glance tiles — Timecaster / Giants / Saltspray — showing tonight's session-average squad burst DPS coloured against the guild targets (175k / 310k / 170k, the same targets the Discord summary judges), plus pulls-reached and average phase duration.
- **Boon uptime as an MVP category.** Quickness and alacrity givers earn up to 30 points on top — 5 each for Timecaster, Giants and Saltspray, 15 across the combined dragons. Scored on the uptime the giver's **subgroup received**, not their own, so self-quickening while the group sits at 40% earns nothing. 95% uptime or better takes the full allocation; below that it ramps linearly. Givers are identified from the existing `PlayerEncounter.Role` (10% generation threshold), read per encounter so a mid-session build swap is scored on what was played. Pure DPS cap at 260 and boon givers at 290 — the gap is intentional, compensating supports for the DPS they give up.
  - **Requires migration 034 + a rescan**: adds `quickness_uptime_pct` / `alacrity_uptime_pct` to `player_encounter_phase_stats` from EI's `buffUptimesActive` (IDs 1187 / 30328). Until **Admin → Manage Logs → Rescan** backfills them, the boon category scores 0 for everyone and the podium behaves as if the category didn't exist.
- **Debilitated stack counts.** EI emits one `Debilitated` mechanic event per stack applied, which turns out to be the clean number the fractional buff-uptime stats never were. The prog page's Player Mechanics Breakdown and Mechanic Trends gain a **Debil Stacks** column (total applications per player — works on all history immediately, since mechanic events were always imported), and migration 035 adds `debilitated_stacks` to `player_encounter_phase_stats` so the per-phase chips and Phase Insights show stacks gained per phase.
  - **Requires migration 035 + a rescan**: `DELETE FROM player_encounter_phase_stats`, then **Admin → Manage Logs → Rescan** (RescanService skips encounters that already have phase-stat rows). Until then the per-phase displays fall back to uptime % only.
- **Shockwaved in the Discord HTCM summary.** The Wall of Shame names whoever ate the most Mordy shockwaves, and MVDPS deducts 3 points per hit — same rate as a chomp. Counts are ICD-grouped per pull, so a double-hit wave costs one penalty, not two.

## [1.17.0] - 2026-07-21

### Added
- **Separate HTCM progression summary in Discord.** Posting a session summary now decides what to post from the night's logs: a night with HTCM CM attempts and no kill gets a dedicated **HTCM Progress** summary, a night with other bosses gets the regular session summary, and a mixed night gets both — from the same button. HTCM prog pulls are excluded from the regular summary (encounter list, MVPs and Wall of Shame) so twenty wipe lines don't drown it out; if the squad *killed* HTCM, it stays in the regular summary like any other boss.
  - The HTCM summary is three embeds in one message: session header (pulls, best phase, best HP%, squad burst DPS, MVDPS, Wall of Shame), per-player **total damage** as `avg | top | max` for **Timecaster / Giants / Saltspray**, and a third with **combined dragons** (Jormag · Kralkatorrik · Mordremoth · Zhaitan · Soo-Won — Primordus deliberately excluded, its arena favours 1200-range builds), **orb pushes** (`this session | best-ever session`) and **boon rips** (`avg | top | max`). `avg`/`top` are tonight, `max` is best-ever across all sessions, and `*` marks a new best. Tables render as fixed-width code blocks rather than embed fields, which would otherwise blow past Discord's 25-field cap; a large roster splits across messages rather than truncating silently.
  - **Most Valuable Proggers** is a top-3 podium scored as a weighted sum of each player's share of the session leader across burst damage, dragon DPS, orb pushes and boon rips, so it self-calibrates instead of relying on fixed conversion constants, minus flat penalties for first deaths, Debilitated stacks carried into Giants and Primo chomps. (Weights and penalty costs revised under Unreleased.)
  - **Debilitated into Giants** reuses the exact per-player slice shown in the HTCM prog page's Phase Insights panel, so the shame award and the page can't disagree. **Chomped by Primo** counts EI's `Jaws.H` (Primordus Jaws) events. Orb pushes count EI's `Orb Push` events with a new 1s ICD — EI emits one event per channel tick (~350ms), so raw counts measured time-on-orb rather than pushes.
  - All tables are filtered to guild members (included players), matching leaderboard behaviour.
  - **Requires a rescan**: sessions imported before migration 032 have no `player_encounter_phase_stats` rows, so their burst/dragon sections come out empty and "best-ever" figures are understated until **Admin → Manage Logs → Rescan** backfills them.
- **Manual mechanic assignment in the Squad Builder.** Each mechanic role in the Mechanics list is now an editable picker (one slot per Min count) — click to assign any squad member, with their capability for that mechanic (Can / Maybe) shown as a hint, or **Clear** to empty a slot. Manual assignments flow through to the Discord post, and manually filling a mechanic clears its conflict banner. Overrides reset on (re-)randomize and, for the affected bosses, on a cut.

## [1.16.1] - 2026-06-29

### Added
- **Strike bosses in the Squad Builder & roles.** Guardian's Glade (Kela, trigger 27124) is now selectable in the Squad Builder boss picker and the admin Mechanic Roles catalog, so you can define mechanic roles for it and include it in a session. Strikes show a `Strike` instance label (instead of a wing number) and are excluded from random raid rolls — add them manually via the chips. Strike-specific comp needs (e.g. Kela's 3rd healer) are modelled as mechanic roles, the same way Kiter (Dhuum) or Pusher (Soulless Horror) are.
- **Manual cut line in the Squad Builder.** Each boss after the first now has a **Cut roles here** button in the Mechanics list. Cutting re-randomizes the squad from that boss onward with no locks, so base roles can fully reshuffle mid-session (useful when a strike or later boss wants a different composition than the rest of the run). Reuses the existing reset-segment banners and the Discord "Mid-set Swaps" output. This generalizes the previous reset, which only appeared on a mechanic-coverage conflict.
- **HTCM prog page — per-player phase insights and burst comparison.** A new `Phase Insights` panel under each session breaks each guildie's deaths, dead-at-phase-start count, and average Debilitated uptime % across the three burst-comparison phase groups: **Void Time Caster**, **Giants** (Void Giant 1 + Void Giant 2, breakbar sub-phases excluded so concurrent damage isn't double-counted), and **Void Saltspray Dragon**. Each expanded pull also gets a **Burst Comparison** table — duration, squad DPS, and per-player DPS across the same three groups so it's obvious when the squad bursts unevenly. Plus a **Session Burst Averages** panel that aggregates the same metrics across every pull in the session (per-player DPS uses each player's actual time in the phase, so missed pulls don't dilute their average). Migration 032 adds the underlying `player_encounter_phase_stats` table (HTCM-only, ~120 rows per pull). EI's per-phase Defenses + BuffUptimesActive + deadCombatTimes (newly parsed) drive the metrics; Debilitated buff ID 67972. Backfill historical HTCM pulls via **Admin → Manage Logs → Rescan**.
- **Saltspray** is now in the HTCM canonical phase order at progression 780 (between Heart 3 Breakbar 3 and Soo-Won 1), so pulls reaching it correctly outrank pulls that died at Zhaitan.
- **Event signups auto-close at start time.** Once an event's scheduled time passes, the bot transitions its status from `Scheduled` to `Closed`, re-renders the Discord embed with all buttons greyed and a 🔒 CLOSED — title prefix, and rejects further button clicks with "signups are closed — the session has started". The attendance roster is preserved as a frozen record. Closing is driven by the existing `EventReminderProcessor` background poller (60s tick, so close lag ≤ 60s past start time). Cancelled events still take precedence over Closed if the admin cancels first.

## [1.16.0] - 2026-06-05

### Added
- **Discord bot event signups (Phase 1)** — schedule one-off events from the dashboard and let raid members sign up via Discord buttons. Each event can define a list of role slots (e.g. *Heal Quick × 1*, *Boon DPS Alac × 1*, *DPS × 6*); signups overflow to Reserve when a slot is full. The Discord embed re-renders in place on every signup change — the live roster shows each player's Discord mention + linked GW2 account name, with separate Reserve and accepted sections. Buttons: one per role slot, **Reserve**, and **Drop out**. Events with no slots defined fall back to Accept / Reserve only. Cancelling an event greys the buttons and marks the embed `CANCELLED`.
  - **Admin pages** at `/admin/events` (list of upcoming + past with edit / cancel / delete / post-to-Discord actions) and `/admin/events/new` + `/admin/events/{id}/edit` (form with role-slot editor). Wrapped in `<AdminAuth>`. Migrations 027 + 028.
  - **Reminder DMs**: opt-in via `/events reminders enabled:true` (status via `/events reminders-status`). When enabled, the bot DMs each accepted user 30 minutes before the event starts. Each event fires reminders exactly once; cancelled events skip the dispatch. Migration 029.
  - **Per-feature channel routing**: separate `/config squad-builder #channel` and `/config events #channel` so squad-composition posts and event signups can be routed to dedicated channels (each falls back to the main notifications channel when unset). Same controls live on the new **Bot Configuration** admin page (`/admin/bot-configuration`). Migration 026.
- **Bot Configuration page** under Configuration in the nav — per-guild row showing all four channel IDs (Notifications, Squad Builder, Events, plus Wall-of-Shame toggle and Notifications-enabled toggle), edits save on blur/toggle.
- **Recurring event templates (Phase 2)** at `/admin/events/templates` — define an event once (name, description, day-of-week, time-of-day, IANA timezone, role slots) and spawn the next occurrence's event with one click via the per-template **"Post [date]"** button. DST-aware (e.g. "Monday 19:00 America/Chicago" stays at 19:00 Chicago across DST shifts). Posting twice for the same occurrence refreshes the live event in place, so editing the template and re-clicking Post pushes the updates to Discord. No auto-poster — scheduling is manual for now. Migration 030.
- **Display timezone picker** on the Events list — re-renders every scheduled time in the picked IANA zone. Defaults to the browser's local TZ; dropdown of common zones with the browser zone auto-inserted at the top.
- **Entry timezone picker** on the Event form — controls how the entered date+time is interpreted on save. Editing an existing event defaults to its stored TZ and shows the time as the wall-clock you originally entered (no surprise shifts from cross-timezone editing).
- **Squad Builder ↔ event signup integration (Phase 3)**:
  - **"Seed players from an upcoming event"** picker at the top of the Squad Builder inputs. Selecting an event replaces the current selection with the event's accepted signups — linked Discord users become guildies, unlinked accepted signups increment the Pug DPS count (capped at 10 total). No automatic role pre-assignment yet; the randomizer still picks roles.
  - **Cross-slot boon caps** on events / templates. Each role slot gets optional `role` (heal / boondps / dps) and `boon` (quick / alac) tags; a per-event **"Enforce raid boon caps"** toggle then caps squad-wide totals at 2 healers, 2 boon DPS, 2 Quickness providers, 2 Alacrity providers. Signups that violate a cap go to Reserve with a specific reason ("The squad already has 2 Quickness providers"). Discord buttons disable (⛔) when a cap is met, mirroring the server check.
  - **"Use Standard Raid preset"** button on event + template forms — one click fills the standard 5-slot composition (Heal Quick / Heal Alac / Quick DPS / Alac DPS / DPS) with proper tags and flips the boon-caps toggle on.
  - **"Save as template"** button on each event in `/admin/events` — opens the template form pre-filled from the event (title, description, role slots, boon-caps, TZ, day-of-week, time-of-day derived from the event's scheduled time in its own TZ). Migration 031.

### Deployment
- Apply migrations 026 (`AddPerFeatureChannels`), 027 (`AddEvents`), 028 (`AddEventSignups`), 029 (`AddEventReminderPreferences`), 030 (`AddEventTemplates`), 031 (`AddBoonCaps`) via `psql` against existing DBs.

## [1.15.4] - 2026-05-27

### Added
- **Squad Builder — "Optimize loading blocks" toggle** on Random Bosses (default on). Keeps bosses sharing an instance back-to-back so the squad skips a loading screen between them: Gorseval → Sabetha; Cairn → MO → Samarog → Deimos; CA → Twin Largos → Qadim; one of Adina/Sabir → Qadim the Peerless (random pick when all three W7 bosses are rolled — the other floats and same-wing avoidance keeps it off both ends of the chain). Broken runs fall back to the existing same-wing avoidance.

### Fixed
- **Discord squad post — Mechanics and Mid-set Swaps no longer truncated.** Both sections were stuffed into a single embed field, which Discord caps at 1024 characters — long squads lost the tail of the boss list (e.g. "Twin Largos • Tan..." with Dhuum missing). Now each boss gets its own full-width mechanics field, prefixed with its order number in the squad. Bosses with no mechanic assignments are kept in the list with a `(no mechanic assignments)` note so the numbering stays consecutive and the commander can spot what still needs assigning. Each reset segment also gets its own swaps field.

## [1.15.3] - 2026-05-22

### Added
- **Stack distance tracking** — each player's average distance to the squad's centroid (from EI's `statsAll.stackDist`; lower = tighter stacking), captured into a new `player_encounters.stack_distance` column (migration 025). Surfaced in three places:
  - **Boon Uptime panel** — a "Dist" column per sub / per player, coloured against the encounter's typical squad distance (green at or below, amber within +10%, red beyond). The baseline is an **outlier-excluded mean** — values far from the median (kiters, e.g. Deimos hand-kite or Qadim the Peerless pylons) are dropped before averaging, so one off-stack player can't mask real drift in everyone else. Boon averages keep the plain mean.
  - **Boss detail** — a squad Distance chip on the Squad Boon Uptime card (same outlier-excluded mean).
  - **Player Profile** — an "Avg stack distance" line in the Boon Coverage card with a guild-average comparison.
  - **Boss quirk notes**: Deimos, Qadim, and Qadim the Peerless show a note that a kite/pylon role is intentionally off the stack, so a high distance / low uptime there isn't misread.
  - Backfill historical encounters via **Admin → Manage Logs → Rescan**.

## [1.15.2] - 2026-05-13

### Added
- **Tier-2 boon tracking** (Might, Fury, Regeneration, Protection, Swiftness) — alongside Quickness and Alacrity:
  - Captured per-player from EI's `buffUptimesActive` into five new `player_encounters` columns (migration 024). Might is average stacks (0-25); the rest are percentage uptime. Backfill historical encounters via **Admin → Manage Logs → Rescan**.
  - The session **"Session Stats" tab is renamed "Boon Uptime"** and rebuilt as per-encounter **heatmap cards**: each encounter card has its own column labels (no sticky-header needed), with color-tinted cells for all 7 boons per sub. A per-card **Subs / Players** toggle switches that encounter between sub-average rows and full per-player rows (grouped under their sub). A red-outlined cell marks the "one bad apple" case — sub average is fine but exactly one member is in the red. Each sub's booner line names the Quickness and Alacrity providers, their elite spec, and tags which one was the healer. The tab finishes with a whole-session **Session average**.
  - **Boss detail** gets a **Squad Boon Uptime** card — whole-squad average of all 7 boons, following the same All Time / This Patch range as the Top DPS toggle.
  - Color thresholds: % boons green > 90 / yellow > 80 / red ≤ 80; Might green ≥ 20 / yellow ≥ 15 / red below.
- **Player Availability page** (Admin → Raid Planning → Availability): admin-locked grid of active members with Monday / Tuesday raid-night availability — green (available), yellow (maybe — one day a week, either), red (not available) — plus a free-text note per player. Changes auto-save. Migration 023.
- **Boss detail page** Top DPS list now has an **All Time / This Patch** toggle, so you can see the current-patch top 5 separately from the all-time top 5. Defaults to This Patch. Overall boss stats and recent encounters stay all-time.
- **Leaderboards** boss names are now links — clicking one opens that boss's detail page.

## [1.15.1] - 2026-05-13

### Changed
- **Upload Logs**: the "Legacy Import (Pre-parsed JSON)" section is hidden — raw `.zevtc` upload is the standard path now. The code is retained behind a flag (`_showLegacyImport`) if it's ever needed again.
- **Nav menu reorganized**: the catch-all "Admin" group is split into three purpose-built groups under a non-interactive **Admin** section header — **Raid Planning** (Squad Builder, Mechanic Roles), **Log Management** (Upload Logs, Manage Logs), and **Configuration** (Manage Data, Manage Achievements, Recap Fun Stats). Top-level "Logs" renamed to **Log Search** to disambiguate it from Log Management.
- **Admin → Manage Logs → Rescan** now shows a real progress bar (X / Y encounters, percent, running updated/unchanged/error counts) instead of just an indeterminate spinner. The status endpoint reports per-encounter progress as the rescan runs.

### Fixed
- **Kodan Brothers** and **Old Lion's Court** now record combined DPS across all bosses. Both were only counting the first target — one Kodan brother, and just the red Prototype at OLC — so DPS read low. They're now flagged as multi-target encounters (like Twin Largos). The Rescan button recomputes DPS for multi-target encounters, so historical logs get corrected without re-import (run **Admin → Manage Logs → Rescan**).

## [1.15.0] - 2026-05-13

### Added
- **Past Sessions browser** (`/sessions`): new top-level page lists the last 30 raid sessions in a left-pane picker; selecting one shows that session's Logs + Session Stats tabs (same content as the Home page's Previous Session panel, just any session). Linked from the main nav as "Past Sessions".
- **Boon Coverage report**:
  - **Home → Previous Session** now has two tabs: **Logs** (existing encounter table) and **Session Stats** (new). Session Stats shows per-encounter Quickness and Alacrity uptime broken out by sub-group, plus the names of the boon generators. Cells are colored green > 90%, yellow > 80%, red ≤ 80%. A bold **Session avg** footer row at the bottom of the table summarises each sub × boon column across the whole session.
  - **Player Profile** boon coverage now excludes encounters under 30 seconds (usually aborted pulls or res-back attempts that skew averages).
  - **Player Profile** boon coverage headline now shows **guild-average comparison** next to each player number (Q-Gen, Q-Self, A-Gen, A-Self). A green ▲ / red ▼ / gray ↔ indicator + delta tells you at a glance whether you're above or below the guild's mean. Guild average uses included members only (no pugs). **Per-boss table now shows the same per-boss guild average + delta in each cell** — surfaces "I'm fine overall but specifically bad on Deimos" patterns.
  - **Player Profile** boon coverage now has a **30d / 90d / All time** range toggle (defaults to 90d). The whole card — headlines, breakdowns, guild comparison, and trend charts — respects the same range so nothing's inconsistent across sections.
  - **Player Profile** per-boss table now groups by canonical boss identity (trigger ID) so EI's occasional split-log artifacts like "Cardinal Adina 1" merge with "Cardinal Adina" instead of showing as separate rows. Session view encounter labels use the canonical name too.
  - **Player Profile** trend chart fixed: previously plotted both Quickness and Alacrity on one chart and forced null buckets to 0, producing a noisy graph with phantom drops. Now renders two separate charts (one per boon) side-by-side, each only including weeks where that boon's slice has actual data. X-axis labels thinned to ~6 visible. Each chart gets a header with avg + first-to-last trend arrow.
  - **Player Profile** gets a new **Boon Coverage** card that splits each player's history two ways: **Generation** (the sub's avg uptime on encounters where they were tagged as the booner — "how well did your booning hold up?") and **Self** (their own uptime on encounters where someone else booned — "did you stay in range?"). The breakdowns live in **As Generator** / **On Myself** sub-tabs so each side gets full width; per-boss and per-profession × role tables now show the slice-specific encounter count next to each cell (so you can tell 78% from 4 fights apart from 78% from 40), and rows with zero encounters in the active slice are hidden. Each tab includes a weekly trend chart at the top — two lines (Quickness / Alacrity) showing how that slice's uptime has moved over time, so a recent dip jumps out.
- **Boon self-uptime capture** (Quickness + Alacrity): the importer now extracts each player's "Phase active duration" uptime from EI's `buffUptimesActive` and stores it in two new columns on `player_encounters` (`quickness_self_uptime`, `alacrity_self_uptime`). Migration 022. Distinct from boon *generation* (what you gave the squad) — this is what you had on yourself. Used by the upcoming Boon Coverage report to (a) compute sub-group average uptime as the Generation metric for booners, and (b) flag positioning issues via the Self metric for non-booners. Historical encounters backfill via **Admin → Manage Logs → Rescan**.

### Changed
- **Squad Builder walkthrough**: page now surfaces a step-by-step hint banner (1: pick players, 2: pick bosses, 3: randomize) and pulses the relevant input on each step. The Random Bosses menu activator is a labeled button (not just a dice icon), and the Players / Pug DPS fields are aligned on the same row.
- **Squad Builder randomizer**: now picks a random attempt among all those tied for the best score instead of keeping the first encountered. Removes a bias where flexible players (Can across many roles) were getting locked into the same slot every build because attempts 1-19 contributed nothing once attempt 0 hit optimal.
- **Squad Builder heal flavors**: each sub's heal (Alac vs Quick) is now randomized per attempt instead of hardcoded to AlacHeal-on-Sub1 + QuickHeal-on-Sub2. The squad can now come back as 2× AlacHeal + 2× Quick boon-DPS, 2× QuickHeal + 2× Alac boon-DPS, or mixed — whichever scores best. Lock-aware: an AlacHeal/Quick-boon-DPS lock pins that sub to Alac-heal flavor; QuickHeal/Alac-boon-DPS pins to Quick-heal.
- **Squad Builder random bosses**: roll now interleaves wings instead of sorting by wing order (largest-bucket-first scheduling, random tie-break) so adjacent picks aren't the same wing when possible. The Count field's +/- arrows no longer close the popup.

## [1.14.0] - 2026-05-05

### Added
- **Trends dashboard** (Player Profile → Trends): per-player progression chart for any boss in any role (DPS / Boon DPS). Plots your kills over time with the **guild median** and **guild record** overlaid, plus your personal best, a "last 5 vs prior 5" trend arrow, and a "X to beat (N%)" note showing how close you are to the record. Boss picker is a type-search autocomplete; kill counts on each option reflect the active range. Range toggle: **This Patch** (default) / **Last 90d** / **All Time**.
- **Squad Builder random boss roll**: 🎲 button next to the boss picker rolls N random bosses with a **multi-select wing filter** (pick any combination, empty = all wings) and replace-vs-append.

### Changed
- **GW2 Elite Insights parser** bumped from v3.18.1.0 to v3.22.0.0. Notable: Mesmer/Mirage shatter clone double-counting fixed (was inflating their DPS), Gorseval subphases restored, Greer phase detection fixed on long splits, multi-target detection fixed on Kaineng Overlook + Arkk. Applies to new imports.

## [1.13.1] - 2026-05-05

### Added
- **Patch DPS records**: bot now toots when someone breaks the current patch's DPS or Boon DPS record on a boss (separate from all-time records). Teal "📯 *TOOT* New Patch Record!" embed.

### Changed
- **Session summary** now lists **every record broken** in the session — kill time, DPS, and Boon DPS — grouped into their own sections: ⏱️ Kill Time Records, 📯 TOOT 📯 DPS Records, and 🛡️ Boon DPS Records. Patch records show alongside all-time records with a *(patch)* tag. Was previously capped at 3 mixed together.

## [1.13.0] - 2026-04-30

### Added
- **Player Roles tracking** — mark which roles you can / can't / maybe / want to learn. Open your **Player Profile → Roles** to set your status across the 8 generic roles (Alac/Quick Heal, Alac/Quick DPS Power & Condi, pure DPS Power & Condi) plus boss-specific mechanic roles (pylon kite, hand kiter, tank slots, cannons, etc.).
- **Roles Matrix** (Stats → Roles Matrix) — heatmap view of who-can-do-what across the whole guild. Colored dots per cell (green Can, orange Maybe, red Can't, blue Want to Learn); click any cell to update. Open to all members so anyone can keep their own row current.
  - **Filter to role** dropdown collapses the matrix to a single column sorted by capability with a summary like "5 Can · 2 Maybe · 1 Learn · 0 Can't · 3 Unset" — answers "who can heal alac tonight?" in a glance.
- **Squad Builder** (Admin → Squad Builder) — pick your players, the night's bosses, and pug count, then randomize a 10-person comp.
  - Honors capabilities (uses Can players first, falls back to Maybe; ignores Can't and Want-to-Learn).
  - Respects per-mechanic constraints (Sabetha cannons require DPS, Deimos hand kiter is pure DPS, Adina tank is healer, etc.).
  - **Manual edit** any slot — swap a player, mark a DPS as PUG, or clear. **Lock** slots before clicking **Re-randomize unlocked** to keep the picks you like.
  - **Conflict reset** — if a mechanic can't be filled because the only capable players are stuck on incompatible base roles, click *Reset from <boss>* to re-solve from that boss onward. The earlier bosses keep their assignment; you'll see a "Roles change at <boss>" diff banner.
  - **Post to Discord** — sends the final composition as an embed to your notification channel with the squad, per-boss mechanics, mid-set swaps, and @-mentions for `/link`'d members.
- **Mechanic Role Catalog** (Admin → Mechanic Roles) — admin-editable list of boss-specific mechanic roles with slot constraints (Any / Prefer Healer / Requires DPS / Requires Pure DPS / etc.) and per-mechanic min/max counts (e.g., Qadim Lamp 2-3). Seeded with Wings 1-7; Wing 8 ready for you to populate.
- **Manual exclusion override** (Admin → Manage Data) — if a player passes the auto-include threshold but hasn't played in a year, click **Exclude** on their row. They drop out of leaderboards, the Roles Matrix, and the Squad Builder until you remove the exclusion.

### Changed
- Roles Matrix uses case-insensitive sorting for player names, and the filter bar wraps gracefully on narrower screens.

### Fixed
- Mechanic Role Catalog group headers now show the actual boss name instead of the literal word "Boss".
- Roles Matrix sticky player column no longer shows dots bleeding through during horizontal scroll on a hovered row.
- Squad Builder boss picker now shows all bosses (Cairn, Samarog, Sabir, Wing 8) even when they have no mechanic roles defined.

## [1.12.0] - 2026-04-13

### Added
- Leaderboard patch reset system: admin can add balance patch dates to reset the leaderboard
- Patch selector on leaderboards page (defaults to most recent patch, with "All Time" option)
- Admin Manage Data page section for adding/removing leaderboard patches

### Changed
- Wall of Shame: replaced "Most Deaths" with "Most First Deaths" (counts how many times a player was the first to die in an encounter)

## [1.11.3]  - 2026-03-10

### Added
- Live checking for "Thorn in My Side" and "Ring of Fire" achievements (now awarded immediately when criteria are met, not just during backfill)
- Manual guild achievement awarding on Admin > Manage Achievements page with custom date support
- Separate Discord notification section for announcing already-earned guild achievements

### Fixed
- Fixed "Thorn in My Side" and "Ring of Fire" achievements not detecting Matthias kills when using alternate trigger ID (16115)
- Fixed trigger ID normalization in expansion-themed achievement checking

## [1.11.2] - 2026-03-03

### Added
- Logs page now has Raids/Strikes toggle to filter by content type
- Strike boss list for filtering strike encounters
- 4 new guild achievements:
  - **Metal Bikini Brigade**: Complete Heavy Metal on all 8 wings
  - **Glass Cannons United**: Complete Cloth Squad on all 8 wings
  - **Cowhide Crusaders**: Complete Leather Lovers on all 8 wings
  - **Triple Threat**: Complete Heavy Metal, Cloth Squad, and Leather Lovers on the same wing

### Fixed
- First kill DPS record now only awards to top DPS player (not everyone in the squad)
- Achievement Discord notifications now display the achievement name correctly

## [1.11.1] - 2026-03-02

### Changed
- Heavy Metal, Cloth Squad, and Leather Lovers achievements are now wing-based instead of single-boss:
  - Must complete an entire wing with only that armor class
  - Must include at least one of each base profession (e.g., Heavy Metal requires at least one Guardian, Warrior, and Revenant)

### Fixed
- Top 5 DPS Discord notifications now show correct rankings when multiple players from the same encounter enter the leaderboard

## [1.11.0] - 2026-02-18

### Added
- 5 new personal achievements:
  - **The Crabs and The Bees**: Complete Guardian's Glade strike mission
  - **Cajun Seafood Boil**: Complete Guardian's Glade without being hit by Scalding Wave
  - **Witness Me**: Be the only one alive when the boss dies
  - **Ambulance**: Resurrect 5+ teammates in a single encounter
  - **The Sacrifice**: Die during Matthias sacrifice mechanic
- 9 new guild achievements:
  - **Full Clear**: Clear all 8 wings in a single session
  - **Musical Chairs achievements** (8): Complete a wing with different boon providers on each boss - no player can repeat the same boon role (heal alac, heal quick, dps alac, dps quick) across different bosses:
    - Wing 1: "Spirit Shuffle"
    - Wing 2: "Salvation Rotation"
    - Wing 3: "Stronghold Swap"
    - Wing 4: "Musical Chairs"
    - Wing 5: "Death's Dance"
    - Wing 6: "Mythwright Medley"
    - Wing 7: "Key Change"
    - Wing 8: "Balrior Ballet"
- **Spec History page** (`/players/{name}/specs`) - New dedicated page showing complete spec and role history:
  - All bosses with completed specs and roles (Heal Alac, DPS Quick, etc.)
  - Kill counts per spec/role combination
  - Accessible from Player Profile and achievement "View All Specs" links

### Changed
- "Most Rubs" MVP stat now shows total time spent resurrecting instead of count (e.g., "1m 23s" instead of "5")

### Fixed
- Search/Clear buttons on Mechanics page now wrap to new line below 1280px to prevent overflow
- HTCM HP% calculation now correctly shows progress relative to all 6 dragons (fixes incorrect values with GW2EI v3.18.1.0)
- Death counting in MVP/Shame stats now handles instant-kill mechanics correctly (first death always counts, deaths 5+ seconds before fight end count)

## [1.10.5] - 2026-02-17

### Changed
- Updated GW2 Elite Insights parser to v3.18.1.0
  - "Kela" renamed to "Guardian's Glade"
  - Additional mechanics now tracked in logs

## [1.10.4] - 2026-02-16

### Added
- 6 new guild achievements for creative squad compositions:
  - **Core Memory**: Complete an encounter with everyone on core classes (no elite specs)
  - **Core 2 Duo**: Complete an entire wing with everyone on core classes only
  - **Chaos Strat**: Complete a raid encounter (Wings 1-8) with 7+ players all in the same subgroup
  - **Chaos Dunk**: Complete an entire raid wing with 7+ players all in the same subgroup
  - **Thorn in My Side**: Complete Wings 1-4 on only Heart of Thorns specializations
  - **Ring of Fire**: Complete Wings 5-7 on only Path of Fire specializations
- Added expansion-based elite spec categorization (HoT, PoF, EoD, JW) for future achievement tracking
- 8 new personal "Shame" achievements for those memorable moments:
  - **Serial Downer**: Go downstate 5+ times in a single encounter without fully dying
  - **Backpack**: Die within the first minute of a boss and still clear
  - **Greedy**: Die to a boss under 10% HP
  - **Pacifist**: Do the least damage on a boss kill
  - **Fast Service Oil Change**: Be the first to step in oil on Deimos on a failed run
  - **Breakfast Special**: Get egged by Gorseval and die to Sabetha's flame wall in the same session
  - **Glass Cannon (Without the Cannon)**: Go down 3+ times while doing less DPS than a boon DPS
  - **Just GG Already**: Be the last one alive on a wipe for 5+ seconds
- Re-parse feature in Admin > Manage Logs to re-process logs with updated GW2EI parser

### Fixed
- Class Completionist achievement now shows progress even when incomplete (e.g., "2/4 Guardian specs on Vale Guardian")

## [1.10.3] - 2025-02-12

### Fixed
- Wing 8 CM Clear achievement fixed: Greer/Ura use NM ID with IsCM flag, Decima CM=26867

## [1.10.2] - 2025-02-12

### Added
- Mechanics page now shows which boss each mechanic comes from
- Mechanics page: Boss filter dropdown to filter mechanics by boss
- Boss names on Mechanics page link to their GW2 Wiki pages
- 9 new profession-specific guild achievements (one for each class):
  - Oops All Downstate (Elementalist), Shroud Squad (Necromancer), The Clone Wars (Mesmer)
  - Blue Man Group (Guardian), Box of Crayons (Warrior), Channel Surfers (Revenant)
  - Over-Engineered (Engineer), Nature Documentary (Ranger), Pickpocket Convention (Thief)

### Changed
- Logs page: Boss dropdown now filters by selected wing
- Logs page: Wing dropdown shows wing names (e.g., "Wing 1 - Spirit Vale")

### Fixed
- Logs page now displays properly on smaller screens
- Wing 3 boss trigger IDs corrected: KC=16235, Xera=16246 (were swapped/incorrect)

## [1.10.1] - 2025-02-12

### Fixed
- Mechanic Lookup page now displays properly on smaller screens
- Removed checkmark indicator from Personal Bests toggle on player profile

## [1.10.0] - 2025-02-12

### Added
- **Achievement System** - Track personal and guild accomplishments
  - 30 Personal Achievements across 9 categories:
    - **Wing Master** (8): Complete all bosses in a wing on every role
    - **Milestones** (4): First Kill, Veteran (50), Centurion (100), Dedicated (25 sessions)
    - **Completion** (4): Clear all bosses in Wings 1-7, Legendary Raider (all CMs), Wing 8 clears
    - **Performance** (4): The Carry (30%+ squad DPS), Immortal (10 deathless kills), Clutch Player, Speed Demon
    - **Records** (2): Record Holder, Former Champion
    - **Spec Diversity** (4): Versatile (10 specs on one boss), Jack of All Trades (20), Master of One (100 kills on one spec), Class Completionist (all 4 elite specs for a profession on one boss)
    - **Support** (3): Guardian Angel (most resurrects), CC Champion (most breakbar), The Enabler (highest boon DPS)
    - **Dedication** (2): Session Warrior (10+ kills in session), Keeping Up (beat personal best 5 times)
    - **Social** (3): Dynamic Duo (50 kills with same partner), Trio, Guild Pride (all guild members)
  - 14 Guild Achievements:
    - **Flawless Wings** (8): Clear entire wing with 0 deaths
    - **Composition** (6): One Trick Guild, Heavy Metal, Cloth Squad, Leather Lovers, No Duplicates, Rainbow Squad
    - **Performance** (4): Bench Warmers, Untouchable, The Comeback, Record Breakers
  - Card-based UI with icons, progress circles, and visual feedback
  - Progress tracking for incomplete achievements
  - Expandable details for Wing Master and Completion achievements
  - Achievement rarity display (X/Y players earned)
  - Links to encounter logs from achievements
- Admin panel for running achievement backfill

## [1.9.1] - 2025-02-10

### Fixed
- HTCM Prog best phase now uses canonical phase ordering (Zhaitan is correctly ranked higher than Void Giant phases)

## [1.9.0] - 2025-02-10

### Added
- Patch notes system with automatic Discord notifications on new versions
- `/patchnotes` command to view current or specific version notes
- `/versions` command to view version history

### Fixed
- Survivor award now correctly excludes /gg deaths (matches Wall of Shame logic)
- Logs view now shows most recent first by default
- HTCM Prog best phase now correctly correlates phase name with phase index
- Session summary header layout improvements for smaller screens

## [1.8.0] - 2025-02-04

### Added
- Session Summary MVP Stats
  - Top DPS (non-support players)
  - Best Boon DPS (support players)
  - Best CC (breakbar damage)
  - Most Resurrects
  - Survivor (fewest deaths)
- Wall of Shame Stats
  - Most Deaths, Most Downs, Least CC, Most Damage Taken
- Wipes now included in MVP stats calculations

## [1.7.2] - 2025-02-03

### Fixed
- Death tracking now excludes /gg (forfeit) deaths for more accurate stats

## [1.7.1] - 2025-02-01

### Fixed
- Rescan service no longer times out
- Background scan context issues
- JSON rescan file path (report.json not log.json)
- Uses built-in arcdps check for healing power

## [1.7.0] - 2025-02-01

### Added
- Healing Power stat tracking
- Healing DPS leaderboard
- ReScan JSON service for re-importing encounter data without re-parsing logs
- Top 5 "Tooter" notifications when records are broken
- Record notifications now show all players who broke the record

### Fixed
- Aetherblade Hideout and Harvest Temple DPS calculations
- Leaderboard now indicates if top DPS was on a boon build

## [1.6.1] - 2025-01-31

### Added
- New bot commands: `/leaderboard`, `/myrecords`, `/myboonrecords`, `/help`

## [1.6.0] - 2025-01-30

### Added
- Discord Bot integration
  - Session end summary notifications
  - New record notifications
  - HTCM progression milestone notifications
  - `/config notifications` - Set notification channel
  - `/config shame` - Toggle Wall of Shame
  - `/config status` - View bot configuration
  - `/link` - Link Discord to GW2 account

### Fixed
- Docker configuration for Discord bot

## [1.5.2] - 2025-01-29

### Fixed
- HTCM Prog UI responsiveness
- DateTime offset display issues
- Home screen date display

## [1.5.1] - 2025-01-28

### Fixed
- Mechanic ICD (internal cooldown) moved to in-memory for performance
- Mordremoth shockwave mechanic tracking
- HTCM HTML log viewer integration

## [1.5.0] - 2025-01-28

### Added
- HTCM (Harvest Temple CM) Progression Tracking
  - Session-by-session progress view
  - Best phase and HP tracking
  - Pull-by-pull breakdown
  - Player mechanics tracking per session
- Mechanics lookup and tracking system
- Damage taken stat in yearly recap
- Download raw .zevtc files from encounter pages

## [1.4.2] - 2025-01-26

### Added
- Delete logs from admin page
- Log links in leaderboard entries

## [1.4.1] - 2025-01-25

### Fixed
- Twin Largos encounter handling (multiple attempts)
- Yearly recap only shows for completed years
- Boss page now only shows guild members in DPS rankings

## [1.4.0] - 2025-01-25

### Added
- Log Search/Filter page with filters for boss, wing, CM, success, date range
- HTML Report Viewer (view reports like dps.report without leaving the app)
- Leaderboards UI with better groupings
- Cloudflare tunnel support for deployment

### Fixed
- Processing race condition

## [1.3.1] - 2025-01-25

### Fixed
- Dockerfile path issues
- PostgreSQL local storage configuration

## [1.3.0] - 2025-01-24

### Added
- Automatic .zevtc log parsing with GW2 Elite Insights
- Drop logs into queue folder for automatic processing
- Docker Compose for local builds

## [1.2.0] - 2025-01-22

### Added
- Personal Player Recap (Spotify Wrapped style yearly summary per player)

## [1.1.1] - 2025-01-22

### Added
- Admin panel with basic authentication
- Most recent session stats on home page
- Boss information pages

### Fixed
- Timestamp handling improvements
- Upload processing reliability

## [1.1.0] - 2025-01-22

### Added
- Yearly Guild Recap feature with fun statistics

## [1.0.0] - 2025-01-21

### Added
- Initial release
- Log import from Elite Insights JSON
- DPS Leaderboards per boss
- Player statistics and profiles
- Guild member filtering (exclude pugs from stats)
- Included players management
- MudBlazor-based responsive UI
- PostgreSQL database storage
- Docker deployment support
