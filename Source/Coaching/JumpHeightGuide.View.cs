using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Coaching;

internal static partial class JumpHeightGuide {
    private sealed class HeightView {
        private static readonly Color Ivory = new(0.94f, 0.93f, 0.87f);
        private static readonly Color Muted = new(0.70f, 0.75f, 0.73f);
        private static readonly Color Teal = new(0.48f, 0.69f, 0.62f);
        private static readonly Color Gold = new(0.83f, 0.68f, 0.43f);

        private readonly GameObject gameObject;
        private readonly RectTransform canvasRect;
        private readonly RectTransform ruler;
        private readonly RectTransform spine;
        private readonly RectTransform targetBand;
        private readonly RectTransform currentMarker;
        private readonly RectTransform lastMarker;
        private readonly Text title;
        private readonly Text result;
        private readonly Text explanation;
        private readonly Text currentLabel;
        private readonly Text lastLabel;
        private readonly Text targetLabel;
        private Camera? camera;
        private float nextCameraLookup;

        internal HeightView() {
            canvasRect = Rect("SpeedrunGymHeightGuide", null);
            gameObject = canvasRect.gameObject;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            Object.DontDestroyOnLoad(gameObject);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var panel = Rect("HeightReadout", canvasRect);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(28, 28);
            panel.sizeDelta = new Vector2(442, 176);
            Fill(panel, new Color(0.055f, 0.067f, 0.071f, 0.94f));
            var accent = Rect("Accent", panel);
            accent.anchorMin = Vector2.zero;
            accent.anchorMax = Vector2.up;
            accent.offsetMin = Vector2.zero;
            accent.offsetMax = new Vector2(3, 0);
            Fill(accent, Teal);

            title = Label("Technique", panel, font, 20, Muted);
            PlaceText(title, 18, 18, 406, 26);
            result = Label("Result", panel, font, 22, Ivory);
            result.fontStyle = FontStyle.Bold;
            PlaceText(result, 18, 48, 406, 30);
            explanation = Label("Explanation", panel, font, 18, Ivory);
            explanation.verticalOverflow = VerticalWrapMode.Truncate;
            PlaceText(explanation, 18, 86, 406, 76);

            ruler = Rect("HeightRuler", canvasRect);
            ruler.sizeDelta = Vector2.zero;
            spine = Rect("Scale", ruler);
            spine.pivot = new Vector2(0.5f, 0);
            Fill(spine, new Color(Muted.r, Muted.g, Muted.b, 0.45f));
            var baseline = Rect("LaunchFloor", ruler);
            baseline.sizeDelta = new Vector2(46, 2);
            Fill(baseline, Muted);
            var baselineLabel = Label("FloorLabel", ruler, font, 18, Muted);
            baselineLabel.text = "Floor";
            baselineLabel.rectTransform.anchoredPosition = new Vector2(38, -16);
            baselineLabel.rectTransform.sizeDelta = new Vector2(80, 26);

            targetBand = Rect("ReferenceBand", ruler);
            Fill(targetBand, new Color(Teal.r, Teal.g, Teal.b, 0.32f));
            targetLabel = Label("TargetLabel", ruler, font, 18, Teal);
            targetLabel.text = "Target";
            targetLabel.rectTransform.sizeDelta = new Vector2(90, 26);
            currentMarker = Rect("CurrentHeight", ruler);
            currentMarker.sizeDelta = new Vector2(34, 3);
            Fill(currentMarker, Ivory);
            currentLabel = Label("CurrentLabel", ruler, font, 18, Ivory);
            currentLabel.text = "Current";
            currentLabel.rectTransform.sizeDelta = new Vector2(90, 26);
            currentLabel.alignment = TextAnchor.MiddleRight;
            lastMarker = Rect("LastHeight", ruler);
            lastMarker.sizeDelta = new Vector2(50, 2);
            Fill(lastMarker, Gold);
            lastLabel = Label("LastLabel", ruler, font, 18, Gold);
            lastLabel.text = "Last";
            lastLabel.rectTransform.sizeDelta = new Vector2(70, 26);
        }

