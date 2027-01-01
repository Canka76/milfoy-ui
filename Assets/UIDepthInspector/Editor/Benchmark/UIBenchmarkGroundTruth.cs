using System;
using System.Collections.Generic;
using UnityEngine;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>What one replayed click reached.</summary>
    [Serializable]
    public class ClickObservation
    {
        /// <summary>Path of the button whose onClick fired, or empty.</summary>
        public string recipient = "";
        /// <summary>Path of the front-most raycast hit, or empty.</summary>
        public string topHit = "";
    }

    [Serializable]
    public class BenchmarkCase
    {
        public string caseId;
        public string kind;
        public string culpritPath;
        public string component;
        public string property;
        public string injectedValue;
        public string cleanValue;
        /// <summary>Button the click is meant to reach.</summary>
        public string intendedPath;
        /// <summary>The block is part of the design, as with a modal dialog.</summary>
        public bool intentional;

        public float clickX;
        public float clickY;
        public ClickObservation before = new ClickObservation();
        public ClickObservation injected = new ClickObservation();
        public ClickObservation reverted = new ClickObservation();

        /// <summary>Second point on the button, clear of a partial overlay.</summary>
        public bool hasOutsidePoint;
        public float outsideX;
        public float outsideY;
        public ClickObservation outside = new ClickObservation();

        /// <summary>Empty until clicks have been replayed.</summary>
        public string classification = "";
    }

    [Serializable]
    public class UIBenchmarkGroundTruth
    {
        public string sceneId;
        public string preset;
        public int seed;
        public string unityVersion;
        public string generatedAt;
        public int totalElements;
        public int screenWidth;
        public int screenHeight;
        public bool replayed;
        public List<BenchmarkCase> cases = new List<BenchmarkCase>();

        public static string ToJson(UIBenchmarkGroundTruth truth) => JsonUtility.ToJson(truth, true);

        public static UIBenchmarkGroundTruth FromJson(string json) => JsonUtility.FromJson<UIBenchmarkGroundTruth>(json);
    }
}
