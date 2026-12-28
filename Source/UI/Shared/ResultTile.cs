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
/// The journal, corner readout and world cues share this result layout.
/// <see cref="Root"/> reports the size the caller needs to reserve.
/// </summary>
internal sealed class ResultTile {
    internal const int Width = 420;
    private readonly JournalArt art;
    private readonly Image symbol, flourish;
    private readonly Image? shadow;
    private readonly Text title;
    private readonly Text message;
    private readonly Text detail;
    private readonly Text grade;
    internal readonly RectTransform Root;

    internal ResultTile(RectTransform parent, JournalArt art, bool framed = true) {
        this.art = art;
        Root = Box(parent, "Result");
        if (framed) shadow = Root.Backboard();
        flourish = Box(Root, "Fleur").Paint(art.BottomFleur, Gold);
        flourish.preserveAspect = true;
        symbol = Box(Root, "Mark").Paint(art[Motif.Empty], Ivory);
        title = art.Text(Root, "", 22);
        grade = art.Text(Root, "", 18, Ivory, TextAnchor.MiddleRight);
        message = art.Text(Root, "", 20);
        detail = art.Text(Root, "", 19, Gold);
    }

    internal void Show(Result result, bool timing, bool frames) =>
        Show(result.Outcome, ResultText.Title(result.Technique.Name, result.Sequence),
            ResultText.Message(result), ResultText.Details(result, timing, frames));

    internal void Show(Outcome outcome, string heading, string text, string? measurements, float width = Width) {
        Paint(outcome);
        const int padding = 16;
        const int mark = 30;
        symbol.rectTransform.At(Vector2.up, padding, -padding, mark, mark);
        title.font = art.Heading;
        grade.enabled = outcome is Outcome.Almost or Outcome.Missed;
        grade.text = ResultText.Label(outcome);
        title.text = heading;
        message.enabled = !string.IsNullOrEmpty(text);
        message.text = text;
        detail.enabled = !string.IsNullOrEmpty(measurements);
        detail.text = measurements ?? "";

        const int left = padding + mark + 10;
        float body = width - left - padding;
        bool columns = detail.enabled && width >= 680;
        float caption = columns ? body * .54f : body;
        float gradeWidth = grade.enabled ? Mathf.Ceil(grade.preferredWidth) + 8 : 0;
        float y = padding + Fit(title, left, padding, caption - gradeWidth);
        if (grade.enabled) Fit(grade, left + caption - gradeWidth, padding + 3, gradeWidth);
        if (message.enabled) y += 4 + Fit(message, left, y + 4, caption);
        if (columns) {
            float detailLeft = left + caption + padding;
            y = Mathf.Max(y, padding + Fit(detail, detailLeft, padding, width - detailLeft - padding));
        } else if (detail.enabled) {
            y += 6 + Fit(detail, left, y + 6, body);
        }
        Root.sizeDelta = new Vector2(width, Mathf.Max(padding + mark, y) + padding + 8);
        flourish.rectTransform.At(Bottom, 0, 0, 190, 28);
    }

    private static float Fit(Text field, float x, float y, float width) {
        field.rectTransform.At(Vector2.up, x, -y, width, 0);
        float height = Mathf.Ceil(Mathf.Max(field.preferredHeight, field.fontSize * 1.28f));
        field.rectTransform.sizeDelta = new Vector2(width, height);
        return height;
    }

    internal void Glance(Result result) {
        var name = result.Technique.ShortName;
        Glance(result.Outcome, ResultText.Compact(result) ?? ResultText.Title(name, result.Sequence), name);
    }

    internal void Glance(Outcome result, string text, string fallback) {
        Paint(result);
        title.enabled = grade.enabled = detail.enabled = false;
        symbol.rectTransform.At(Left, 8, 0, 30, 30);
        message.fontSize = 21;
        message.resizeTextForBestFit = false;
        // Keep a short correction visible even when it needs a second line.
        message.text = string.IsNullOrEmpty(text) ? fallback : text;
        const int maxWidth = 326;
        message.rectTransform.At(Left, 46, 0, maxWidth, 46);
        if (message.preferredHeight > 54) message.text = fallback;
        float width = Mathf.Min(maxWidth, Mathf.Ceil(message.preferredWidth) + 4);
        message.Fit(16, 21);
        message.rectTransform.sizeDelta = new Vector2(width, 46);
        Root.sizeDelta = new Vector2(width + 56, 60);
        flourish.rectTransform.At(Bottom, 0, -7, 150, 21);
    }

    private void Paint(Outcome outcome) {
        if (shadow) shadow!.sprite = art.Backboard;
        flourish.sprite = art.BottomFleur;
        flourish.enabled = flourish.sprite;
        symbol.sprite = art[outcome.Icon()];
        symbol.color = grade.color = outcome.Tint();
    }
}
