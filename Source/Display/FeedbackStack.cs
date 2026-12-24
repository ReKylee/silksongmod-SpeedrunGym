using System;
using System.Collections.Generic;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

internal sealed class FeedbackStack {
    private const int Capacity = 3;
    private const int Inset = 28;
    private const int Gap = 6;
    private readonly Settings settings;
    private readonly List<Card> active = new(Capacity + 1);
    private readonly Stack<Card> idle = new(Capacity);
    private readonly Card notice;
    private ToastPlacement placement;
    private bool three;
    private float cornerHeight, lifetime;

    internal bool HasAnchors { get; private set; }

    internal FeedbackStack(RectTransform parent, JournalArt art, Settings settings) {
        this.settings = settings;
        placement = settings.Placement.Value;
        three = settings.LastThree.Value;
        notice = new Card(parent, art);
        for (int i = 0; i < Capacity; i++) idle.Push(new Card(parent, art));
    }

    internal void Add(string title, string summary, string shortTitle, Result? result = null) {
        try {
            SyncLayout();
            if (!result.HasValue) {
                if (active.Remove(notice)) notice.Hide();
            } else if (idle.Count == 0) {
                Remove(active[0] == notice ? 1 : 0);
            }

            var card = result.HasValue ? idle.Peek() : notice;
            var grade = result?.Verdict ?? Verdict.Observed;
            card.Age = card.Offset = 0;
            card.Anchor = null;
            card.Fade.alpha = 1;
            if (placement != ToastPlacement.TopRight) {
                var hero = HeroController.UnsafeInstance;
                if (hero) {
                    card.Anchor = hero.transform.position + new Vector3(hero.cState.facingRight ? 1 : -1, 2, 0);
                    card.World.Glance(grade, result?.Compact ?? summary, shortTitle);
                }
            }
            card.InCorner = placement != ToastPlacement.World || !card.Anchor.HasValue;
            if (card.InCorner) {
                var detail = result is { } attempt
                    ? Metrics.Format(attempt, settings.ShowTiming.Value, settings.ShowFrames.Value) : null;
                card.Corner.Show(grade, title, summary, detail);
            }
            if (result.HasValue) idle.Pop();
            active.Add(card);
            Layout();
        } catch (Exception error) {
            Log.Error("Could not show practice feedback", error);
        }
    }

    internal void Step(float elapsed) {
        if (active.Count == 0) return;
        SyncLayout();
        bool rescale = lifetime != settings.Duration.Value;
        if (elapsed <= 0 && !rescale) return;
        lifetime = settings.Duration.Value;
        int total = active.Count;
        for (int i = total - 1; i >= 0; --i) {
            var card = active[i];
            card.Age += elapsed;
            if (card.Age >= lifetime) Remove(i);
            else if (rescale || card.Age > lifetime * .8f)
                card.Fade.alpha = Mathf.Clamp01((lifetime - card.Age) / (lifetime * .2f));
        }
        if (total != active.Count) Layout();
    }

    private void Remove(int index) {
        var card = active[index];
        card.Hide();
        active.RemoveAt(index);
        if (card != notice) idle.Push(card);
    }

    internal void Clear() {
        while (active.Count > 0) Remove(active.Count - 1);
        HasAnchors = false;
        cornerHeight = 0;
    }

    private void SyncLayout() {
        if (placement != settings.Placement.Value) {
            placement = settings.Placement.Value;
            Clear();
        }
        if (three == settings.LastThree.Value) return;
        three = settings.LastThree.Value;
        Layout();
    }

    private void Layout() {
        cornerHeight = 0;
        HasAnchors = false;
        int limit = three ? Capacity : 1;
        for (int i = active.Count - 1; i >= 0; --i) {
            var card = active[i];
            HasAnchors |= card.Anchor.HasValue;
            bool show = card.InCorner && (card == notice || limit-- > 0);
            card.Corner.Root.SetVisible(show);
            if (!show) continue;
            card.Corner.Root.anchoredPosition = new Vector2(-Inset, -Inset - cornerHeight);
            cornerHeight += card.Corner.Root.sizeDelta.y + Gap;
        }
    }

    internal void PlaceWorld(in Projection view) {
        for (int i = 0; i < active.Count; i++) {
            var card = active[i];
            card.World.Root.SetVisible(card.Anchor is { } point && view.Locate(point, out var local)
                && TryPlace(card, i, local, view.Bounds));
        }
    }

    // Older cues keep their row. Search outward from the preferred row of each new cue.
    private bool TryPlace(Card card, int index, Vector2 origin, Rect screen) {
        var tile = card.World.Root;
        var half = tile.sizeDelta / 2;
        float x = Mathf.Clamp(origin.x, screen.xMin + Inset + half.x, screen.xMax - Inset - half.x);
        float floor = screen.yMin + Inset + half.y;
        float ceiling = screen.yMax - Inset - half.y;
        if (x + half.x + Gap > screen.xMax - Inset - ResultTile.Width) ceiling -= cornerHeight;
        if (floor > ceiling) return false;
        float start = Mathf.Clamp(origin.y + card.Offset, floor, ceiling);
        float pitch = tile.sizeDelta.y + Gap;
        for (int step = 0; step <= 2 * index; ++step) {
            float y = start + (step % 2 == 0 ? -1 : 1) * ((step + 1) / 2) * pitch;
            if (y < floor || y > ceiling) continue;
            bool free = true;
            for (int j = 0; j < index; j++) {
                var other = active[j].World.Root;
                if (!other.gameObject.activeSelf) continue;
                if (Mathf.Abs(other.anchoredPosition.y - y) >= pitch - .01f ||
                    Mathf.Abs(other.anchoredPosition.x - x) >= other.sizeDelta.x / 2 + half.x + Gap) continue;
                free = false;
                break;
            }
            if (!free) continue;
            if (step > 0) card.Offset = y - origin.y;
            tile.anchoredPosition = new Vector2(x, y);
            return true;
        }
        return false;
    }

    private sealed class Card {
        internal readonly CanvasGroup Fade;
        internal readonly ResultTile Corner, World;
        internal Vector3? Anchor;
        internal float Age, Offset;
        internal bool InCorner;

        internal Card(RectTransform canvas, JournalArt art) {
            var layer = Box(canvas, "Attempt");
            layer.Fill();
            Fade = layer.gameObject.AddComponent<CanvasGroup>();
            Fade.blocksRaycasts = Fade.interactable = false;
            Corner = new ResultTile(layer, art);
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
