using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class CompatibilityTests {
    [Fact]
    public void PluginDoesNotReferenceTheDownspikeFieldRemovedInPatch33404() {
        var path = Path.Combine(AppContext.BaseDirectory, "Compatibility", "SpeedrunGymPlus.dll");
        using var plugin = new PEReader(File.OpenRead(path));
        var metadata = plugin.GetMetadataReader();
        var owners = from handle in metadata.MemberReferences
                     let member = metadata.GetMemberReference(handle)
                     where member.Parent.Kind == HandleKind.TypeReference
                         && member.GetKind() == MemberReferenceKind.Field
                         && metadata.StringComparer.Equals(member.Name, "heroCtrl")
                     select metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        Assert.DoesNotContain(owners, type => type.Namespace.IsNil && metadata.StringComparer.Equals(type.Name, "Downspike"));
    }
}
