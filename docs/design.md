# KTLO: design

*Status: design approved on 15 Dec 2026. No code yet.*

## 1. The pitch

**KTLO** ("keep the lights on", ops slang for the work of keeping a system running) is a browser game where you are on call for a company whose servers are falling apart overnight. The system is a small glowing machine city: requests flow through it as dots, queues pile up, connection pools fill, and failures spread from one district to the next. You fix things by typing real ops commands into a terminal docked under the city.

It has two modes on one engine:

- **Academy** (solo): short lessons that each teach one real concept, ending in an exam night.
- **Night Shift** (solo or 2–4 co-op): survive 00:00 → 06:00 with uptime left. In co-op each player sees only their own district, so the team has to talk.

## 2. Why this project

A personal showcase project. It should show:

- A simulated system whose cascading failures emerge from a model, not from scripted rules.
- A deterministic engine with event-sourced replays.
- One engine that runs in tests, in the browser (WebAssembly) and on a server.
- Server-authoritative co-op with per-player views of shared state.
- Simulation testing: bots play thousands of shifts in CI.
- Solid tests.

**What success looks like:** a stranger opens a link and is playing lesson 1 within a minute; the README has a GIF of the city going red district by district; an engineer gets the joke immediately; someone who finishes Academy recognises these failure patterns and knows where to look first.

## 3. Goals, non-goals, anti-goals

**Goals**
- One click to try, no install, no account.
- Failures that emerge from the model and can be explained cause by cause.
- Lessons that are accurate enough that a working engineer would not wince.
- The same seed and the same commands always give the same night.

**Non-goals**
- A real shell, a real SQL engine or a real Linux machine. Commands are a fixed set of recognised patterns.
- Mobile play (typing is the game). Desktop browsers only at first.
- Accounts and logins before the leaderboard milestone.
- Teaching any one company's tooling (no Kubernetes, no cloud consoles).

**Anti-goals** (it fails if these happen, even if it works)
- It plays as a lookup table: see alert, type the matching fix.
- It claims more than it teaches. The claim is "you'll recognise these patterns and know where to look first", never "you can now run production".
- A lesson states something wrong about real systems.
- The scope grows so that nothing public ships. Every milestone must end in something that can be shown.

## 4. Game design

### Shift structure
- The clock runs 00:00 → 06:00. At 2 real seconds per game minute that is 12 minutes; the exact length is tuned by playing.
- Engine tick: 10 per second, independent of drawing.
- **Error budget:** the shift starts with an uptime budget (for example a 99.5% target). Requests that fail or are too slow burn it. Budget at 0 loses; reaching 06:00 with budget left wins.
- **Score:** uptime kept (shown as "nines") first, then the number of incidents, mean time to mitigate, and hints used. The formula can change until the leaderboard milestone; after that it is frozen per engine version.

### The simulated system
The engine models flow in aggregate. It counts requests per tick; it does not simulate each request.

- `traffic` produces requests per tick from a seeded curve.
- `api` instances each handle a limited number per tick; memory pressure lowers that limit.
- Each request holds a `db` connection for a time that depends on query speed. The pool has a fixed size. When it is full, requests wait, then time out.
- `workers` pull jobs from a queue at a fixed rate. The queue grows when they fall behind.
- `disk` fills from log volume, which rises with traffic and with errors. At 100% the db turns read-only.
- Outbound calls need `dns`. TLS needs a valid `cert`.

Cascades come from this model. Example: scale `api` past the db connection limit and the pool runs out with no special rule written for it.

All maths is integer or fixed-point (see section 8).

### Faults
A fault is data: what it changes in the model, how it starts, and what ends it. The engine loop does not know fault types.

| Fault | What it changes | First slice? |
|---|---|---|
| Traffic spike | Multiplies requests per tick | Yes |
| Disk filling | Multiplies log growth | Yes |
| Slow database | A long query holds locks and connections | Yes |
| Memory leak | An api version loses capacity over time | Later |
| Bad deploy | A new version with a high error rate, sometimes with a migration | Later |
| DNS outage | The resolver fails; outbound calls fail and the queue backs up | Later |
| Certificate expiry | A countdown, then TLS errors | Later |

### Symptoms, not causes
Alerts state what is observably wrong ("api latency 2.4 s"). Several faults can produce the same symptom. Finding the cause is the game.

### Incidents and "resolved"
- An **incident** is a stretch of time when the budget is burning. It opens when burning starts and closes when burning has stopped for a set number of game minutes. This also covers outages the player causes, where no fault was injected.
- **Mitigated** means the burning stopped. That closes the incident and stops its clock, in line with lesson 1 (stop the bleeding first).
- **Root cause removed** is tracked separately. Each fault definition states what ends it. A fault that is only mitigated can open a new incident later. The debrief shows both.

