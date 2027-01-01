using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>
    /// Builds a seeded uGUI scene. Positions are explicit, with no layout groups, so an overlay placed
    /// on a button stays on it. Object names carry no information about injected changes.
    /// </summary>
    public static class UISyntheticSceneGenerator
    {
        public const string RootContainerName = "GeneratedUIRoot";

        const int Columns = 8;
        const int Rows = 9;
        const float CellWidth = 1920f / Columns;
        const float CellHeight = 1080f / Rows;

        static readonly string[] s_Words =
        {
            "Play", "Shop", "Quests", "Map", "Profile", "Inventory", "Settings", "Help", "Mail", "Friends", "Ranking", "Upgrade"
        };

        struct TargetButton
        {
            public GameObject Go;
            public Text Label;
            public Vector2 Position;
            public Vector2 Size;
        }

        struct PendingCase
        {
            public BenchmarkCase Case;
            public Transform Culprit;
            public Transform Intended;
        }

        public static void ClearBenchmarkUI()
        {
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name == RootContainerName)
                        UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        public static GameObject Generate(UIBenchmarkPresetConfig config, int seed, out UIBenchmarkGroundTruth groundTruth)
        {
            ClearBenchmarkUI();
            var rng = new System.Random(seed);

            var root = new GameObject(RootContainerName);
            new GameObject("EventSystem", typeof(EventSystem)).transform.SetParent(root.transform, false);
            var canvas = CreateCanvas("Canvas_0", root.transform, 0);
            var overlay = config.canvasCount > 1 ? CreateCanvas("Canvas_1", root.transform, 20) : canvas;

            var kinds = PickKinds(config, rng);
            int elements = Mathf.RoundToInt(config.targetElementCount * (0.8f + 0.4f * (float)rng.NextDouble()));
            int buttonCount = Mathf.Max(kinds.Count + 2, elements / 4);

            // One widget per cell: widgets never overlap unless a case makes them.
            var cells = new List<int>(Columns * Rows);
            for (int i = 0; i < Columns * Rows; i++) cells.Add(i);
            Shuffle(cells, rng);
            int nextCell = 0;

            var groups = CreateGroups(canvas.transform, rng.Next(2, 6), rng);
            var buttons = new List<TargetButton>(buttonCount);
            for (int i = 0; i < buttonCount; i++)
            {
                var size = new Vector2(rng.Next(140, 201), rng.Next(50, 81));
                var position = CellPosition(cells[nextCell++], rng);
                buttons.Add(CreateButton(groups[rng.Next(groups.Count)], position, size, Pick(s_Words, rng), RandomColor(rng)));
            }

            int lowerExtras = rng.Next(3, 7), upperExtras = rng.Next(4, 8);
            int extras = lowerExtras + upperExtras;
            int labelCount = Mathf.Min(elements - buttonCount * 2 - extras, cells.Count - nextCell - kinds.Count - extras);
            for (int i = 0; i < labelCount; i++)
                CreateLabel(groups[rng.Next(groups.Count)], CellPosition(cells[nextCell++], rng), new Vector2(180, 40), Pick(s_Words, rng));

            for (int i = 0; i < lowerExtras; i++)
                AddOrdinaryWidget(groups[rng.Next(groups.Count)], CellPosition(cells[nextCell++], rng), rng);

            // Everything below is drawn after the buttons it may cover.
            var upper = CreateGroups(overlay.transform, rng.Next(1, 4), rng);
            var pending = new List<PendingCase>(kinds.Count);
            for (int i = 0; i < kinds.Count; i++)
            {
                var button = buttons[i];
                var parent = upper[rng.Next(upper.Count)];
                pending.Add(AddCase(kinds[i], button, parent, CellPosition(cells[nextCell], rng), rng));
                if (kinds[i] == CaseKind.MissingSprite) nextCell++;
            }

            for (int i = 0; i < upperExtras; i++)
            {
                var widget = AddOrdinaryWidget(upper[rng.Next(upper.Count)], CellPosition(cells[nextCell++], rng), rng);
                widget.SetSiblingIndex(rng.Next(widget.parent.childCount));
            }

            AssignNeutralNames(root.transform, rng);

            groundTruth = new UIBenchmarkGroundTruth
            {
                preset = config.presetType.ToString(),
                seed = seed,
                unityVersion = Application.unityVersion,
                generatedAt = DateTime.UtcNow.ToString("o"),
                totalElements = root.GetComponentsInChildren<RectTransform>(true).Length
            };
            for (int i = 0; i < pending.Count; i++)
            {
                var c = pending[i].Case;
                c.caseId = $"case_{i + 1:D2}";
                c.culpritPath = GetPath(pending[i].Culprit);
                c.intendedPath = GetPath(pending[i].Intended);
                groundTruth.cases.Add(c);
            }

            Canvas.ForceUpdateCanvases();
            return root;
        }

        /// <summary>Full path including the scene root, as the exporter writes it.</summary>
        public static string GetPath(Transform t) => Export.UIAIContextExporter.GetFullPath(t);

        /// <summary>Resolves a path from <see cref="GetPath"/>, including inactive objects.</summary>
        public static Transform Resolve(Transform root, string path)
        {
            return path.StartsWith(root.name + "/", StringComparison.Ordinal) ? root.Find(path.Substring(root.name.Length + 1)) : null;
        }

        public static Sprite BuiltinSprite() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        static List<string> PickKinds(UIBenchmarkPresetConfig config, System.Random rng)
        {
            var kinds = new List<string>();
            void Add(bool enabled, string kind)
            {
                if (!enabled) return;
                int count = rng.Next(1, config.maxCasesPerKind + 1);
                for (int i = 0; i < count; i++) kinds.Add(kind);
            }

            Add(config.injectGhostBlockers, CaseKind.GhostBlocker);
            Add(config.injectSpatialOverlaps, CaseKind.Occlusion);
            Add(config.injectCanvasGroupTraps, CaseKind.CanvasGroupBlock);
            Add(config.injectMissingSprites, CaseKind.MissingSprite);
            Add(config.injectNestedLabelRaycasts, CaseKind.NestedLabel);
            // Look-alikes that are not defects appear in every scene, clean ones included.
            Add(true, CaseKind.BenignOverlay);
            Add(true, CaseKind.Modal);
            Shuffle(kinds, rng);
            return kinds;
        }

        /// <summary>
        /// Widgets in empty cells that resemble the injected objects but cover nothing. Without them, any
        /// click-receiving image that is not a button would be a defect.
        /// </summary>
        static Transform AddOrdinaryWidget(Transform parent, Vector2 position, System.Random rng)
        {
            var size = new Vector2(rng.Next(60, 201), rng.Next(40, 81));
            switch (rng.Next(5))
            {
                case 0:
                    return CreateButton(parent, position, size, Pick(s_Words, rng), RandomColor(rng)).Go.transform;
                case 1:
                    return CreateImage(parent, position, size, new Color(1f, 1f, 1f, 0f), true).transform;
                case 2:
                {
                    var hidden = CreateImage(parent, position, size, RandomColor(rng), true);
                    hidden.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
                    return hidden.transform;
                }
                case 3:
                {
                    var panel = CreateImage(parent, position, size, RandomColor(rng), true);
                    CreateLabel(panel.transform, Vector2.zero, size, Pick(s_Words, rng));
                    return panel.transform;
                }
                default:
                    return CreateImage(parent, position, size, RandomColor(rng), true).transform;
            }
        }

        static PendingCase AddCase(string kind, TargetButton target, Transform parent, Vector2 freePosition, System.Random rng)
        {
            var result = new PendingCase
            {
                Case = new BenchmarkCase { kind = kind, component = "Image", property = "raycastTarget", injectedValue = "true", cleanValue = "false" },
                Intended = target.Go.transform
            };
            var cover = target.Size + new Vector2(rng.Next(4, 21), rng.Next(4, 21));

            switch (kind)
            {
                case CaseKind.GhostBlocker:
                    result.Culprit = CreateImage(parent, target.Position, cover, new Color(1f, 1f, 1f, 0f), true).transform;
                    break;

                case CaseKind.Occlusion:
                {
                    // Covers 60% of the width, leaving a strip where the button should still respond.
                    float width = target.Size.x * 0.6f;
                    float side = rng.Next(2) == 0 ? -1f : 1f;
                    var position = target.Position + new Vector2(side * (target.Size.x - width) * 0.5f, 0f);
                    result.Culprit = CreateImage(parent, position, new Vector2(width, cover.y), RandomColor(rng), true).transform;
                    result.Case.hasOutsidePoint = true;
                    break;
                }

                case CaseKind.CanvasGroupBlock:
                {
                    var go = CreateImage(parent, target.Position, cover, RandomColor(rng), true).gameObject;
                    go.AddComponent<CanvasGroup>().alpha = 0f;
                    result.Culprit = go.transform;
                    result.Case.component = "CanvasGroup";
                    result.Case.property = "blocksRaycasts";
                    break;
                }

                case CaseKind.MissingSprite:
                {
                    var image = CreateImage(parent, freePosition, new Vector2(60, 60), Color.white, true);
                    image.sprite = null;
                    result.Culprit = image.transform;
                    result.Case.property = "sprite";
                    result.Case.injectedValue = "null";
                    result.Case.cleanValue = "assigned";
                    break;
                }

                case CaseKind.NestedLabel:
                    target.Label.raycastTarget = true;
                    result.Culprit = target.Label.transform;
                    result.Case.component = "Text";
                    break;

                case CaseKind.BenignOverlay:
                    result.Culprit = CreateImage(parent, target.Position, cover, WithAlpha(RandomColor(rng), 0.3f), false).transform;
                    result.Case.injectedValue = "false";
                    break;

                case CaseKind.Modal:
                {
                    var backdrop = CreateImage(parent, target.Position, new Vector2(236, 116), new Color(0f, 0f, 0f, 0.6f), true);
                    CreateLabel(backdrop.transform, new Vector2(0, 35), new Vector2(200, 30), "Confirm purchase?");
                    CreateButton(backdrop.transform, new Vector2(0, -35), new Vector2(90, 30), "OK", RandomColor(rng));
                    result.Culprit = backdrop.transform;
                    result.Case.intentional = true;
                    break;
                }
            }
            return result;
        }

        static GameObject CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            // Expand keeps the 1920x1080 reference area on screen at any Game view size.
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return go;
        }

        /// <summary>Randomly nested full-size containers, so depth varies without moving widgets.</summary>
        static List<Transform> CreateGroups(Transform canvas, int count, System.Random rng)
        {
            var groups = new List<Transform>(count);
            for (int i = 0; i < count; i++)
            {
                var parent = groups.Count == 0 || rng.Next(3) == 0 ? canvas : groups[rng.Next(groups.Count)];
                var rt = CreateRect(parent, Vector2.zero, Vector2.zero);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                groups.Add(rt);
            }
            return groups;
        }

        static RectTransform CreateRect(Transform parent, Vector2 position, Vector2 size)
        {
            var rt = new GameObject("Item", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            return rt;
        }

        static Image CreateImage(Transform parent, Vector2 position, Vector2 size, Color color, bool raycastTarget)
        {
            var image = CreateRect(parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = BuiltinSprite();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        static Text CreateLabel(Transform parent, Vector2 position, Vector2 size, string content)
        {
            var text = CreateRect(parent, position, size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        static TargetButton CreateButton(Transform parent, Vector2 position, Vector2 size, string content, Color color)
        {
            var image = CreateImage(parent, position, size, color, true);
            image.gameObject.AddComponent<Button>();
            return new TargetButton
            {
                Go = image.gameObject,
                Label = CreateLabel(image.transform, Vector2.zero, size, content),
                Position = position,
                Size = size
            };
        }

        static void AssignNeutralNames(Transform root, System.Random rng)
        {
            var items = new List<Transform>();
            foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (!rt.TryGetComponent<Canvas>(out _)) items.Add(rt);
            }
            var numbers = new List<int>(items.Count);
            for (int i = 0; i < items.Count; i++) numbers.Add(i);
            Shuffle(numbers, rng);
            for (int i = 0; i < items.Count; i++) items[i].name = $"Item_{numbers[i]:D3}";
        }

        static Vector2 CellPosition(int cell, System.Random rng)
        {
            float x = (cell % Columns + 0.5f) * CellWidth - 960f + rng.Next(-10, 11);
            float y = (cell / Columns + 0.5f) * CellHeight - 540f + rng.Next(-10, 11);
            return new Vector2(x, y);
        }

        static Color RandomColor(System.Random rng) =>
            new Color(0.2f + 0.6f * (float)rng.NextDouble(), 0.2f + 0.6f * (float)rng.NextDouble(), 0.2f + 0.6f * (float)rng.NextDouble(), 1f);

        static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        static string Pick(string[] values, System.Random rng) => values[rng.Next(values.Length)];

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
