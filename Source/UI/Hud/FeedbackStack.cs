using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// Keeps the most recent results in display order. A notice gets a separate slot
/// so replacing it never pushes a practice result off the screen.
/// </summary>
internal sealed class FeedbackStack {
    private const int Capacity = 3;
    private const int Inset = 28;
    private const int Gap = 6;
    private readonly Settings settings;
    private readonly JournalArt art;
    private readonly RectTransform canvas, panel;
    private readonly Image backdrop;
    private Card? newestCorner;
    private readonly Card[] results = new Card[Capacity];
    private readonly Card notice;
    private readonly List<Card> active = new(Capacity + 1);
    private int next;
    private ToastPlacement placement;
    private bool lastThree;
    private float cornerHeight;

    internal bool HasAnchors { get; private set; }

    internal FeedbackStack(RectTransform parent, JournalArt art, Settings settings) {
        canvas = parent;
        this.settings = settings;
        this.art = art;
        placement = settings.Placement.Value;
        lastThree = settings.LastThree.Value;
        panel = Box(parent, "Corner feedback");
        backdrop = panel.Backboard(.88f);
        panel.SetVisible(false);
        notice = new Card(parent, art);
        for (int i = 0; i < results.Length; i++) results[i] = new Card(parent, art);
    }

    internal void Show(Result result) {
        var card = results[next];
        next = (next + 1) % results.Length;
        Prepare(card);
        var technique = result.Technique;
        if (InCorner(card)) {
            var title = ResultText.Title(technique.Name, result.Sequence);
            var detail = ResultText.Details(result, settings.ShowTiming.Value, settings.ShowFrames.Value);
            card.Corner.Show(result.Outcome, title, ResultText.Message(result), detail);
        }
        if (card.Anchor.HasValue) {
            var cue = ResultText.Compact(result) ?? ResultText.Title(technique.ShortName, result.Sequence);
            card.World.Glance(result.Outcome, cue, technique.ShortName);
        }
        Layout();
    }

    internal void Notice(string title, string message) {
        Prepare(notice);
        if (InCorner(notice)) notice.Corner.Show(Outcome.Observed, title, message, null);
        if (notice.Anchor.HasValue) notice.World.Glance(Outcome.Observed, message, title);
        Layout();
    }

    private void Prepare(Card card) {
        SyncSettings();
        if (active.Remove(card)) card.Hide();
        card.Age = card.Offset = 0;
        card.Fade.alpha = 1;
        card.Anchor = null;
        if (placement != ToastPlacement.TopRight) {
            var hero = HeroController.UnsafeInstance;
            if (hero)
                card.Anchor = hero.transform.position + new Vector3(hero.cState.facingRight ? 1 : -1, 2, 0);
        }
        active.Add(card);
    }

    // A result can arrive between scenes, when there is no hero to anchor a cue to.
    private bool InCorner(Card card) => placement != ToastPlacement.World || !card.Anchor.HasValue;

    /// <summary>
    /// Cards stay on screen for the configured number of real seconds.
    /// The pause menu and journal freeze the timer but still allow layout changes.
    /// </summary>
    internal void Advance(bool paused) {
        if (active.Count == 0) return;
        SyncSettings();
        if (paused || Time.timeScale <= 0) return;

        float elapsed = Time.unscaledDeltaTime;
        float lifetime = settings.Duration.Value;
        int count = active.Count;
        for (int i = count - 1; i >= 0; i--) {
            var card = active[i];
            card.Age += elapsed;
            if (card.Age >= lifetime) {
                card.Hide();
                active.RemoveAt(i);
                continue;
            }
            // Extending the display time can put a fading card back at full opacity.
            float opacity = Mathf.Min(1, (lifetime - card.Age) / (lifetime * .2f));
            if (card.Fade.alpha == opacity) continue;
            card.Fade.alpha = opacity;
            if (card == newestCorner) backdrop.canvasRenderer.SetAlpha(opacity);
        }
        if (count != active.Count) Layout();
    }

    internal void Clear() {
        foreach (var card in active) card.Hide();
        active.Clear();
        Layout();
    }

    private void SyncSettings() {
        if (placement != settings.Placement.Value) {
            placement = settings.Placement.Value;
            Clear();
        }
        if (lastThree == settings.LastThree.Value) return;
        lastThree = settings.LastThree.Value;
        Layout();
    }

