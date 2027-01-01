# Milfoy Benchmark

## Status: no results yet; earlier figures withdrawn

Figures published here before 2027 (for example 18,040 vs 1,070 tokens, 79.5 vs 4.7 s, F1 0.667 vs 1.000)
were not measurements. When no run record existed, the trial script computed tokens and time from the number of
injected defects, copied the correct answers into the Milfoy record, and added a false positive to the baseline.
No agent was run. Do not cite those figures. Version 0.2.1 and its changelog still contain them.

## What is measured

Each scene is given to the same agent in three forms. Each run sees one form and nothing else.

| Condition | Agent sees |
| --- | --- |
| `raw` | The saved `.unity` scene |
| `geometry` | Markdown table of elements: draw order, path, components, rectangle, alpha, raycast settings, text |
| `full` | The same table plus Milfoy's diagnostics and suggested fixes |

`geometry - raw` estimates the effect of representation. `full - geometry` estimates the effect of supplying
diagnostics. Milfoy's analyzer is also scored alone, without an agent.

## Labels

Each case targets one button. In Play Mode the same point is clicked through Unity's event system before the
change, with it, and after it is undone.

| Classification | Meaning |
| --- | --- |
| `confirmed_failure` | The click is lost with the change and returns after reversal. Only these count as defects. |
| `intentional_block` | A modal dialog covers the button by design |
| `redundant_hit` | Another object is hit first, but the button still fires |
| `configuration_warning` | A missing sprite, with the button unaffected |
| `no_effect` | The button is unaffected |
| `invalid` | The button did not work before the change or after reversal. The scene is rejected. |

Every scene, including clean ones, contains a harmless overlay, a modal dialog, and click-receiving or invisible
objects that cover nothing.

## Run it

Unity 6000.7.0a2 and Python 3. Do not pass `-quit` or `-nographics` when generating scenes.

```bash
# 1. Scenes: repeat for CleanReference, CasualHud, DeepProduction and ChaoticStress
Unity.exe -batchmode -projectPath . \
  -executeMethod UIDepthInspector.Editor.Export.UIDepthInspectorCLI.GenerateBenchmark \
  -benchmarkPreset CasualHud -benchmarkSeed 1 -benchmarkSeedCount 10 \
  -benchmarkOutDir BenchmarkTrials/scenes

# 2. Agent runs (Claude Code 2.1.248+ by default; interrupted batches resume)
python tools/benchmark/run_trials.py --scenes BenchmarkTrials/scenes --out BenchmarkTrials/runs \
  --model <exact model id> --repeats 3

# 3. Scores
python tools/benchmark/score.py --scenes BenchmarkTrials/scenes --runs BenchmarkTrials/runs \
  --out BenchmarkTrials/report
```

Overhead: `Tools > Milfoy > Profile Overhead` writes raw samples to `BenchmarkTrials/profile.json`. The
`UIDepthInspectorCLI.ProfileOverhead` batch entry point covers the save-time stages only.

## Scoring rules

- A prediction matches when object path and defect class both match. Duplicates count once.
- Counts are pooled before scores are computed. A zero denominator gives an undefined score.
- Timeouts and unreadable answers count as no predictions. Agent errors are outages: reported, retried, not scored.
- False-alarm proportions use answered runs; time and token medians use completed runs.
- Runs from different models are never pooled. Repeated preset and seed pairs, and runs on changed scenes, are rejected.
- Runs that used a file tool outside their workspace are excluded and listed.
- Differences use scene and repeat pairs present in both conditions. Intervals resample whole scenes.
- Time runs from agent process start to exit. It ends at a diagnosis, not a tested repair.
- Tokens are the agent's reported input, cache creation, cache read and output counts.

## Limits

- Scenes are synthetic. Size, nesting and defect count vary together across presets.
- Blockers are axis-aligned images on overlay canvases. Masks, rotation, camera and world-space canvases are not covered.
- The diagnostics describe the last save and carry no timestamp, so an agent cannot tell that they are stale.
- `full` is not the shipped `.milfoy/ui-context.md`: it adds the geometry table so that it matches `geometry`.
