"""Score recorded runs against click-verified labels.

Rules: a prediction matches when path and class both match, once per pair. Only cases classified
`confirmed_failure` by click replay are reference defects. Counts are pooled (micro) before computing
scores. A score with a zero denominator is undefined, not 0 or 1. Timeouts and unreadable answers count as
no predictions. Agent errors are outages: they are listed and not scored.

    python tools/benchmark/score.py --scenes BenchmarkTrials/scenes --runs BenchmarkTrials/runs \
        --out BenchmarkTrials/report
"""
import argparse
import csv
import json
import random
import statistics
from collections import Counter, defaultdict
from pathlib import Path

from run_trials import input_hash

CONFIRMED = "confirmed_failure"
ORDER = ("raw", "geometry", "full", "analyzer")
PAIRS = (("geometry", "raw"), ("full", "geometry"), ("full", "raw"))
BOOTSTRAP_SAMPLES = 2000


def _key(defect):
    return defect["path"].strip().replace("\\", "/").strip("/"), defect["class"]


def match(reference, predicted):
    """Return (tp, fp, fn) as sets of (path, class)."""
    ref, pred = {_key(d) for d in reference}, {_key(d) for d in predicted}
    return ref & pred, pred - ref, ref - pred


def metrics(tp, fp, fn):
    return {"precision": tp / (tp + fp) if tp + fp else None,
            "recall": tp / (tp + fn) if tp + fn else None,
            "f1": 2 * tp / (2 * tp + fp + fn) if tp + fp + fn else None}


def _load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def _summary(rows):
    counts = [sum(len(r[k]) for r in rows) for k in ("tp", "fp", "fn")]
    fp_on = Counter(r["labels"].get(path, "unlabelled_object") for r in rows for path, _ in r["fp"])
    return {"runs": len(rows), "scenes": len({r["scene"] for r in rows}),
            "tp": counts[0], "fp": counts[1], "fn": counts[2], **metrics(*counts), "fp_on": dict(fp_on)}


def _by_class(rows):
    classes = sorted({c for r in rows for k in ("tp", "fp", "fn") for _, c in r[k]})
    out = {}
    for name in classes:
        counts = [sum(c == name for r in rows for _, c in r[k]) for k in ("tp", "fp", "fn")]
        out[name] = {"tp": counts[0], "fp": counts[1], "fn": counts[2], **metrics(*counts)}
    return out


def _f1(rows):
    return metrics(*(sum(len(r[k]) for r in rows) for k in ("tp", "fp", "fn")))["f1"]


def _compare(rows_a, rows_b):
    """Paired F1 difference over (scene, repeat) pairs present on both sides.

    Scenes are resampled whole, so repeat runs stay together.
    """
    a, b = ({(r["scene"], r["repeat"]): r for r in rows} for rows in (rows_a, rows_b))
    pairs = defaultdict(list)
    for key in sorted(a.keys() & b.keys()):
        pairs[key[0]].append((a[key], b[key]))
    shared = sorted(pairs)

    def difference(scenes):
        fa = _f1([p[0] for s in scenes for p in pairs[s]])
        fb = _f1([p[1] for s in scenes for p in pairs[s]])
        return None if fa is None or fb is None else fa - fb

    interval = None
    if len(shared) > 1:
        rng = random.Random(0)
        draws = [difference(rng.choices(shared, k=len(shared))) for _ in range(BOOTSTRAP_SAMPLES)]
        draws = sorted(d for d in draws if d is not None)
        if draws:
            last = len(draws) - 1
            interval = [draws[round(0.025 * last)], draws[round(0.975 * last)]]
    return {"scenes": len(shared), "unpaired_runs": len(a.keys() ^ b.keys()), "f1_difference": difference(shared), "ci95": interval}


