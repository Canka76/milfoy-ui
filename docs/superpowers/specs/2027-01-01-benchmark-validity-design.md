# Benchmark validity redesign

Status: approved 2027-01-01. Source: `Milfoy_Review_4_Me.docx` (issue IDs below refer to it).

## Intent

Make the benchmark able to support a paper. The published figures (18,040 vs 1,070 tokens,
79.5 vs 4.7 s, F1 0.667 vs 1.000) were produced by formulas in `tools/run_benchmark_trial.ps1`,
which also copied ground-truth paths into the Milfoy record. The author confirmed no real logs exist.

## Goals

1. Remove the simulation path and every claim derived from it (M09). Missing trial records are an error.
2. Generate varied scenes from the seed, with neutral object names and no injection labels in any
   agent-visible file. Include benign overlays, valid child labels and intentional modals as controls (M01, M02, M03).
3. Save each generated scene so the raw-scene condition has a real file to read (M01).
4. Replay clicks through Unity's event system before injection, after injection and after reversal.
   Record scene, target, coordinates, expected recipient and observed recipient. Classify each case as
   confirmed failure, redundant hit, configuration warning or intentional block (M02).
5. Compare three agent inputs on the same scenes: raw scene, geometry only, full Markdown export.
   Score the analyzer alone on the same cases. No JSON in the Markdown conditions (M01).
6. Log real runs: model, prompt, tools, order, repetition, stop reason, timestamps, token categories (M03, M04, M06).
7. Score object and class matches. Report TP, FP and FN by condition, tier and class. Leave undefined
   scores undefined; report the false-alarm proportion for clean scenes (M08).
8. Measure managed allocation, retained memory, CPU time and save time per workload (M05, M06).
9. Draft manuscript corrections from measured results only.

## Non-goals

- The 20-person workload study, and autonomous repair. Both stay prospective.
- New viewport features.

## Anti-goals

- Any generated, estimated or defaulted value that can be mistaken for a measurement.
- Ground truth derived from Milfoy's own flags.

## Constraints

- Unity 6000.7.0a2, not installed on the current workstation. Click replay, profiling and scene
  generation cannot be claimed as working until run there.
- Layout must be settled before blockers are positioned and before clicks are replayed.
- The manuscript is not in the repository; goal 9 needs it.

## Approaches

- **Redesign the benchmark (chosen).** Supports the attribution and functional claims; needs new runs.
- **Reconstruct the reported results.** Cheapest, but ruled out: there are no logs.
- **Reword the paper as a proposal.** Honest and quick, but leaves M01 and M02 unanswered. Remains the
  fallback if the runs do not happen.

## Left to the builder

File layout, log format, scene variation ranges, and agent runner implementation.
