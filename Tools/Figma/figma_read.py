"""Shoppix Figma design reader (READ-ONLY) for design-based UI testing.

The Shoppix Figma file may be viewed and read, never changed (user, 29/12/2026). This tool only sends HTTP GET to
the Figma REST API with a personal access token that has only the file_content:read + file_metadata:read scopes, so it
cannot change anything. Token and file key: FIGMA_TOKEN / FIGMA_FILE_KEY in .env (gitignored, never print them).
The token expires after 90 days (made 29/12/2026, expires 29/03/2027): make a new one the same way (Docs/Figma/README.md).

The UI/UX team keeps one Figma page per app area ("-Tutorials hub", "-Survey UI", "-Rewards flow" ...). --page takes
a page id or any part of its name (case-insensitive, e.g. --page tutorial). --node takes a node id ("14311:5014",
"14311-5014") or a whole Figma URL (its node-id).

Commands:
  pages                                         every page (area) with its id
  screens --page <p> [--screen <regex>]         screens (frames) of a page, grouped by section, with id and size
  export  --page <p> [--screen <regex>] [--scale 2] [--out <dir>]
                                                PNG + texts of every screen into artifacts/figma/<page>/ + index.md
  texts   --node <id>                           every text of a frame in reading order
  compare --node <id> --xml <page source.xml>   Figma texts vs the app's page source (Appium/uiautomator XML):
                                                what is missing in the app, what the app shows extra
  find    (--page <p> | --node <id>) --name <regex>   layers whose name matches
  tree    --node <id> [--depth 2]               layer tree
  png     --node <id>[,<id>] [--scale 2] [--out <dir>]   render nodes to PNG
  json    --node <id> [--depth N]               raw node JSON (colours, fonts, effects, sizes)

Animated (Figma Motion) icons export as Lottie only in the Figma app (select the layer > Export > Animated > Lottie).
"""
import argparse
import html
import json
import os
import re
import sys
import time
import unicodedata
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
API = "https://api.figma.com/v1"
SCREEN_TYPES = ("FRAME", "COMPONENT", "COMPONENT_SET", "INSTANCE")


def load_env():
    env = {}
    path = os.path.join(ROOT, ".env")
    if os.path.exists(path):
        for line in open(path, encoding="utf-8").read().splitlines():
            if "=" in line and not line.lstrip().startswith("#"):
                k, v = line.split("=", 1)
                env[k.strip()] = v.strip()
    env.update({k: v for k, v in os.environ.items() if k.startswith("FIGMA_")})
    if not env.get("FIGMA_TOKEN"):
        sys.exit("FIGMA_TOKEN missing in .env (read-only Figma personal access token, see Docs/Figma/README.md)")
    env.setdefault("FIGMA_FILE_KEY", "lBMYnTflvzJxBPfv7cNsan")
    return env


class RateLimited(Exception):
    pass


def get(env, path, **params):
    query = urllib.parse.urlencode({k: v for k, v in params.items() if v is not None})
    url = f"{API}{path}{'?' + query if query else ''}"
    for attempt in range(4):
        req = urllib.request.Request(url, method="GET", headers={"X-Figma-Token": env["FIGMA_TOKEN"]})
        try:
            with urllib.request.urlopen(req, timeout=300) as r:
                return json.load(r)
        except urllib.error.HTTPError as e:
            if e.code == 403:
                sys.exit("Figma 403: FIGMA_TOKEN expired or wrong (make a new read-only token, Docs/Figma/README.md)")
            if e.code != 429:
                raise
            retry = int(e.headers.get("Retry-After") or 0)
            if retry > 300 or attempt == 3:
                until = time.strftime("%d/%m/%Y %H:%M", time.localtime(time.time() + retry))
                raise RateLimited(f"Figma API limit for {path.split('?')[0]} (view-only seat, type "
                                  f"{e.headers.get('x-figma-rate-limit-type')}) until about {until}")
            print(f"(Figma rate limit, waiting {retry or 20} s)", file=sys.stderr)
            time.sleep(retry or 20)


def node_id(text):
    m = re.search(r"node-id=([0-9]+[-:][0-9]+)", text)
    return (m.group(1) if m else text.strip()).replace("-", ":")


