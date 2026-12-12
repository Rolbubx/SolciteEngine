using System.Runtime.InteropServices;
using OpenTK.Mathematics;

namespace SolciteEngine.Core;

/// <summary>Vertex layout: position, normal, UV, tangent, colour (locations 0..4).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Vertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 UV;
    public Vector3 Tangent;
    public Vector4 Color;

    public static readonly int SizeInBytes = Marshal.SizeOf<Vertex>();

    public Vertex(Vector3 position, Vector3 normal, Vector2 uv)
    {
        Position = position;
        Normal = normal;
        UV = uv;
        Tangent = Vector3.UnitX;
        Color = Vector4.One;
    }

    public Vertex(Vector3 position, Vector3 normal, Vector2 uv, Vector4 color) : this(position, normal, uv)
    {
        Color = color;
    }
}

/// <summary>
/// Skinning data of a vertex (locations 6 and 7): up to four bones and their weights. Kept apart from <see cref="Vertex"/>
/// so mesh data files of static models keep their layout.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct SkinVertex
{
    /// <summary>Bone indices (whole numbers stored as floats).</summary>
    public Vector4 BoneIds;
    public Vector4 Weights;

    public static readonly int SizeInBytes = Marshal.SizeOf<SkinVertex>();
}
