"""Matplotlib analytics: crime type distribution and regional (state / district / city) patterns.
Data comes from MySQL (district_crime_stats, criminals, crimes); if no stats are stored, the bundled CSV is used."""
import csv
from collections import defaultdict
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.colors import LinearSegmentedColormap
import numpy as np

import config

THEMES = {
    "dark":  {"bg": "#0F1724", "panel": "#162033", "fg": "#E6EDF7", "muted": "#8EA0BC", "grid": "#26344D"},
    "light": {"bg": "#FFFFFF", "panel": "#F4F7FB", "fg": "#1B2434", "muted": "#5B6B85", "grid": "#DCE4F0"},
}
PALETTE = ["#4C8DFF", "#22D3A6", "#FFB547", "#FF6B81", "#A78BFA", "#38BDF8", "#F472B6", "#94A3B8"]


def _style(theme):
    t = THEMES[theme]
    plt.rcParams.update({
        "figure.facecolor": t["bg"], "axes.facecolor": t["panel"], "savefig.facecolor": t["bg"],
        "axes.edgecolor": t["grid"], "axes.labelcolor": t["muted"], "text.color": t["fg"],
        "xtick.color": t["muted"], "ytick.color": t["muted"], "grid.color": t["grid"],
        "axes.titleweight": "bold", "axes.titlesize": 14, "axes.titlecolor": t["fg"],
        "font.family": "DejaVu Sans", "axes.spines.top": False, "axes.spines.right": False,
    })
    return t


INTERACTIVE = False      # True -> keep figures open so plt.show() gives zoom/pan windows


def _save(fig, out_dir, name, title, files):
    p = Path(out_dir) / name
    fig.savefig(p, dpi=140, bbox_inches="tight")
    if not INTERACTIVE:
        plt.close(fig)
    files.append({"key": p.stem, "title": title, "path": str(p)})


def load_stats(db=None):
    rows = db.district_stats() if db else []
    if not rows:
        with open(config.DATA_DIR / "crime_stats_maharashtra.csv", newline="", encoding="utf-8") as f:
            rows = [{"state": r["state"], "district": r["district"], "crime_type": r["crime_type"],
                     "cases": int(r["cases"]), "lat": float(r["lat"]), "lng": float(r["lng"])} for r in csv.DictReader(f)]
    return [{**r, "cases": int(r["cases"]), "lat": float(r["lat"] or 0), "lng": float(r["lng"] or 0)} for r in rows]


def _fmt(n):
    return f"{n/1000:.1f}k" if n >= 1000 else str(int(n))


def chart_crime_types(stats, t, out, files):
    tot = defaultdict(int)
    for r in stats:
        tot[r["crime_type"]] += r["cases"]
    items = sorted(tot.items(), key=lambda kv: kv[1])
    fig, ax = plt.subplots(figsize=(10, 6.2))
    colors = [PALETTE[i % len(PALETTE)] for i in range(len(items))]
    bars = ax.barh([k for k, _ in items], [v for _, v in items], color=colors, height=0.68)
    for b, (_, v) in zip(bars, items):
        ax.text(v + max(tot.values()) * 0.01, b.get_y() + b.get_height() / 2, _fmt(v), va="center", fontsize=9, color=t["fg"])
    ax.set_title("Crime type distribution", loc="left", pad=14)
    ax.set_xlabel("Registered cases (all districts)")
    ax.grid(axis="x", alpha=.5); ax.set_axisbelow(True); ax.margins(x=.1)
    _save(fig, out, "crime_types.png", "Crime type distribution", files)


def chart_type_share(stats, t, out, files):
    tot = defaultdict(int)
    for r in stats:
        tot[r["crime_type"]] += r["cases"]
    top = sorted(tot.items(), key=lambda kv: -kv[1])
    main, rest = top[:6], sum(v for _, v in top[6:])
    labels = [k for k, _ in main] + (["Other"] if rest else [])
    vals = [v for _, v in main] + ([rest] if rest else [])
    fig, ax = plt.subplots(figsize=(7.2, 6))
    w, _ = ax.pie(vals, colors=PALETTE[:len(vals)], startangle=90, counterclock=False,
                  wedgeprops=dict(width=0.38, edgecolor=t["bg"], linewidth=2))
    ax.text(0, 0.06, _fmt(sum(vals)), ha="center", va="center", fontsize=26, fontweight="bold", color=t["fg"])
    ax.text(0, -0.14, "total cases", ha="center", va="center", fontsize=10, color=t["muted"])
    ax.legend(w, [f"{l}  ({v/sum(vals)*100:.0f}%)" for l, v in zip(labels, vals)], loc="center left",
              bbox_to_anchor=(1, 0.5), frameon=False, labelcolor=t["fg"])
    ax.set_title("Share of crime types", loc="left", pad=10)
    _save(fig, out, "type_share.png", "Share of crime types", files)


