using System.Text.Json;
using SolciteEngine.Utils;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Silk.NET.Assimp;
using StbImageSharp;
using AiMaterial = Silk.NET.Assimp.Material;
using AiMesh = Silk.NET.Assimp.Mesh;
using AiScene = Silk.NET.Assimp.Scene;
using AiTexture = Silk.NET.Assimp.Texture;

namespace SolciteEngine.Core;

/// <summary>
/// Assimp import for FBX, glTF/GLB, OBJ and friends: triangulates, bakes node transforms, generates normals and
/// tangents when missing, and loads textures (external files, files stored under another machine's paths, and
/// textures embedded in the model file).
/// </summary>
internal static unsafe class ModelLoader
{
    private sealed class Context
    {
        public required Assimp Assimp { get; init; }
        public required AiScene* Scene { get; init; }
        public required string Directory { get; init; }
        public Dictionary<string, Texture?> Textures { get; } = new();
        public Dictionary<string, PendingTexture> Pending { get; } = new();
        public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A texture to decode: from a file, from bytes embedded in the model, or already raw pixels.</summary>
    private sealed class PendingTexture
    {
        public required string Name { get; init; }      // the file path, or "embedded:N"
        public required bool Srgb { get; init; }
        public string? File { get; init; }
        public byte[]? Encoded { get; init; }            // PNG/JPG bytes stored inside the model
        public byte[]? Rgba { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string? Error { get; set; }
    }

    public static Model Load(string path)
    {
        if (!System.IO.File.Exists(path)) throw new FileNotFoundException($"Model file not found: {path}", path);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var assimp = Assimp.GetApi();
        const PostProcessSteps steps =
            PostProcessSteps.Triangulate |
            PostProcessSteps.GenerateSmoothNormals |
            PostProcessSteps.CalculateTangentSpace |
            PostProcessSteps.JoinIdenticalVertices |
            PostProcessSteps.GenerateUVCoords |
            PostProcessSteps.SortByPrimitiveType |
            PostProcessSteps.ImproveCacheLocality |
            PostProcessSteps.LimitBoneWeights;   // at most four bones per vertex (what the skinning shader reads)

        // Static models are flattened below; animated ones keep their node tree and bones.
        const PostProcessSteps flatten =
            PostProcessSteps.RemoveRedundantMaterials |   // identical materials become one...
            PostProcessSteps.OptimizeMeshes |             // ...so meshes sharing a material merge: fewer draw calls
            PostProcessSteps.PreTransformVertices;        // flattens the node tree into world-space meshes

        AiScene* scene = assimp.ImportFile(path, (uint)steps);
        if (scene == null || scene->MRootNode == null || (scene->MFlags & (uint)SceneFlags.Incomplete) != 0)
        {
            string error = assimp.GetErrorStringS();
            if (scene != null) assimp.ReleaseImport(scene);
            throw new InvalidOperationException($"Assimp failed to import '{path}': {error}");
        }

        bool animated = scene->MNumAnimations > 0;
        if (!animated)
        {
            scene = assimp.ApplyPostProcessing(scene, (uint)flatten);
            if (scene == null)
                throw new InvalidOperationException($"Assimp failed to import '{path}': {assimp.GetErrorStringS()}");
        }

        try
        {
            var context = new Context
            {
                Assimp = assimp,
                Scene = scene,
                Directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "",
            };
            context.Files.Add(Path.GetFullPath(path));
            AddCompanionFiles(path, context.Files);
            long importMs = watch.ElapsedMilliseconds;

            // Textures first, all of them decoded at once on every core (the slowest part of loading a big model),
            // while the meshes are built on this thread.
            var used = new List<uint>();
            for (uint i = 0; i < scene->MNumMeshes; i++)
            {
                AiMesh* aiMesh = scene->MMeshes[i];
                if (aiMesh->MNumVertices == 0 || aiMesh->MNumFaces == 0) continue;
                used.Add(i);
                RequestTextures(context, scene->MMaterials[aiMesh->MMaterialIndex]);
            }
            var decoding = DecodeTexturesAsync(context);

            var rig = animated ? BuildRig(scene) : null;
            var meshes = new List<(uint index, Mesh mesh)>();
            foreach (uint i in used) meshes.Add((i, BuildMesh(scene->MMeshes[i], rig, i)));

            decoding.Wait();
            long decodedMs = watch.ElapsedMilliseconds;
            UploadTextures(context);
            long uploadMs = watch.ElapsedMilliseconds - decodedMs;

            var parts = new List<ModelPart>();
            foreach (var (i, mesh) in meshes)
            {
                AiMesh* aiMesh = scene->MMeshes[i];
                var material = BuildMaterial(context, scene->MMaterials[aiMesh->MMaterialIndex]);
                if (path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase))
                    material.Color = LinearToSrgb(material.Color);
                string name = aiMesh->MName.AsString;
                parts.Add(new ModelPart(mesh, material, string.IsNullOrEmpty(name) ? $"mesh{i}" : name));
            }

            if (parts.Count == 0) throw new InvalidOperationException($"'{path}' contains no triangle meshes.");

            var model = new Model(Path.GetFileName(path), parts, context.Textures.Values.OfType<Texture>())
            {
                SourcePath = Path.GetFullPath(path),
            };
            model.SourceFiles = context.Files.ToList();
            if (rig != null && rig.Bones.Count > 0)
            {
                model.Skeleton = rig.ToSkeleton();
                model.Clips = BuildClips(scene, rig);
            }
            int textureCount = context.Textures.Values.Count(t => t != null);
            Log.Info($"'{Path.GetFileName(path)}': {parts.Count} part(s), {parts.Sum(p => p.Mesh.Indices.Length / 3)} triangles, " +
                     (model.Clips.Count > 0 ? $"{model.Clips.Count} animation(s), " : "") +
                     $"{textureCount} texture(s) in {watch.ElapsedMilliseconds} ms (Assimp {importMs} ms" +
                     (textureCount > 0 ? $", textures decoded {decodedMs - importMs} ms, GPU upload {uploadMs} ms)." : ")."));
            return model;
        }
        finally
        {
            assimp.ReleaseImport(scene);
        }
    }

