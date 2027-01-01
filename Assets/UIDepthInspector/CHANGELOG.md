# Changelog

All notable changes to this project will be documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).
This project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.3.0](https://github.com/Canka76/milfoy-ui/compare/v0.2.1...v0.3.0) (2027-01-01)


### Features

* **benchmark:** verify labels by click and run real agents ([88f0650](https://github.com/Canka76/milfoy-ui/commit/88f0650830f3e0d88e79ef6567bb6b9dd97ffec8))
* **export:** list every canvas in the report header ([041d3bf](https://github.com/Canka76/milfoy-ui/commit/041d3bf6f873a750c4805141e5bb6b9484f16026))


### Bug Fixes

* **benchmark:** withdraw simulated results ([e8c3275](https://github.com/Canka76/milfoy-ui/commit/e8c327539a0897a6623f2d2a0bcd5c81a95e2a1e))
* **diagnostics:** correct scaled rects and group transparency ([e4af453](https://github.com/Canka76/milfoy-ui/commit/e4af453aa1c1976b0de36de700aa94b9104e0b36))

## [0.2.1](https://github.com/Canka76/milfoy-ui/compare/v0.2.0...v0.2.1) (2026-10-27)


### Bug Fixes

* **cli:** provide FindObjectsSortMode overload to FindObjectsByType ([98e1d16](https://github.com/Canka76/milfoy-ui/commit/98e1d16d14f6c4407ac9a335d7b4a5abb5e4a7b3))

## [0.2.0](https://github.com/Canka76/milfoy-ui/compare/v0.1.0...v0.2.0) (2026-09-19)


### Features

* **benchmark:** add CLI entrypoints, trial runner script, and documentation ([06de0c4](https://github.com/Canka76/milfoy-ui/commit/06de0c44aed19e4151f5a1ac62996432e11771ae))
* **benchmark:** add preset configs and UISyntheticSceneGenerator with clean teardown ([dcd8ac9](https://github.com/Canka76/milfoy-ui/commit/dcd8ac9c89a3953fc5c0ddbb6068796920dc9d92))
* **benchmark:** add UIBenchmarkGroundTruth models and JSON serialization ([50b91cb](https://github.com/Canka76/milfoy-ui/commit/50b91cbb84f74e65a61be43d27671a7a3494032e))
* **benchmark:** add UIBenchmarkWindow Editor GUI and toolbar integration ([2d67285](https://github.com/Canka76/milfoy-ui/commit/2d67285e2c2a1e049e1fb363272e2b1ccc10babd))
* **benchmark:** implement UIBenchmarkEvaluator and comparative report formatting ([b480314](https://github.com/Canka76/milfoy-ui/commit/b480314cc2813aefbe5797f0374d29c9666dd268))
* **benchmark:** verify all 5 anomaly types in generator and diagnostic analyzer ([8154532](https://github.com/Canka76/milfoy-ui/commit/815453298fe2b3020ade9fa1826bbfa787002a27))
* **diagnostics:** add spatial occlusion analysis and zero-gc lookups ([d8bdeec](https://github.com/Canka76/milfoy-ui/commit/d8bdeecd0947a1a971047614f2dd1ca7b9784781))
* **export:** add token-optimized AI exporters and CLI dump modes ([f5d8183](https://github.com/Canka76/milfoy-ui/commit/f5d81838d55e4d084f7bd232e56763bcd60771d7))
* **export:** add zero-overhead scene-saved auto-exporter ([0ceab9a](https://github.com/Canka76/milfoy-ui/commit/0ceab9a914b5a23f122bb025b1a82ec7b440f5ba))
* **ui:** refine depth inspector window and viewport styling ([a34fcb3](https://github.com/Canka76/milfoy-ui/commit/a34fcb3c49dd71a659f71dd1e943b93aca6b6825))


### Bug Fixes

* **benchmark:** ensure UIDepthInspectorWindow is open before setting Selection in InspectInViewport ([f9bfa15](https://github.com/Canka76/milfoy-ui/commit/f9bfa15419f5b3159aafd5fd1a04efc37d8104d1))
* **benchmark:** flush static UIRenderTreeCollector state in test teardown ([ad9e3c6](https://github.com/Canka76/milfoy-ui/commit/ad9e3c636e2f95153f046e7d056d0c16ae7ec480))
* **benchmark:** integrate System.Random for procedural card count and set HideAndDontSave on default sprite ([232787a](https://github.com/Canka76/milfoy-ui/commit/232787a566cbd151422d20e899c6b105205cc40b))
* **benchmark:** refine evaluator path matching and unify delta formatting in markdown report ([1661ed5](https://github.com/Canka76/milfoy-ui/commit/1661ed5f4b742a598ccae88778d2db06306f15af))
* **benchmark:** register BenchmarkResult_Serialization test in AutoTestRunner ([4f96695](https://github.com/Canka76/milfoy-ui/commit/4f9669503c7e9c3ea2adfd4ff1ad77d6b1c0a5d3))
* **benchmark:** tolerate Unity domain unload exit code when report artifacts exist ([df83476](https://github.com/Canka76/milfoy-ui/commit/df83476a1dc3ff8a6363d39d4ccbb47abeb029ac))

## [0.1.0] - 2026-09-19

> **Withdrawn (2027-01-01):** the token reduction and precision/recall figures below came from a simulation, not agent
> runs. The idle overhead, zero-allocation and "<300 tokens" claims were never backed by recorded measurements. See
> [the benchmark page](https://github.com/Canka76/milfoy-ui/blob/main/docs/BENCHMARK_RESULTS.md).

### Added
- **Interactive 3D Exploded Viewport**:
  - Projects flat 2D uGUI Canvases into an interactive 3D layered scene using `PreviewRenderUtility`.
  - Configurable depth separation slider (Z-axis layer spacing).
  - Orbit, pan, and zoom camera controls supporting both perspective and orthographic projections.
  - Solo element isolation mode (`Double Click` / `Space`) with background layer dimming.
  - Visual front and back orientation indicators in 3D viewport space.
- **Real-Time UI Diagnostic Analyzer**:
  - Zero-allocation inspection loop tagging UI defects.
  - Ghost blocker detection for invisible graphics (`alpha == 0` or transparent color) with active `raycastTarget`.
  - Missing sprite detection on `Image` components and zero-size rect detection.
  - Nested label raycast trap detection on child `Text` or `TextMeshProUGUI` inside buttons.
  - `CanvasGroup` transparency and raycast inheritance analysis.
- **Spatial Occlusion Analysis**:
  - C# 2D screen-space touch intersection engine.
  - Detects overlapping sibling layers and multi-Canvas sorting order conflicts.
  - Computes exact pixel overlap metrics for touch-stealing occluders.
- **Passive AI Diagnostic Cache**:
  - Event-driven auto-exporter hooked into `EditorSceneManager.sceneSaved`.
  - Generates token-optimized `.milfoy/ui-context.md` (<300 tokens) and structured `.milfoy/ui-context.json` with deterministic `fixAction` payloads.
  - 0% idle CPU and RAM overhead with zero open ports or background polling.
- **UI Benchmark Lab**:
  - In-Editor window (`Tools > Milfoy > Benchmark Lab`) for deterministic procedural uGUI generation.
  - 5 defect injection categories across 4 complexity presets (`CleanReference`, `CasualHud`, `DeepProduction`, `ChaoticStress`).
  - Automated dual-agent performance evaluation suite (`tools/run_benchmark_trial.ps1`).
  - Empirical verification demonstrating -94.2% token reduction and 100% precision/recall.
- **Visual Enhancements & Customization**:
  - Per-element custom color picker with `SessionState` persistence.
  - Neon corner bracket selection highlighting with dimming for non-selected layers.
  - Bi-directional 3-way selection synchronization between 3D Viewport, Hierarchy, and Draw-Order Stack List.
- **Headless Batchmode CLI**:
  - `UIDepthInspectorCLI.DumpContext` for headless context extraction in CI/CD.
  - `UIDepthInspectorCLI.GenerateBenchmark` and `EvaluateBenchmark` for unattended challenge trials.
- **Comprehensive Test Suite**:
  - 30 automated unit tests registered in `AutoTestRunner.cs` covering render collection, sorting orders, depth placement, anomaly diagnostics, and CLI pipelines.
