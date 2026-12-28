using System;
using System.Collections.Generic;
using Silksong.AssetHelper.Core;
using Silksong.AssetHelper.ManagedAssets;
using SpeedrunGym.Game;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Display;

/// <summary>
/// The game owns inventory art and texture sheets. The journal owns the sprites
/// it takes from those sheets, including copies returned by <see cref="SpriteAtlas.GetSprite"/>.
/// </summary>
internal sealed class Illustrations : IDisposable {
    // Register with AssetHelper in Awake and defer loading until the journal opens.
    private readonly ManagedAsset<SpriteAtlas> prompts = ManagedAsset<SpriteAtlas>.FromNonSceneAsset(
        "Assets/Sprites/_Atlases/Prompts.spriteatlas", "atlases_assets_assets/sprites/_atlases/prompts.spriteatlas");
    private readonly ManagedAsset<GameObject> hits = ManagedAsset<GameObject>.FromNonSceneAsset(
        "Assets/Collections/EnemyHitEffects Data/EnemyHitEffects.prefab", "sharedeffects_assets_all");
    private readonly Dictionary<string, Sprite?> copies = new(StringComparer.Ordinal);
    private readonly Dictionary<Texture2D, RenderTexture> thumbnails = [];
    private bool disposed;

    internal void Draw(GlyphImage target, string name) {
        try {
            var tool = ToolItemManager.UnsafeInstance ? ToolItemManager.GetToolByName(name) : null;
            var icon = tool is ToolItemSkill skill && skill.PromptSprite
                ? skill.PromptSprite : tool ? tool!.InventorySpriteBase : null;
            if (icon) {
                target.Illustrate(icon!, ThumbnailSheet(icon!.texture));
                return;
            }
            if (prompts.IsLoaded && prompts.Handle.Result is { } atlas) {
                if (!copies.TryGetValue(name, out var sprite)) copies.Add(name, sprite = atlas.GetSprite(name));
                if (sprite) {
                    target.Illustrate(sprite!, ThumbnailSheet(sprite!.texture));
                    return;
                }
            }
        } catch (Exception error) {
            Log.Warning($"Could not read {name}. {error.Message}");
        }
        target.Illustrate(target.Art[Motif.Wings]);
    }

    /// <summary>
    /// Enemy hit effects are frames in a tk2d collection. Use the frame's UVs so
    /// repacking the game texture does not change which slash appears in the journal.
    /// </summary>
    internal Sprite? Impact(string frame) {
        if (copies.TryGetValue(frame, out var sprite)) return sprite;
        if (!hits.IsLoaded) return null;
        var collection = hits.Handle.Result?.GetComponent<tk2dSpriteCollectionData>();
        var effect = collection?.GetSpriteDefinition(frame);
        if (effect?.material?.mainTexture is Texture2D sheet && effect.uvs is [var first, _, _, var last]) {
            var size = new Vector2(sheet.width, sheet.height);
            var start = Vector2.Scale(Vector2.Min(first, last), size);
            var end = Vector2.Scale(Vector2.Max(first, last), size);
            if (end.x > start.x && end.y > start.y)
                sprite = Sprite.Create(sheet, new Rect(start, end - start), Widgets.Center, 100, 0, SpriteMeshType.FullRect);
        }
        copies.Add(frame, sprite);
        return sprite;
    }

    // Filter each sheet once. Tools, abilities and movement use separate game atlases.
    private Texture ThumbnailSheet(Texture2D source) {
        if (source.mipmapCount > 1) return source;
        if (!thumbnails.TryGetValue(source, out var sheet)) {
            sheet = new RenderTexture(source.width / 2, source.height / 2, 0) {
                useMipMap = true,
                filterMode = FilterMode.Trilinear,
                mipMapBias = -.45f
            };
            thumbnails.Add(source, sheet);
        }
        if (sheet.IsCreated()) return sheet;
        var previous = RenderTexture.active;
        try { Graphics.Blit(source, sheet); }
        finally { RenderTexture.active = previous; }
        return sheet;
    }

    internal void Request(Action redraw) {
        if (disposed || !AddressablesData.IsAddressablesLoaded) return;
        Load(prompts);
        Load(hits);

        void Load<T>(ManagedAsset<T> asset) where T : Object {
            if (asset.HasBeenLoaded) return;
            try {
                asset.Load().Completed += request => {
                    if (disposed) return;
                    if (request.Result) redraw();
                    else {
                        Log.Warning($"Could not load {asset.Key}. {request.OperationException?.Message}");
                        asset.Unload();
                    }
                };
            } catch (Exception error) {
                Log.Warning($"Could not load journal artwork. {error.Message}");
                asset.Unload();
            }
        }
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        foreach (var sprite in copies.Values)
            if (sprite) Object.Destroy(sprite);
        copies.Clear();
        foreach (var sheet in thumbnails.Values) Object.Destroy(sheet);
        thumbnails.Clear();
        hits.Unload();
        prompts.Unload();
    }
}