    // ---- meshes ----------------------------------------------------------------------------------

    private static Mesh BuildMesh(AiMesh* m, Rig? rig, uint meshIndex)
    {
        var vertices = new Vertex[m->MNumVertices];
        bool hasNormals = m->MNormals != null;
        bool hasUvs = m->MTextureCoords[0] != null;
        bool hasTangents = m->MTangents != null;
        bool hasColors = m->MColors[0] != null;

        for (int v = 0; v < vertices.Length; v++)
        {
            var p = m->MVertices[v];
            vertices[v].Position = new Vector3(p.X, p.Y, p.Z);
            vertices[v].Color = Vector4.One;

            if (hasNormals)
            {
                var n = m->MNormals[v];
                vertices[v].Normal = new Vector3(n.X, n.Y, n.Z);
            }
            if (hasUvs)
            {
                var uv = m->MTextureCoords[0][v];
                vertices[v].UV = new Vector2(uv.X, uv.Y);
            }
            if (hasTangents)
            {
                var t = m->MTangents[v];
                vertices[v].Tangent = new Vector3(t.X, t.Y, t.Z);
            }
            if (hasColors)
            {
                var c = m->MColors[0][v];
                vertices[v].Color = new Vector4(c.X, c.Y, c.Z, c.W);
            }
        }

        var indices = new List<uint>((int)m->MNumFaces * 3);
        for (uint f = 0; f < m->MNumFaces; f++)
        {
            var face = m->MFaces[f];
            if (face.MNumIndices != 3) continue; // points/lines are skipped
            indices.Add(face.MIndices[0]);
            indices.Add(face.MIndices[1]);
            indices.Add(face.MIndices[2]);
        }
        var indexArray = indices.ToArray();

        if (!hasNormals) Mesh.GenerateNormals(vertices, indexArray);

        SkinVertex[]? skin = rig != null ? BuildSkin(m, rig, meshIndex, vertices) : null;
        return new Mesh(vertices, indexArray, OpenTK.Graphics.OpenGL4.PrimitiveType.Triangles,
            generateTangents: !hasTangents, skin: skin);
    }

    // ---- skeleton and animations -----------------------------------------------------------------

