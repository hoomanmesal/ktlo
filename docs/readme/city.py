"""Draw the README banner: the KTLO machine city through one night shift.

Run `python3 docs/readme/city.py` to rewrite docs/readme/city.svg.

Everything is CSS animation inside the SVG (no script, fonts or links), so
GitHub plays it in an <img>. One loop is 30 s: the clock runs 00:00 -> 06:00
while the sky lightens, request dots flow traffic -> api -> db -> disk, and
around 03:00 the db district flickers, goes dim (requests queue at its door)
and comes back on. The sky, uptime and clock return to night over the last 1.5 s.
With reduced motion every animation is paused, which leaves a still frame.
"""

from pathlib import Path

W, H = 1200, 360
SKY = 64          # height of the sky bar
LOOP = 30         # seconds per loop
TRIP = 6          # seconds for one request to cross the city (divides LOOP)

C = {
    "night": "#04191d",
    "ground": "#06262b",
    "plot": "#0a343a",
    "edge": "#14545a",
    "pipe": "#0f4a50",
    "teal": "#2bb5a3",
    "mint": "#8ff5cf",
    "amber": "#f3b440",
    "red": "#ef5b5b",
    "ink": "#cfeee6",
}
MONO = "ui-monospace,SFMono-Regular,Menlo,Consolas,'Liberation Mono',monospace"

LANES = [150, 212, 274]     # y of the three api machines
MID = 212                   # y of the main line


def lane_path(y):
    return (f"M150 {MID} L236 {MID} L236 {y} L330 {y} L450 {y} "
            f"L544 {y} L544 {MID} L958 {MID}")


def pct(seconds):
    return f"{seconds / LOOP * 100:.2f}%"


out = []
add = out.append

# ---------------------------------------------------------------- styles
css = [
    f"text{{font-family:{MONO};}}",
    ".lbl{font-size:18px;fill:#9fd8cc;letter-spacing:.04em}",
    # request dots ride their lane's path
    *[f".l{i}{{offset-path:path('{lane_path(y)}');offset-rotate:0deg}}"
      for i, y in enumerate(LANES)],
    f".dot{{animation:trip {TRIP}s linear infinite}}",
    "@keyframes trip{0%{offset-distance:0%;opacity:0}4%{opacity:1}"
    "96%{opacity:1}100%{offset-distance:100%;opacity:0}}",
    # sky: dawn wash, stars out, sun up
    f".dawn{{animation:dawn {LOOP}s linear infinite}}",
    "@keyframes dawn{0%,8%{opacity:0}80%,95%{opacity:1}100%{opacity:0}}",
    f".stars{{animation:stars {LOOP}s linear infinite}}",
    "@keyframes stars{0%,10%{opacity:1}75%,95%{opacity:0}100%{opacity:1}}",
    f".sun{{animation:sun {LOOP}s ease-in-out infinite}}",
    "@keyframes sun{0%,55%{transform:translateY(40px);opacity:0}"
    "85%,95%{transform:translateY(0);opacity:1}100%{transform:translateY(40px);opacity:0}}",
    f".tint{{animation:tint {LOOP}s linear infinite}}",
    "@keyframes tint{0%,8%{opacity:0}85%,95%{opacity:.1}100%{opacity:0}}",
    # the db district loses power once a night
    f".db{{animation:flicker {LOOP}s linear infinite}}",
    "@keyframes flicker{0%,40%{opacity:1}40.4%{opacity:.35}40.8%{opacity:1}"
    "41.6%{opacity:.25}42%{opacity:.85}42.6%,55%{opacity:.22}"
    "55.4%{opacity:.7}55.8%{opacity:.3}56.6%,100%{opacity:1}}",
    f".warn{{animation:warn {LOOP}s linear infinite}}",
    "@keyframes warn{0%,42.5%{opacity:0}42.6%,56.5%{opacity:1}56.6%,100%{opacity:0}}",
    # while the db is dark, requests stop at its door instead of flowing on
    f".stall{{animation:warn {LOOP}s linear infinite}}",
    f".back{{animation:back {LOOP}s ease-out infinite}}",
    "@keyframes back{0%,56.5%{opacity:0}56.7%{opacity:.9}64%,100%{opacity:0}}",
    f".uptime{{transform-box:fill-box;transform-origin:left;animation:uptime {LOOP}s linear infinite}}",
    "@keyframes uptime{0%,42%{transform:scaleX(1)}56%,95%{transform:scaleX(.82)}100%{transform:scaleX(1)}}",
    # db pool slots fill in turn, the disk tank breathes
    ".slot{animation:slot 3s steps(1) infinite}",
    "@keyframes slot{0%{fill:#8ff5cf}60%,100%{fill:#0f4a50}}",
    f".tank{{transform-box:fill-box;transform-origin:center;animation:tank {TRIP}s ease-in-out infinite}}",
    "@keyframes tank{0%,100%{transform:scale(.78)}50%{transform:scale(.9)}}",
    ".blink{animation:blink 7s steps(1) infinite}",
    "@keyframes blink{0%{opacity:1}12%{opacity:.25}16%,100%{opacity:1}}",
]