### Commands
- **Real syntax and real output format** where a short, standard command exists: Linux (`df -h`, `du -sh /var/log/*`, `top`, `tail`), PostgreSQL (`select * from pg_stat_activity;`, `select pg_terminate_backend(<pid>);`, `create index …`), DNS (`dig <host>`).
- **Simple verbs** where every company differs: `deploys`, `rollback`, `restart <svc>`, `scale <svc> <n>`, `migrate down`, `dns use backup`, `renew cert`.
- **Game commands:** `help`, `status`, `ack <alert>`, `runbook <topic>`, `page <name>` (ask for a hint).
- The parser accepts a fixed list of patterns and is forgiving about case and spacing. There are no pipes and no file system. An unknown command gets a helpful hint.
- Commands take game time to run (a restart is about 30 game-seconds).
- The debrief names the real-world equivalent of every simple verb used.

### Hints
`page` a senior engineer. Hint 1 says where to look, hint 2 what it means, hint 3 the fix. Each costs score. In lessons, hints are written per lesson. Elsewhere, a hint points at the earliest cause in the chain behind the current burn, whether that is a fault or the player's own command ("look at what changed at 02:14"). Later, in solo Night Shift, the same character can become a bot teammate who is sometimes wrong.

### Debrief and postmortem
Every engine event records the event that caused it. After a shift or lesson the game shows:

- The timeline: faults, symptoms, commands, budget burned.
- The cause chain in plain words ("you restarted the api at 02:14; that caused the connection storm at 02:15").
- An **"in real life"** note: the real concept, the real command, where the simulation simplifies, and a link to a public postmortem where this happened. All text is original.

Each debrief has a shareable link with a replay scrubber (section 7).

### Roles and fog (co-op)
- Districts: **App** (api, workers, deploys), **Data** (db, disk), **Network** (dns, cert, traffic).
- A role decides what you see, not what you can do. Your own district is clear; the others are fogged. The server sends each player only their own view.
- **Commands follow the same rule.** A command that changes something (`restart`, `scale`, `rollback`, `select pg_terminate_backend(<pid>);`) works from any seat. A command that only reads (`df -h`, `top`, `select * from pg_stat_activity;`) returns output only for your own district. For another district it answers that you have no access and names the role that does. A teammate can act on your word but cannot look for themselves.
- Every command result is tagged with a district and a seat, and passes through the same view projection as the city. This is in the engine from M0; solo play uses one seat that sees everything.
- A **Runbook** role holds the runbook, which is sometimes out of date, and sees only the overview.
- Players talk over their own voice call. There is no in-game player chat in M3, which avoids moderating chat on a public server.
- How roles split for 2, 3 and 4 players gets its own short design pass before the co-op milestone.

### Voice
A named fictional company with a few recurring characters, such as a CEO who asks "any ETA?" in a chat pane mid-outage. Names and text are original; they are not chosen yet.

## 5. Academy

A separate mode with its own menu entry. Progress is saved in the browser; no account is needed. The learner is a backend developer who has never been on call.

Each lesson has four steps: a 30-second briefing, a guided incident, the same fault again unguided with a twist, then the debrief.

| # | Lesson | What you learn | Milestone |
|---|---|---|---|
| 1 | Your first page | Uptime targets and error budgets; stop the bleeding before finding the root cause | M1 |
| 2 | Disk full | Finding what is growing; why a full disk turns a database read-only | M1 |
| 3 | Slow is the new down | Latency, saturation and queues; a fixed order for where to look | M1 |
| 4 | The pool | Connection pools, slow queries, locks and indexes | M2 |
| 5 | Friday deploy | Rolling back versus fixing forward; migrations that can be undone safely | M2 |
| 6 | Thundering herd | Restart and retry storms, backlog floods, scaling limits | M2 |
| 7 | It's always DNS | DNS caching and failover; certificate expiry | M2 |
| 8 | Incident commander | Roles, status updates, a blameless postmortem (co-op) | M3 |
| Exam | A full night shift | No hints; everything at once | M2 |

Every simplification in a lesson carries a visible "real life is messier" note.

**Persian.** Academy lesson text (briefings, guidance, hints, debriefs) is available in English and Persian. Night Shift mode is English only. The terminal, commands, command output and city labels stay English and left-to-right in both modes, because they are the real thing being taught. Lesson text is shown in ordinary web page panels beside the city, not drawn inside it, so right-to-left layout works from M1. The Persian text itself is written in M2, once the English lessons have settled.