    /// <summary>The node tree and bones collected while importing an animated model.</summary>
    private sealed class Rig
    {
        public readonly List<string> Names = new();
        public readonly List<int> Parents = new();
        public readonly List<Matrix4> Local = new();
        public readonly List<Matrix4> Global = new();
        public readonly Dictionary<string, int> NodeByName = new();
        public readonly Dictionary<uint, int> NodeOfMesh = new();   // the first node that uses a mesh
        public readonly HashSet<int> Animated = new();               // nodes under (or on) an animated node
        public readonly List<int> Bones = new();                     // node of each bone
        public readonly List<Matrix4> Offsets = new();
        public readonly Dictionary<int, int> BoneOfNode = new();

        public int BoneFor(int node, Matrix4 offset)
        {
            if (BoneOfNode.TryGetValue(node, out int bone)) return bone;
            bone = Bones.Count;
            BoneOfNode[node] = bone;
            Bones.Add(node);
            Offsets.Add(offset);
            return bone;
        }

        public Skeleton ToSkeleton()
        {
            var position = new Vector3[Names.Count];
            var rotation = new Quaternion[Names.Count];
            var scale = new Vector3[Names.Count];
            for (int i = 0; i < Names.Count; i++)
            {
                var m = Local[i];
                position[i] = m.ExtractTranslation();
                scale[i] = m.ExtractScale();
                rotation[i] = m.ExtractRotation();
            }
            return new Skeleton
            {
                NodeNames = Names.ToArray(), Parents = Parents.ToArray(),
                BindPosition = position, BindRotation = rotation, BindScale = scale,
                BoneNodes = Bones.ToArray(), BoneOffsets = Offsets.ToArray(),
            };
        }
    }

    /// <summary>Assimp matrices are row-major with column vectors; OpenTK's are the transpose.</summary>
    private static Matrix4 ToMatrix(System.Numerics.Matrix4x4 m) => new(
        m.M11, m.M21, m.M31, m.M41,
        m.M12, m.M22, m.M32, m.M42,
        m.M13, m.M23, m.M33, m.M43,
        m.M14, m.M24, m.M34, m.M44);

    private static Rig BuildRig(AiScene* scene)
    {
        var rig = new Rig();

        var channelNodes = new HashSet<string>();
        for (uint a = 0; a < scene->MNumAnimations; a++)
        {
            var animation = scene->MAnimations[a];
            for (uint c = 0; c < animation->MNumChannels; c++)
                channelNodes.Add(animation->MChannels[c]->MNodeName.AsString);
        }

        void Visit(Node* node, int parent, bool animatedAbove)
        {
            int index = rig.Names.Count;
            string name = node->MName.AsString;
            var local = ToMatrix(node->MTransformation);
            rig.Names.Add(name);
            rig.Parents.Add(parent);
            rig.Local.Add(local);
            rig.Global.Add(parent < 0 ? local : local * rig.Global[parent]);
            rig.NodeByName.TryAdd(name, index);
            bool animated = animatedAbove || channelNodes.Contains(name);
            if (animated) rig.Animated.Add(index);
            for (uint i = 0; i < node->MNumMeshes; i++) rig.NodeOfMesh.TryAdd(node->MMeshes[i], index);
            for (uint i = 0; i < node->MNumChildren; i++) Visit(node->MChildren[i], index, animated);
        }
        Visit(scene->MRootNode, -1, false);
        return rig;
    }