def chart_top_districts(stats, t, out, files, n=10):
    by_d, by_t = defaultdict(lambda: defaultdict(int)), defaultdict(int)
    for r in stats:
        by_d[r["district"]][r["crime_type"]] += r["cases"]; by_t[r["crime_type"]] += r["cases"]
    top_types = [k for k, _ in sorted(by_t.items(), key=lambda kv: -kv[1])[:5]]
    dists = sorted(by_d, key=lambda d: -sum(by_d[d].values()))[:n][::-1]
    fig, ax = plt.subplots(figsize=(10.5, 6.2))
    left = np.zeros(len(dists))
    for i, ty in enumerate(top_types + ["Other"]):
        vals = np.array([by_d[d][ty] if ty != "Other" else sum(v for k, v in by_d[d].items() if k not in top_types) for d in dists], float)
        ax.barh(dists, vals, left=left, color=PALETTE[i], label=ty, height=0.68)
        left += vals
    for y, v in enumerate(left):
        ax.text(v + left.max() * .01, y, _fmt(v), va="center", fontsize=9, color=t["fg"])
    ax.set_title(f"Top {n} districts by registered cases", loc="left", pad=14)
    ax.legend(ncol=3, frameon=False, labelcolor=t["fg"], loc="lower right", fontsize=8.5)
    ax.grid(axis="x", alpha=.5); ax.set_axisbelow(True); ax.margins(x=.08)
    _save(fig, out, "top_districts.png", "Top districts", files)


def chart_heatmap(stats, t, out, files, n_dist=15, n_types=8):
    by_d, by_t = defaultdict(lambda: defaultdict(int)), defaultdict(int)
    for r in stats:
        by_d[r["district"]][r["crime_type"]] += r["cases"]; by_t[r["crime_type"]] += r["cases"]
    types = [k for k, _ in sorted(by_t.items(), key=lambda kv: -kv[1])[:n_types]]
    dists = sorted(by_d, key=lambda d: -sum(by_d[d].values()))[:n_dist]
    m = np.array([[by_d[d][ty] for ty in types] for d in dists], float)
    norm = m / m.max(axis=0, keepdims=True)          # each crime type scaled 0..1 -> shows regional hot-spots
    cmap = LinearSegmentedColormap.from_list("cis", [t["panel"], "#3B6FE0", "#22D3A6", "#FFB547", "#FF6B81"])
    fig, ax = plt.subplots(figsize=(10.5, 7))
    im = ax.imshow(norm, cmap=cmap, aspect="auto")
    ax.set_xticks(range(len(types))); ax.set_xticklabels([x.replace(" and ", "\n& ").replace("Kidnapping", "Kidnap.") for x in types], rotation=0, fontsize=8)
    ax.set_yticks(range(len(dists))); ax.set_yticklabels(dists)
    for i in range(len(dists)):
        for j in range(len(types)):
            ax.text(j, i, _fmt(m[i, j]), ha="center", va="center", fontsize=7.5, color="#0B1220" if norm[i, j] > .55 else t["fg"])
    ax.spines[:].set_visible(False); ax.tick_params(length=0)
    cb = fig.colorbar(im, ax=ax, fraction=0.03, pad=0.02); cb.set_label("relative intensity within crime type", color=t["muted"])
    cb.outline.set_visible(False); cb.ax.yaxis.set_tick_params(color=t["muted"])
    ax.set_title("Regional hot-spots: district x crime type", loc="left", pad=14)
    _save(fig, out, "regional_heatmap.png", "Regional heat-map", files)


def chart_geo(stats, t, out, files):
    pts = {}
    for r in stats:
        d = pts.setdefault(r["district"], {"lat": r["lat"], "lng": r["lng"], "n": 0})
        d["n"] += r["cases"]
    names = list(pts)
    lat, lng = np.array([pts[k]["lat"] for k in names]), np.array([pts[k]["lng"] for k in names])
    n = np.array([pts[k]["n"] for k in names], float)
    fig, ax = plt.subplots(figsize=(9, 7.2))
    sc = ax.scatter(lng, lat, s=60 + 1500 * (n / n.max()) ** 1.2, c=n, cmap="plasma", alpha=.85, edgecolors=t["bg"], linewidths=1.2)
    for i in np.argsort(-n)[:8]:
        ax.annotate(names[i], (lng[i], lat[i]), xytext=(6, 6), textcoords="offset points", fontsize=8.5, color=t["fg"])
    ax.set_xlabel("Longitude"); ax.set_ylabel("Latitude"); ax.grid(alpha=.4)
    cb = fig.colorbar(sc, ax=ax, fraction=0.035, pad=0.02); cb.set_label("total cases", color=t["muted"]); cb.outline.set_visible(False)
    ax.set_title("Geographic spread of registered cases", loc="left", pad=14)
    _save(fig, out, "geo_spread.png", "Geographic spread", files)


