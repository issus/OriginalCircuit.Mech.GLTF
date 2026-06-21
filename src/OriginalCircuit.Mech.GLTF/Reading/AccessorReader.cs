using System;
using System.Buffers.Binary;
using System.Numerics;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// Decodes typed element data out of a <see cref="GltfDocument"/>'s accessors and binary buffer.
/// Supports the subset this library writes and needs to read back: <c>VEC3</c> FLOAT attributes and
/// unsigned scalar indices. Pure byte decoding — NativeAOT/trim-safe.
/// </summary>
public static class AccessorReader
{
    /// <summary>Reads a <c>VEC3</c> FLOAT accessor as an array of <see cref="Vector3"/>.</summary>
    public static Vector3[] ReadVector3(GltfDocument document, int accessorIndex)
    {
        ArgumentNullException.ThrowIfNull(document);
        Accessor accessor = GetAccessor(document, accessorIndex);
        if (accessor.Type != "VEC3" || accessor.ComponentType != GltfConstants.Float)
        {
            throw new InvalidOperationException($"Accessor {accessorIndex} is not a VEC3 FLOAT accessor.");
        }

        (byte[] buffer, int baseOffset, int stride) = Locate(document, accessor, elementSize: 12);

        var result = new Vector3[accessor.Count];
        for (int i = 0; i < accessor.Count; i++)
        {
            int offset = baseOffset + (i * stride);
            result[i] = new Vector3(
                BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(offset)),
                BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(offset + 4)),
                BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(offset + 8)));
        }

        return result;
    }

    /// <summary>
    /// Reads a SCALAR unsigned-integer index accessor (UNSIGNED_BYTE/SHORT/INT) as <see cref="int"/>s.
    /// </summary>
    public static int[] ReadIndices(GltfDocument document, int accessorIndex)
    {
        ArgumentNullException.ThrowIfNull(document);
        Accessor accessor = GetAccessor(document, accessorIndex);
        if (accessor.Type != "SCALAR")
        {
            throw new InvalidOperationException($"Accessor {accessorIndex} is not a SCALAR accessor.");
        }

        int componentSize = accessor.ComponentType switch
        {
            GltfConstants.UnsignedByte => 1,
            GltfConstants.UnsignedShort => 2,
            GltfConstants.UnsignedInt => 4,
            _ => throw new InvalidOperationException($"Accessor {accessorIndex} has a non-index component type {accessor.ComponentType}."),
        };

        (byte[] buffer, int baseOffset, int stride) = Locate(document, accessor, componentSize);

        var result = new int[accessor.Count];
        for (int i = 0; i < accessor.Count; i++)
        {
            int offset = baseOffset + (i * stride);
            result[i] = accessor.ComponentType switch
            {
                GltfConstants.UnsignedByte => buffer[offset],
                GltfConstants.UnsignedShort => BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(offset)),
                _ => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(offset))),
            };
        }

        return result;
    }

    private static Accessor GetAccessor(GltfDocument document, int accessorIndex)
    {
        if (document.Root.Accessors is not { } accessors || accessorIndex < 0 || accessorIndex >= accessors.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(accessorIndex), $"No accessor {accessorIndex}.");
        }

        return accessors[accessorIndex];
    }

    private static (byte[] Buffer, int BaseOffset, int Stride) Locate(GltfDocument document, Accessor accessor, int elementSize)
    {
        if (accessor.BufferView is not int viewIndex || document.Root.BufferViews is not { } views || viewIndex >= views.Count)
        {
            throw new InvalidOperationException("Accessor has no resolvable buffer view.");
        }

        BufferView view = views[viewIndex];
        int baseOffset = (view.ByteOffset ?? 0) + (accessor.ByteOffset ?? 0);
        int stride = view.ByteStride ?? elementSize;

        int lastByte = baseOffset + ((accessor.Count - 1) * stride) + elementSize;
        if (accessor.Count > 0 && lastByte > document.Binary.Length)
        {
            throw new InvalidOperationException("Accessor data runs past the end of the buffer.");
        }

        return (document.Binary, baseOffset, stride);
    }
}