        internal void Show(HeroController hero, bool neutral, float floorY, HeightReference? reference,
            float? lastHeight, string status, string detail, HeightComparison? comparison, bool showRuler) {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            SetText(title, neutral ? "Neutral pogo height" : "Sprint jump height");
            SetText(result, status);
            SetText(explanation, detail);
            result.color = comparison == HeightComparison.Within ? Teal
                : comparison.HasValue ? Gold : Ivory;
            if (!showRuler || !TryGetCamera()) {
                ruler.gameObject.SetActive(false);
                return;
            }

            var position = hero.col2d.bounds.center;
            position.y = floorY;
            var floor = Project(position);
            position.y = hero.col2d.bounds.min.y;
            float currentY = Project(position).y - floor.y;
            float maximum = Mathf.Max(Mathf.Max(3f, FootY(hero) - floorY + 0.4f),
                Mathf.Max((float)(reference?.Maximum ?? 0) + 0.6f, (lastHeight ?? 0) + 0.4f));
            position.y = floorY + maximum;
            float top = Project(position).y - floor.y;
            var bounds = canvasRect.rect;
            if (floor.y < bounds.yMin + 24 || floor.y > bounds.yMax - 40 || top <= 0) {
                ruler.gameObject.SetActive(false);
                return;
            }

            ruler.gameObject.SetActive(true);
            ruler.anchoredPosition = new Vector2(Mathf.Clamp(floor.x - 104, bounds.xMin + 120, bounds.xMax - 160), floor.y);
            spine.sizeDelta = new Vector2(2, Mathf.Min(top, bounds.yMax - floor.y - 30));
            currentMarker.anchoredPosition = new Vector2(0, currentY);
            currentLabel.rectTransform.anchoredPosition = new Vector2(-70, currentY);
            targetBand.gameObject.SetActive(reference.HasValue);
            targetLabel.gameObject.SetActive(reference.HasValue);
            if (reference is { } band) {
                position.y = floorY + (float)band.Minimum;
                float minimum = Project(position).y - floor.y;
                position.y = floorY + (float)band.Maximum;
                float maximumY = Project(position).y - floor.y;
                targetBand.anchoredPosition = new Vector2(0, (minimum + maximumY) / 2);
                targetBand.sizeDelta = new Vector2(46, Mathf.Max(4, maximumY - minimum));
                targetLabel.rectTransform.anchoredPosition = new Vector2(68, maximumY + 18);
            }

            lastMarker.gameObject.SetActive(lastHeight.HasValue);
            lastLabel.gameObject.SetActive(lastHeight.HasValue);
            if (lastHeight is { } last) {
                position.y = floorY + last;
                float lastY = Project(position).y - floor.y;
                lastMarker.anchoredPosition = new Vector2(0, lastY);
                lastLabel.rectTransform.anchoredPosition = new Vector2(62, lastY - 10);
            }
        }

        private bool TryGetCamera() {
            if ((!camera || !camera!.isActiveAndEnabled) && Time.unscaledTime >= nextCameraLookup) {
                camera = Camera.main;
                nextCameraLookup = Time.unscaledTime + 0.5f;
            }
            return camera && camera!.isActiveAndEnabled;
        }

        private Vector2 Project(Vector3 position) {
            var screen = camera!.WorldToScreenPoint(position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var point);
            return point;
        }

        internal void Hide() {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        internal void Dispose() => Object.Destroy(gameObject);

        internal void ResetCamera() {
            camera = null;
            nextCameraLookup = 0;
        }

        private static RectTransform Rect(string name, RectTransform? parent) {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            if (parent) rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private static void Fill(RectTransform rect, Color color) {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static Text Label(string name, RectTransform parent, Font font, int size, Color color) {
            var label = Rect(name, parent).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static void PlaceText(Text text, float left, float top, float width, float height) {
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
            text.alignment = TextAnchor.UpperLeft;
        }

        private static void SetText(Text text, string value) {
            if (text.text != value) text.text = value;
        }
    }
}
