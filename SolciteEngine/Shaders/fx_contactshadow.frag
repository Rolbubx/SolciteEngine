// Screen-space contact shadows: from each pixel, march a short ray towards the sun through the depth buffer.
// If the ray goes behind what the camera sees, something small is blocking the sun right there.
in vec2 vUV;
out vec4 FragColor;

uniform sampler2D uInput;   // the scene (HDR)
uniform sampler2D uDepth;
uniform vec2 uTexel;
uniform mat4 uViewProj;
uniform mat4 uInvViewProj;
uniform vec3 uCameraPos;
uniform vec3 uSunDir;       // towards the sun
uniform float uNear;
uniform float uFar;
uniform float uLength;      // world units marched towards the sun
uniform float uThickness;   // world units: a blocker thinner than this lets the light through behind it
uniform float uIntensity;   // 0..1
uniform float uFadeStart;
uniform float uFadeEnd;
uniform float uSunFade;     // 0 when the sun is down or hidden
uniform int uSteps;

float linearDepth(float d)
{
    float z = d * 2.0 - 1.0;
    return 2.0 * uNear * uFar / (uFar + uNear - z * (uFar - uNear));
}

float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }

void main()
{
    vec3 color = texture(uInput, vUV).rgb;
    float depth = texture(uDepth, vUV).r;
    if (depth >= 0.99999) { FragColor = vec4(color, 1.0); return; }

    vec4 wp = uInvViewProj * vec4(vUV * 2.0 - 1.0, depth * 2.0 - 1.0, 1.0);
    vec3 p = wp.xyz / wp.w;
    float dist = length(p - uCameraPos);
    float fade = (1.0 - smoothstep(uFadeStart, max(uFadeEnd, uFadeStart + 0.01), dist)) * uSunFade * uIntensity;
    if (fade <= 0.0) { FragColor = vec4(color, 1.0); return; }

    // Scale the ray with distance so far pixels do not march across the whole screen, and never start inside the surface.
    float len = uLength * clamp(dist / 10.0, 1.0, 3.0);
    vec3 end = p + uSunDir * len;
    vec4 c0 = uViewProj * vec4(p, 1.0);
    vec4 c1 = uViewProj * vec4(end, 1.0);
    if (c0.w <= 0.0001 || c1.w <= 0.0001) { FragColor = vec4(color, 1.0); return; }   // ray leaves the view in front/behind

    vec3 s0 = vec3(c0.xy / c0.w * 0.5 + 0.5, c0.w);   // xy = uv, z = linear view depth
    vec3 s1 = vec3(c1.xy / c1.w * 0.5 + 0.5, c1.w);

    float jitter = ign(gl_FragCoord.xy);
    float shadow = 0.0;
    for (int i = 0; i < uSteps; i++)
    {
        float t = (float(i) + jitter + 0.5) / float(uSteps);
        // t grows quadratically: fine steps near the surface (where contact shadows live), wider ones further out
        t = t * t;
        vec3 s = mix(s0, s1, t);
        if (s.x < 0.0 || s.x > 1.0 || s.y < 0.0 || s.y > 1.0) break;

        float sceneZ = linearDepth(texture(uDepth, s.xy).r);
        float diff = s.z - sceneZ;   // > 0: the ray is behind the visible surface
        // Ignore tiny differences (self-shadowing, depth noise) and anything much deeper than the blocker is thick
        float bias = 0.02 + 0.004 * s0.z;
        if (diff > bias && diff < uThickness) { shadow = 1.0; break; }
    }

    // Fade out the ends of the ray (a hit at the very end of the march is the least reliable)
    FragColor = vec4(color * (1.0 - shadow * fade), 1.0);
}
