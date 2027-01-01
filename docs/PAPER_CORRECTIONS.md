# Paper corrections

Status of each item in `Milfoy_Review_4_Me.docx`. The manuscript is not in this repository, so nothing here has been
applied to it.

## Withdraw first

The reported results were simulated (see [BENCHMARK_RESULTS.md](BENCHMARK_RESULTS.md)). Remove from the abstract, §4.2,
§6 and anywhere else: every token, time, turn, precision, recall and F1 value, every percentage derived from them, the
results table and the text chart. This replaces several of the review's suggestions:

- **M09:** do not use the suggested sentence. It calls the figures a "reported comparison". Delete the original sentence.
- **m01, m02, m03, m04, m07:** obsolete. The table and chart they correct are removed.
- **M06, §1.2:** remove the 300-token and 15,000-30,000-token figures. Neither has a recorded source.

## Ready to use

**M07, §3.2.** The review's wording says the upper element must be non-interactable. The analyzer does not check that. Use:

> The analyzer flags a potential occlusion when the rectangle of an interactive element overlaps that of an active,
> visible, raycast-enabled element drawn above it, excluding its own descendants. This geometric test alone cannot
> establish whether the intended control receives the event.

**Taxonomy, missing sprite.** The analyzer labels any raycast-enabled Image without a sprite a ghost blocker. Unity draws such
an image as a solid rectangle, so it is not invisible. Describe it as a configuration warning. Zero-size elements have a
separate check and are skipped by the overlap test.

**M10, §6.** Use the review's text as written.

**M12, abstract.** "a Unity uGUI inspection framework for developers and coding agents"

**M13, abstract.** Use "whose exported description refreshes when the scene is saved". The review's shorter wording would also
cover the viewport, which updates between saves.

**M14, before §6.** Use the review's text as written.

**M15, §1.3.** The design now has three conditions:

> Agent comparison. We compare token use, time to diagnosis and defect localization under three input conditions: raw Unity
> scene files, a geometric description, and the same description with Milfoy's diagnostics.

**m06, m08 and section 6 of the review.** Apply as written, except Table 1, which waits for new results.

**Analyzer result, §6.** Measured on 40 scenes; see [BENCHMARK_RESULTS.md](BENCHMARK_RESULTS.md#analyzer-alone):

> Without an agent, the analyzer located all 80 click-confirmed defects in 40 synthetic scenes but also raised 295 false
> alarms (precision 0.213). The scenes contain only defect classes the analyzer was designed to detect, so recall
> on other defects is unknown.

## If submitted before new runs

Present the agent comparison as a proposed protocol in the future tense, with no observed performance. The analyzer
result above can be reported.

## Waiting for evidence

| Issue | Needed | Source |
| --- | --- | --- |
| M01 | Runs in all three conditions (the analyzer alone is done) | `report.md`, archived `input/` folders |
| M02 | Done: replayed clicks for 40 scenes | `ground-truth.json` per scene |
| M03 | Scene counts, seeds, model, prompt, order, repeats | `report.md`, `runs/manifest.json` |
| M04 | Elapsed time; call it "time to diagnosis" | `run.json` |
| M05 | Editor profile | `BenchmarkTrials/profile.json` |
| M06 | Token categories and export stage times | `run.json`, `profile.json` |
| M08 | TP, FP and FN by condition, tier and class | `report.md`, `results.csv` |

## Needs the author

- **M11:** prior work on visual inspection, UI diagnostics and agent context reduction.
- **m05:** full author names, order and affiliations.
- **References:** identify or remove entries 2 and 4; complete the Unity and Apple entries; cite the NASA-TLX source.
- **User study:** ethics review, consent, data handling and sample justification before recruitment.