    /// <summary>
    /// Bone weights of a mesh (the strongest four per vertex). A mesh without bones is either baked at its node's
    /// bind transform (nothing above it moves) or follows its node as a single rigid bone.
    /// </summary>
    private static SkinVertex[]? BuildSkin(AiMesh* m, Rig rig, uint meshIndex, Vertex[] vertices)
    {
        rig.NodeOfMesh.TryGetValue(meshIndex, out int ownerNode);

        if (m->MNumBones == 0)
        {
            if (!rig.Animated.Contains(ownerNode))
            {
                Bake(vertices, rig.Global[ownerNode]);
                return null;
            }
            int bone = rig.BoneFor(ownerNode, Matrix4.Identity);
            var rigid = new SkinVertex[vertices.Length];
            for (int v = 0; v < rigid.Length; v++)
            {
                rigid[v].BoneIds = new Vector4(bone, 0, 0, 0);
                rigid[v].Weights = new Vector4(1, 0, 0, 0);
            }
            return rigid;
        }

        var influences = new List<(int bone, float weight)>?[vertices.Length];
        for (uint b = 0; b < m->MNumBones; b++)
        {
            var aiBone = m->MBones[b];
            if (!rig.NodeByName.TryGetValue(aiBone->MName.AsString, out int node)) continue;
            int bone = rig.BoneFor(node, ToMatrix(aiBone->MOffsetMatrix));
            for (uint w = 0; w < aiBone->MNumWeights; w++)
            {
                var weight = aiBone->MWeights[w];
                if (weight.MWeight <= 0f || weight.MVertexId >= influences.Length) continue;
                (influences[weight.MVertexId] ??= new()).Add((bone, weight.MWeight));
            }
        }

        var skin = new SkinVertex[vertices.Length];
        for (int v = 0; v < skin.Length; v++)
        {
            var list = influences[v];
            if (list == null) continue;   // no bone: the shader leaves the vertex where it is
            var top = list.OrderByDescending(i => i.weight).Take(4).ToArray();
            float total = top.Sum(i => i.weight);
            var ids = new float[4];
            var weights = new float[4];
            for (int k = 0; k < top.Length; k++)
            {
                ids[k] = top[k].bone;
                weights[k] = top[k].weight / total;
            }
            skin[v].BoneIds = new Vector4(ids[0], ids[1], ids[2], ids[3]);
            skin[v].Weights = new Vector4(weights[0], weights[1], weights[2], weights[3]);
        }
        return skin;
    }

    /// <summary>Applies a matrix to positions, normals and tangents (the static parts of an animated model).</summary>
    private static void Bake(Vertex[] vertices, Matrix4 matrix)
    {
        if (matrix == Matrix4.Identity) return;
        var normalMatrix = new Matrix3(matrix);
        if (Math.Abs(matrix.Determinant) > 1e-12f) normalMatrix = new Matrix3(Matrix4.Transpose(Matrix4.Invert(matrix)));
        for (int v = 0; v < vertices.Length; v++)
        {
            vertices[v].Position = Vector3.TransformPosition(vertices[v].Position, matrix);
            vertices[v].Normal = SafeNormalize(normalMatrix * vertices[v].Normal);
            vertices[v].Tangent = SafeNormalize(new Matrix3(matrix) * vertices[v].Tangent);
        }
    }

    private static Vector3 SafeNormalize(Vector3 v) => v.LengthSquared > 1e-12f ? Vector3.Normalize(v) : Vector3.UnitY;

    private static IReadOnlyList<AnimationClip> BuildClips(AiScene* scene, Rig rig)
    {
        var clips = new List<AnimationClip>();
        for (uint a = 0; a < scene->MNumAnimations; a++)
        {
            var animation = scene->MAnimations[a];
            double ticks = animation->MTicksPerSecond > 0 ? animation->MTicksPerSecond : 25.0;   // Assimp's own default
            string name = animation->MName.AsString;
            if (string.IsNullOrWhiteSpace(name)) name = $"Animation{a}";

            var tracks = new List<NodeTrack>();
            for (uint c = 0; c < animation->MNumChannels; c++)
            {
                var channel = animation->MChannels[c];
                if (!rig.NodeByName.TryGetValue(channel->MNodeName.AsString, out int node)) continue;

                var positionTimes = new float[channel->MNumPositionKeys];
                var positions = new Vector3[positionTimes.Length];
                for (int k = 0; k < positions.Length; k++)
                {
                    var key = channel->MPositionKeys[k];
                    positionTimes[k] = (float)(key.MTime / ticks);
                    positions[k] = new Vector3(key.MValue.X, key.MValue.Y, key.MValue.Z);
                }
                var rotationTimes = new float[channel->MNumRotationKeys];
                var rotations = new Quaternion[rotationTimes.Length];
                for (int k = 0; k < rotations.Length; k++)
                {
                    var key = channel->MRotationKeys[k];
                    rotationTimes[k] = (float)(key.MTime / ticks);
                    rotations[k] = new Quaternion(key.MValue.X, key.MValue.Y, key.MValue.Z, key.MValue.W);
                }
                var scaleTimes = new float[channel->MNumScalingKeys];
                var scales = new Vector3[scaleTimes.Length];
                for (int k = 0; k < scales.Length; k++)
                {
                    var key = channel->MScalingKeys[k];
                    scaleTimes[k] = (float)(key.MTime / ticks);
                    scales[k] = new Vector3(key.MValue.X, key.MValue.Y, key.MValue.Z);
                }
                tracks.Add(new NodeTrack
                {
                    Node = node,
                    PositionTimes = positionTimes, Positions = positions,
                    RotationTimes = rotationTimes, Rotations = rotations,
                    ScaleTimes = scaleTimes, Scales = scales,
                });
            }
            clips.Add(new AnimationClip { Name = name, Duration = (float)(animation->MDuration / ticks), Tracks = tracks.ToArray() });
        }
        return clips;
    }

