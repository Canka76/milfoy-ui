using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UIDepthInspector.Editor.Core;
using UIDepthInspector.Editor.Diagnostics;
using UIDepthInspector.Editor.Export;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>
    /// Writes the three agent inputs for one scene. "full" is "geometry" plus Milfoy's diagnostics,
    /// so the difference between them is the diagnostic assistance alone.
    /// </summary>
    public static class UIBenchmarkExporter
    {
        [Serializable]
        public class Prediction
        {
            public string path;
            // Serialized as "class" by ToJson; "class" is a C# keyword.
            public string defectClass;
        }

        public static void Export(UIBenchmarkGroundTruth truth, string sceneDir, string savedScenePath)
        {
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var entries = UIRenderTreeCollector.Collect(canvases);
            UIDiagnosticAnalyzer.Analyze(entries);
            RequireSettledLayout(truth, entries);

            Canvas main = null;
            foreach (var canvas in canvases)
            {
                if (canvas.isRootCanvas && (main == null || canvas.sortingOrder < main.sortingOrder)) main = canvas;
            }

            string geometry = FormatGeometry(entries);
            string diagnostics = UIAIContextExporter.ExportToCompactMarkdown(entries, main, ExportMode.Anomalies);
            string raw = Directory.CreateDirectory(Path.Combine(sceneDir, "conditions", "raw")).FullName;
            File.Copy(savedScenePath, Path.Combine(raw, "scene.unity"), true);
            Write(Path.Combine(sceneDir, "conditions", "geometry", "ui.md"), geometry);
            Write(Path.Combine(sceneDir, "conditions", "full", "ui.md"), geometry + "\n" + diagnostics);
            Write(Path.Combine(sceneDir, "private", "analyzer.json"), FormatPredictions(Predict(entries)));
        }

        /// <summary>
        /// The labels are measured in Play Mode but the rectangles are read in Edit Mode. Without a usable
        /// display size there, agents would get wrong geometry for correctly labelled scenes.
        /// </summary>
        static void RequireSettledLayout(UIBenchmarkGroundTruth truth, IReadOnlyList<UIElementEntry> entries)
        {
            var rects = new Dictionary<string, Rect>(entries.Count);
            foreach (var e in entries)
            {
                if (e.WorldRect.width <= 0f || e.WorldRect.height <= 0f)
                    throw new InvalidOperationException($"{e.Name} has no size. The editor has no usable display size.");
                rects[UIAIContextExporter.GetFullPath(e.Transform)] = e.WorldRect;
            }
            foreach (var c in truth.cases)
            {
                if (c.kind != CaseKind.MissingSprite && !rects[c.culpritPath].Overlaps(rects[c.intendedPath]))
                    throw new InvalidOperationException($"{c.caseId}: the overlay does not cover its button.");
            }
        }

        /// <summary>Scene facts only: no flags, diagnostic names or suggested fixes.</summary>
        public static string FormatGeometry(IReadOnlyList<UIElementEntry> entries)
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine("# UI elements");
            sb.AppendLine("Rows are in draw order, back to front. Rectangles are screen pixels from the bottom left: x, y, width, height.");
            sb.AppendLine("`alpha` is the graphic's own alpha; `groupAlpha` is the product of CanvasGroups on it and above it.");
            sb.AppendLine();
            sb.AppendLine("| draw | path | components | rect | alpha | groupAlpha | raycastTarget | blocksRaycasts | active | text |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var e in entries)
            {
                var r = e.WorldRect;
                e.Transform.TryGetComponent<Text>(out var text);
                float own = e.Transform.GetComponent<Graphic>().color.a;
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2} | {3:0.#}, {4:0.#}, {5:0.#}, {6:0.#} | {7:0.##} | {8:0.##} | {9} | {10} | {11} | {12} |\n",
                    e.GlobalDrawIndex, UIAIContextExporter.GetFullPath(e.Transform), ComponentNames(e.Transform),
                    r.x, r.y, r.width, r.height, own, e.GroupAlpha, e.RaycastTarget, e.BlocksRaycasts, e.IsActive, text != null ? text.text : "");
            }
            return sb.ToString();
        }

        /// <summary>Milfoy's own answer to the agents' question, at most one class per object.</summary>
        public static List<Prediction> Predict(IReadOnlyList<UIElementEntry> entries)
        {
            var predictions = new List<Prediction>();
            foreach (var e in entries)
            {
                string defectClass = null;
                if ((e.Flags & DiagnosticFlags.GroupTransparent) != 0) defectClass = CaseKind.CanvasGroupBlock;
                else if ((e.Flags & DiagnosticFlags.GhostBlocker) != 0) defectClass = CaseKind.GhostBlocker;
                else if ((e.Flags & DiagnosticFlags.OcclusionBlocker) != 0) defectClass = CaseKind.Occlusion;
                if (defectClass != null)
                    predictions.Add(new Prediction { path = UIAIContextExporter.GetFullPath(e.Transform), defectClass = defectClass });
            }
            return predictions;
        }

        // Names are generated (Item_000), so no JSON escaping is needed.
        static string FormatPredictions(List<Prediction> predictions)
        {
            var rows = predictions.ConvertAll(p => $"{{\"path\": \"{p.path}\", \"class\": \"{p.defectClass}\"}}");
            return "{\"defects\": [" + string.Join(", ", rows) + "]}";
        }

        static string ComponentNames(Transform t)
        {
            var names = new List<string>();
            foreach (var component in t.GetComponents<Component>())
            {
                if (!(component is Transform) && !(component is CanvasRenderer)) names.Add(component.GetType().Name);
            }
            return string.Join("+", names);
        }

        static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
        }
    }
}
