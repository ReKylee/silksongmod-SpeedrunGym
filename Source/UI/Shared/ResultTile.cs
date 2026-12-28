using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

internal static class ResultStyle {
    extension(Outcome outcome) {
        internal Color Tint() => outcome switch {
            Outcome.Success => Jade,
            Outcome.Almost => Amber,
            Outcome.Missed => Coral,
            _ => Sky
        };

        internal Motif Icon() => outcome switch {
            Outcome.Success => Motif.Checked,
            Outcome.Almost => Motif.Star,
            Outcome.Missed => Motif.Close,
            _ => Motif.Empty
        };
    }
}

/// <summary>
/// The journal and the HUD use the same card. Both layouts update <see cref="Root"/>
/// to the size the caller needs to reserve.
/// </summary>
internal sealed class ResultTile {
    internal const int Width = 420;
    private readonly JournalArt art;
    private readonly Image symbol;
    private readonly Text title;
    private readonly Text message;
    private readonly Text detail;
    private readonly Text grade;
    internal readonly RectTransform Root;

    internal ResultTile(RectTransform parent, JournalArt art) {
        this.art = art;
        Root = Box(parent, "Result");
        Root.Frame(art[Motif.Readout], opacity: .97f);
        symbol = Box(Root, "Mark").Paint(art[Motif.Empty], Ivory);
        title = art.Text(Root, "", 16, Silver);
        grade = art.Text(Root, "", 18);
        grade.fontStyle = FontStyle.Bold;
        message = art.Text(Root, "", 20);
        detail = art.Text(Root, "", 17, Gold);
    }

    internal void Show(Outcome outcome, string heading, string text, string? measurements, float width = Width) {
        Paint(outcome);
        symbol.rectTransform.At(Vector2.up, 16, -16, 34, 34);
        grade.enabled = title.enabled = true;
        grade.text = ResultText.Label(outcome);
        title.text = heading;
        message.enabled = !string.IsNullOrEmpty(text);
        message.text = text;
        message.fontSize = 20;
        message.resizeTextForBestFit = false;
        detail.enabled = !string.IsNullOrEmpty(measurements);
        detail.text = measurements ?? "";

        const int left = 62;
        float body = width - left - 16;
        bool columns = detail.enabled && width >= 680;
        float caption = columns ? body * .54f : body;
        float prefix = Mathf.Ceil(grade.preferredWidth) + 6;
        float y = 16 + Mathf.Max(Fit(grade, left, 16, prefix), Fit(title, left + prefix + 8, 16, caption - prefix - 8));
        if (message.enabled) y += 4 + Fit(message, left, y + 4, caption);
        if (detail.enabled) {
            if (columns) y = Mathf.Max(y, 16 + Fit(detail, left + caption + 16, 16, body - caption - 16));
            else y += 6 + Fit(detail, left, y + 6, body);
        }
        Root.sizeDelta = new Vector2(width, Mathf.Max(16 + symbol.rectTransform.sizeDelta.y, y) + 16);
    }

    private static float Fit(Text field, float x, float y, float width) {
        field.rectTransform.At(Vector2.up, x, -y, width, 0);
        float height = Mathf.Ceil(Mathf.Max(field.preferredHeight, field.fontSize * 1.28f));
        field.rectTransform.sizeDelta = new Vector2(width, height);
        return height;
    }

    internal void Glance(Outcome result, string text, string fallback) {
        Paint(result);
        title.enabled = grade.enabled = detail.enabled = false;
        symbol.rectTransform.At(Left, 12, 0, 24, 24);
        message.enabled = true;
        message.fontSize = 18;
        message.resizeTextForBestFit = false;
        message.text = text;
        if (string.IsNullOrEmpty(text) || text.Contains('\n') || message.preferredWidth > 228)
            message.text = fallback;
        float width = Mathf.Min(232, Mathf.Ceil(message.preferredWidth) + 4);
        message.Fit(13, 18);
        message.rectTransform.At(Left, 42, 0, width, 28);
        Root.sizeDelta = new Vector2(width + 56, 44);
    }

    private void Paint(Outcome outcome) {
        symbol.sprite = art[outcome.Icon()];
        symbol.color = grade.color = outcome.Tint();
    }
}
