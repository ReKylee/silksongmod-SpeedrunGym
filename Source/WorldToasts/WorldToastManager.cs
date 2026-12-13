using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Source.WorldToasts;

internal enum ToastPlacement {
    NearHero,
    TopRight,
}

// The plugin owns this canvas and calls Update from LateUpdate.
internal sealed class WorldToastManager {
    private const int Capacity = 3;
    private const int DefaultFontSize = 18;
    private const float FadeFraction = 0.2f;
    private const float ScreenMargin = 28f;
    private const float StackGap = 8f;

    internal static float MaxAge = 3f;
    internal static ToastPlacement Placement { get; set; } = ToastPlacement.TopRight;

    private static WorldToastManager? instance;

    private readonly Canvas canvas;
    private readonly RectTransform canvasRect;
    private readonly ToastView[] entries = new ToastView[Capacity];
    private readonly int[] displayOrder = new int[Capacity];
    private readonly Rect[] placedRects = new Rect[Capacity];
    private Camera? worldCamera;
    private float nextCameraLookup;
    private long sequence;
    private bool destroyed;

    private WorldToastManager(Canvas canvas, RectTransform canvasRect) {
        this.canvas = canvas;
        this.canvasRect = canvasRect;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (int i = 0; i < entries.Length; i++)
            entries[i] = new ToastView(canvasRect, font);
    }

    internal static WorldToastManager Create() {
        if (instance != null) instance.Destroy();

        var go = new GameObject("SpeedrunGymToastCanvas", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        Object.DontDestroyOnLoad(go);
        return instance = new WorldToastManager(canvas, (RectTransform)go.transform);
    }

    internal static void ClearAll() => instance?.ClearAllInner();

    private void ClearAllInner() {
        for (int i = 0; i < entries.Length; i++)
            entries[i].Hide();
        worldCamera = null;
        nextCameraLookup = 0f;
    }

    internal void Destroy() {
        if (destroyed) return;
        destroyed = true;
        if (instance == this) instance = null;
        ClearAllInner();
        if (canvas) Object.Destroy(canvas.gameObject);
    }

    internal static void ShowCoach(
        string techniqueId,
        string techniqueName,
        CoachVerdict verdict,
        string correction,
        string? timingDetail = null
    ) {
        if (instance == null || instance.destroyed || !instance.canvas) return;

        var hero = HeroController.UnsafeInstance;
        var entry = instance.Acquire(techniqueId);
        entry.SetContent(techniqueName, VerdictLabel(verdict), correction, timingDetail, VerdictColor(verdict));
        instance.Activate(entry,
            hero ? hero!.transform.position + Vector3.up * 1.5f : Vector3.zero,
            hasWorldPosition: hero);
    }

    private ToastView Acquire(string key) {
        ToastView? available = null;
        var oldest = entries[0];
        for (int i = 0; i < entries.Length; i++) {
            var entry = entries[i];
            if (entry.Active && entry.Key == key)
                return entry;
            if (!entry.Active && available == null) available = entry;
            if (entry.Sequence < oldest.Sequence) oldest = entry;
        }

        var selected = available ?? oldest;
        selected.Key = key;
        return selected;
    }

    private void Activate(ToastView entry, Vector3 worldPosition, bool hasWorldPosition) {
        entry.StartedAt = Time.unscaledTime;
        entry.Sequence = ++sequence;
        entry.WorldPosition = worldPosition;
        entry.HasWorldPosition = hasWorldPosition;
        entry.Active = true;
        entry.Opacity.alpha = 1f;
        entry.GameObject.SetActive(true);
        Layout(entry.StartedAt);
    }

    internal void Update() {
        if (destroyed || !canvas) return;
        float now = Time.unscaledTime;
        float lifetime = Mathf.Clamp(MaxAge, 1f, 10f);
        for (int i = 0; i < entries.Length; i++) {
            var entry = entries[i];
            if (!entry.Active) continue;

            float age = now - entry.StartedAt;
            if (age >= lifetime) {
                entry.Hide();
                continue;
            }

            entry.Opacity.alpha = Mathf.Clamp01((lifetime - age) / (lifetime * FadeFraction));
        }
        Layout(now);
    }

    private void Layout(float now) {
        int count = 0;
        for (int i = 0; i < entries.Length; i++) {
            if (!entries[i].Active) continue;

            int insertAt = count;
            while (insertAt > 0 && entries[displayOrder[insertAt - 1]].Sequence < entries[i].Sequence) {
                displayOrder[insertAt] = displayOrder[insertAt - 1];
                insertAt--;
            }
            displayOrder[insertAt] = i;
            count++;
        }
        if (count == 0) return;

        var bounds = canvasRect.rect;
        float cornerTop = bounds.yMax - ScreenMargin;
        for (int i = 0; i < count; i++) {
            var entry = entries[displayOrder[i]];
            var size = entry.Rect.sizeDelta;
            Vector2 position = new(bounds.xMax - ScreenMargin - size.x / 2f, cornerTop - size.y / 2f);
            if (Placement == ToastPlacement.NearHero) {
                if (TryGetAnchor(entry, now, out var anchor))
                    position = ClampPosition(anchor + Vector2.up * (size.y / 2f + StackGap), size, bounds);
                if (!TryAvoidOverlap(position, size, bounds, i, out position)) {
                    LayoutCorner(count, bounds);
                    return;
                }
            }
            entry.Rect.anchoredPosition = position;
            placedRects[i] = new Rect(position - size / 2f, size);
            cornerTop -= size.y + StackGap;
        }
    }

    private void LayoutCorner(int count, Rect bounds) {
        float top = bounds.yMax - ScreenMargin;
        for (int i = 0; i < count; i++) {
            var entry = entries[displayOrder[i]];
            var size = entry.Rect.sizeDelta;
            entry.Rect.anchoredPosition = new Vector2(bounds.xMax - ScreenMargin - size.x / 2f, top - size.y / 2f);
            top -= size.y + StackGap;
        }
    }

    private bool TryGetAnchor(ToastView entry, float now, out Vector2 anchor) {
        anchor = default;
        if (!entry.HasWorldPosition) return false;

        if (!worldCamera && now >= nextCameraLookup) {
            worldCamera = Camera.main;
            nextCameraLookup = now + 0.5f;
        }
        if (!worldCamera) return false;

        var position = entry.WorldPosition;
        var screenPoint = worldCamera!.WorldToScreenPoint(position);
        if (screenPoint.z < 0f) {
            screenPoint.x = Screen.width - screenPoint.x;
            screenPoint.y = Screen.height - screenPoint.y;
        }
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out anchor);
    }