    // ---- materials -------------------------------------------------------------------------------

    // glTF colour factors are linear; Material.Color is sRGB (the renderer converts it to linear). Without this
    // a factor below 1 darkens twice (0.33 became 0.09).
    private static Color4 LinearToSrgb(Color4 c)
    {
        static float S(float x) => x <= 0.0031308f ? x * 12.92f : 1.055f * MathF.Pow(x, 1f / 2.4f) - 0.055f;
        return new Color4(S(c.R), S(c.G), S(c.B), c.A);
    }


    private static Material BuildMaterial(Context ctx, AiMaterial* m)
    {
        var assimp = ctx.Assimp;
        var material = new Material
        {
            // glTF stores its colour texture as "base colour", FBX/OBJ as "diffuse"
            DiffuseMap = LoadTexture(ctx, m, TextureType.Diffuse, srgb: true)
                         ?? LoadTexture(ctx, m, TextureType.BaseColor, srgb: true),
            SpecularMap = LoadTexture(ctx, m, TextureType.Specular, srgb: false),
            // OBJ files often store bump maps under "Height"
            NormalMap = LoadTexture(ctx, m, TextureType.Normals, srgb: false)
                        ?? LoadTexture(ctx, m, TextureType.Height, srgb: false),
        };

        System.Numerics.Vector4 color;
        if (assimp.GetMaterialColor(m, Assimp.MaterialColorDiffuseBase, 0, 0, &color) == Return.Success ||
            assimp.GetMaterialColor(m, "$clr.base", 0, 0, &color) == Return.Success)
        {
            material.Color = new Color4(color.X, color.Y, color.Z, 1f);
            // A white-ish tint is expected when a texture supplies the colour; very dark factors come from
            // exporters that leave the factor at (0,0,0) next to a texture, which would hide it.
            if (material.DiffuseMap != null && color.X + color.Y + color.Z < 0.03f) material.Color = Color4.White;
        }

        float shininess = 0;
        uint max = 1;
        if (assimp.GetMaterialFloatArray(m, Assimp.MaterialShininessBase, 0, 0, &shininess, &max) == Return.Success
            && shininess > 1f)
            material.Shininess = Math.Min(shininess, 256f);

        float opacity = 1f;
        max = 1;
        if (assimp.GetMaterialFloatArray(m, Assimp.MaterialOpacityBase, 0, 0, &opacity, &max) == Return.Success &&
            opacity is > 0.01f and < 0.999f)
            material.Opacity = opacity;

        return material;
    }

    // The texture slots read for every material (the same list BuildMaterial uses).
    private static readonly (TextureType type, bool srgb)[] TextureSlots =
    {
        (TextureType.Diffuse, true), (TextureType.BaseColor, true), (TextureType.Specular, false),
        (TextureType.Normals, false), (TextureType.Height, false),
    };

    /// <summary>The texture of a material slot, decoded and uploaded earlier (null if the slot is empty or failed).</summary>
    private static Texture? LoadTexture(Context ctx, AiMaterial* m, TextureType type, bool srgb) =>
        Reference(ctx, m, type) is { } reference && ctx.Textures.TryGetValue(Key(reference, srgb), out var texture) ? texture : null;

