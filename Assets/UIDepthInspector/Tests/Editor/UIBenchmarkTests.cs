using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UIDepthInspector.Editor.Benchmark;
using UIDepthInspector.Editor.Core;
using UIDepthInspector.Editor.Diagnostics;
using UIDepthInspector.Editor.Export;
namespace UIDepthInspector.Editor.Tests
{
    [TestFixture]
    public class UIBenchmarkTests
    {
        [TearDown]
        public void TearDown() => UISyntheticSceneGenerator.ClearBenchmarkUI();

        static GameObject Generate(UIBenchmarkPresetType preset, int seed, out UIBenchmarkGroundTruth truth) =>
            UISyntheticSceneGenerator.Generate(UIBenchmarkPreset.GetConfig(preset), seed, out truth);

        [Test]
        public void Classifier_LabelsFromObservedClicks()
        {
            string Classify(string kind, bool intentional, string before, string injected, string topHit, string reverted) =>
                UICaseClassifier.Classify(kind, intentional, "B", before, injected, topHit, reverted);

            Assert.AreEqual("confirmed_failure", Classify(CaseKind.GhostBlocker, false, "B", "", "X", "B"));
            Assert.AreEqual("intentional_block", Classify(CaseKind.Modal, true, "B", "", "X", "B"));
            Assert.AreEqual("redundant_hit", Classify(CaseKind.NestedLabel, false, "B", "B", "B/Label", "B"));
            Assert.AreEqual("configuration_warning", Classify(CaseKind.MissingSprite, false, "B", "B", "B", "B"));
            Assert.AreEqual("no_effect", Classify(CaseKind.GhostBlocker, false, "B", "B", "B", "B"));
            Assert.AreEqual("invalid", Classify(CaseKind.GhostBlocker, false, "", "", "X", "B"));
            Assert.AreEqual("invalid", Classify(CaseKind.GhostBlocker, false, "B", "", "X", ""));
        }

        [Test]
        public void Generator_SameSeedRepeats_DifferentSeedsDiffer()
        {
            string Describe(int seed)
            {
                var root = Generate(UIBenchmarkPresetType.ChaoticStress, seed, out _);
                return string.Join("\n", root.GetComponentsInChildren<RectTransform>(true)
                    .Select(t => $"{UISyntheticSceneGenerator.GetPath(t)} {t.anchoredPosition} {t.sizeDelta}"));
            }

            string first = Describe(7);
            Assert.AreEqual(first, Describe(7));
            Assert.AreNotEqual(first, Describe(8));
        }

        [Test]
        public void Generator_CleanPreset_HasControlsButNoCandidateDefects()
        {
            Generate(UIBenchmarkPresetType.CleanReference, 3, out var truth);
            CollectionAssert.AreEquivalent(new[] { CaseKind.BenignOverlay, CaseKind.Modal }, truth.cases.Select(c => c.kind));
        }

        [Test]
        public void Generator_Names_AreNeutralAndUnique()
        {
            var root = Generate(UIBenchmarkPresetType.ChaoticStress, 5, out _);
            var names = root.GetComponentsInChildren<RectTransform>(true).Select(t => t.name).ToList();
            CollectionAssert.AllItemsAreUnique(names);
            foreach (string name in names) StringAssert.IsMatch(@"^(Item_\d{3}|Canvas_\d)$", name);
        }

        [Test]
        public void Generator_Blockers_OverlapTheirButton([NUnit.Framework.Range(1, 20)] int seed)
        {
            var root = Generate(UIBenchmarkPresetType.ChaoticStress, seed, out var truth);
            foreach (var c in truth.cases.Where(c => c.kind != CaseKind.MissingSprite))
            {
                var culprit = WorldRect(UISyntheticSceneGenerator.Resolve(root.transform, c.culpritPath));
                var button = WorldRect(UISyntheticSceneGenerator.Resolve(root.transform, c.intendedPath));
                Assert.IsTrue(culprit.Overlaps(button), $"{c.caseId} ({c.kind}) does not cover its button");
            }
        }

        [Test]
        public void GeometryExport_CarriesNoDiagnostics()
        {
            Generate(UIBenchmarkPresetType.ChaoticStress, 5, out _);
            var entries = UIRenderTreeCollector.Collect();
            UIDiagnosticAnalyzer.Analyze(entries);
            string geometry = UIBenchmarkExporter.FormatGeometry(entries).ToLowerInvariant();
            foreach (string word in new[] { "ghost", "occlu", "blocker", "anomal", "fix", "flag", "nested", "milfoy", "chaotic" })
                StringAssert.DoesNotContain(word, geometry);
        }

