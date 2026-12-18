using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class AssemblyDependencyTests {
    [Fact]
    public void DownspikeHooksDoNotReferenceTheRemovedOwnerField() {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Compatibility", "SpeedrunGym.dll");
        using var stream = File.OpenRead(assemblyPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();

        // A missing native field can fail during JIT compilation, before a hook's catch runs.
        foreach (var handle in metadata.MemberReferences) {
            var member = metadata.GetMemberReference(handle);
            if (member.GetKind() != MemberReferenceKind.Field || member.Parent.Kind != HandleKind.TypeReference
                || metadata.GetString(member.Name) != "heroCtrl") continue;
            var owner = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
            Assert.False(metadata.GetString(owner.Namespace).Length == 0 && metadata.GetString(owner.Name) == "Downspike",
                "The compiled mod must not bind Downspike.heroCtrl, which is absent in game version 1.1.33404.");
        }
    }

    [Fact]
    public void SingleFileInstallIncludesJournalSheetAndCredits() {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Compatibility", "SpeedrunGym.dll");
        var assembly = Assembly.LoadFile(assemblyPath);
        using var sheet = assembly.GetManifestResourceStream("SpeedrunGym.Journal.png");
        using var notices = assembly.GetManifestResourceStream("SpeedrunGym.NOTICES.txt");
        Assert.NotNull(sheet);
        Assert.NotNull(notices);
        Assert.True(notices.Length > 0);

        // JournalArt reads a four by four grid of 64 px cells.
        Span<byte> header = stackalloc byte[24];
        sheet.ReadExactly(header);
        Assert.True(header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        Assert.Equal(256, BinaryPrimitives.ReadInt32BigEndian(header[16..]));
        Assert.Equal(256, BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }

    [Fact]
    public void CoreAssemblyDoesNotReferenceDebugMod() {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Compatibility", "SpeedrunGym.dll");
        using var stream = File.OpenRead(assemblyPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        var references = metadata.AssemblyReferences.Select(handle =>
            metadata.GetString(metadata.GetAssemblyReference(handle).Name));

        // Inspect the compiled DLL, including generated code and method bodies.
        Assert.DoesNotContain("DebugMod", references);
    }
}