# clock: one label per hour, each shown in its slot of the loop
HOUR = 4  # seconds per in-game hour
for h in range(7):
    if h == 0:
        frames = f"0%,{pct(HOUR - .01)}{{opacity:1}}{pct(HOUR)},{pct(29.25)}{{opacity:0}}100%{{opacity:1}}"
    elif h < 6:
        frames = (f"0%,{pct(h * HOUR - .01)}{{opacity:0}}{pct(h * HOUR)},{pct((h + 1) * HOUR - .01)}{{opacity:1}}"
                  f"{pct((h + 1) * HOUR)},100%{{opacity:0}}")
    else:
        frames = f"0%,{pct(24 - .01)}{{opacity:0}}{pct(24)},{pct(28.5)}{{opacity:1}}{pct(29.25)},100%{{opacity:0}}"
    css.append(f".h{h}{{opacity:{1 if h == 0 else 0};animation:h{h} {LOOP}s linear infinite}}")
    css.append(f"@keyframes h{h}{{{frames}}}")

css.append("@media (prefers-reduced-motion:reduce){*{animation-play-state:paused!important}}")

add(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" '
    'role="img" aria-labelledby="t d">')
add('<title id="t">KTLO: keep the lights on</title>')
add('<desc id="d">A small machine city seen from above at night. Glowing request dots flow from '
    'traffic through three api machines and a database to a disk tank. A clock runs from 00:00 '
    'to 06:00 while the sky turns to dawn. Partway through the night the database district '
    'flickers and goes dark under a warning sign while requests wait at its door, then its lights '
    'come back on.</desc>')
add("<style>" + "".join(css) + "</style>")

# ---------------------------------------------------------------- defs
add("<defs>")
add('<clipPath id="frame"><rect width="1200" height="360" rx="18"/></clipPath>')
add(f'<clipPath id="skyclip"><rect width="{W}" height="{SKY}"/></clipPath>')
add(f'<linearGradient id="nightsky" x1="0" y1="0" x2="0" y2="1">'
    f'<stop offset="0" stop-color="#020f12"/><stop offset="1" stop-color="#0a2f37"/></linearGradient>')
add('<linearGradient id="dawnsky" x1="0" y1="0" x2="0" y2="1">'
    '<stop offset="0" stop-color="#1f5a6e"/><stop offset=".65" stop-color="#5f8f8c"/>'
    '<stop offset="1" stop-color="#f2b27a"/></linearGradient>')
add('<radialGradient id="glow"><stop offset="0" stop-color="#ffd9a0"/>'
    '<stop offset=".35" stop-color="#ffb86b" stop-opacity=".7"/>'
    '<stop offset="1" stop-color="#ffb86b" stop-opacity="0"/></radialGradient>')
add('<radialGradient id="halo"><stop offset="0" stop-color="#8ff5cf" stop-opacity=".55"/>'
    '<stop offset="1" stop-color="#8ff5cf" stop-opacity="0"/></radialGradient>')
