in vec2 vUV;
out vec4 FragColor;

uniform sampler2D uInput;   // the scene
uniform sampler2D uGi;      // the blurred bounced light
uniform float uIntensity;
uniform float uColorBleed;  // 0 = white bounce, 1 = tinted by the receiving surface's own colour

void main()
{
    vec3 scene = texture(uInput, vUV).rgb;
    vec3 gi = texture(uGi, vUV).rgb;

    // No albedo buffer: the lit colour's hue stands in for the surface colour (a red wall takes red bounces best)
    float luma = dot(scene, vec3(0.2126, 0.7152, 0.0722));
    vec3 hue = clamp(scene / max(luma, 0.05), 0.0, 2.0);
    vec3 albedo = mix(vec3(0.5), hue * 0.5, uColorBleed);

    FragColor = vec4(scene + gi * albedo * uIntensity, 1.0);
}
