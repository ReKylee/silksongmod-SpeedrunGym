using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class OptionalDependencyTests {
    [Fact]
    public void DebugModIsAbsentFromEveryTypeLayout() {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Compatibility", "SpeedrunGym.dll");
        using var stream = File.OpenRead(assemblyPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        var signatures = new OptionalTypeSignatures();
        var references = new List<string>();

        // Mono resolves fields during IsAssignableFrom, even for private nested
        // types. Scan the built DLL so generated closures are covered too.
        foreach (var handle in metadata.TypeDefinitions) {
            var type = metadata.GetTypeDefinition(handle);
            string typeName = metadata.GetString(type.Name);
            if (signatures.ContainsOptionalType(metadata, type.BaseType))
                references.Add($"{typeName} base type");
            foreach (var contractHandle in type.GetInterfaceImplementations()) {
                var contract = metadata.GetInterfaceImplementation(contractHandle);
                if (signatures.ContainsOptionalType(metadata, contract.Interface))
                    references.Add($"{typeName} interface");
            }
            foreach (var fieldHandle in type.GetFields()) {
                var field = metadata.GetFieldDefinition(fieldHandle);
                if (field.DecodeSignature(signatures, genericContext: null))
                    references.Add($"{typeName}.{metadata.GetString(field.Name)}");
            }
        }

        Assert.Empty(references);
    }

    private sealed class OptionalTypeSignatures : ISignatureTypeProvider<bool, object?> {
        internal bool ContainsOptionalType(MetadataReader reader, EntityHandle handle) => handle.Kind switch {
            HandleKind.TypeReference => GetTypeFromReference(reader, (TypeReferenceHandle)handle, 0),
            HandleKind.TypeSpecification => GetTypeFromSpecification(reader, null, (TypeSpecificationHandle)handle, 0),
            _ => false,
        };

        public bool GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) {
            var type = reader.GetTypeReference(handle);
            return type.ResolutionScope.Kind switch {
                HandleKind.AssemblyReference => reader.GetString(reader.GetAssemblyReference(
                    (AssemblyReferenceHandle)type.ResolutionScope).Name) == "DebugMod",
                HandleKind.TypeReference => GetTypeFromReference(reader, (TypeReferenceHandle)type.ResolutionScope, 0),
                _ => false,
            };
        }

        public bool GetTypeFromSpecification(MetadataReader reader, object? genericContext,
            TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

        public bool GetGenericInstantiation(bool genericType, ImmutableArray<bool> typeArguments) =>
            genericType || typeArguments.Any(value => value);

        public bool GetFunctionPointerType(MethodSignature<bool> signature) =>
            signature.ReturnType || signature.ParameterTypes.Any(value => value);

        public bool GetArrayType(bool elementType, ArrayShape shape) => elementType;
        public bool GetByReferenceType(bool elementType) => elementType;
        public bool GetPointerType(bool elementType) => elementType;
        public bool GetSZArrayType(bool elementType) => elementType;
        public bool GetPinnedType(bool elementType) => elementType;
        public bool GetModifiedType(bool modifier, bool unmodifiedType, bool isRequired) => modifier || unmodifiedType;
        public bool GetGenericMethodParameter(object? genericContext, int index) => false;
        public bool GetGenericTypeParameter(object? genericContext, int index) => false;
        public bool GetPrimitiveType(PrimitiveTypeCode typeCode) => false;
        public bool GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => false;
    }
}
