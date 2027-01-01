<p align="center">
  <img src="https://raw.githubusercontent.com/Canka76/milfoy-ui/main/.github/assets/logo.png" alt="milfoy-ui logo" width="140"/>
</p>

<h1 align="center">milfoy-ui</h1>

<p align="center">
  <b>Interactive 3D Exploded Viewport & AI Diagnostic Engine for Unity uGUI</b>
</p>

<p align="center">
  <a href="https://unity.com"><img src="https://img.shields.io/badge/Unity-6000.0%2B%20%7C%202022.3%2B-blue.svg?logo=unity" alt="Unity 6000.0+ | 2022.3+"/></a>
  <a href="https://package.openupm.com"><img src="https://img.shields.io/npm/v/com.canka.milfoy-ui?label=openupm&registry_uri=https://package.openupm.com" alt="OpenUPM"/></a>
  <a href="LICENSE.md"><img src="https://img.shields.io/badge/License-MIT-green.svg" alt="MIT License"/></a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/Canka76/milfoy-ui/main/.github/assets/banner.gif" alt="milfoy-ui banner" width="100%"/>
</p>

---

## 📖 Overview

**milfoy-ui** is a Unity Editor tool and AI diagnostic engine that transforms flat, tangled 2D uGUI Canvases into an interactive 3D exploded viewport—while simultaneously equipping AI coding agents (Cursor, Claude, Copilot, Antigravity) with compact UI diagnostics.

### 🎮 For Game Developers: Visual 3D Exploded Inspection
Stop guessing why a button is unclickable, which invisible overlay is intercepting touches, or how nested Canvases are sorted. Milfoy separates your UI elements along the Z-axis in an intuitive 3D camera view with real-time diagnostic flags, spatial occlusion heatmaps, and bi-directional 3-way selection synchronization.

### 🤖 For AI Coding Agents: Diagnostic Snapshot on Save
Whenever you save a scene in Unity, Milfoy writes hierarchy bounds, raycast blockers and potential screen-space occlusions to `.milfoy/ui-context.md` and `.json`, so an agent can read them instead of parsing the `.unity` YAML. The files describe the last save, not unsaved changes.

---

## 🧪 Benchmark Status