add('<pattern id="streets" width="40" height="40" patternUnits="userSpaceOnUse">'
    f'<path d="M40 0H0V40" fill="none" stroke="{C["edge"]}" stroke-opacity=".28" stroke-width="1"/></pattern>')
add("</defs>")

add('<g clip-path="url(#frame)">')

# ---------------------------------------------------------------- ground
add(f'<rect width="{W}" height="{H}" fill="{C["ground"]}"/>')
add(f'<rect y="{SKY}" width="{W}" height="{H - SKY}" fill="url(#streets)"/>')

# ---------------------------------------------------------------- sky bar
add(f'<rect width="{W}" height="{SKY}" fill="url(#nightsky)"/>')
add(f'<rect class="dawn" width="{W}" height="{SKY}" fill="url(#dawnsky)"/>')
stars = [(38, 14), (96, 40), (151, 22), (214, 48), (262, 12), (330, 34), (402, 18), (455, 46),
         (521, 26), (588, 10), (640, 40), (702, 20), (761, 50), (818, 30), (870, 14), (1150, 44),
         (1176, 16), (60, 52), (372, 52), (680, 6)]
add('<g class="stars" fill="#d8fff3">' + "".join(
    f'<circle cx="{x}" cy="{y}" r="{1.4 if i % 3 else 1}" opacity="{.5 + (i % 4) * .12:.2f}"/>'
    for i, (x, y) in enumerate(stars)) + "</g>")
add(f'<g clip-path="url(#skyclip)"><g class="sun"><circle cx="760" cy="{SKY + 6}" r="70" fill="url(#glow)"/>'
    f'<circle cx="760" cy="{SKY + 6}" r="16" fill="#ffd9a0"/></g></g>')
add(f'<line x1="0" y1="{SKY}" x2="{W}" y2="{SKY}" stroke="{C["teal"]}" stroke-opacity=".5"/>')

# uptime meter, left of the sky bar
add('<text class="lbl" x="28" y="39">uptime</text>')
add(f'<rect x="112" y="26" width="160" height="12" rx="3" fill="#02292b" stroke="{C["edge"]}"/>')
add(f'<rect class="uptime" x="114" y="28" width="156" height="8" rx="2" fill="{C["mint"]}"/>')

# clock, right of the sky bar
add(f'<g font-size="30" font-weight="600" fill="{C["mint"]}" text-anchor="end">')
for h in range(7):
    add(f'<text class="h{h}" x="1172" y="44">0{h}:00</text>')
add("</g>")

# ---------------------------------------------------------------- pipes
pipe = f'fill="none" stroke="{C["pipe"]}" stroke-width="6" stroke-linecap="round" stroke-linejoin="round"'
for y in LANES:
    add(f'<path d="{lane_path(y)}" {pipe}/>')

# ---------------------------------------------------------------- request dots
lane_off = [0, TRIP / 3 * 2, TRIP / 3]
per_lane = 4
for i in range(len(LANES)):
    for k in range(per_lane):
        delay = -(k * TRIP / per_lane + lane_off[i] / per_lane)
        add(f'<g class="dot l{i}" style="animation-delay:{delay:.2f}s">'
            f'<circle r="11" fill="url(#halo)"/><circle r="3.6" fill="{C["mint"]}"/></g>')

# ---------------------------------------------------------------- traffic gate
add(f'<rect x="40" y="152" width="110" height="120" rx="12" fill="{C["plot"]}" stroke="{C["edge"]}"/>')
for j, y in enumerate((178, 212, 246)):
    add(f'<path d="M66 {y - 8} l10 8 -10 8 M84 {y - 8} l10 8 -10 8 M102 {y - 8} l10 8 -10 8" '
        f'fill="none" stroke="{C["teal"]}" stroke-width="3" stroke-linecap="round" '
        f'class="blink" style="animation-delay:-{j * 2.3:.1f}s"/>')
add('<text class="lbl" x="95" y="296" text-anchor="middle">traffic</text>')


