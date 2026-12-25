<p align="center">
  <img src="docs/readme/city.svg" width="100%" alt="A small glowing machine city seen from above at night. Request dots flow from traffic through three api machines and a database to a disk tank. A clock runs from 00:00 to 06:00 as the sky turns to dawn, and partway through the night the database district flickers and goes dark under a warning sign, with requests waiting at its door, before its lights come back on.">
</p>

# KTLO: keep the lights on

A browser game where you are on call for a company whose servers are falling apart overnight. The system is a small glowing machine city; you keep it alive by typing real ops commands into a terminal.

- **Academy:** short lessons that each teach one real incident-response concept.
- **Night Shift:** survive 00:00 → 06:00 with uptime left, solo or in 2–4 player co-op.

**Status:** early build. The engine can be played as lines of text in a terminal; there is no browser game yet.

With the .NET 10 SDK installed:

```
dotnet run --project src/Ktlo.Sim -- play [--seed N] [--speed X] [--out FILE]
dotnet run --project src/Ktlo.Sim -- replay FILE
```

`play` runs one shift and saves it to `shift-<seed>.jsonl` unless `--out` names another file; an existing file is replaced. Type `help` for the commands, and press Ctrl-C to stop early. `replay` plays a saved shift again and checks that everything in it happens again.

- [Design](docs/design.md)
- [Plans](docs/plans/)

The banner is an illustration, not a screenshot. To redraw it, edit and run `python3 docs/readme/city.py`.