def _usage(runs):
    """Medians cover completed runs only; a run that stopped early did not reach a diagnosis."""
    done = [r for r in runs if r["stop_reason"] == "completed"]
    totals = [sum(r["tokens"].values()) for r in done if r["tokens"] and None not in r["tokens"].values()]

    def median(values):
        values = [v for v in values if v is not None]
        return statistics.median(values) if values else None

    categories = {}
    for name in ("input", "cache_creation", "cache_read", "output"):
        categories[name] = median([(r["tokens"] or {}).get(name) for r in done])
    return {"runs": len(runs), "completed": len(done), "total_tokens_median": median(totals),
            "runs_without_tokens": len(done) - len(totals), "token_medians": categories,
            "elapsed_seconds_median": median([r["elapsed_seconds"] for r in done]),
            "turns_median": median([r["turns"] for r in done]),
            "stop_reasons": dict(Counter(r["stop_reason"] for r in runs))}


def score(scenes_dir, runs_dir):
    scenes, rejected, seen = {}, {}, {}
    for path in sorted(Path(scenes_dir).glob("*/private/ground-truth.json")):
        truth, name = _load(path), path.parent.parent.name
        if not truth.get("replayed"):
            rejected[name] = "clicks were not replayed"
        elif any(c["classification"] == "invalid" for c in truth["cases"]):
            rejected[name] = "a target did not behave as expected before injection or after reversal"
        elif (truth["preset"], truth["seed"]) in seen:
            rejected[name] = f"same preset and seed as {seen[truth['preset'], truth['seed']]}"
        else:
            seen[truth["preset"], truth["seed"]] = name
            scenes[name] = {
                "tier": truth["preset"], "seed": truth["seed"],
                "labels": {c["culpritPath"]: c["classification"] for c in truth["cases"]},
                "reference": [{"path": c["culpritPath"], "class": c["kind"]}
                              for c in truth["cases"] if c["classification"] == CONFIRMED],
                "analyzer": _load(path.with_name("analyzer.json"))["defects"]}

    def row(scene, condition, predicted, repeat=1, answered=True):
        info = scenes[scene]
        tp, fp, fn = match(info["reference"], predicted or [])
        return {"scene": scene, "condition": condition, "tier": info["tier"], "labels": info["labels"],
                "clean": not info["reference"],
                "repeat": repeat, "answered": answered, "tp": tp, "fp": fp, "fn": fn}

    runs, excluded, stale = [], [], []
    for path in sorted(Path(runs_dir).glob("*/run.json")):
        run = _load(path)
        if run["scene"] not in scenes:
            continue
        if run["input_sha256"] != input_hash(Path(scenes_dir) / run["scene"] / "conditions" / run["condition"]):
            stale.append(path.parent.name)
        elif run["contaminated"]:
            excluded.append(path.parent.name)
        else:
            runs.append(run)
    models = sorted({r["model"] for r in runs})
    if len(models) > 1:
        raise ValueError(f"runs from several models cannot be pooled: {', '.join(models)}")

    rows = [row(r["scene"], r["condition"], r["defects"], r["repeat"], r["defects"] is not None)
            for r in runs if r["stop_reason"] != "agent_error"]
    rows += [row(name, "analyzer", info["analyzer"]) for name, info in scenes.items()]
    grouped = defaultdict(list)
    for r in rows:
        grouped[r["condition"]].append(r)
    conditions = [c for c in ORDER if c in grouped]

    tiers = defaultdict(list)
    for name, info in scenes.items():
        tiers[info["tier"]].append(info["seed"])

    false_alarms = {}
    for c in conditions:
        clean = [r for r in grouped[c] if r["clean"] and r["answered"]]
        if clean:
            alarms = sum(bool(r["fp"]) for r in clean)
            false_alarms[c] = {"runs": len(clean), "with_false_alarm": alarms, "proportion": alarms / len(clean)}

    return {
        "models": models,
        "scenes_by_tier": {t: {"scenes": len(s), "seeds": sorted(s)} for t, s in tiers.items()},
        "rejected_scenes": rejected, "excluded_runs": excluded, "stale_runs": stale,
        "overall": {c: _summary(grouped[c]) for c in conditions},
        "by_tier": {c: {t: _summary([r for r in grouped[c] if r["tier"] == t])
                        for t in tiers if any(r["tier"] == t for r in grouped[c])} for c in conditions},
        "by_class": {c: _by_class(grouped[c]) for c in conditions},
        "false_alarms": false_alarms,
        "comparisons": {f"{a} - {b}": _compare(grouped[a], grouped[b])
                        for a, b in PAIRS if a in grouped and b in grouped},
        "usage": {c: _usage([r for r in runs if r["condition"] == c]) 
                  for c in ORDER if any(r["condition"] == c for r in runs)},
    }


