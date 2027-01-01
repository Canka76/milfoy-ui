using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UIDepthInspector.Editor.Benchmark
{
    /// <summary>
    /// Enters Play Mode on the open scene and clicks each case's button before the change, with it, and after
    /// it is undone. Clicks go through EventSystem.RaycastAll and the same event handlers as real input.
    /// </summary>
    public static class UIInteractionReplay
    {
        const int SettleFrames = 3;
        const double TimeoutSeconds = 120;

        static UIBenchmarkGroundTruth s_Truth;
        static Action<Exception> s_OnDone;
        static Exception s_Error;
        static bool s_SavedRunInBackground;
        static double s_Deadline;
        static bool s_SavedOptionsEnabled;
        static EnterPlayModeOptions s_SavedOptions;
        static string s_Clicked;

        /// <summary>Fills in observations and classifications, then calls onDone in Edit Mode with any error.</summary>
        public static void Begin(UIBenchmarkGroundTruth truth, Action<Exception> onDone)
        {
            if (s_Truth != null) throw new InvalidOperationException("A replay is already running.");
            s_Truth = truth;
            s_OnDone = onDone;
            s_Error = null;
            s_Deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;

            // Static state must survive entering Play Mode.
            s_SavedOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            s_SavedOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;

            s_SavedRunInBackground = Application.runInBackground;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
                StartReplay();
            else if (change == PlayModeStateChange.EnteredEditMode)
                Finish();
        }

        static void StartReplay()
        {
            // Otherwise frames stop whenever the editor loses focus.
            Application.runInBackground = true;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name != UISyntheticSceneGenerator.RootContainerName) continue;
                // A scene MonoBehaviour hosts the coroutine, so clicks happen inside the player loop,
                // where Screen and EventSystem refer to the Game view.
                go.GetComponentInChildren<EventSystem>().StartCoroutine(Guard(Replay(s_Truth, go.transform)));
                return;
            }
            Stop(new InvalidOperationException("The generated UI is not in the active scene."));
        }

        static IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                try
                {
                    if (!routine.MoveNext()) break;
                }
                catch (Exception ex)
                {
                    s_Error = ex;
                    break;
                }
                yield return null;
            }
            Stop(s_Error);
        }

        static void Tick()
        {
            if (s_Error == null && EditorApplication.timeSinceStartup > s_Deadline)
                Stop(new TimeoutException($"Click replay did not finish within {TimeoutSeconds} s."));
        }

        static void Stop(Exception error)
        {
            s_Error = error;
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            else Finish();
        }

        static void Finish()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.update -= Tick;
            Application.runInBackground = s_SavedRunInBackground;
            EditorSettings.enterPlayModeOptions = s_SavedOptions;
            EditorSettings.enterPlayModeOptionsEnabled = s_SavedOptionsEnabled;
            if (s_Error == null && !s_Truth.replayed)
                s_Error = new OperationCanceledException("Play Mode ended before the replay finished.");
            var done = s_OnDone;
            s_Truth = null;
            s_OnDone = null;
            done(s_Error);
        }

        static IEnumerator Replay(UIBenchmarkGroundTruth truth, Transform root)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                string path = UISyntheticSceneGenerator.GetPath(button.transform);
                button.onClick.AddListener(() => s_Clicked = path);
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            truth.screenWidth = Screen.width;
            truth.screenHeight = Screen.height;

            foreach (var c in truth.cases)
            {
                var culprit = UISyntheticSceneGenerator.Resolve(root, c.culpritPath);
                var intended = UISyntheticSceneGenerator.Resolve(root, c.intendedPath);
                if (culprit == null || intended == null)
                    throw new InvalidOperationException($"{c.caseId}: objects not found in the saved scene.");

                var target = ScreenRect(intended);
                var point = target.center;
                var cover = ScreenRect(culprit);
                if (cover.Overlaps(target))
                {
                    point = new Vector2(
                        (Mathf.Max(cover.xMin, target.xMin) + Mathf.Min(cover.xMax, target.xMax)) * 0.5f,
                        (Mathf.Max(cover.yMin, target.yMin) + Mathf.Min(cover.yMax, target.yMax)) * 0.5f);
                }
                c.clickX = point.x;
                c.clickY = point.y;

                culprit.gameObject.SetActive(false);
                for (int i = 0; i < SettleFrames; i++) yield return null;
                c.before = Click(point);

                culprit.gameObject.SetActive(true);
                Apply(c, culprit, c.injectedValue);
                for (int i = 0; i < SettleFrames; i++) yield return null;
                c.injected = Click(point);
                if (c.hasOutsidePoint)
                {
                    bool coversLeft = cover.center.x < target.center.x;
                    var outside = new Vector2(coversLeft ? (cover.xMax + target.xMax) * 0.5f : (target.xMin + cover.xMin) * 0.5f, target.center.y);
                    c.outsideX = outside.x;
                    c.outsideY = outside.y;
                    c.outside = Click(outside);
                }

                Apply(c, culprit, c.cleanValue);
                // A modal is undone by closing it, not by letting clicks through its backdrop.
                if (c.intentional) culprit.gameObject.SetActive(false);
                for (int i = 0; i < SettleFrames; i++) yield return null;
                c.reverted = Click(point);

                culprit.gameObject.SetActive(true);
                Apply(c, culprit, c.injectedValue);

                c.classification = UICaseClassifier.Classify(c.kind, c.intentional, c.intendedPath,
                    c.before.recipient, c.injected.recipient, c.injected.topHit, c.reverted.recipient);
            }
            truth.replayed = true;
        }

        static void Apply(BenchmarkCase c, Transform culprit, string value)
        {
            switch (c.property)
            {
                case "raycastTarget":
                    culprit.GetComponent<Graphic>().raycastTarget = value == "true";
                    break;
                case "blocksRaycasts":
                    culprit.GetComponent<CanvasGroup>().blocksRaycasts = value == "true";
                    break;
                case "sprite":
                    culprit.GetComponent<Image>().sprite = value == "null" ? null : UISyntheticSceneGenerator.BuiltinSprite();
                    break;
                default:
                    throw new InvalidOperationException($"{c.caseId}: unknown property '{c.property}'.");
            }
        }

        static ClickObservation Click(Vector2 position)
        {
            var observation = new ClickObservation();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = position,
                pressPosition = position,
                button = PointerEventData.InputButton.Left,
                clickCount = 1
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            if (hits.Count == 0) return observation;

            var top = hits[0].gameObject;
            observation.topHit = UISyntheticSceneGenerator.GetPath(top.transform);
            pointer.pointerCurrentRaycast = hits[0];
            pointer.pointerPressRaycast = hits[0];

            s_Clicked = "";
            ExecuteEvents.ExecuteHierarchy(top, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(top, pointer, ExecuteEvents.pointerUpHandler);
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            if (handler != null) ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
            observation.recipient = s_Clicked;
            return observation;
        }

        // Overlay canvases: world units are screen pixels.
        static Rect ScreenRect(Transform t)
        {
            var corners = new Vector3[4];
            ((RectTransform)t).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