        [Test]
        public void Analyzer_SeparatesGroupTransparencyFromGraphicAlpha()
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                Generate(UIBenchmarkPresetType.ChaoticStress, seed, out var truth);
                var entries = UIRenderTreeCollector.Collect();
                UIDiagnosticAnalyzer.Analyze(entries);
                var predicted = UIBenchmarkExporter.Predict(entries).ToDictionary(p => p.path, p => p.defectClass);
                foreach (var c in truth.cases.Where(c => c.kind == CaseKind.GhostBlocker || c.kind == CaseKind.CanvasGroupBlock))
                    Assert.AreEqual(c.kind, predicted[c.culpritPath], $"seed {seed}, {c.caseId}");
            }
        }

        [Test]
        public void Collector_ReportsScaledRects()
        {
            var root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                root.transform.localScale = Vector3.one * 0.5f;
                var image = new GameObject("Image", typeof(RectTransform), typeof(Image));
                image.transform.SetParent(root.transform, false);
                image.GetComponent<RectTransform>().sizeDelta = new Vector2(100, 40);

                var rect = UIRenderTreeCollector.Collect(new[] { root.GetComponent<Canvas>() })[0].WorldRect;
                Assert.AreEqual(50f, rect.width, 0.01f);
                Assert.AreEqual(20f, rect.height, 0.01f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static Rect WorldRect(Transform t)
        {
            var corners = new Vector3[4];
            ((RectTransform)t).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void Presets_AllTypes_ReturnValidConfigurations()
        {
            var types = (UIBenchmarkPresetType[])Enum.GetValues(typeof(UIBenchmarkPresetType));
            foreach (var type in types)
            {
                var cfg = UIBenchmarkPreset.GetConfig(type);
                if (cfg == null)
                    throw new Exception($"Expected non-null config for preset {type}");
                if (string.IsNullOrEmpty(cfg.name))
                    throw new Exception($"Expected non-empty name for preset {type}");
                if (cfg.targetElementCount <= 0)
                    throw new Exception($"Expected targetElementCount > 0 for preset {type}");
                if (cfg.canvasCount <= 0)
                    throw new Exception($"Expected canvasCount > 0 for preset {type}");

                Assert.IsNotNull(cfg);
                Assert.IsNotEmpty(cfg.name);
                Assert.Greater(cfg.targetElementCount, 0);
                Assert.Greater(cfg.canvasCount, 0);
            }
        }

        [Test]
        public void CLI_ParseBenchmarkPreset_ResolvesAllPresetsAndDefaults()
        {
            Assert.AreEqual(UIBenchmarkPresetType.CleanReference, UIDepthInspectorCLI.ParseBenchmarkPreset("CleanReference"));
            Assert.AreEqual(UIBenchmarkPresetType.CleanReference, UIDepthInspectorCLI.ParseBenchmarkPreset("cleanreference"));
            Assert.AreEqual(UIBenchmarkPresetType.CasualHud, UIDepthInspectorCLI.ParseBenchmarkPreset("CasualHud"));
            Assert.AreEqual(UIBenchmarkPresetType.CasualHud, UIDepthInspectorCLI.ParseBenchmarkPreset("casualhud"));
            Assert.AreEqual(UIBenchmarkPresetType.DeepProduction, UIDepthInspectorCLI.ParseBenchmarkPreset("DeepProduction"));
            Assert.AreEqual(UIBenchmarkPresetType.ChaoticStress, UIDepthInspectorCLI.ParseBenchmarkPreset("ChaoticStress"));
            Assert.AreEqual(UIBenchmarkPresetType.Custom, UIDepthInspectorCLI.ParseBenchmarkPreset("Custom"));
            Assert.AreEqual(UIBenchmarkPresetType.CasualHud, UIDepthInspectorCLI.ParseBenchmarkPreset(""));
            Assert.AreEqual(UIBenchmarkPresetType.CasualHud, UIDepthInspectorCLI.ParseBenchmarkPreset(null));
            Assert.Throws<ArgumentException>(() => UIDepthInspectorCLI.ParseBenchmarkPreset("NonExistentPreset"));
        }
    }
}
