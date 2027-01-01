"""Run real agents on generated scenes and log what happened.

Each run gets an isolated workspace holding only its condition's file. Nothing is simulated:
a run that fails is recorded as failed, and a value the agent did not report is null.

    python tools/benchmark/run_trials.py --scenes BenchmarkTrials/scenes --out BenchmarkTrials/runs \
        --model <exact model id> --repeats 3
"""
import argparse
import hashlib
import json
import os
import random
import re
import shutil
import signal
import subprocess
import tempfile
import time
from datetime import datetime, timezone
from pathlib import Path

PROMPT = Path(__file__).with_name("prompt.md")
CONDITIONS = ("raw", "geometry", "full")
CLASSES = ("ghost_blocker", "occlusion", "canvas_group_block")
# Settings that must not change between runs pooled in one output folder.
FIXED = ("model", "command", "prompt", "timeout_seconds")


def claude_command(model, max_turns):
    return ["claude", "-p", "--model", model, "--output-format", "stream-json", "--verbose",
            "--max-turns", str(max_turns), "--tools", "Read,Grep,Glob", "--allowedTools", "Read,Grep,Glob",
            "--restricted", "--strict-mcp-config"]


def parse_answer(text):
    """Return the last valid {"defects": [...]} object in the text, or None."""
    decoder = json.JSONDecoder()
    answer = None
    for start in (m.start() for m in re.finditer(r"\{", text or "")):
        try:
            value, _ = decoder.raw_decode(text, start)
        except ValueError:
            continue
        defects = value.get("defects")
        if isinstance(defects, list) and all(
                isinstance(d, dict) and isinstance(d.get("path"), str) and d.get("class") in CLASSES
                for d in defects):
            answer = [{"path": d["path"], "class": d["class"]} for d in defects]
    return answer


def parse_transcript(text):
    """Read Claude Code stream-json. Missing fields stay None."""
    final, tool_inputs = {}, []
    for line in text.splitlines():
        try:
            event = json.loads(line)
        except ValueError:
            continue
        if not isinstance(event, dict):
            continue
        if event.get("type") == "result":
            final = event
        elif event.get("type") == "assistant":
            for block in event.get("message", {}).get("content", []):
                if block.get("type") == "tool_use":
                    tool_inputs.append((block.get("name"), block.get("input", {})))
    usage = final.get("usage")
    tokens = None
    if usage:
        tokens = {"input": usage.get("input_tokens"),
                  "cache_creation": usage.get("cache_creation_input_tokens"),
                  "cache_read": usage.get("cache_read_input_tokens"),
                  "output": usage.get("output_tokens")}
    return {"answer_text": final.get("result"), "turns": final.get("num_turns"), "tokens": tokens,
            "tool_calls": len(tool_inputs), "tool_inputs": tool_inputs,
            "agent_subtype": final.get("subtype")}


def outside_paths(tool_inputs, workspace):
    """File-tool paths and globs that reach outside the workspace. A second check behind --restricted."""
    root = Path(workspace).resolve()
    slug = re.sub(r"[^A-Za-z0-9]", "-", Path(workspace).name)
    outside = []
    for tool, arguments in tool_inputs:
        values = [arguments.get(k) for k in ("file_path", "path", "notebook_path")]
        # Grep's "pattern" is a regular expression, Glob's is a path.
        values.append(arguments.get("pattern" if tool == "Glob" else "glob"))
        for value in values:
            if not isinstance(value, str) or not value:
                continue
            # Claude Code spills long tool results into its own folder for this workspace.
            if "tool-results" in value and slug in re.sub(r"[^A-Za-z0-9]", "-", value):
                continue
            fixed = re.split(r"[*?{\[]", value)[0]
            if ".." in value or value.startswith("~") or not (root / fixed).resolve().is_relative_to(root):
                outside.append(value)
    return outside


def input_hash(folder):
    digest = hashlib.sha256()
    for path in sorted(p for p in Path(folder).rglob("*") if p.is_file()):
        digest.update(path.relative_to(folder).as_posix().encode() + b"\0" + path.read_bytes())
    return digest.hexdigest()


def run_agent(command, prompt, cwd, timeout):
    """Return (stdout, stderr, exit code), with exit code None on timeout."""
    windows = os.name == "nt"
    process = subprocess.Popen(command, cwd=cwd, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                               text=True, encoding="utf-8", errors="replace", start_new_session=not windows)
    try:
        stdout, stderr = process.communicate(prompt, timeout=timeout)
        return stdout, stderr, process.returncode
    except subprocess.TimeoutExpired:
        # The command may be a launcher script, so stop its children too.
        if windows:
            subprocess.run(["taskkill", "/T", "/F", "/PID", str(process.pid)], capture_output=True)
        else:
            os.killpg(process.pid, signal.SIGKILL)
        stdout, stderr = process.communicate()
        return stdout, stderr, None


