using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class AssemblyDependencyTests {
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