    private bool TryAvoidOverlap(Vector2 desired, Vector2 size, Rect bounds, int placedCount, out Vector2 closest) {
        closest = desired;
        if (Fits(desired, size, placedCount)) return true;

        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < placedCount; i++) {
            for (int direction = -1; direction <= 1; direction += 2) {
                float edge = direction < 0 ? placedRects[i].yMin : placedRects[i].yMax;
                var candidate = ClampPosition(new Vector2(desired.x, edge + direction * (size.y / 2f + StackGap)), size, bounds);
                float distance = Mathf.Abs(candidate.y - desired.y);
                if (distance >= closestDistance || !Fits(candidate, size, placedCount)) continue;
                closest = candidate;
                closestDistance = distance;
            }
        }
        return !float.IsPositiveInfinity(closestDistance);
    }

    private bool Fits(Vector2 position, Vector2 size, int placedCount) {
        var rect = new Rect(position - size / 2f, size);
        for (int i = 0; i < placedCount; i++)
            if (rect.Overlaps(placedRects[i])) return false;
        return true;
    }

    private static Vector2 ClampPosition(Vector2 position, Vector2 size, Rect bounds) => new(
        Mathf.Clamp(position.x, bounds.xMin + ScreenMargin + size.x / 2f, bounds.xMax - ScreenMargin - size.x / 2f),
        Mathf.Clamp(position.y, bounds.yMin + ScreenMargin + size.y / 2f, bounds.yMax - ScreenMargin - size.y / 2f));

    private static string VerdictLabel(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => "Good",
        CoachVerdict.Almost => "Almost",
        CoachVerdict.Missed => "Missed",
        CoachVerdict.Observed => "Observed",
        CoachVerdict.Interrupted => "Interrupted",
        _ => "Observed",
    };

    private static Color VerdictColor(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => new(0.53f, 0.71f, 0.59f),
        CoachVerdict.Almost => new(0.83f, 0.68f, 0.43f),
        CoachVerdict.Missed => new(0.79f, 0.47f, 0.47f),
        CoachVerdict.Interrupted => new(0.69f, 0.64f, 0.75f),
        _ => new(0.60f, 0.69f, 0.75f),
    };

    private sealed class ToastView {
        private const float Width = 360f;
        private const float Padding = 14f;
        private const float VerdictWidth = 90f;
        private readonly Image accent;
        private readonly Text title;
        private readonly Text verdict;
        private readonly Text correction;
        private readonly Text detail;
        private readonly RectTransform titleRect;
        private readonly RectTransform verdictRect;
        private readonly RectTransform correctionRect;
        private readonly RectTransform detailRect;

        internal readonly GameObject GameObject;
        internal readonly RectTransform Rect;
        internal readonly CanvasGroup Opacity;
        internal bool Active;
        internal string? Key;
        internal long Sequence;
        internal float StartedAt;
        internal Vector3 WorldPosition;
        internal bool HasWorldPosition;

        internal ToastView(RectTransform parent, Font font) {
            GameObject = new GameObject("PracticeToast", typeof(RectTransform));
            Rect = (RectTransform)GameObject.transform;
            Rect.SetParent(parent, false);
            Rect.anchorMin = Rect.anchorMax = Rect.pivot = new Vector2(0.5f, 0.5f);
            Opacity = GameObject.AddComponent<CanvasGroup>();
            Opacity.interactable = false;
            Opacity.blocksRaycasts = false;

            var backdrop = GameObject.AddComponent<Image>();
            backdrop.color = new Color(0.055f, 0.063f, 0.071f, 0.94f);
            backdrop.raycastTarget = false;

            var accentObject = new GameObject("VerdictAccent", typeof(RectTransform));
            var accentRect = (RectTransform)accentObject.transform;
            accentRect.SetParent(Rect, false);
            accentRect.anchorMin = Vector2.zero;
            accentRect.anchorMax = Vector2.up;
            accentRect.pivot = Vector2.zero;
            accentRect.sizeDelta = new Vector2(3f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            accent = accentObject.AddComponent<Image>();
            accent.raycastTarget = false;

            title = CreateText("Technique", font, 17, new Color(0.94f, 0.92f, 0.86f), out titleRect);
            title.fontStyle = FontStyle.Bold;
            verdict = CreateText("Verdict", font, 14, Color.white, out verdictRect);
            verdict.alignment = TextAnchor.UpperRight;
            correction = CreateText("Correction", font, DefaultFontSize, new Color(0.91f, 0.91f, 0.87f), out correctionRect);
            detail = CreateText("Timing", font, 14, new Color(0.69f, 0.72f, 0.72f), out detailRect);
            GameObject.SetActive(false);
        }

        private Text CreateText(string name, Font font, int fontSize, Color color, out RectTransform rect) {
            var go = new GameObject(name, typeof(RectTransform));
            rect = (RectTransform)go.transform;
            rect.SetParent(Rect, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        internal void SetContent(string technique, string verdictText, string message, string? timing, Color color) {
            title.text = technique;
            verdict.text = verdictText;
            correction.text = message;
            detail.text = timing ?? "";
            accent.color = verdict.color = color;

            float contentWidth = Width - Padding * 2f;
            float top = Padding;
            bool hasTitle = !string.IsNullOrEmpty(technique);
            bool hasVerdict = !string.IsNullOrEmpty(verdictText);
            title.enabled = hasTitle;
            verdict.enabled = hasVerdict;
            if (hasTitle || hasVerdict) {
                float titleWidth = hasVerdict ? contentWidth - VerdictWidth - StackGap : contentWidth;
                float titleHeight = SetTextRect(title, titleRect, Padding, top, titleWidth, 2);
                float verdictHeight = SetTextRect(verdict, verdictRect, Width - Padding - VerdictWidth, top + 1f, VerdictWidth, 1);
                top += Mathf.Max(titleHeight, verdictHeight) + StackGap;
            }

            top += SetTextRect(correction, correctionRect, Padding, top, contentWidth, 4);
            bool hasDetail = !string.IsNullOrWhiteSpace(timing);
            detail.enabled = hasDetail;
            if (hasDetail) {
                top += StackGap;
                top += SetTextRect(detail, detailRect, Padding, top, contentWidth, 4);
            }
            Rect.sizeDelta = new Vector2(Width, top + Padding);
        }

        private static float SetTextRect(Text text, RectTransform rect, float left, float top, float width, int maxLines) {
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, 200f);
            float lineHeight = text.fontSize * 1.35f;
            float height = Mathf.Ceil(Mathf.Clamp(text.preferredHeight, lineHeight, lineHeight * maxLines));
            rect.sizeDelta = new Vector2(width, height);
            return height;
        }

        internal void Hide() {
            Active = false;
            Key = null;
            if (GameObject) GameObject.SetActive(false);
        }
    }
}

[HarmonyLib.HarmonyPatch]
internal static class WorldToastPatches {
    [HarmonyLib.HarmonyPrefix]
    [HarmonyLib.HarmonyPatch(typeof(GameManager), nameof(GameManager.BeginSceneTransition))]
    private static void BeginSceneTransition() {
        try {
            WorldToastManager.ClearAll();
        } catch (System.Exception e) {
            Log.Error(e);
        }
    }
}