def run_trial(scene_dir, condition, repeat, runs_dir, model, command, timeout):
    scene_dir = Path(scene_dir)
    folder = Path(runs_dir) / f"{scene_dir.name}__{condition}__r{repeat}"
    folder.mkdir(parents=True, exist_ok=True)
    source = scene_dir / "conditions" / condition
    shutil.copytree(source, folder / "input", dirs_exist_ok=True)
    prompt = PROMPT.read_text(encoding="utf-8")

    with tempfile.TemporaryDirectory(prefix="uitrial_", ignore_cleanup_errors=True) as workspace:
        shutil.copytree(source, workspace, dirs_exist_ok=True)
        started_at = datetime.now(timezone.utc).isoformat()
        start = time.monotonic()
        stdout, stderr, code = run_agent(command, prompt, workspace, timeout)
        elapsed = time.monotonic() - start
        parsed = parse_transcript(stdout)
        outside = outside_paths(parsed["tool_inputs"], workspace)

    defects = None
    if code is None:
        stop_reason = "timeout"
    elif code != 0:
        stop_reason = "agent_error"
    else:
        defects = parse_answer(parsed["answer_text"])
        stop_reason = "completed" if defects is not None else "invalid_answer"

    record = {
        "scene": scene_dir.name, "condition": condition, "repeat": repeat, "model": model,
        "input_sha256": input_hash(source),
        "command": command, "started_at": started_at, "elapsed_seconds": elapsed,
        "elapsed_boundary": "agent process start to process exit; ends at a diagnosis, not a repair",
        "timeout_seconds": timeout, "exit_code": code, "stop_reason": stop_reason,
        "agent_subtype": parsed["agent_subtype"], "turns": parsed["turns"],
        "tool_calls": parsed["tool_calls"], "tokens": parsed["tokens"],
        "contaminated": bool(outside), "outside_paths": outside, "defects": defects,
    }
    (folder / "transcript.jsonl").write_text(stdout, encoding="utf-8")
    (folder / "stderr.txt").write_text(stderr, encoding="utf-8")
    # Written last: its presence marks the run as finished.
    (folder / "run.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
    return record


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--scenes", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--model", required=True, help="exact model version, recorded with every run")
    parser.add_argument("--conditions", nargs="+", choices=CONDITIONS, default=list(CONDITIONS))
    parser.add_argument("--repeats", type=int, default=3)
    parser.add_argument("--order-seed", type=int, default=1, help="seed for the shuffled run order")
    parser.add_argument("--timeout", type=float, default=600)
    parser.add_argument("--max-turns", type=int, default=30)
    parser.add_argument("--agent", nargs=argparse.REMAINDER,
                        help="other agent command; reads the prompt on stdin, prints Claude stream-json. Must be last.")
    args = parser.parse_args()

    scenes = sorted(p.parent.parent for p in args.scenes.glob("*/private/ground-truth.json"))
    if not scenes:
        parser.error(f"no generated scenes in {args.scenes}")
    command = args.agent or claude_command(args.model, args.max_turns)
    if not shutil.which(command[0]):
        parser.error(f"agent command not found: {command[0]}")
    command[0] = shutil.which(command[0])

    plan = [(s, c, r) for s in scenes for c in args.conditions for r in range(1, args.repeats + 1)]
    random.Random(args.order_seed).shuffle(plan)
    args.out.mkdir(parents=True, exist_ok=True)
    manifest_path = args.out / "manifest.json"
    manifest = {"model": args.model, "command": command, "prompt": PROMPT.read_text(encoding="utf-8"),
                "timeout_seconds": args.timeout, "order_seed": args.order_seed, "repeats": args.repeats,
                "order": [f"{s.name}__{c}__r{r}" for s, c, r in plan]}
    if manifest_path.exists():
        previous = json.loads(manifest_path.read_text(encoding="utf-8"))
        changed = [k for k in FIXED if previous[k] != manifest[k]]
        if changed:
            parser.error(f"{args.out} holds runs with a different {', '.join(changed)}; use a new --out")
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

    for index, (scene, condition, repeat) in enumerate(plan, 1):
        name = f"{scene.name}__{condition}__r{repeat}"
        recorded = args.out / name / "run.json"
        if recorded.exists():
            old = json.loads(recorded.read_text(encoding="utf-8"))
            # An agent error is an outage, not an answer, so it is tried again.
            if old["stop_reason"] != "agent_error" and old["input_sha256"] == input_hash(scene / "conditions" / condition):
                print(f"[{index}/{len(plan)}] {name}: already recorded")
                continue
        record = run_trial(scene, condition, repeat, args.out, args.model, command, args.timeout)
        flag = " CONTAMINATED" if record["contaminated"] else ""
        print(f"[{index}/{len(plan)}] {name}: {record['stop_reason']}{flag}", flush=True)


if __name__ == "__main__":
    main()
