namespace SolciteEngine.Core;

/// <summary>What the renderer shows instead of the finished picture (see <see cref="Renderer.View"/>).</summary>
public enum DebugView
{
    /// <summary>The normal, finished picture.</summary>
    Final,
    /// <summary>Plain grey shapes, lit from the camera: the geometry alone.</summary>
    Geometry,
    /// <summary>Triangle edges.</summary>
    Wireframe,
    /// <summary>Surface colour (textures and tints) without any light.</summary>
    Albedo,
    /// <summary>Surface direction as a colour.</summary>
    Normals,
    /// <summary>Distance from the camera: black is near, white is far (logarithmic, up to 500 m).</summary>
    Depth,
    /// <summary>Light alone, on grey surfaces.</summary>
    Lighting,
    /// <summary>Sun shadows: black is shadowed.</summary>
    Shadows,
    /// <summary>The cheapest pass there is: one flat colour per mesh, nothing else.</summary>
    Basic
}