def chart_records(db, t, out, files):
    status, city = db.records_by("status"), db.records_by("city")
    if not status:
        return
    fig, (a1, a2) = plt.subplots(1, 2, figsize=(12, 5.2), gridspec_kw={"width_ratios": [1, 1.3]})
    w, _ = a1.pie([r["n"] for r in status], colors=PALETTE, startangle=90, counterclock=False,
                  wedgeprops=dict(width=0.4, edgecolor=t["bg"], linewidth=2))
    a1.text(0, 0, str(sum(r["n"] for r in status)), ha="center", va="center", fontsize=24, fontweight="bold", color=t["fg"])
    a1.legend(w, [f"{r['label']} ({r['n']})" for r in status], loc="upper center", bbox_to_anchor=(.5, 0), ncol=2, frameon=False, labelcolor=t["fg"], fontsize=8.5)
    a1.set_title("Records by status", loc="left")
    top = city[:8][::-1]
    a2.barh([r["label"] or "n/a" for r in top], [r["n"] for r in top], color=PALETTE[0], height=.65)
    for y, r in enumerate(top):
        a2.text(r["n"] + .05, y, str(r["n"]), va="center", fontsize=9, color=t["fg"])
    a2.set_title("Records by city", loc="left"); a2.grid(axis="x", alpha=.5); a2.set_axisbelow(True)
    a2.xaxis.get_major_locator().set_params(integer=True)
    _save(fig, out, "records_overview.png", "Criminal records overview", files)


def chart_monthly(db, t, out, files):
    rows = db.crimes_by_month()
    if len(rows) < 2:
        return
    x = [r["label"] for r in rows]; y = [r["n"] for r in rows]
    fig, ax = plt.subplots(figsize=(10.5, 4.6))
    ax.plot(x, y, color=PALETTE[1], lw=2.6, marker="o", ms=6, mfc=t["bg"], mew=2)
    ax.fill_between(range(len(x)), y, color=PALETTE[1], alpha=.15)
    ax.set_xticks(range(len(x))); ax.set_xticklabels(x, rotation=45, ha="right", fontsize=8)
    ax.set_title("Recorded offences per month (criminal records)", loc="left", pad=12)
    ax.grid(axis="y", alpha=.5); ax.yaxis.get_major_locator().set_params(integer=True)
    _save(fig, out, "monthly_trend.png", "Monthly trend", files)


def chart_record_crimes(db, t, out, files):
    rows = db.crimes_by_type()
    if not rows:
        return
    rows = rows[:10][::-1]
    fig, ax = plt.subplots(figsize=(9, 5))
    ax.barh([r["label"] for r in rows], [r["n"] for r in rows], color=PALETTE[3], height=.65)
    for y, r in enumerate(rows):
        ax.text(r["n"] + .03, y, str(r["n"]), va="center", fontsize=9, color=t["fg"])
    ax.set_title("Offences linked to stored records", loc="left", pad=12)
    ax.grid(axis="x", alpha=.5); ax.set_axisbelow(True); ax.xaxis.get_major_locator().set_params(integer=True)
    _save(fig, out, "record_offences.png", "Offences in records", files)


def generate_all(db, out_dir, theme="dark", interactive=False):
    """Writes all PNG charts. With interactive=True the figures also open in Matplotlib windows (zoom / pan / save)."""
    global INTERACTIVE
    INTERACTIVE = interactive
    if interactive:
        import sys
        plt.switch_backend("MacOSX" if sys.platform == "darwin" else "TkAgg")
    out = Path(out_dir); out.mkdir(parents=True, exist_ok=True)
    t = _style(theme)
    stats, files = load_stats(db), []
    for fn in (chart_crime_types, chart_type_share, chart_top_districts, chart_heatmap, chart_geo):
        fn(stats, t, out, files)
    if db:
        for fn in (chart_records, chart_monthly, chart_record_crimes):
            try:
                fn(db, t, out, files)
            except Exception as e:                      # one failing chart must not stop the rest
                import sys; sys.stderr.write(f"[charts] {fn.__name__} skipped: {e}\n")
    if interactive:
        plt.show()
    return files