    private static string Key(string reference, bool srgb) => (srgb ? "s:" : "l:") + reference;

    private static string? Reference(Context ctx, AiMaterial* m, TextureType type)
    {
        if (ctx.Assimp.GetMaterialTextureCount(m, type) == 0) return null;
        AssimpString str;
        if (ctx.Assimp.GetMaterialTexture(m, type, 0, &str, null, null, null, null, null, null) != Return.Success) return null;
        string reference = str.AsString;
        return reference.Length == 0 ? null : reference;
    }

    /// <summary>Finds where each texture of the material comes from (file or embedded); decoding happens later, in parallel.</summary>
    private static void RequestTextures(Context ctx, AiMaterial* m)
    {
        foreach (var (type, srgb) in TextureSlots)
        {
            if (Reference(ctx, m, type) is not { } reference) continue;
            string key = Key(reference, srgb);
            if (ctx.Pending.ContainsKey(key) || ctx.Textures.ContainsKey(key)) continue;

            PendingTexture? pending;
            if (reference.StartsWith('*'))
            {
                pending = int.TryParse(reference.AsSpan(1), out int index) ? PrepareEmbedded(ctx, index, srgb) : null;
            }
            else if (ResolveTextureFile(ctx.Directory, reference) is { } file)
            {
                ctx.Files.Add(file);
                pending = new PendingTexture { Name = file, Srgb = srgb, File = file };
            }
            else
            {
                // Some files (GLB, FBX) keep the image inside and refer to it by its original file name.
                int index = FindEmbeddedByName(ctx, reference);
                pending = index >= 0 ? PrepareEmbedded(ctx, index, srgb) : null;
                if (pending == null) Log.Warn($"Texture '{reference}' referenced by the model was not found near '{ctx.Directory}'.");
            }

            if (pending != null) ctx.Pending[key] = pending;
            else ctx.Textures[key] = null;
        }
    }

    /// <summary>Decodes every requested image on the thread pool (file reading and PNG/JPG decoding).</summary>
    private static Task DecodeTexturesAsync(Context ctx)
    {
        var work = ctx.Pending.Values.Where(p => p.Rgba == null).ToList();
        if (work.Count == 0) return Task.CompletedTask;

        StbImage.stbi_set_flip_vertically_on_load(1); // GL's v axis points up (set once, before the workers start)
        return Task.Run(() => Parallel.ForEach(work, pending =>
        {
            try
            {
                var bytes = pending.Encoded ?? System.IO.File.ReadAllBytes(pending.File!);
                var image = ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlueAlpha);
                pending.Rgba = image.Data;
                pending.Width = image.Width;
                pending.Height = image.Height;
            }
            catch (Exception e)
            {
                pending.Error = e.Message;
            }
        }));
    }

    /// <summary>Creates the GL textures (this must happen on the GL thread).</summary>
    private static void UploadTextures(Context ctx)
    {
        foreach (var (key, pending) in ctx.Pending)
        {
            if (pending.Rgba == null)
            {
                Log.Warn($"Texture '{pending.Name}' failed to load: {pending.Error ?? "unknown format"}");
                ctx.Textures[key] = null;
                continue;
            }
            var texture = Texture.FromPixels(pending.Rgba, pending.Width, pending.Height, pending.Name, pending.Srgb);
            texture.SetMaxAnisotropy(8f);   // sharp at grazing angles (floors, walls seen along their length)
            ctx.Textures[key] = texture;
        }
        ctx.Pending.Clear();
    }