# Snapshot of the design (gitignored, shared by every chat on this machine). The file-read endpoints (GET file / nodes)
# allow only a few calls for a view-only seat (429 with Retry-After of days, seen 29/12/2026), so every answer is kept
# until --refresh; the cheap /meta call tells when the design changed after the snapshot.
CACHE = os.path.join(ROOT, "artifacts", "figma", "_cache")
REFRESH = False


def find_node(root, nid):
    for n, _ in walk(root):
        if n.get("id") == nid:
            return n
    return None


def snapshot_files():
    return [os.path.join(CACHE, f) for f in os.listdir(CACHE) if f.startswith("n_")] if os.path.isdir(CACHE) else []


def nodes(env, ids, depth=None):
    """Nodes with their whole subtree, from the snapshot or GET /files?ids= (saved to the snapshot)."""
    found = {}
    if not REFRESH:
        for path in snapshot_files():
            snap = json.load(open(path, encoding="utf-8"))
            roots = [r for r in (find_node(snap["document"], i) for i in snap.get("ids", [])) if r]
            for i in ids:
                found[i] = found.get(i) or next((n for n in (find_node(r, i) for r in roots) if n), None)
            found = {k: v for k, v in found.items() if v}
            if len(found) == len(ids):
                warn_if_changed(env, snap)
                return found
    try:
        doc = get(env, f"/files/{env['FIGMA_FILE_KEY']}", ids=",".join(ids))["document"]
    except RateLimited as e:
        sys.exit(f"{e}.\nNot in the snapshot yet: {', '.join(i for i in ids if i not in found)}. "
                 "Use the browser method (Docs/Figma/README.md) or try again after that time.")
    os.makedirs(CACHE, exist_ok=True)
    key = "n_" + "_".join(sorted(i.replace(":", "-").replace(";", "+") for i in ids))[:150] + ".json"
    json.dump({"fetched": time.strftime("%Y-%m-%dT%H:%M:%S"), "designTouched": touched(env), "ids": ids,
               "document": doc},
              open(os.path.join(CACHE, key), "w", encoding="utf-8"))
    return {i: find_node(doc, i) for i in ids}


_META = {}


def touched(env):
    """Last change of the design (cheap /meta endpoint, not rate limited like the file read)."""
    if "t" not in _META:
        try:
            _META["t"] = get(env, f"/files/{env['FIGMA_FILE_KEY']}/meta")["file"]["last_touched_at"]
        except Exception:
            _META["t"] = None
    return _META["t"]


def warn_if_changed(env, snap):
    now = touched(env)
    if now and snap.get("designTouched") and now > snap["designTouched"]:
        print(f"(Snapshot from {snap['fetched']}; the design changed on {now}: run with --refresh to update it)",
              file=sys.stderr)


def page_list(env):
    path = os.path.join(CACHE, "pages.json")
    if os.path.exists(path) and not REFRESH:
        return json.load(open(path, encoding="utf-8"))
    try:
        pages = [{"id": p["id"], "name": p["name"]}
                 for p in get(env, f"/files/{env['FIGMA_FILE_KEY']}", depth=1)["document"]["children"]]
    except RateLimited as e:
        if os.path.exists(path):
            return json.load(open(path, encoding="utf-8"))
        sys.exit(str(e))
    os.makedirs(CACHE, exist_ok=True)
    json.dump(pages, open(path, "w", encoding="utf-8"))
    return pages


def find_page(env, text):
    pages = page_list(env)
    nid = node_id(text)
    hits = [p for p in pages if p["id"] == nid] or \
           [p for p in pages if text.lower() in p["name"].lower() and not p["name"].strip().startswith("---")]
    if not hits:
        sys.exit(f"No page matches '{text}'. Pages: " + ", ".join(p["name"].strip() for p in pages))
    if len(hits) > 1:
        exact = [p for p in hits if clean_name(p["name"]).lower() == text.lower()]
        if len(exact) != 1:
            sys.exit(f"'{text}' matches several pages: " + ", ".join(f"{p['name'].strip()} ({p['id']})" for p in hits))
        hits = exact
    return hits[0]


def clean_name(name):
    return " ".join(name.split()).strip("- ")


