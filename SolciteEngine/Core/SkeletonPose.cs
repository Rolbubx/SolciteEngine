using OpenTK.Mathematics;

namespace SolciteEngine.Core;

/// <summary>
/// The pose of one object using a skinned model: the local transform of every node, and from it the matrices the GPU skins
/// with. Starts in the pose the model was made in; an <see cref="Scripting.Animator"/> moves it.
/// </summary>
public sealed class SkeletonPose
{
    private readonly Model _model;
    private readonly Matrix4[] _local;
    private readonly Matrix4[] _global;
    private readonly float[]?[] _partBones;   // per model part: the bone matrices, 16 floats each (null for a part without a skin)
    private bool _dirty = true;

    public SkeletonPose(Model model)
    {
        _model = model;
        Skeleton = model.Skeleton ?? throw new ArgumentException("The model has no skeleton.", nameof(model));
        _local = (Matrix4[])Skeleton.BindLocal.Clone();
        _global = new Matrix4[Skeleton.Count];
        _partBones = new float[model.Parts.Count][];
        Update();
    }

    public Skeleton Skeleton { get; }

    /// <summary>Puts every node back in the pose the model was made in.</summary>
    public void Reset()
    {
        Array.Copy(Skeleton.BindLocal, _local, _local.Length);
        _dirty = true;
    }

    /// <summary>Sets the transform of a node relative to its parent.</summary>
    public void SetLocal(int node, Matrix4 local)
    {
        _local[node] = local;
        _dirty = true;
    }

    public void SetLocal(int node, Vector3 position, Quaternion rotation, Vector3 scale) => SetLocal(node, Skeleton.Compose(position, rotation, scale));

    /// <summary>Where a node is, relative to the model's origin (the pose as of the last <see cref="Update"/>).</summary>
    public Matrix4 NodeMatrix(int node) => _global[node];

    /// <summary>Recomputes the node and bone matrices after the local transforms changed (does nothing if they did not).</summary>
    public void Update()
    {
        if (!_dirty) return;
        _dirty = false;
        var parents = Skeleton.Parents;
        for (int i = 0; i < _local.Length; i++)
            _global[i] = parents[i] < 0 ? _local[i] : _local[i] * _global[parents[i]];

        var parts = _model.Parts;
        for (int p = 0; p < parts.Count; p++)
        {
            var skin = parts[p].Mesh.Skin;
            if (skin == null) continue;
            var bones = _partBones[p] ??= new float[skin.BoneNodes.Length * 16];
            for (int b = 0; b < skin.BoneNodes.Length; b++)
            {
                var m = skin.BoneOffsets[b] * _global[skin.BoneNodes[b]];
                int o = b * 16;
                bones[o] = m.M11; bones[o + 1] = m.M12; bones[o + 2] = m.M13; bones[o + 3] = m.M14;
                bones[o + 4] = m.M21; bones[o + 5] = m.M22; bones[o + 6] = m.M23; bones[o + 7] = m.M24;
                bones[o + 8] = m.M31; bones[o + 9] = m.M32; bones[o + 10] = m.M33; bones[o + 11] = m.M34;
                bones[o + 12] = m.M41; bones[o + 13] = m.M42; bones[o + 14] = m.M43; bones[o + 15] = m.M44;
            }
        }
    }

    /// <summary>The bone matrices to upload for model part <paramref name="part"/> (null if it is not skinned).</summary>
    internal float[]? BonesOf(int part) => _partBones[part];
}
