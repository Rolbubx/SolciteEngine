using OpenTK.Mathematics;
using SolciteEngine.Core;

namespace SolciteEngine.Effects;

/// <summary>
/// Screen-space ambient occlusion: darkens creases, corners and the contact between objects and the ground.
/// Built from the depth buffer alone (normals are rebuilt from it), applied to the HDR image before fog and bloom.
/// </summary>
public sealed class SsaoEffect : SinglePassEffect
{
    protected override string ShaderName => "fx_ssao";

    /// <summary>How far, in world units, an object can hide its surroundings.</summary>
    public float Radius { get; set; } = 0.6f;

    /// <summary>Strength of the darkening (0 = none).</summary>
    public float Intensity { get; set; } = 1.2f;

    /// <summary>Contrast: higher values keep open areas clean and darken only the deep creases.</summary>
    public float Power { get; set; } = 1.5f;

    /// <summary>Depth tolerance in world units; raise it if flat surfaces look dirty.</summary>
    public float Bias { get; set; } = 0.03f;

    /// <summary>The effect fades out between these two distances from the camera.</summary>
    public float FadeStart { get; set; } = 40f;
    public float FadeEnd { get; set; } = 90f;

    protected override void SetUniforms(Shader shader, PostContext context)
    {
        var camera = context.Camera;
        var viewProj = camera.ViewMatrix * camera.ProjectionMatrix;
        shader.SetMatrix4("uViewProj", viewProj);
        shader.SetMatrix4("uInvViewProj", Matrix4.Invert(viewProj));
        shader.SetVector3("uCameraPos", camera.Position);
        shader.SetFloat("uNear", camera.Near);
        shader.SetFloat("uFar", camera.Far);
        shader.SetFloat("uRadius", MathF.Max(Radius, 0.01f));
        shader.SetFloat("uIntensity", Intensity);
        shader.SetFloat("uPower", MathF.Max(Power, 0.01f));
        shader.SetFloat("uBias", Bias);
        shader.SetFloat("uFadeStart", FadeStart);
        shader.SetFloat("uFadeEnd", FadeEnd);
    }
}
