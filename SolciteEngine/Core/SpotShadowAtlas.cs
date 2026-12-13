using SolciteEngine.Utils;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace SolciteEngine.Core;

/// <summary>
/// One depth texture holding the shadow maps of up to four spot lights, a tile each (2 x 2), so the lit shader needs a
/// single extra texture. Each spot is rendered with a perspective projection that just covers its cone.
/// </summary>
public sealed class SpotShadowAtlas : IDisposable
{
    public const int TileSize = 1024;
    public const int Tiles = 2;   // per side

    private readonly Framebuffer _framebuffer = Framebuffer.CreateDepth(TileSize * Tiles, TileSize * Tiles);

    public int DepthTexture => _framebuffer.DepthTexture;

    /// <summary>Near plane of every spot shadow map (the shader linearises depth with it).</summary>
    public const float Near = 0.1f;

    /// <summary>Binds the atlas and clears it (once per frame, before the tiles are drawn).</summary>
    public void Begin()
    {
        _framebuffer.Bind();
        GL.Enable(EnableCap.DepthTest);
        GL.DepthMask(true);
        GL.Clear(ClearBufferMask.DepthBufferBit);
    }

    /// <summary>Limits drawing to one tile (0..3).</summary>
    public void SelectTile(int tile) =>
        GL.Viewport(tile % Tiles * TileSize, tile / Tiles * TileSize, TileSize, TileSize);

    /// <summary>World to the spot's clip space, and the tangent of half its field of view.</summary>
    public static Matrix4 LightMatrix(SpotLight spot, out float tanHalfFov)
    {
        float halfFov = Math.Clamp(spot.OuterAngle * 1.08f, 5f, 85f) * MathUtil.Deg2Rad;   // a little wider than the cone: the soft edge is filtered
        tanHalfFov = MathF.Tan(halfFov);
        var up = MathF.Abs(spot.Direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        var view = Matrix4.LookAt(spot.Position, spot.Position + spot.Direction, up);
        var projection = Matrix4.CreatePerspectiveFieldOfView(halfFov * 2f, 1f, Near, MathF.Max(spot.Range, Near + 1f));
        return view * projection;
    }

    public void Bind(TextureUnit unit) => _framebuffer.BindDepthTexture(unit);

    public void Dispose() => _framebuffer.Dispose();
}
