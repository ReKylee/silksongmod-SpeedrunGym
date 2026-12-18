using SpeedrunGym.Coaching;
using SpeedrunGym.Source.WorldToasts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

// The same result fits a corner toast, the journal and the performance page.
internal sealed class ResultCard {
    private readonly JournalArt art;
    private readonly Image icon;
    private readonly Text verdict;
    private readonly Text title;
    private readonly Text cue;
    private readonly Text timing;
    internal RectTransform Rect { get; }

    internal ResultCard(RectTransform rect, Font font, JournalArt art) {
        Rect = rect;
        this.art = art;
        var panel = JournalArt.Frame(rect.gameObject.AddComponent<Image>(), art.Readout);
        panel.raycastTarget = false;
        panel.color = new Color(1, 1, 1, .96f);
        icon = Child("Outcome").gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        verdict = Label("Verdict", 18, MenuPalette.Text);
        verdict.fontStyle = FontStyle.Bold;
        title = Label("Technique", 16, MenuPalette.Muted);
        cue = Label("Cue", 20, MenuPalette.Text);
        timing = Label("Timing", 17, MenuPalette.Accent);

        RectTransform Child(string name) {
            var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            child.SetParent(rect, false);
            child.anchorMin = child.anchorMax = child.pivot = Vector2.up;
            return child;
        }

        Text Label(string name, int size, Color color) {
            var text = Child(name).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }
    }

    private void ShowVerdict(CoachVerdict result) {
        verdict.text = result switch {
            CoachVerdict.Good => "Good",
            CoachVerdict.Almost => "Almost",
            CoachVerdict.Missed => "Missed",
            CoachVerdict.Interrupted => "Interrupted",
            _ => "Observed",
        };
        icon.sprite = result switch {
            CoachVerdict.Good => art.Checked,
            CoachVerdict.Almost => art.Star,
            CoachVerdict.Missed => art.Close,
            CoachVerdict.Interrupted => art.Reset,
            _ => art.Empty,
        };
        icon.color = verdict.color = MenuPalette.Outcome(result);
    }

    internal float ShowLatest(float width, AttemptHistory history) {
        Rect.gameObject.SetActive(history.Count > 0);
        if (history.Count == 0) return 0;
        var latest = history[history.Count - 1];
        return Show(width, "Last attempt", latest.Verdict, latest.Message, latest.Detail);
    }

    internal Vector2 ShowFeedback(ToastPlacement placement, string technique, CoachVerdict result,
        string message, string? detail, string? compactMessage) {
        if (placement == ToastPlacement.TopRight) {
            const float width = 420;
            return new Vector2(width, Show(width, technique, result, message, detail));
        }

        string hint = compactMessage ?? message;
        if (hint.Length > 23 || hint.Contains("\n")) hint = technique;
        return ShowGlance(result, hint);
    }

    private float Show(float width, string heading, CoachVerdict result, string message, string? detail) {
        ShowVerdict(result);
        title.enabled = true;
        title.text = heading;
        cue.resizeTextForBestFit = false;
        cue.fontSize = 20;
        cue.text = message;
        timing.enabled = !string.IsNullOrWhiteSpace(detail);
        timing.text = detail ?? "";

        const float left = 64, padding = 16;
        bool split = timing.enabled && width >= 660;
        float body = width - left - padding;
        float textWidth = split ? body * .53f : body;
        float verdictWidth = Mathf.Ceil(verdict.preferredWidth) + 4;
        float top = padding;
        float titleHeight = PlaceText(title, left + verdictWidth + 12, top, textWidth - verdictWidth - 12);
        top += Mathf.Max(titleHeight, PlaceText(verdict, left, top, verdictWidth)) + 4;
        top += PlaceText(cue, left, top, textWidth);
        if (timing.enabled) {
            if (split) {
                float height = PlaceText(timing, left + textWidth + 20, padding, body - textWidth - 20);
                top = Mathf.Max(top, padding + height);
                timing.rectTransform.anchoredPosition = new Vector2(left + textWidth + 20, -(top + padding - height) / 2);
            } else {
                top += 8;
                top += PlaceText(timing, left, top, body);
            }
        }
        Place(icon.rectTransform, padding, padding + 1, 36, 36);
        return top + padding;
    }

    private Vector2 ShowGlance(CoachVerdict result, string message) {
        ShowVerdict(result);
        title.enabled = timing.enabled = false;
        cue.text = message;
        cue.fontSize = 16;
        cue.resizeTextMinSize = 13;
        cue.resizeTextMaxSize = 16;
        cue.resizeTextForBestFit = true;
        float width = Mathf.Clamp(Mathf.Max(verdict.preferredWidth, cue.preferredWidth) + 60, 126, 246);
        const float height = 64;
        Place(icon.rectTransform, 10, (height - 28) * .5f, 28, 28);
        Place(verdict.rectTransform, 44, 8, width - 56, 24);
        Place(cue.rectTransform, 44, 32, width - 56, 22);
        return new Vector2(width, height);
    }

    private static float PlaceText(Text text, float x, float y, float width) {
        var rect = text.rectTransform;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        float height = Mathf.Ceil(Mathf.Max(text.preferredHeight, text.fontSize * 1.3f));
        Place(rect, x, y, width, height);
        return height;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height) {
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
