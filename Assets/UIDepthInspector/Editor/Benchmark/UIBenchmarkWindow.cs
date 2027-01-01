using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UIDepthInspector.Editor.Benchmark
{
    public class UIBenchmarkWindow : EditorWindow
    {
        [MenuItem("Tools/Milfoy/Benchmark Lab", false, 100)]
        public static void ShowWindow()
        {
            var wnd = GetWindow<UIBenchmarkWindow>("Benchmark Lab");
            wnd.minSize = new Vector2(480, 520);
            wnd.Show();
        }

        [SerializeField] UIBenchmarkPresetType _selectedPreset = UIBenchmarkPresetType.CasualHud;
        [SerializeField] int _seed = 42;
        [SerializeField] int _targetElementCount = 35;
        [SerializeField] int _canvasCount = 1;
        [SerializeField] bool _injectGhostBlockers = true;
        [SerializeField] bool _injectSpatialOverlaps = true;
        [SerializeField] bool _injectMissingSprites = false;
        [SerializeField] bool _injectNestedRaycasts = true;
        [SerializeField] bool _injectCanvasGroupTraps = false;

        [SerializeField] string _statusMessage = "Ready. Configure parameters and generate a synthetic benchmark.";
        [SerializeField] MessageType _statusType = MessageType.Info;

        Vector2 _scrollPos;
        bool _showAnomaliesFoldout = true;
        bool _showDetailsFoldout = false;
        UIBenchmarkGroundTruth _cachedGroundTruth;

        void OnEnable()
        {
            ApplyPresetConfig(_selectedPreset);
        }

        void ApplyPresetConfig(UIBenchmarkPresetType preset)
        {
            _selectedPreset = preset;
            if (preset == UIBenchmarkPresetType.Custom) return;

            var config = UIBenchmarkPreset.GetConfig(preset);
            _targetElementCount = config.targetElementCount;
            _canvasCount = config.canvasCount;
            _injectGhostBlockers = config.injectGhostBlockers;
            _injectSpatialOverlaps = config.injectSpatialOverlaps;
            _injectMissingSprites = config.injectMissingSprites;
            _injectNestedRaycasts = config.injectNestedLabelRaycasts;
            _injectCanvasGroupTraps = config.injectCanvasGroupTraps;
        }

        void MarkCustom()
        {
            _selectedPreset = UIBenchmarkPresetType.Custom;
        }

        void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            EditorGUILayout.Space(6);

            DrawPresetSection();
            EditorGUILayout.Space(8);

            DrawConfigurationSection();
            EditorGUILayout.Space(8);

            DrawActionsSection();
            EditorGUILayout.Space(8);

            DrawStatusSection();

            EditorGUILayout.EndScrollView();
        }

        void DrawHeader()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var titleStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 14,
                    alignment = TextAnchor.MiddleLeft
                };
                EditorGUILayout.LabelField("Milfoy UI Benchmark Lab", titleStyle);
                EditorGUILayout.LabelField("Procedural uGUI synthetic scene generator with click-verified labels.", EditorStyles.miniLabel);
            }
        }

        void DrawPresetSection()
        {
            EditorGUILayout.LabelField("Benchmark Preset", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var newPreset = (UIBenchmarkPresetType)EditorGUILayout.EnumPopup("Preset", _selectedPreset);
            if (EditorGUI.EndChangeCheck())
            {
                ApplyPresetConfig(newPreset);
            }
        }

        void DrawConfigurationSection()
        {
            EditorGUILayout.LabelField("Scene Parameters", EditorStyles.boldLabel);

            // Seed & Randomize
            using (new EditorGUILayout.HorizontalScope())
            {
                _seed = EditorGUILayout.IntField(new GUIContent("RNG Seed", "Deterministic random generator seed."), _seed);
                if (GUILayout.Button("Randomize Seed", GUILayout.Width(120)))
                {
                    _seed = UnityEngine.Random.Range(1, 999999);
                    GUI.FocusControl(null);
                }
            }

            // Element count
            EditorGUI.BeginChangeCheck();
            _targetElementCount = EditorGUILayout.IntSlider(
                new GUIContent("Target Elements", "Target number of UI elements to procedurally generate (15 to 120)."),
                _targetElementCount, 15, 120);
            if (EditorGUI.EndChangeCheck())
            {
                MarkCustom();
            }

            // Anomaly checkboxes
            _showAnomaliesFoldout = EditorGUILayout.Foldout(_showAnomaliesFoldout, "Injected Cases", true);
            if (_showAnomaliesFoldout)
            {
                EditorGUI.indentLevel++;
                EditorGUI.BeginChangeCheck();

                _injectGhostBlockers = EditorGUILayout.Toggle(
                    new GUIContent("Ghost Blockers", "Transparent images (alpha=0) that intercept raycasts."),
                    _injectGhostBlockers);

                _injectSpatialOverlaps = EditorGUILayout.Toggle(
                    new GUIContent("Spatial Overlaps", "Higher-order sibling cards or headers occluding interactive buttons underneath."),
                    _injectSpatialOverlaps);

                _injectMissingSprites = EditorGUILayout.Toggle(
                    new GUIContent("Missing Sprites", "Active Graphic components with missing (null) sprite references but raycasts enabled."),
                    _injectMissingSprites);

                _injectNestedRaycasts = EditorGUILayout.Toggle(
                    new GUIContent("Nested Raycasts", "Nested child Text/Labels inside buttons with redundant raycastTarget=true."),
                    _injectNestedRaycasts);

                _injectCanvasGroupTraps = EditorGUILayout.Toggle(
                    new GUIContent("CanvasGroup Traps", "CanvasGroups with alpha=0 that still block raycasts."),
                    _injectCanvasGroupTraps);

                if (EditorGUI.EndChangeCheck())
                {
                    MarkCustom();
                }
                EditorGUI.indentLevel--;
            }
        }

        void DrawActionsSection()
        {
            EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

            // Generate Button
            var oldColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.35f, 0.75f, 1f, 1f);
            if (GUILayout.Button(new GUIContent("Generate Benchmark UI", "Generates deterministic uGUI synthetic hierarchy and shows its cases below."), GUILayout.Height(30)))
            {
                GenerateBenchmark();
            }
            GUI.backgroundColor = oldColor;

            EditorGUILayout.Space(2);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Clear Benchmark UI", "Tears down any generated benchmark hierarchy in the scene.")))
                {
                    ClearBenchmark();
                }

                if (GUILayout.Button(new GUIContent("Inspect in 3D Viewport", "Opens UIDepthInspector and selects the generated benchmark Canvas.")))
                {
                    InspectInViewport();
                }
            }

            EditorGUILayout.Space(2);

            if (GUILayout.Button(new GUIContent("Generate Verified Scene", "Replaces the open scene, replays clicks in Play Mode, and writes agent inputs to BenchmarkTrials/scenes.")))
            {
                GenerateVerifiedScene();
            }
        }

        void DrawStatusSection()
        {
            EditorGUILayout.LabelField("Status & Ground Truth", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(_statusMessage, _statusType);

            if (_cachedGroundTruth != null && _cachedGroundTruth.cases.Count > 0)
            {
                _showDetailsFoldout = EditorGUILayout.Foldout(_showDetailsFoldout, $"Cases ({_cachedGroundTruth.cases.Count})", true);
                if (_showDetailsFoldout)
                {
                    EditorGUI.indentLevel++;
                    for (int i = 0; i < _cachedGroundTruth.cases.Count; i++)
                    {
                        var a = _cachedGroundTruth.cases[i];
                        EditorGUILayout.LabelField($"[{a.kind}] {a.culpritPath} {a.classification}", EditorStyles.miniLabel);
                    }
                    EditorGUI.indentLevel--;
                }
            }
        }

        UIBenchmarkPresetConfig CurrentConfig() => new UIBenchmarkPresetConfig
        {
            presetType = _selectedPreset,
            name = _selectedPreset.ToString(),
            targetElementCount = _targetElementCount,
            canvasCount = _canvasCount,
            maxCasesPerKind = UIBenchmarkPreset.GetConfig(_selectedPreset).maxCasesPerKind,
            injectGhostBlockers = _injectGhostBlockers,
            injectSpatialOverlaps = _injectSpatialOverlaps,
            injectMissingSprites = _injectMissingSprites,
            injectNestedLabelRaycasts = _injectNestedRaycasts,
            injectCanvasGroupTraps = _injectCanvasGroupTraps
        };

        void GenerateBenchmark()
        {
            try
            {
                var rootGo = UISyntheticSceneGenerator.Generate(CurrentConfig(), _seed, out _cachedGroundTruth);

                // Select primary canvas
                var canvas = rootGo.GetComponentInChildren<Canvas>();
                if (canvas != null)
                {
                    Selection.activeGameObject = canvas.gameObject;
                }
                else
                {
                    Selection.activeGameObject = rootGo;
                }

                _statusMessage = $"Generated {_cachedGroundTruth.totalElements} elements and {_cachedGroundTruth.cases.Count} cases. Cases are unverified until clicks are replayed.";
                _statusType = MessageType.Info;
                Debug.Log($"[UIBenchmarkWindow] {_statusMessage}");
            }
            catch (Exception ex)
            {
                _statusMessage = $"Generation failed: {ex.Message}";
                _statusType = MessageType.Error;
                Debug.LogError($"[UIBenchmarkWindow] {ex}");
            }
        }

        void ClearBenchmark()
        {
            try
            {
                UISyntheticSceneGenerator.ClearBenchmarkUI();
                _cachedGroundTruth = null;
                _statusMessage = "Cleared benchmark UI containers from active scene.";
                _statusType = MessageType.Info;
                Debug.Log("[UIBenchmarkWindow] Cleared benchmark UI hierarchy.");
            }
            catch (Exception ex)
            {
                _statusMessage = $"Failed to clear benchmark UI: {ex.Message}";
                _statusType = MessageType.Error;
                Debug.LogError($"[UIBenchmarkWindow] {ex}");
            }
        }

        void InspectInViewport()
        {
            try
            {
                UIDepthInspectorWindow.ShowWindow();

                var rootGo = GameObject.Find(UISyntheticSceneGenerator.RootContainerName);
                if (rootGo != null)
                {
                    var canvas = rootGo.GetComponentInChildren<Canvas>();
                    Selection.activeGameObject = canvas != null ? canvas.gameObject : rootGo;
                }

                _statusMessage = "Opened Milfoy 3D Viewport and focused generated benchmark Canvas.";
                _statusType = MessageType.Info;
            }
            catch (Exception ex)
            {
                _statusMessage = $"Failed to inspect in viewport: {ex.Message}";
                _statusType = MessageType.Error;
                Debug.LogError($"[UIBenchmarkWindow] {ex}");
            }
        }

        void GenerateVerifiedScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            const string outDir = "BenchmarkTrials/scenes";
            UIBenchmarkBatch.Run(CurrentConfig(), _seed, 1, outDir, error =>
            {
                _statusMessage = error == null ? $"Wrote a click-verified scene to '{outDir}'." : $"Replay failed: {error.Message}";
                _statusType = error == null ? MessageType.Info : MessageType.Error;
                if (error != null) Debug.LogException(error);
                Repaint();
            });
        }
    }
}