def _num(value, digits=3):
    if value is None:
        return "undefined"
    return f"{value:.{digits}f}" if isinstance(value, float) else f"{value:,}"


def _table(headers, rows):
    lines = ["| " + " | ".join(headers) + " |", "|" + " --- |" * len(headers)]
    return "\n".join(lines + ["| " + " | ".join(str(c) for c in r) + " |" for r in rows]) + "\n"


def _count_rows(groups):
    for condition, items in groups.items():
        for name, m in items.items():
            yield [condition, name, m["tp"], m["fp"], m["fn"],
                   _num(m["precision"]), _num(m["recall"]), _num(m["f1"])]


def write_outputs(result, out_dir):
    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "results.json").write_text(json.dumps(result, indent=2), encoding="utf-8")

    header = ["condition", "group", "tp", "fp", "fn", "precision", "recall", "f1"]
    overall = {c: {"all": m} for c, m in result["overall"].items()}
    with open(out_dir / "results.csv", "w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["breakdown"] + header)
        for name, groups in (("overall", overall), ("tier", result["by_tier"]), ("class", result["by_class"])):
            writer.writerows([name] + r for r in _count_rows(groups))

    parts = ["# Benchmark results\n", f"Models: {', '.join(result['models']) or 'no agent runs'}\n",
             "## Scenes\n", _table(["Tier", "Scenes", "Seeds"], [
                 [t, v["scenes"], ", ".join(map(str, v["seeds"]))] for t, v in result["scenes_by_tier"].items()])]
    if result["rejected_scenes"]:
        parts += ["Rejected scenes:\n", *(f"- {s}: {why}" for s, why in result["rejected_scenes"].items()), ""]
    if result["excluded_runs"]:
        parts += [f"Excluded runs (read outside the workspace): {', '.join(result['excluded_runs'])}\n"]
    if result["stale_runs"]:
        parts += [f"Ignored runs (scene changed since the run): {', '.join(result['stale_runs'])}\n"]
    for title, groups in (("Overall", overall), ("By tier", result["by_tier"]), ("By defect class", result["by_class"])):
        parts += [f"## {title}\n", _table([h.capitalize() for h in header], _count_rows(groups))]
    parts += ["## Clean scenes\n", _table(["Condition", "Runs", "With a false alarm", "Proportion"], [
        [c, v["runs"], v["with_false_alarm"], _num(v["proportion"])] for c, v in result["false_alarms"].items()])]
    parts += ["## Paired F1 differences\n", _table(["Comparison", "Scenes", "Unpaired runs", "Difference", "95% interval"], [
        [n, v["scenes"], v["unpaired_runs"], _num(v["f1_difference"]),
         " to ".join(map(_num, v["ci95"])) if v["ci95"] else "undefined"]
        for n, v in result["comparisons"].items()])]
    parts += ["## Cost to diagnosis (medians of completed runs)\n", _table(
        ["Condition", "Runs", "Completed", "Total tokens", "Runs without tokens", "Seconds", "Turns", "Stop reasons"], [
            [c, v["runs"], v["completed"], _num(v["total_tokens_median"]), v["runs_without_tokens"],
             _num(v["elapsed_seconds_median"], 1), _num(v["turns_median"]),
             ", ".join(f"{k}: {n}" for k, n in v["stop_reasons"].items())] for c, v in result["usage"].items()])]
    (out_dir / "report.md").write_text("\n".join(parts), encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--scenes", type=Path, required=True)
    parser.add_argument("--runs", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    try:
        result = score(args.scenes, args.runs)
    except ValueError as error:
        parser.error(str(error))
    if not result["scenes_by_tier"]:
        reasons = "; ".join(f"{s}: {why}" for s, why in result["rejected_scenes"].items())
        parser.error(f"no verified scenes to score. {reasons}")
    write_outputs(result, args.out)
    print(f"Wrote {args.out / 'report.md'}")


if __name__ == "__main__":
    main()
