import contextlib
import io
import json
import os
import sys
import tempfile
import time
import unittest
import unittest.mock
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import run_trials
import score

GHOST = {"path": "Canvas/A", "class": "ghost_blocker"}


def write_scene(root, scene_id, classification="confirmed_failure", replayed=True, preset="CasualHud", seed=None):
    base = Path(root) / scene_id
    for condition, name in (("raw", "scene.unity"), ("geometry", "ui.md"), ("full", "ui.md")):
        folder = base / "conditions" / condition
        folder.mkdir(parents=True)
        (folder / name).write_text(condition)
    private = base / "private"
    private.mkdir()
    cases = [] if classification is None else [{
        "caseId": "c1", "kind": "ghost_blocker", "culpritPath": "Canvas/A", "classification": classification}]
    (private / "ground-truth.json").write_text(json.dumps({
        "sceneId": scene_id, "preset": preset, "seed": seed or int(scene_id[1:]), "replayed": replayed, "cases": cases}))
    (private / "analyzer.json").write_text(json.dumps({"defects": [GHOST]}))


def write_run(root, scene_id, condition, defects, repeat=1, **extra):
    folder = Path(root) / f"{scene_id}__{condition}__r{repeat}"
    folder.mkdir(parents=True)
    record = {"scene": scene_id, "condition": condition, "repeat": repeat, "model": "m",
              "input_sha256": run_trials.input_hash(Path(root).parent / "scenes" / scene_id / "conditions" / condition),
              "stop_reason": "completed", "contaminated": False, "defects": defects,
              "elapsed_seconds": 2.0, "turns": 3,
              "tokens": {"input": 10, "cache_creation": 0, "cache_read": 5, "output": 2}}
    record.update(extra)
    (folder / "run.json").write_text(json.dumps(record))


class Base(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self._tmp.cleanup)
        self.root = Path(self._tmp.name)
        self.scenes, self.runs = self.root / "scenes", self.root / "runs"
        self.scenes.mkdir()
        self.runs.mkdir()


