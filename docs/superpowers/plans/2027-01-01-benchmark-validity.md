# Benchmark Validity Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Replace the simulated benchmark with one that verifies defects by clicking and records real agent runs.

**Architecture:** Unity generates scenes, exports three agent inputs, and replays clicks in Play Mode to label each case. A stdlib Python runner executes agents in isolated workspaces and a separate scorer reads only logs and verified labels. The C# evaluator and PowerShell simulator are removed.

**Tech Stack:** Unity 6000.7.0a2, uGUI, NUnit; Python 3 standard library.

**Spec:** `docs/superpowers/specs/2027-01-01-benchmark-validity-design.md`

## Global Constraints

- No generated, estimated or defaulted value may pass for a measurement: absent data is `null`, undefined scores are `null`.
- Labels come from click replay, never from Milfoy flags.
- No defect names, seeds, presets or counts in agent-visible files.
- `CHANGELOG.md` is managed by release-please; do not edit it.

## Review Focus

- A scene whose target is not clickable before injection: reject it, do not score it.
- An agent reading outside its workspace: mark the run contaminated and exclude it.
- A timeout or malformed answer: keep the run, score it as no predictions, report the count.
- The same defect reported twice: count it once.
- A clean scene: precision, recall and F1 undefined; false alarm reported.

## Data layout

```
<out>/scene_0001/conditions/{raw/scene.unity,geometry/ui.md,full/ui.md}
<out>/scene_0001/private/{ground-truth.json,analyzer.json}
<runs>/<scene>__<condition>__r<k>/{run.json,transcript.jsonl,stderr.txt,input/}
```

`ground-truth.json`: `sceneId, preset, seed, unityVersion, totalElements, screenWidth, screenHeight, replayed, cases[]`.
Case: `caseId, kind, culpritPath, component, property, injectedValue, cleanValue, intendedPath, intentional, click{X,Y}, outside{X,Y}, before, injected, reverted, outside` (each observation has `recipient, topHit`), `classification`.
Kinds: `ghost_blocker, occlusion, canvas_group_block, missing_sprite, nested_label, benign_overlay, modal`.
Classifications: `confirmed_failure, redundant_hit, configuration_warning, intentional_block, no_effect, invalid`.
Answer: `{"defects":[{"path":"...","class":"ghost_blocker|occlusion|canvas_group_block"}]}`.

### Task 1: Scorer — `tools/benchmark/score.py`, `tools/benchmark/test_benchmark.py`

Produces `match(reference, predicted) -> (tp, fp, fn)` on `(path, class)` sets, `metrics(tp, fp, fn) -> dict`, `score(scenes_dir, runs_dir) -> dict`, CLI writing `results.json`, `results.csv`, `report.md`.

- [ ] Failing tests: duplicates, wrong class, undefined scores, clean false alarm, invalid and unreplayed scenes rejected, paired bootstrap resamples scenes.
- [ ] Implement; `python -m unittest discover -s tools/benchmark` passes.

### Task 2: Runner — `tools/benchmark/run_trials.py`, `tools/benchmark/prompt.md`

Produces `parse_transcript(text) -> dict`, `parse_answer(text) -> list | None`, `outside_paths(transcript, workspace) -> list`, `run_trial(...) -> dict`.

- [ ] Failing tests with a fake agent process: success, prose around JSON, timeout, malformed answer, outside read, missing usage stays `null`, private files never copied.
- [ ] Implement; same command passes.

### Task 3: Unity scenes and labels — `Editor/Benchmark/`

`UICaseClassifier.Classify(kind, intentional, expected, before, injected, topHit, reverted) -> string` (no Unity types), `UISyntheticSceneGenerator.Generate(config, seed, out groundTruth)`, `UIBenchmarkExporter.Export(...)`, `UIInteractionReplay.Begin(groundTruth, onDone)`, `UIBenchmarkBatch.Run(preset, seedStart, seedCount, outDir, onDone)`.

- [ ] Tests: classifier table, determinism, distinct layouts across seeds, neutral names, culprit overlaps intended button, geometry export carries no flag text.
- [ ] Remove `UIBenchmarkEvaluator.cs`, `EvaluateBenchmark`, `tools/run_benchmark_trial.ps1`; rewire CLI, window, `AutoTestRunner`.
- [ ] Compile against Unity reference assemblies; run in Unity when available.

### Task 4: Profiler — `Editor/Benchmark/UIBenchmarkProfiler.cs`

- [ ] Time collect, analyze, serialize and write separately; sample idle and viewport frames; write raw samples with editor version, hardware and warm-up.

### Task 5: Claims and paper text

- [ ] Remove simulated and unmeasured claims from both READMEs, `AGENTS.md`, `docs/`, and launch templates; rewrite `docs/BENCHMARK_RESULTS.md` as a withdrawal notice plus protocol.
- [ ] `docs/PAPER_CORRECTIONS.md`: each review ID as usable now, corrected, or blocked on a named measurement.
- [ ] `git grep` for the withdrawn figures returns only the withdrawal notice, corrections file, specs, plans and `CHANGELOG.md`.