    /// <summary>The embedded texture whose stored file name matches <paramref name="reference"/>, or -1.</summary>
    private static int FindEmbeddedByName(Context ctx, string reference)
    {
        string wanted = Path.GetFileName(Uri.UnescapeDataString(reference.Replace('\\', '/')));
        for (int i = 0; i < ctx.Scene->MNumTextures; i++)
        {
            string stored = ctx.Scene->MTextures[i]->MFilename.AsString;
            if (stored.Length > 0 && string.Equals(Path.GetFileName(stored.Replace('\\', '/')), wanted, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Textures can be stored relative to the model, as absolute paths from the artist's machine, or under a
    /// different folder name. Try the path as written, then the file name next to the model, then a search below
    /// the model's folder (and its parent).
    /// </summary>
    private static string? ResolveTextureFile(string directory, string reference)
    {
        if (reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return null;   // inline data: embedded
        // glTF writes URIs: "my%20wood.png" is the file "my wood.png".
        if (reference.Contains('%'))
        {
            string unescaped = Uri.UnescapeDataString(reference);
            if (unescaped != reference && ResolveTextureFile(directory, unescaped) is { } found) return found;
        }

        string normalized = reference.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

        string direct = Path.IsPathRooted(normalized) ? normalized : Path.Combine(directory, normalized);
        if (System.IO.File.Exists(direct)) return direct;

        string fileName = Path.GetFileName(normalized);
        if (fileName.Length == 0) return null;

        string sibling = Path.Combine(directory, fileName);
        if (System.IO.File.Exists(sibling)) return sibling;

        foreach (var root in new[] { directory, Directory.GetParent(directory)?.FullName })
        {
            if (root == null || !Directory.Exists(root)) continue;
            try
            {
                var found = Directory.EnumerateFiles(root, fileName, new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    MatchCasing = MatchCasing.CaseInsensitive,
                    MaxRecursionDepth = 4,
                    IgnoreInaccessible = true,
                }).FirstOrDefault();
                if (found != null) return found;
            }
            catch (IOException) { }
        }
        return null;
    }

    /// <summary>
    /// A texture stored inside the model file ("*0", "*1", ... as used by GLB and many FBX files): compressed bytes are
    /// copied out for the parallel decoder, raw texels are converted right away.
    /// </summary>
    private static PendingTexture? PrepareEmbedded(Context ctx, int index, bool srgb)
    {
        if (index < 0 || index >= ctx.Scene->MNumTextures)
        {
            Log.Warn($"Embedded texture '*{index}' does not exist.");
            return null;
        }

        AiTexture* embedded = ctx.Scene->MTextures[index];
        string name = $"embedded:{index}";
        if (embedded->MHeight == 0)
        {
            // Compressed (PNG/JPG...) bytes; MWidth is the byte count.
            var bytes = new ReadOnlySpan<byte>(embedded->PcData, (int)embedded->MWidth).ToArray();
            return new PendingTexture { Name = name, Srgb = srgb, Encoded = bytes };
        }

        // Raw BGRA texels; flip rows to match the bottom-left origin used everywhere else.
        int width = (int)embedded->MWidth, height = (int)embedded->MHeight;
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            var texel = embedded->PcData[y * width + x];
            int o = ((height - 1 - y) * width + x) * 4;
            pixels[o] = texel.R;
            pixels[o + 1] = texel.G;
            pixels[o + 2] = texel.B;
            pixels[o + 3] = texel.A;
        }
        return new PendingTexture { Name = name, Srgb = srgb, Rgba = pixels, Width = width, Height = height };
    }

    // ---- files the model depends on --------------------------------------------------------------

    /// <summary>Lists side files a format refers to by name: the .mtl of an OBJ, the .bin/images of a glTF.</summary>
    private static void AddCompanionFiles(string path, HashSet<string> files)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
        try
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".obj":
                    foreach (var line in System.IO.File.ReadLines(path))
                        if (line.StartsWith("mtllib ", StringComparison.Ordinal))
                        {
                            string mtl = Path.GetFullPath(Path.Combine(directory, line[7..].Trim()));
                            if (System.IO.File.Exists(mtl)) files.Add(mtl);
                        }
                    break;

                case ".gltf":
                    using (var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path)))
                        foreach (var section in new[] { "buffers", "images" })
                            if (doc.RootElement.TryGetProperty(section, out var array))
                                foreach (var entry in array.EnumerateArray())
                                    if (entry.TryGetProperty("uri", out var uri) && uri.GetString() is { } value &&
                                        !value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                                    {
                                        string file = Path.GetFullPath(Path.Combine(directory, Uri.UnescapeDataString(value)));
                                        if (System.IO.File.Exists(file)) files.Add(file);
                                    }
                    break;
            }
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            Log.Warn($"Could not scan '{path}' for side files: {e.Message}");
        }
    }
}