class ScoreTests(Base):
    def test_duplicate_report_counts_once(self):
        tp, fp, fn = score.match([GHOST], [GHOST, dict(GHOST)])
        self.assertEqual((len(tp), len(fp), len(fn)), (1, 0, 0))

    def test_right_object_wrong_class_is_not_a_match(self):
        tp, fp, fn = score.match([GHOST], [{"path": "Canvas/A", "class": "occlusion"}])
        self.assertEqual((len(tp), len(fp), len(fn)), (0, 1, 1))

    def test_undefined_scores_stay_none(self):
        self.assertEqual(score.metrics(0, 0, 0), {"precision": None, "recall": None, "f1": None})
        self.assertEqual(score.metrics(0, 0, 2), {"precision": None, "recall": 0.0, "f1": 0.0})

    def test_clean_scene_reports_false_alarm(self):
        write_scene(self.scenes, "s1", None, preset="CleanReference")
        write_run(self.runs, "s1", "raw", [GHOST])
        write_run(self.runs, "s1", "full", [])
        out = score.score(self.scenes, self.runs)
        self.assertEqual(out["false_alarms"]["raw"], {"runs": 1, "with_false_alarm": 1, "proportion": 1.0})
        self.assertEqual(out["false_alarms"]["full"]["proportion"], 0.0)
        self.assertIsNone(out["overall"]["full"]["f1"])

    def test_invalid_and_unreplayed_scenes_are_rejected(self):
        write_scene(self.scenes, "s1", "invalid")
        write_scene(self.scenes, "s2", replayed=False)
        for s in ("s1", "s2"):
            write_run(self.runs, s, "raw", [GHOST])
        out = score.score(self.scenes, self.runs)
        self.assertEqual(sorted(out["rejected_scenes"]), ["s1", "s2"])
        self.assertEqual(out["overall"], {})

    def test_unconfirmed_case_is_not_a_reference_defect(self):
        write_scene(self.scenes, "s1", "redundant_hit")
        write_run(self.runs, "s1", "raw", [GHOST])
        row = score.score(self.scenes, self.runs)["overall"]["raw"]
        self.assertEqual((row["tp"], row["fp"], row["fn"]), (0, 1, 0))
        self.assertEqual(row["fp_on"], {"redundant_hit": 1})

    def test_contaminated_excluded_and_timeout_scored_as_miss(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [GHOST], contaminated=True)
        write_run(self.runs, "s1", "full", None, stop_reason="timeout")
        out = score.score(self.scenes, self.runs)
        self.assertNotIn("raw", out["overall"])
        self.assertEqual(out["excluded_runs"], ["s1__raw__r1"])
        self.assertEqual(out["overall"]["full"]["fn"], 1)
        self.assertEqual(out["usage"]["full"]["stop_reasons"], {"timeout": 1})

    def test_missing_tokens_are_not_zero(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [], tokens=None)
        usage = score.score(self.scenes, self.runs)["usage"]["raw"]
        self.assertIsNone(usage["total_tokens_median"])
        self.assertEqual(usage["runs_without_tokens"], 1)

    def test_paired_interval_needs_independent_scenes(self):
        write_scene(self.scenes, "s1")
        for r in (1, 2, 3):
            write_run(self.runs, "s1", "raw", [], repeat=r)
            write_run(self.runs, "s1", "geometry", [GHOST], repeat=r)
        pair = score.score(self.scenes, self.runs)["comparisons"]["geometry - raw"]
        self.assertEqual(pair["scenes"], 1)
        self.assertEqual(pair["f1_difference"], 1.0)
        self.assertIsNone(pair["ci95"])

    def test_paired_interval_over_scenes(self):
        for s in ("s1", "s2", "s3"):
            write_scene(self.scenes, s)
            write_run(self.runs, s, "raw", [])
            write_run(self.runs, s, "geometry", [GHOST])
        pair = score.score(self.scenes, self.runs)["comparisons"]["geometry - raw"]
        self.assertEqual(pair["ci95"], [1.0, 1.0])

    def test_analyzer_scored_and_report_written(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [])
        out = score.score(self.scenes, self.runs)
        self.assertEqual(out["overall"]["analyzer"]["tp"], 1)
        score.write_outputs(out, self.root / "report")
        report = (self.root / "report" / "report.md").read_text(encoding="utf-8")
        self.assertIn("undefined", report)
        self.assertIn("CasualHud", report)

    def test_agent_error_is_listed_not_scored(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", None, stop_reason="agent_error", elapsed_seconds=0.1)
        write_run(self.runs, "s1", "raw", [GHOST], repeat=2)
        out = score.score(self.scenes, self.runs)
        self.assertEqual((out["overall"]["raw"]["tp"], out["overall"]["raw"]["fn"]), (1, 0))
        self.assertEqual(out["usage"]["raw"]["elapsed_seconds_median"], 2.0)
        self.assertEqual(out["usage"]["raw"]["stop_reasons"], {"agent_error": 1, "completed": 1})

    def test_timeout_on_clean_scene_is_not_a_correct_rejection(self):
        write_scene(self.scenes, "s1", None)
        write_run(self.runs, "s1", "raw", None, stop_reason="timeout")
        self.assertNotIn("raw", score.score(self.scenes, self.runs)["false_alarms"])

    def test_duplicate_seed_rejected(self):
        write_scene(self.scenes, "s1", seed=4)
        write_scene(self.scenes, "s2", seed=4)
        self.assertEqual(list(score.score(self.scenes, self.runs)["rejected_scenes"]), ["s2"])

    def test_run_on_changed_scene_ignored(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [GHOST], input_sha256="old")
        out = score.score(self.scenes, self.runs)
        self.assertEqual(out["stale_runs"], ["s1__raw__r1"])
        self.assertNotIn("raw", out["overall"])

    def test_models_are_not_pooled(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [])
        write_run(self.runs, "s1", "full", [], model="other")
        with self.assertRaises(ValueError):
            score.score(self.scenes, self.runs)

    def test_comparison_uses_matched_repeats_only(self):
        write_scene(self.scenes, "s1")
        write_run(self.runs, "s1", "raw", [GHOST])
        for r, found in ((1, [GHOST]), (2, []), (3, [])):
            write_run(self.runs, "s1", "geometry", found, repeat=r)
        pair = score.score(self.scenes, self.runs)["comparisons"]["geometry - raw"]
        self.assertEqual((pair["f1_difference"], pair["unpaired_runs"]), (0.0, 2))


FAKE = r"""
import json, sys, time, pathlib
mode = sys.argv[1]
prompt = sys.stdin.read()
files = sorted(p.name for p in pathlib.Path('.').rglob('*') if p.is_file())
if mode == 'timeout':
    time.sleep(30)
path = {'outside': str(pathlib.Path.home() / 'secret.md'), 'parent': '../x.md'}.get(mode, files[0])
print(json.dumps({'type': 'assistant', 'message': {'content': [
    {'type': 'tool_use', 'name': 'Read', 'input': {'file_path': path}}]}}))
answer = 'I could not tell.' if mode == 'bad' else 'Here:\n```json\n{"defects":[{"path":"Canvas/A","class":"ghost_blocker"}]}\n```\nDone {ok}.'
final = {'type': 'result', 'result': answer, 'num_turns': 2, 'files': files}
if mode != 'nousage':
    final['usage'] = {'input_tokens': 7, 'cache_creation_input_tokens': 1, 'cache_read_input_tokens': 3, 'output_tokens': 4}
print(json.dumps(final))
sys.exit(3 if mode == 'crash' else 0)
"""


class RunnerTests(Base):
    def run_mode(self, mode, timeout=20):
        write_scene(self.scenes, "s1")
        fake = self.root / "fake.py"
        fake.write_text(FAKE)
        return run_trials.run_trial(self.scenes / "s1", "geometry", 1, self.runs, "m",
                                    [sys.executable, str(fake), mode], timeout)

    def test_success_records_everything(self):
        r = self.run_mode("ok")
        self.assertEqual((r["stop_reason"], r["defects"], r["turns"]), ("completed", [GHOST], 2))
        self.assertEqual(r["tokens"], {"input": 7, "cache_creation": 1, "cache_read": 3, "output": 4})
        self.assertFalse(r["contaminated"])
        self.assertGreater(r["elapsed_seconds"], 0)
        folder = self.runs / "s1__geometry__r1"
        self.assertEqual(json.loads((folder / "run.json").read_text()), r)
        self.assertEqual([p.name for p in (folder / "input").iterdir()], ["ui.md"])
        final = json.loads((folder / "transcript.jsonl").read_text().splitlines()[-1])
        self.assertEqual(final["files"], ["ui.md"])

    def test_timeout(self):
        r = self.run_mode("timeout", timeout=1)
        self.assertEqual((r["stop_reason"], r["defects"], r["tokens"]), ("timeout", None, None))

    @unittest.skipUnless(os.name == "nt", "launcher scripts are a Windows case")
    def test_timeout_stops_children_of_a_launcher(self):
        script = self.root / "sleep.py"
        script.write_text("import time; time.sleep(15)")
        launcher = self.root / "agent.cmd"
        launcher.write_text(f'@"{sys.executable}" "{script}"\n')
        start = time.monotonic()
        _, _, code = run_trials.run_agent([str(launcher)], "", self.root, 1)
        self.assertIsNone(code)
        self.assertLess(time.monotonic() - start, 8)

    def test_audit_of_globs_and_paths(self):
        inside = [("Read", {"file_path": "ui.md"}), ("Read", {"file_path": str(self.root / "ui.md")}),
                  ("Glob", {"pattern": "**/*.md"}), ("Grep", {"pattern": "/a|..", "glob": "*.md"}),
                  ("Read", {"file_path": f"/home/u/.claude/projects/-tmp-{self.root.name.replace('_', '-')}/x/tool-results/1.txt"})]
        self.assertEqual(run_trials.outside_paths(inside, self.root), [])
        for bad in ("/milfoy-ui/**/ground-truth.json", "~/**", "{../*,x}", "../**"):
            self.assertEqual(run_trials.outside_paths([("Glob", {"pattern": bad})], self.root), [bad])
        self.assertEqual(run_trials.outside_paths([("Read", {"file_path": "~/x.md"})], self.root), ["~/x.md"])

    def test_resume_retries_errors_and_refuses_new_settings(self):
        write_scene(self.scenes, "s1")
        fake = self.root / "fake.py"
        fake.write_text(FAKE)

        def main(mode, *extra):
            argv = ["run_trials", "--scenes", str(self.scenes), "--out", str(self.runs), "--model", "m",
                    "--conditions", "raw", "--repeats", "1", *extra, "--agent", sys.executable, str(fake), mode]
            with unittest.mock.patch.object(sys, "argv", argv), contextlib.redirect_stdout(io.StringIO()), \
                    contextlib.redirect_stderr(io.StringIO()):
                run_trials.main()

        record = self.runs / "s1__raw__r1" / "run.json"
        main("crash")
        first = json.loads(record.read_text())["started_at"]
        main("crash")
        self.assertNotEqual(json.loads(record.read_text())["started_at"], first)
        with self.assertRaises(SystemExit):
            main("crash", "--timeout", "5")

    def test_malformed_answer(self):
        r = self.run_mode("bad")
        self.assertEqual((r["stop_reason"], r["defects"]), ("invalid_answer", None))

    def test_crash(self):
        self.assertEqual(self.run_mode("crash")["stop_reason"], "agent_error")

    def test_missing_usage_is_null(self):
        self.assertIsNone(self.run_mode("nousage")["tokens"])

    def test_outside_read_contaminates(self):
        self.assertTrue(self.run_mode("outside")["contaminated"])

    def test_parent_read_contaminates(self):
        self.assertTrue(self.run_mode("parent")["contaminated"])

    def test_prompt_does_not_leak_labels(self):
        text = run_trials.PROMPT.read_text(encoding="utf-8").lower()
        for word in ("milfoy", "inject", "seed", "preset"):
            self.assertNotIn(word, text)


if __name__ == "__main__":
    unittest.main()
