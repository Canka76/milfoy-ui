using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>Generates, exports and click-verifies one scene per seed.</summary>
    public static class UIBenchmarkBatch
    {
        const string TempFolder = "Assets/MilfoyBenchmarkTemp";

        /// <summary>Replaces the open scene. Calls onDone with the first error, or null.</summary>
        public static void Run(UIBenchmarkPresetConfig config, int seedStart, int seedCount, string outDir, Action<Exception> onDone)
        {
            RunSeed(config, seedStart, seedStart + seedCount, outDir, onDone);
        }

        static void RunSeed(UIBenchmarkPresetConfig config, int seed, int end, string outDir, Action<Exception> onDone)
        {
            if (seed >= end)
            {
                AssetDatabase.DeleteAsset(TempFolder);
                onDone(null);
                return;
            }

            try
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                UISyntheticSceneGenerator.Generate(config, seed, out var truth);

                Directory.CreateDirectory(TempFolder);
                string scenePath = TempFolder + "/scene.unity";
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new IOException($"Could not save {scenePath}.");

                string sceneDir = NextSceneDir(outDir);
                truth.sceneId = Path.GetFileName(sceneDir);
                UIBenchmarkExporter.Export(truth, sceneDir, scenePath);

                UIInteractionReplay.Begin(truth, error =>
                {
                    // Written even on failure: an unreplayed scene is rejected by the scorer.
                    File.WriteAllText(Path.Combine(sceneDir, "private", "ground-truth.json"), UIBenchmarkGroundTruth.ToJson(truth));
                    if (error != null)
                    {
                        onDone(error);
                        return;
                    }
                    int invalid = truth.cases.FindAll(c => c.classification == UICaseClassifier.Invalid).Count;
                    string message = $"[Milfoy Benchmark] {truth.sceneId}: {truth.cases.Count} cases replayed, {invalid} invalid.";
                    if (invalid > 0) Debug.LogWarning(message);
                    else Debug.Log(message);
                    EditorApplication.delayCall += () => RunSeed(config, seed + 1, end, outDir, onDone);
                });
            }
            catch (Exception ex)
            {
                onDone(ex);
            }
        }

        static string NextSceneDir(string outDir)
        {
            for (int i = 1; ; i++)
            {
                string dir = Path.Combine(outDir, $"scene_{i:D4}");
                if (Directory.Exists(dir)) continue;
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }
}