## 6. The graphical client

**Direction: "the living system".**

- **Layout:** the city fills the top of the screen. The terminal is docked along the bottom. A side strip holds the pager, chat and lesson panels. A top bar shows the clock as a sky moving from night to dawn, and the uptime budget as a draining meter.
- **The city:** each component is a machine. Requests are dots moving along pipes. A waiting request is a dot that has stopped. The db pool is a row of slots that fill. The disk is a tank. A struggling machine changes colour and shape, and shows a marker.
- **Cause and effect:** when one event causes another, a line of light runs between the two machines.
- **Fog:** in co-op, districts you cannot see are dim outlines with the owner's name.
- **Click to inspect:** clicking a machine puts the matching inspect command into the terminal; the player still presses Enter.
- **Art:** everything is drawn in code (shapes, particles, light). No art packs.
- **Palette:** dark teal background with mint and teal accents, amber for warning, red for failing. Colour is never the only signal; every state also has a shape or a label.
- **Access:** the whole game is playable by keyboard. A reduced-motion setting stills the particles.
- **Screen:** desktop browsers, 1280×720 and up.
- **Assets:** everything is served from the game's own site, with no third-party CDNs.
- **Language:** all lesson and interface text lives in separate files. Lesson panels support right-to-left text from M1 (section 5).

The city grows with the lessons: lesson 1 needs only the api machines and the uptime meter, and each later lesson adds one district.

## 7. Architecture

Through M2 there is no server. The engine is compiled to WebAssembly and runs in the player's browser, so the whole game is static files on GitHub Pages.

```
 browser (static files from GitHub Pages)
 ┌──────────────────────────────────────────────────────────────┐
 │ TypeScript client            commands   ┌───────────────────┐ │
 │ city (PixiJS)              ───────────▶ │ Ktlo.Engine │ │
 │ terminal (xterm.js)        ◀─────────── │ (WebAssembly)     │ │
 │ lesson panels (HTML)          views     └───────────────────┘ │
 └──────────────────────────────────────────────────────────────┘

 dev / CI ──▶ Ktlo.Sim (headless): line-mode play · bots · replays

 M3 co-op ──▶ Ktlo.Server on a real host: the same engine, rooms, per-player views
```

- **`Ktlo.Engine`** (class library, no I/O): world state, tick loop, flow model, fault definitions, command parser (text → intent), validation, effects, events with causes, per-seat views.
- **`Ktlo.Engine.Tests`** (xUnit).
- **`Ktlo.Sim`** (console): headless runner. Plays a shift in line mode for development, replays a log, and runs bots over many seeds and reports win rates.
- **`Ktlo.Wasm`** (.NET browser WebAssembly, no Blazor): a thin wrapper that exposes the engine to JavaScript: start a shift from a seed, send a command, advance ticks, read the view for a seat.
- **`web/`** (TypeScript, PixiJS, xterm.js): draws the view and sends typed commands. It holds no game rules. It drives the clock by asking the engine to advance ticks; the engine itself never reads the time.
- **`Ktlo.Server`** (ASP.NET Core, SignalR) arrives in M3 for co-op. GitHub Pages cannot host it; it needs a real host.
- **Authority.** In solo play the engine runs on the player's machine, so nothing is protected, and nothing needs to be until the leaderboard. Leaderboard scores (M4) are verified by re-running the replay on a server. In co-op the server runs the engine, owns all state, validates every command and sends each player only their view.
- **Replay format:** JSONL. Line 1 is `{seed, engineVersion, tuningHash, players, faults}`, where `tuningHash` is a hash of the tuning numbers and `faults` lists the scheduled faults. Each later line is a command stamped with its **tick number and seat**, or an engine event. A state hash is written every N ticks. A replay re-runs the engine and checks events and hashes. A replay re-runs only on the same engine version and tuning hash.
- **Shared links.** A shared debrief link carries the replay itself (seed and commands, compressed) in the address, plus the engine version. The browser re-runs it. Each released engine build stays on the site under its own versioned path, so old links keep working after updates. Nothing is stored on a server.
- **Storage:** Academy progress lives in the browser. PostgreSQL arrives only with the leaderboard.
- **Runtime:** .NET 10.

## 8. Determinism rules

- No `DateTime.Now`, no wall-clock timing and no unseeded randomness in the engine.
- The engine uses its own small seeded random generator, not `System.Random`, so results do not change between .NET versions.
- Integer or fixed-point maths only. No floating-point maths functions.
- Never depend on the iteration order of `Dictionary` or `HashSet`.
- Commands in the same tick apply in seat order.

