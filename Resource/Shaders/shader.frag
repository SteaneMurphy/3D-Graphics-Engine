#version 330 core

/*
    Works out the final colour of each pixel with Phong lighting from one
    directional light (the sun):

    - ambient: a fixed 0.2 so faces turned away from the sun aren't black
    - diffuse: brighter the more the surface faces the sun
    - specular: a highlight where the sun reflects towards the camera

    The base colour is the texture tinted by the material colour, or just the
    material colour if the part has no texture.
*/
uniform sampler2D tex;              // texture to be rendered
uniform vec3 colour;                // material colour (Kd from the .mtl)
uniform bool useTexture;            // false for parts with no texture
uniform vec3 lightDir;              // vector direction of directional scene light
uniform vec3 viewPos;               // camera view position

uniform int fogMode;                // 0: none, 1: linear, 2: exponential, 3: exponential squared
uniform vec3 fogColour;             // linear colour, matched to the skybox horizon
uniform float fogDensity;           // exponential modes
uniform float fogStart;             // linear mode: fog begins here...
uniform float fogEnd;               // ...and is total here

in vec3 vNorm;                      // normals sent to frag
in vec2 vUV;                        // UVs sent to frag
in vec3 vWorldPos;                  // pixel world position sent to frag

out vec4 fragColour;                // pixel colour out

void main()
{
    float dist = length(viewPos - vWorldPos);

    float fog = 0.0;
    if (fogMode == 0)
    {
        fog = 0.0;
    }
    else if (fogMode == 1)
    {
        fog = (dist - fogStart) / (fogEnd - fogStart);
    }
    else if (fogMode == 2)
    {
        fog = 1.0 - exp(-dist * fogDensity);
    }
    else if (fogMode == 3)
    {
        fog = 1.0 - exp(-pow(dist * fogDensity, 2.0));
    }

    vec3 unitNormal = normalize(vNorm);
    vec3 unitLight = normalize(-lightDir);                                          // reversed sun -> object
    float dotProduct = max(dot(unitNormal, unitLight), 0.0);                        // diffuse, 0 when facing away

    vec3 viewVector = normalize(viewPos - vWorldPos);                               // pixel -> camera
    vec3 reflectVector = reflect(-unitLight, unitNormal);                           // sunlight bounced off the surface
    float specular = pow(max(dot(viewVector, reflectVector), 0.0), 32.0) * 0.3;     // shininess 32, strength 0.3

    vec3 texLinear = pow(texture(tex, vUV).rgb, vec3(2.2));
    vec3 base = useTexture ? texLinear * colour : colour;

    vec3 lit = base * (0.2 + dotProduct) + specular;                                // ambient + diffuse, then specular on top (linear)

    fog = clamp(fog, 0.0, 1.0);
    lit = mix(lit, fogColour, fog);

    fragColour = vec4(pow(lit, vec3(1.0 / 2.2)), 1.0);                              // Convert back to sRGB for the screen
}

/*
    References

    Brown, C. W. (2015). Combining ambient, diffuse, and specular lighting. LearnWebGL.
        https://learnwebgl.brown37.net/09_lights/lights_combined.html

    de Vries, J. (n.d.-a). Basic lighting. LearnOpenGL.
        https://learnopengl.com/Lighting/Basic-Lighting

    de Vries, J. (n.d.-b). Gamma correction. LearnOpenGL.
        https://learnopengl.com/Advanced-Lighting/Gamma-Correction

    de Vries, J. (n.d.-c). Light casters. LearnOpenGL.
        https://learnopengl.com/Lighting/Light-casters

    de Vries, J. (n.d.-d). Shaders. LearnOpenGL.
        https://learnopengl.com/Getting-started/Shaders

    de Vries, J. (n.d.-e). Textures. LearnOpenGL.
        https://learnopengl.com/Getting-started/Textures

    Khronos Group. (n.d.-a). exp [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/exp.xhtml

    Khronos Group. (n.d.-b). mix [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/mix.xhtml

    Khronos Group. (n.d.-c). reflect [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/reflect.xhtml

    Khronos Group. (n.d.-d). texture [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/texture.xhtml

    Microsoft. (n.d.). Fog formulas (Direct3D 9). Microsoft Learn.
        https://learn.microsoft.com/en-us/windows/win32/direct3d9/fog-formulas

    Nettle, P. (1999, August 23). Phong illumination explained. GameDev.net.
        https://gamedev.net/tutorials/programming/graphics/phong-illumination-explained-r667
*/