def box(n):
    b = n.get("absoluteBoundingBox") or {}
    return b.get("x", 0), b.get("y", 0), b.get("width", 0), b.get("height", 0)


def walk(n, depth=0):
    yield n, depth
    for c in n.get("children", []):
        yield from walk(c, depth + 1)


def screens_of(page, pattern=None):
    """Screens = frames on the page or inside sections/groups (not nested inside another frame)."""
    rx = re.compile(pattern, re.I) if pattern else None
    found = []

    def visit(n, section):
        for c in n.get("children", []):
            if c.get("visible", True) is False:
                continue
            if c["type"] in ("SECTION", "GROUP"):
                visit(c, (section + " / " if section else "") + clean_name(c["name"]))
            elif c["type"] in SCREEN_TYPES:
                if not rx or rx.search(c["name"]) or rx.search(section):
                    found.append((section, c))

    visit(page, "")
    return found


def texts_of(n):
    items = [(box(t)[1], box(t)[0], t["characters"]) for t, _ in walk(n)
             if t["type"] == "TEXT" and t.get("visible", True) and t.get("characters", "").strip()]
    return [t for _, _, t in sorted(items, key=lambda i: (round(i[0] / 4), i[1]))]


def safe(name):
    return re.sub(r"[^\w\- ]", "_", clean_name(name)).strip()[:80] or "unnamed"


def render(env, ids, scale):
    urls = {}
    for i in range(0, len(ids), 20):
        urls.update(get(env, f"/images/{env['FIGMA_FILE_KEY']}", ids=",".join(ids[i:i + 20]), scale=scale,
                        format="png")["images"])
    return urls


def cmd_pages(env, a):
    print(f"Shoppix design, last changed {touched(env)}")
    for p in page_list(env):
        print(f"  {p['id']:>12}  {p['name'].strip()}")


def load_page(env, a):
    p = find_page(env, a.page)
    return p, nodes(env, [p["id"]])[p["id"]]


def cmd_screens(env, a):
    p, page = load_page(env, a)
    found = screens_of(page, a.screen)
    print(f"{clean_name(p['name'])} ({p['id']}): {len(found)} screens")
    last = None
    for section, n in found:
        if section != last:
            print(f"  [{section or 'page'}]")
            last = section
        x, y, w, h = box(n)
        print(f"    {n['id']:>14}  {w:.0f}x{h:.0f}  {clean_name(n['name'])}")