Earlier versions of this page reported token, time and accuracy gains. Those figures were simulated and have been withdrawn. The replacement benchmark verifies defects with replayed clicks and records real agent runs. So far only the analyzer has been measured: on 40 synthetic scenes it found all 80 confirmed defects but also raised 295 false alarms (21.3% precision). No agent comparison has been published. See [the results and protocol](https://github.com/Canka76/milfoy-ui/blob/main/docs/BENCHMARK_RESULTS.md).

---

## ✨ Key Capabilities & Features

### 🔍 1. Interactive 3D Exploded Viewport
- **Z-Axis Layer Separation**: Smoothly spread UI layers along the depth axis using the **Layer Spacing (Z)** slider to inspect exact draw ordering.
- **Intuitive Camera Navigation**: Orbit (`Left Drag` or `Alt + Drag`), Pan (`Middle Drag`), and Zoom (`Scroll Wheel`) in perspective or orthographic modes.
- **Solo Mode (`Double Click` / `Space`)**: Isolate a single element in 3D while temporarily dimming the rest of the hierarchy.
- **Front / Back Orientation Badges**: Immediate visual indicators identifying Canvas front vs. back orientation in 3D space.

### ⚠️ 2. Real-Time Diagnostic Badges
- **Ghost Blocker Detection**: Instantly flags invisible elements (`alpha == 0` or transparent graphic) that have `raycastTarget = true` blocking clicks.
- **Spatial Occlusion Analysis**: Computes 2D screen-space touch intersections between overlapping Canvases and interactive buttons directly in C#, tagging occluders with `DiagnosticFlags.OcclusionBlocker` and providing exact pixel overlaps.
- **Missing Sprites & Zero-Size Rects**: Spots broken sprite references and `0x0` dimensions acting as active raycast targets.
- **Nested Label Raycasts**: Detects redundant `raycastTarget = true` on child `Text` or `TextMeshProUGUI` components inside buttons.
- **CanvasGroup Transparency Traps**: Identifies `alpha = 0` or non-interactable `CanvasGroup` components that still block raycasts.

### 🎨 3. Custom Color Coding & Neon Selection Glow
- **Session-Persistent Color Coding**: Assign distinct colors to specific UI elements via inline color pickers with `SessionState` persistence.
- **Neon Corner Brackets**: High-visibility glowing selection frame around the active UI element.
- **Background Layer Dimming**: Non-selected layers gently dim to spotlight the focused element in deep hierarchies.

### 🔄 4. Bi-Directional 3-Way Synchronization
- Seamless selection sync between **3D Viewport ↔ Unity Hierarchy ↔ Draw-Order Stack List**.
- Selecting an item in any view automatically updates the selection across all views in real time.

### 🧪 5. UI Benchmark Lab (`Tools > Milfoy > Benchmark Lab`)
- **Seeded UI Generator**: Builds varied uGUI scenes with neutral object names, injected changes, and harmless look-alikes.
- **Click-Verified Labels**: Replays each button click before a change, with it, and after it is undone.
- **Agent Trials**: `tools/benchmark/` runs real agents on three matched inputs and scores them.

---

## 🚀 Quick Start & Installation

### Option A: Install via OpenUPM (Recommended)
```bash
openupm add com.canka.milfoy-ui
```

### Option B: Install via Unity Package Manager (Git URL)
1. Open the Unity Editor.
2. Navigate to **Window > Package Manager**.
3. Click the **`+`** icon in the top-left and select **Add package from git URL...**.
4. Enter:
   ```text
   https://github.com/Canka76/milfoy-ui.git?path=/Assets/UIDepthInspector
   ```

### Usage
1. Open the inspector via the Unity menu:
   - **`Window > UI > UI 3D Depth Inspector`** (or **`Tools > Milfoy > UI 3D Depth Inspector`**).
2. Select any GameObject in your Canvas hierarchy.
3. Adjust the **Layer Spacing (Z)** slider in the toolbar to spread out the UI hierarchy in 3D.
4. Click any UI element in the 3D viewport, stack list, or Hierarchy window to inspect properties and diagnostic badges.

---

## 🎮 Controls & Keyboard Cheatsheet

| Input | Action |
|---|---|
| **Left Mouse Drag** (or **Alt + Left Drag**) | Orbit 3D camera around the Canvas center |
| **Alt + Left Drag** / **Middle Mouse Drag** | Pan viewport camera |
| **Scroll Wheel** | Zoom camera in / out |
| **Left Click** | Select UI element (synchronized across Viewport, Hierarchy, and Stack List) |
| **`F`** | **Frame Selected**: Centers camera on the currently selected UI element |
| **`Escape`** | **Exit Solo Mode**: Returns to full Canvas view from isolated element mode |

---

## 🏗️ Architecture

- **Pooled Tree Collection**: `UIRenderTreeCollector` traverses the uGUI render hierarchy with reusable lists to reduce allocations.
- **Dirty-Checking Cache**: `UIRenderTreeCache` avoids re-collecting trees when Canvas transform hierarchies are stable.
- **Passive Event-Driven Exporter**: `UIAIContextAutoExporter` listens to `EditorSceneManager.sceneSaved` to maintain `.milfoy/ui-context.*` without background threads, HTTP servers, or polling loops.
- **Native Unlit Diagnostic Shaders**: Fast custom shader (`UIQuadDiagnostic.shader`) renders diagnostic stripes and highlights in a single pass.
- **Zero Player Overhead**: The entire package compiles strictly in Editor assemblies (`Editor/`). Zero bytes and zero scripts are included in standalone player builds.

---

## 🤖 Headless Batchmode CLI (CI / CD)

Milfoy provides parameterless batchmode entry points for automated workflows:

```bash
# Dump compact AI context
Unity.exe -batchmode -quit -projectPath . \
  -executeMethod UIDepthInspector.Editor.Export.UIDepthInspectorCLI.DumpContext \
  -dumpFormat md \
  -dumpMode anomalies \
  -dumpOutput "ui-context.md"

# Generate click-verified benchmark scenes (no -quit: the editor enters Play Mode, then exits)
Unity.exe -batchmode -projectPath . \
  -executeMethod UIDepthInspector.Editor.Export.UIDepthInspectorCLI.GenerateBenchmark \
  -benchmarkPreset ChaoticStress -benchmarkSeed 1 -benchmarkSeedCount 10 \
  -benchmarkOutDir "BenchmarkTrials/scenes"
```

---

## 🌟 Community, Support & Contributing

- **Star on GitHub**: If Milfoy saves you time debugging uGUI, consider giving us a star on [GitHub](https://github.com/Canka76/milfoy-ui)!
- **Contributing**: We welcome bug reports, feature requests, and PRs. Check out [CONTRIBUTING.md](CONTRIBUTING.md) to get started.
- **OpenUPM**: Milfoy is fully available on OpenUPM for instant package integration.


## 📄 License

This project is licensed under the **MIT License**. See [LICENSE.md](LICENSE.md) for details.
