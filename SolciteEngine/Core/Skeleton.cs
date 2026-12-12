using OpenTK.Mathematics;

namespace SolciteEngine.Core;

/// <summary>
/// The node tree of an animated model plus the bones the skinned meshes are bound to. Nodes are stored parents first,
/// so a pose is evaluated in one pass. Shared by every object using the model; the per-object state is the <see cref="Animator"/>.
/// </summary>
public sealed class Skeleton
{
    /// <summary>The most bones the lit and shadow shaders can skin with (the size of <c>uBones</c>).</summary>
    public const int MaxBones = 128;

    public required string[] NodeNames { get; init; }

    /// <summary>Parent node of each node (-1 for the root). Always smaller than the node's own index.</summary>
    public required int[] Parents { get; init; }

    public required Vector3[] BindPosition { get; init; }
    public required Quaternion[] BindRotation { get; init; }
    public required Vector3[] BindScale { get; init; }

    /// <summary>The node each bone follows.</summary>
    public required int[] BoneNodes { get; init; }

    /// <summary>Takes a vertex from mesh space into the bone's space at bind time (identity for rigid parts).</summary>
    public required Matrix4[] BoneOffsets { get; init; }

    public int NodeCount => NodeNames.Length;
    public int BoneCount => BoneNodes.Length;

    /// <summary>Index of the node called <paramref name="name"/>, or -1.</summary>
    public int FindNode(string name) => Array.IndexOf(NodeNames, name);

    public static Matrix4 Compose(Vector3 position, Quaternion rotation, Vector3 scale) =>
        Matrix4.CreateScale(scale) * Matrix4.CreateFromQuaternion(rotation) * Matrix4.CreateTranslation(position);
}

/// <summary>Position, rotation and scale keys of one node over time (times in seconds, ascending). Empty arrays = not animated.</summary>
public sealed class NodeTrack
{
    public required int Node { get; init; }
    public required float[] PositionTimes { get; init; }
    public required Vector3[] Positions { get; init; }
    public required float[] RotationTimes { get; init; }
    public required Quaternion[] Rotations { get; init; }
    public required float[] ScaleTimes { get; init; }
    public required Vector3[] Scales { get; init; }

    internal static int Segment(float[] times, float t, out float blend)
    {
        blend = 0;
        if (times.Length == 1 || t <= times[0]) return 0;
        int last = times.Length - 1;
        if (t >= times[last]) return last;
        int lo = 0, hi = last;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (times[mid] <= t) lo = mid; else hi = mid;
        }
        float span = times[hi] - times[lo];
        blend = span > 1e-8f ? (t - times[lo]) / span : 0;
        return lo;
    }

    internal Vector3 SamplePosition(float t, Vector3 fallback) => Sample(PositionTimes, Positions, t, fallback);
    internal Vector3 SampleScale(float t, Vector3 fallback) => Sample(ScaleTimes, Scales, t, fallback);

    private static Vector3 Sample(float[] times, Vector3[] values, float t, Vector3 fallback)
    {
        if (times.Length == 0) return fallback;
        int i = Segment(times, t, out float blend);
        return blend == 0 ? values[i] : Vector3.Lerp(values[i], values[i + 1], blend);
    }

    internal Quaternion SampleRotation(float t, Quaternion fallback)
    {
        if (RotationTimes.Length == 0) return fallback;
        int i = Segment(RotationTimes, t, out float blend);
        return blend == 0 ? Rotations[i] : Quaternion.Slerp(Rotations[i], Rotations[i + 1], blend);
    }
}

/// <summary>One named animation of a model (a walk cycle, a door opening...).</summary>
public sealed class AnimationClip
{
    public required string Name { get; init; }

    /// <summary>Length in seconds.</summary>
    public required float Duration { get; init; }

    public required NodeTrack[] Tracks { get; init; }
}