def machine(x, y, w, h, lights, key):
    s = [f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="8" fill="#0d454b" stroke="{C["teal"]}" stroke-width="1.5"/>']
    gap = (w - 16) / lights
    for n in range(lights):
        cls = ' class="blink"' if (n + key) % 4 == 0 else ""
        s.append(f'<rect{cls} x="{x + 8 + n * gap + 2:.1f}" y="{y + h / 2 - 4}" width="{gap - 4:.1f}" '
                 f'height="8" rx="2" fill="{C["mint"]}" style="animation-delay:-{(n * 1.7 + key * 2.9) % 7:.1f}s"/>')
    return "".join(s)


# ---------------------------------------------------------------- api district
add(f'<rect x="300" y="116" width="180" height="192" rx="14" fill="{C["plot"]}" stroke="{C["edge"]}"/>')
for i, y in enumerate(LANES):
    add(machine(330, y - 20, 120, 40, 6, i))
add('<text class="lbl" x="390" y="332" text-anchor="middle">api</text>')

# ---------------------------------------------------------------- db district
# during the outage the pipe past the db door is empty: a strip of plain street
# and pipe covers the moving dots from the door to the disk
add('<g class="stall" opacity="0">'
    f'<rect x="552" y="198" width="388" height="28" fill="{C["ground"]}"/>'
    '<rect x="552" y="198" width="388" height="28" fill="url(#streets)"/>'
    f'<path d="M552 {MID} H940" fill="none" stroke="{C["pipe"]}" stroke-width="6"/></g>')
# the plot stays solid; only its lights go out
add(f'<rect x="620" y="130" width="190" height="164" rx="14" fill="{C["plot"]}" stroke="{C["edge"]}"/>')
add('<g class="db">')
add(machine(650, MID - 26, 130, 52, 5, 1))
add('<g>')
for n in range(8):
    add(f'<rect class="slot" x="{648 + n * 17}" y="252" width="12" height="16" rx="3" '
        f'fill="{C["pipe"]}" style="animation-delay:-{(8 - n) * 3 / 8:.3f}s"/>')
add('</g>')
add('<text class="lbl" x="715" y="160" text-anchor="middle">db</text>')
add('</g>')
# the outage: amber outline and a warning sign while the district is dark
add(f'<g class="warn">'
    + "".join(f'<circle cx="{x}" cy="{MID}" r="4" fill="{C["amber"]}"/>' for x in (566, 584, 602))
    + f'<rect x="620" y="130" width="190" height="164" rx="14" fill="none" '
    f'stroke="{C["amber"]}" stroke-width="2" stroke-dasharray="8 6"/>'
    f'<path d="M715 96 L735 128 L695 128 Z" fill="{C["amber"]}"/>'
    f'<rect x="713" y="106" width="4" height="12" rx="1" fill="{C["night"]}"/>'
    f'<circle cx="715" cy="122.5" r="2.2" fill="{C["night"]}"/></g>')
# and the moment the lights come back on
add(f'<rect class="back" x="614" y="124" width="202" height="176" rx="18" fill="none" '
    f'stroke="{C["mint"]}" stroke-width="3"/>')

# ---------------------------------------------------------------- disk tank
add(f'<rect x="940" y="130" width="164" height="164" rx="14" fill="{C["plot"]}" stroke="{C["edge"]}"/>')
add(f'<circle cx="1022" cy="{MID}" r="58" fill="#0d454b" stroke="{C["teal"]}" stroke-width="1.5"/>')
add(f'<circle class="tank" cx="1022" cy="{MID}" r="52" fill="{C["teal"]}" fill-opacity=".55"/>')
add(f'<circle cx="1022" cy="{MID}" r="58" fill="none" stroke="{C["mint"]}" stroke-opacity=".35" '
    f'stroke-dasharray="2 9"/>')
add('<text class="lbl" x="1022" y="318" text-anchor="middle">disk</text>')

# dawn light over the whole city
add(f'<rect class="tint" y="{SKY}" width="{W}" height="{H - SKY}" fill="#ffcf9a" opacity="0"/>')

add("</g>")
add(f'<rect x=".5" y=".5" width="{W - 1}" height="{H - 1}" rx="18" fill="none" stroke="{C["edge"]}"/>')
add("</svg>")

Path(__file__).with_name("city.svg").write_text("\n".join(out) + "\n")
