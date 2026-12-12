layout(location = 0) in vec3 aPosition;
layout(location = 6) in vec4 aBoneIds;
layout(location = 7) in vec4 aBoneWeights;

uniform mat4 uLightSpace;
uniform mat4 uModel;
uniform bool uSkinned;
uniform mat4 uBones[128];

void main()
{
    vec3 position = aPosition;
    if (uSkinned && dot(aBoneWeights, vec4(1.0)) > 0.001)
    {
        mat4 skin = uBones[int(aBoneIds.x + 0.5)] * aBoneWeights.x + uBones[int(aBoneIds.y + 0.5)] * aBoneWeights.y +
                    uBones[int(aBoneIds.z + 0.5)] * aBoneWeights.z + uBones[int(aBoneIds.w + 0.5)] * aBoneWeights.w;
        position = (skin * vec4(aPosition, 1.0)).xyz;
    }
    gl_Position = uLightSpace * uModel * vec4(position, 1.0);
}
