using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UIDepthInspector.Editor.Core;
using UIDepthInspector.Editor.Diagnostics;
using UIDepthInspector.Editor.Export;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>
    /// Records raw samples; it draws no conclusions. Stage workloads time the save-time export on each preset.
    /// Frame workloads need a visible editor and are skipped in batchmode.
    /// </summary>
    public static class UIBenchmarkProfiler
    {
        const int WarmupSamples = 20;
        const int Samples = 200;
        const string OutputPath = "BenchmarkTrials/profile.json";

        [Serializable]
        public class Workload
        {
            public string name;
            public string preset;
            public int elements;
            public int warmupSamples = WarmupSamples;
            public List<double> milliseconds = new List<double>();
            /// <summary>Frame workloads only: bytes allocated in each editor frame, all sources.</summary>
            public List<long> allocatedBytesPerFrame = new List<long>();
            /// <summary>Managed heap in use after a full collection.</summary>
            public long retainedBytesBefore;
            public long retainedBytesAfter;
        }

        [Serializable]
        public class Report
        {
            public string unityVersion;
            public string operatingSystem;
            public string processor;
            public int systemMemoryMb;
            public string graphicsDevice;
            public string recordedAt;
            public List<Workload> workloads = new List<Workload>();
        }

        static Report s_Report;
        static Action s_OnDone;

        [MenuItem("Tools/Milfoy/Profile Overhead", false, 101)]
        static void RunFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Run(() => EditorUtility.RevealInFinder(OutputPath));
        }

        /// <summary>Replaces the open scene.</summary>
        public static void Run(Action onDone)
        {
            s_OnDone = onDone;
            s_Report = new Report
            {
                unityVersion = Application.unityVersion,
                operatingSystem = SystemInfo.operatingSystem,
                processor = SystemInfo.processorType,
                systemMemoryMb = SystemInfo.systemMemorySize,
                graphicsDevice = SystemInfo.graphicsDeviceName,
                recordedAt = DateTime.UtcNow.ToString("o")
            };

            // Presets run smallest first, so the growth of the collector's pooled lists shows in retained bytes.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var preset in new[]
                     {
                         UIBenchmarkPresetType.CleanReference, UIBenchmarkPresetType.CasualHud,
                         UIBenchmarkPresetType.DeepProduction, UIBenchmarkPresetType.ChaoticStress
                     })
            {
                UISyntheticSceneGenerator.Generate(UIBenchmarkPreset.GetConfig(preset), 1, out var truth);
                MeasureStages(preset.ToString(), truth.totalElements);
            }

            if (Application.isBatchMode)
            {
                Finish();
                return;
            }

            // The last and largest scene stays open for the frame workloads.
            string largest = UIBenchmarkPresetType.ChaoticStress.ToString();
            foreach (var open in Resources.FindObjectsOfTypeAll<UIDepthInspectorWindow>()) open.Close();
            Selection.activeGameObject = null;
            MeasureFrames("idle_window_closed", largest, null, () =>
            {
                var window = EditorWindow.GetWindow<UIDepthInspectorWindow>();
                MeasureFrames("idle_window_open", largest, null, () =>
                    MeasureFrames("viewport_redraw_every_frame", largest, window.Repaint, () =>
                    {
                        window.Close();
                        Finish();
                    }));
            });
        }

        static void MeasureStages(string preset, int elements)
        {
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string file = Path.Combine(Path.GetTempPath(), "milfoy-profile.tmp");
            List<UIElementEntry> entries = null;
            string markdown = null, json = null;

            MeasureStage("collect", preset, elements, () => entries = UIRenderTreeCollector.Collect(canvases));
            MeasureStage("analyze", preset, elements, () => UIDiagnosticAnalyzer.Analyze(entries),
                () => entries = UIRenderTreeCollector.Collect(canvases));
            MeasureStage("serialize", preset, elements, () =>
            {
                markdown = UIAIContextExporter.ExportToCompactMarkdown(entries, canvases[0], ExportMode.Anomalies);
                json = UIAIContextExporter.ExportToJson(entries, canvases[0], ExportMode.Anomalies);
            });
            MeasureStage("write", preset, elements, () =>
            {
                File.WriteAllText(file, markdown);
                File.WriteAllText(file, json);
            });
            MeasureStage("save_export_total", preset, elements, UIAIContextAutoExporter.ExportActiveContext);
            File.Delete(file);
        }

        static void MeasureStage(string name, string preset, int elements, Action action, Action setup = null)
        {
            var workload = new Workload { name = name, preset = preset, elements = elements, retainedBytesBefore = GC.GetTotalMemory(true) };
            var watch = new Stopwatch();
            for (int i = 0; i < WarmupSamples + Samples; i++)
            {
                setup?.Invoke();
                watch.Restart();
                action();
                watch.Stop();
                if (i >= WarmupSamples) workload.milliseconds.Add(watch.Elapsed.TotalMilliseconds);
            }
            workload.retainedBytesAfter = GC.GetTotalMemory(true);
            s_Report.workloads.Add(workload);
        }

        static void MeasureFrames(string name, string preset, Action eachFrame, Action next)
        {
            var workload = new Workload { name = name, preset = preset, retainedBytesBefore = GC.GetTotalMemory(true) };
            ProfilerRecorder allocated = default, mainThread = default;
            int tick = 0;

            void Step()
            {
                eachFrame?.Invoke();
                if (tick++ < WarmupSamples) return;
                if (tick == WarmupSamples + 1)
                {
                    allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", Samples);
                    mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", Samples);
                    return;
                }
                // The recorders count profiler frames, not update ticks. Stop waiting if none arrive.
                if (mainThread.Count < Samples && tick < WarmupSamples + Samples * 10) return;

                EditorApplication.update -= Step;
                // A recorder that saw nothing leaves its list empty rather than full of zeros.
                foreach (var sample in allocated.ToArray()) workload.allocatedBytesPerFrame.Add(sample.Value);
                foreach (var sample in mainThread.ToArray()) workload.milliseconds.Add(sample.Value * 1e-6);
                allocated.Dispose();
                mainThread.Dispose();
                workload.retainedBytesAfter = GC.GetTotalMemory(true);
                s_Report.workloads.Add(workload);
                next();
            }
            EditorApplication.update += Step;
        }

        static void Finish()
        {
            UISyntheticSceneGenerator.ClearBenchmarkUI();
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, JsonUtility.ToJson(s_Report, true));
            UnityEngine.Debug.Log($"[Milfoy Benchmark] Wrote raw profile samples to {OutputPath}.");
            s_OnDone?.Invoke();
        }
    }
}