def cmd_export(env, a):
    p, page = load_page(env, a)
    found = screens_of(page, a.screen)
    out = a.out or os.path.join(ROOT, "artifacts", "figma", safe(p["name"]))
    os.makedirs(out, exist_ok=True)
    urls = render(env, [n["id"] for _, n in found], a.scale)
    lines = [f"# Figma: {clean_name(p['name'])} ({p['id']})", "",
             f"Design last changed: {touched(env)}", ""]
    for section, n in found:
        base = f"{safe(section) + '__' if section else ''}{safe(n['name'])}_{n['id'].replace(':', '-')}"
        if urls.get(n["id"]):
            urllib.request.urlretrieve(urls[n["id"]], os.path.join(out, base + ".png"))
        texts = texts_of(n)
        with open(os.path.join(out, base + ".txt"), "w", encoding="utf-8") as f:
            f.write("\n".join(texts) + "\n")
        lines += [f"## {section + ' / ' if section else ''}{clean_name(n['name'])} ({n['id']})", "",
                  f"![{base}]({base}.png)", ""] + [f"- {t.replace(chr(10), ' / ')}" for t in texts] + [""]
        print(f"{n['id']:>14}  {len(texts):3d} texts  {base}.png")
    with open(os.path.join(out, "index.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print(f"{len(found)} screens -> {out}")


def cmd_texts(env, a):
    for t in texts_of(nodes(env, [node_id(a.node)])[node_id(a.node)]):
        print(t.replace("\n", " / "))


def norm(t):
    t = unicodedata.normalize("NFKC", html.unescape(t)).replace("\u2019", "'").replace("\u2018", "'")
    t = t.replace("\u201c", '"').replace("\u201d", '"').replace("\u2026", "...")
    return " ".join(t.split()).strip().lower()


def cmd_compare(env, a):
    fig = texts_of(nodes(env, [node_id(a.node)])[node_id(a.node)])
    app = []
    for n in ET.parse(a.xml).getroot().iter():
        for attr in ("text", "content-desc", "label", "value", "name"):
            v = n.get(attr)
            if v and v.strip() and not re.fullmatch(r"[\w.]*_[\w.]+", v.strip()):
                app.append(v)
    app_n = {norm(t) for t in app}
    app_blob = " | ".join(app_n)
    fig_n = {norm(t) for t in fig}
    # status bar / nav bar texts of the mock-up are not part of the screen under test
    ignore = {norm(x) for x in ("9:30", "9:41")}
    missing = [t for t in fig if norm(t) not in app_n and norm(t) not in ignore and norm(t) not in app_blob]
    extra = [t for t in dict.fromkeys(app) if norm(t) not in fig_n and not any(norm(t) in f for f in fig_n)
             and norm(t) not in ("content description",)]
    print(f"Figma texts: {len(fig)}, app texts: {len(app)}")
    print(f"\nIn Figma, not in the app ({len(missing)}):")
    for t in missing:
        print("  - " + t.replace("\n", " / "))
    print(f"\nIn the app, not in Figma ({len(extra)}):")
    for t in extra:
        print("  + " + t.replace("\n", " / "))


def cmd_find(env, a):
    if a.page:
        _, root = load_page(env, a)
    else:
        root = nodes(env, [node_id(a.node)])[node_id(a.node)]
    rx = re.compile(a.name, re.I)
    for n, d in walk(root):
        if rx.search(n.get("name", "")):
            x, y, w, h = box(n)
            print(f"{n['id']:>14}  {n['type']:<10} {w:.0f}x{h:.0f}  {clean_name(n['name'])}")


def cmd_tree(env, a):
    root = nodes(env, [node_id(a.node)], depth=a.depth)[node_id(a.node)]
    for n, d in walk(root):
        if d > a.depth:
            continue
        x, y, w, h = box(n)
        size = f" {w:.0f}x{h:.0f}" if w else ""
        print(f"{'  ' * d}{clean_name(n['name'])}  [{n['type']}{size}] {n['id']}")


def cmd_png(env, a):
    ids = [node_id(i) for i in a.node.split(",")]
    out = a.out or os.path.join(ROOT, "artifacts", "figma")
    os.makedirs(out, exist_ok=True)
    names = {k: (v or {}).get("name", k) for k, v in nodes(env, ids, depth=0).items()}
    for i, url in render(env, ids, a.scale).items():
        if not url:
            print(f"{i}: no image")
            continue
        path = os.path.join(out, f"{safe(names.get(i, i))}_{i.replace(':', '-')}.png")
        urllib.request.urlretrieve(url, path)
        print(path)


def cmd_json(env, a):
    print(json.dumps(nodes(env, [node_id(a.node)], depth=a.depth)[node_id(a.node)], indent=1))


def main():
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--refresh", action="store_true", help="read from Figma again instead of the snapshot")
    sub = p.add_subparsers(dest="cmd", required=True)
    sub.add_parser("pages")
    s = sub.add_parser("screens")
    s.add_argument("--page", required=True)
    s.add_argument("--screen")
    s = sub.add_parser("export")
    s.add_argument("--page", required=True)
    s.add_argument("--screen")
    s.add_argument("--scale", type=float, default=2)
    s.add_argument("--out")
    s = sub.add_parser("compare")
    s.add_argument("--node", required=True)
    s.add_argument("--xml", required=True)
    s = sub.add_parser("find")
    g = s.add_mutually_exclusive_group(required=True)
    g.add_argument("--page")
    g.add_argument("--node")
    s.add_argument("--name", required=True)
    for name in ("tree", "texts", "png", "json"):
        s = sub.add_parser(name)
        s.add_argument("--node", required=True)
        if name in ("tree", "json"):
            s.add_argument("--depth", type=int, default=2 if name == "tree" else None)
        if name == "png":
            s.add_argument("--scale", type=float, default=2)
            s.add_argument("--out")
    a = p.parse_args()
    global REFRESH
    REFRESH = a.refresh
    globals()[f"cmd_{a.cmd}"](load_env(), a)


if __name__ == "__main__":
    main()