    private void Layout() {
        cornerHeight = 0;
        newestCorner = null;
        HasAnchors = false;
        float available = canvas.rect.height - 2 * Inset;
        int remaining = lastThree ? Capacity : 1;
        for (int i = active.Count - 1; i >= 0; --i) {
            var card = active[i];
            HasAnchors |= card.Anchor.HasValue;
            var corner = card.Corner.Root;
            bool show = InCorner(card) && (card == notice || remaining > 0);
            // Keep the newest complete results when multiple corrections fill the screen.
            if (show && newestCorner != null && cornerHeight + corner.sizeDelta.y > available) {
                show = false;
                if (card != notice) remaining = 0;
            }
            corner.SetVisible(show);
            if (!show) continue;
            newestCorner ??= card;
            if (card != notice) remaining--;
            corner.anchoredPosition = new Vector2(-Inset, -Inset - cornerHeight);
            cornerHeight += corner.sizeDelta.y;
        }

        // All corner results share one backdrop. It fades with the last visible result.
        panel.SetVisible(newestCorner != null);
        if (newestCorner == null) return;
        backdrop.sprite = art.Backboard;
        panel.At(Vector2.one, -Inset, -Inset, ResultTile.Width, cornerHeight);
        backdrop.canvasRenderer.SetAlpha(newestCorner.Fade.alpha);
    }

    /// <summary>
    /// Projects each cue from the point where the action happened. Older cues have
    /// first choice of rows when the camera brings two anchors together.
    /// </summary>
    internal void PlaceWorld(in Projection view) {
        for (int i = 0; i < active.Count; i++) {
            var card = active[i];
            card.World.Root.SetVisible(card.Anchor is { } point && view.Locate(point, out var local)
                && TryPlace(card, i, local, view.Bounds));
        }
    }

    private bool TryPlace(Card card, int index, Vector2 origin, Rect screen) {
        var tile = card.World.Root;
        var half = tile.sizeDelta / 2;
        float x = Mathf.Clamp(origin.x, screen.xMin + Inset + half.x, screen.xMax - Inset - half.x);
        float floor = screen.yMin + Inset + half.y;
        float ceiling = screen.yMax - Inset - half.y;
        if (cornerHeight > 0 && x + half.x + Gap > screen.xMax - Inset - ResultTile.Width)
            ceiling -= cornerHeight + Gap;
        if (floor > ceiling) return false;

        float start = Mathf.Clamp(origin.y + card.Offset, floor, ceiling);
        float pitch = tile.sizeDelta.y + Gap;
        // Try the current row first, then alternate above and below it.
        for (int step = 0; step <= 2 * index; step++) {
            int row = step % 2 == 0 ? -step / 2 : (step + 1) / 2;
            float y = start + row * pitch;
            if (y < floor || y > ceiling || Overlaps(index, x, y, half.x, pitch)) continue;
            if (row != 0) card.Offset = y - origin.y;
            tile.anchoredPosition = new Vector2(x, y);
            return true;
        }
        return false;
    }

    private bool Overlaps(int index, float x, float y, float halfWidth, float pitch) {
        for (int i = 0; i < index; i++) {
            var other = active[i].World.Root;
            if (!other.gameObject.activeSelf) continue;
            var position = other.anchoredPosition;
            if (Mathf.Abs(position.y - y) < pitch - .01f &&
                Mathf.Abs(position.x - x) < other.sizeDelta.x / 2 + halfWidth + Gap) return true;
        }
        return false;
    }

    private sealed class Card {
        internal readonly CanvasGroup Fade;
        internal readonly ResultTile Corner, World;
        internal Vector3? Anchor;
        internal float Age, Offset;

        internal Card(RectTransform canvas, JournalArt art) {
            var layer = Box(canvas, "Attempt");
            layer.Fill();
            Fade = layer.gameObject.AddComponent<CanvasGroup>();
            Fade.blocksRaycasts = Fade.interactable = false;
            Corner = new ResultTile(layer, art, framed: false);
            Corner.Root.anchorMin = Corner.Root.anchorMax = Corner.Root.pivot = Vector2.one;
            World = new ResultTile(layer, art);
            Hide();
        }

        internal void Hide() {
            Corner.Root.SetVisible(false);
            World.Root.SetVisible(false);
        }
    }
}
