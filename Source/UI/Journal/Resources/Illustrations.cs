using System;
using System.Collections.Generic;
using Silksong.AssetHelper.Core;
using Silksong.AssetHelper.ManagedAssets;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Journal;

/// <summary>
/// Looks up an inventory icon or a prompt atlas sprite by the name in the technique.
/// Native tool icons belong to the game. The journal owns the copies returned by
/// <see cref="SpriteAtlas.GetSprite"/> and releases them on disposal.
/// </summary>
internal sealed class Illustrations(JournalArt art) : IDisposable {
    private readonly ManagedAssetBundle bundle = new("atlases_assets_assets/sprites/_atlases/prompts.spriteatlas");
    private readonly Dictionary<string, Sprite?> copies = new(StringComparer.Ordinal);
    private SpriteAtlas? atlas;
    private Action? refresh;
    private bool disposed;

    internal Sprite Get(string name) {
        try {
            var tool = ToolItemManager.UnsafeInstance ? ToolItemManager.GetToolByName(name) : null;
            if (tool is ToolItemSkill skill && skill.PromptSprite) return skill.PromptSprite;
            if (tool && tool!.InventorySpriteBase) return tool.InventorySpriteBase;
            if (atlas) {
                if (!copies.TryGetValue(name, out var sprite)) copies.Add(name, sprite = atlas!.GetSprite(name));
                if (sprite) return sprite!;
            }
        } catch (Exception error) {
            Log.Warning($"Could not read {name}. {error.Message}");
        }
        return art[Motif.Wings];
    }

    /// <summary>
    /// Load the prompt atlas on the first visit after Addressables is ready. A visit
    /// during a pending load shares the original request.
    /// </summary>
    internal void Request(Action redraw) {
        if (disposed || refresh != null || atlas || !AddressablesData.IsAddressablesLoaded) return;
        refresh = redraw;
        try {
            var request = bundle.Load();
            request.Completed += LoadAtlas;
        } catch (Exception error) {
            Failed(error.Message);
        }
    }

    private void LoadAtlas(AsyncOperationHandle<IAssetBundleResource> request) {
        if (disposed) return;
        try {
            var assets = request.Result?.GetAssetBundle();
            if (!assets) {
                Failed("Bundle missing");
                return;
            }
            var names = assets!.GetAllAssetNames();
            var path = names.Length == 1 ? names[0] :
                Array.Find(names, name => name.EndsWith("/prompts.spriteatlas", StringComparison.OrdinalIgnoreCase));
            if (path == null) {
                Failed("Atlas missing");
                return;
            }
            assets.LoadAssetAsync<SpriteAtlas>(path).completed += Ready;
        } catch (Exception error) {
            Failed(error.Message);
        }
    }

    private void Ready(AsyncOperation operation) {
        if (disposed) return;
        atlas = ((AssetBundleRequest)operation).asset as SpriteAtlas;
        if (!atlas) {
            Failed("Atlas unavailable");
            return;
        }
        var redraw = refresh;
        refresh = null;
        redraw?.Invoke();
    }

    private void Failed(string reason) {
        Log.Warning($"Could not load journal illustrations. {reason}");
        refresh = null;
        bundle.Unload();
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        refresh = null;
        foreach (var sprite in copies.Values)
            if (sprite) Object.Destroy(sprite);
        copies.Clear();
        bundle.Unload();
    }
}