## 9. Testing

- **Determinism:** the same seed and commands give the same state hash, twice.
- **Replay:** a recorded shift replays with matching events and hashes.
- **Faults:** each fault has a test for its fix path.
- **Emergent cascades:** at least two, for example scaling api past the db limit, and disk full turning the db read-only.
- **Random input:** random command sequences never crash the engine, and invariants hold (connections in use never exceed pool size; no negative counts).
- **Bots:** an idle bot loses and a scripted "ideal" bot wins across many seeds. The report feeds difficulty tuning.
- **Parser:** every accepted command pattern and the hint for unknown input.
- **Views:** a seat's view contains nothing from a district it cannot see.
- **CI:** GitHub Actions runs all of this on every push, and publishes the site from M2.

## 10. Safety of a public server (from M3)

- There is never a real shell behind the terminal.
- Limits on input length, command rate per connection, rooms, and idle time.
- The server checks the origin of browser connections.

## 11. Approaches considered

**How the system fails**
1. Scripted incidents with hand-written cascade rules. Easy to tune, but plays as a lookup table and cannot teach "what if I do the wrong thing".
2. **A flow model with injected faults (chosen).** Cascades emerge and can be explained. Harder to tune, which is why the bot harness is built with it.

**Where it runs**
1. A game server for everything. One code path, but it needs paid hosting before anyone can play.
2. **The engine in the browser for solo play, a server only for co-op (chosen).** Free static hosting on GitHub Pages and nothing to keep running. It costs a WebAssembly download of a few megabytes and a second way of hosting the engine.

**What the player looks at**
1. A terminal only, over SSH. The original idea; few visitors would try it.
2. A terminal plus a live map and postmortem pages.
3. **A full graphical client (chosen).** The most work; the best first impression and the best teaching tool.

**Art direction for the client**
1. **The living system (chosen).** Shows queues, pools and storms directly; fog expresses roles; drawn in code.
2. The desk at night. Strongest mood, but the system stays as numbers on monitors.
3. Mission control. Easiest to build; closest to a dashboard.

**How real the commands are**
1. Game commands only. Easiest; teaches concepts but no tooling.
2. **Real where a standard command exists (chosen).**
3. A full fake shell. No end to what players expect to work.

**Client technology**
1. **TypeScript with PixiJS and xterm.js (chosen).** Loads at once, strong drawing performance, thin client.
2. An all-C# client (Godot or Blazor). One language, but expected to load slower in a browser.

## 12. Milestones

Each milestone gets its own implementation plan when it starts.

**M0: engine, headless**
- Flow model with api, db and disk. Three faults: traffic spike, disk filling, slow database.
- Command parser, events with causes, per-seat views, replay with state hashes.
- `Ktlo.Sim`: line-mode play, replay, bot runs.
- **Done when:** `dotnet test` passes; a shift can be won and lost in line mode; a replay reproduces the shift exactly; the idle bot loses and the ideal bot wins across many seeds.

**M1: the city and lessons 1–3, local**
- `Ktlo.Wasm` and the web client in the living-system direction, for one player. No server.
- Lessons 1–3 with briefing, guidance, hints and debrief. Lesson panels support right-to-left text.
- **Done when:** someone who has never seen it finishes lesson 1 in a local browser with no help; it works by keyboard only and with reduced motion.

**M2: public, full solo**
- The other four faults, the remaining districts, lessons 4–7 and the exam night.
- Published on GitHub Pages, shareable debrief links with replay, Persian lesson text, README with the GIF, CI.
- **Done when:** a stranger can start lesson 1 from a link in under a minute; the exam night can be won and lost; difficulty is tuned from bot data and from playing.

**M3: co-op**
- `Ktlo.Server` on a real host: rooms with join codes, 2–4 seats, roles with fog, the runbook role, lesson 8, reconnect to your seat.
- **Done when:** three people on three machines finish a shift together, and a dropped player can reconnect.

**M4: polish**
- A daily shift with a leaderboard whose scores are verified by re-running the replay (PostgreSQL).
- Chat interruptions as a mechanic, bot teammates, a status page for the game server, an SSH text client.

## 13. Left to the builder

- Every number: capacities, rates, budget size, fault timings, shift length. Tune from bot data, then by hand.
- The exact list of accepted command patterns per lesson, within the rule in section 4.
- The shape of the calls between the web client and the engine.
- The fixed-point representation and the random generator's algorithm.
- Project layout inside each project, and the client's build tooling.
- Lesson wording, within the accuracy rule.
