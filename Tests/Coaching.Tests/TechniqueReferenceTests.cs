using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using SpeedrunGym.Source.Menu;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class TechniqueReferenceTests {
    private const string Guide = "https://silksong-megathread.fyi/tech/combat/#nail-dash-resets";

    [Theory]
    [InlineData(Guide)]
    [InlineData("https://silksong-megathread.fyi/media/gifs/combat-tech/nail-jump-dash-slow.gif")]
    [InlineData("https://silksong-megathread.fyi/media/gifs/movement-tech/npogo.gif")]
    [InlineData("https://silksong-megathread.fyi/tech/movement/#neutral-pogos--pogo-nils--pogo-lag-canceling")]
    [InlineData("https://github.com/jakobhellermann/silksongmod-SpeedrunGym")]
    [InlineData("https://github.com/jakobhellermann/hk-fsms")]
    public void CatalogReferenceLocationsAreAccepted(string url) {
        Assert.True(TechniqueReference.TryGetUri(url, out var uri));
        Assert.Equal(url, uri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://silksong-megathread.fyi/media/gifs/combat-tech/other/file.gif")]
    [InlineData("https://silksong-megathread.fyi/media/gifs/combat-tech/file.exe")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/tech/combat/#nail-dash-resets")]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://silksong-megathread.fyi/tech/combat/")]
    [InlineData("https://silksong-megathread.fyi.example.com/tech/combat/")]
    [InlineData("https://silksong-megathread.fyi@other.example/tech/combat/")]
    [InlineData("https://user@silksong-megathread.fyi/tech/combat/")]
    [InlineData("https://silksong-megathread.fyi:444/tech/combat/")]
    [InlineData("https://silksong-megathread.fyi/tech/combat/?redirect=other.example")]
    [InlineData("https://silksong-megathread.fyi/other/")]
    [InlineData("https://github.com/another-owner/another-repository")]
    public void OtherLocationsCannotReachTheShellOrClipboard(string? url) {
        Assert.False(TechniqueReference.TryGetUri(url, out _));
    }

    [Fact]
    public async Task BrowserRequestPreservesTheAnchorAndUsesTheRegisteredUrlHandler() {
        ProcessStartInfo? request = null;

        string status = await TechniqueReference.OpenAsync(Guide, info => {
            request = info;
            return null;
        });

        Assert.NotNull(request);
        Assert.Equal(Guide, request.FileName);
        Assert.True(request.UseShellExecute);
        Assert.Empty(request.Arguments);
        Assert.False(request.ErrorDialog);
        Assert.StartsWith("Browser requested.", status);
        Assert.Contains("Copy link", status);
    }

    [Fact]
    public async Task MissingBrowserHandlerReportsFailureWithACopyFallback() {
        string status = await TechniqueReference.OpenAsync(Guide,
            _ => throw new Win32Exception("No browser is registered."));

        Assert.Contains("Could not start your browser", status);
        Assert.Contains("Copy link", status);
    }

    [Fact]
    public async Task InvalidReferenceNeverCallsTheShell() {
        bool called = false;

        string status = await TechniqueReference.OpenAsync("file:///tmp/run", _ => {
            called = true;
            return null;
        });

        Assert.False(called);
        Assert.Equal("This reference link is unavailable.", status);
    }

    [Fact]
    public void CopyPreservesTheAnchorAndRunsOnTheCallingThread() {
        string? copied = null;
        int callerThread = Environment.CurrentManagedThreadId;
        int clipboardThread = -1;

        string status = TechniqueReference.Copy(Guide, value => {
            copied = value;
            clipboardThread = Environment.CurrentManagedThreadId;
        });

        Assert.Equal(Guide, copied);
        Assert.Equal(callerThread, clipboardThread);
        Assert.StartsWith("Link copied.", status);
    }

    [Fact]
    public void ClipboardFailureIsReportedWithoutClaimingACopy() {
        string status = TechniqueReference.Copy(Guide,
            _ => throw new InvalidOperationException("Clipboard is unavailable."));

        Assert.Contains("Could not copy the link", status);
        Assert.Contains("Open reference", status);
    }

    [Fact]
    public void InvalidReferenceNeverChangesTheClipboard() {
        bool called = false;
        string status = TechniqueReference.Copy("https://other.example/", _ => called = true);

        Assert.False(called);
        Assert.Equal("This reference link is unavailable.", status);
    }
}
