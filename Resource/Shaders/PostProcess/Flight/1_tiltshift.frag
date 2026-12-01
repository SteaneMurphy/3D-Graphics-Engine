#version 330 core
out vec4 outColour;
uniform vec3 iResolution;
uniform float iTime;
uniform int iFrame;
uniform sampler2D iChannel0;
uniform sampler2D iChannel1;
uniform sampler2D iChannel2;
uniform sampler2D iDepth;
uniform mat4 iInvProjection, iInvView;
uniform vec3 iCameraPos, iFocus;

/*
    Depth-based Tilt-shift
    By kidcolt, godotshaders.com, MIT licence.
    https://godotshaders.com/shader/depth-based-tilt-shift/

    Blurs everything except a slab of the world around the focal point (here: the plane),
    which makes the scene look like a miniature model. The blur comes from reading a
    blurrier mip level of the scene texture the further a pixel is from the focal plane.

    Ported from Godot (spatial full-screen quad):
      depth_texture -> iDepth, screen_texture -> iChannel0, SCREEN_UV -> gl_FragCoord.xy / iResolution.xy
      INV_PROJECTION_MATRIX -> iInvProjection, CAMERA (INV_VIEW_MATRIX) -> iInvView
      CAMERA_POSITION_WORLD -> iCameraPos, focal_point -> iFocus, ALBEDO -> outColour
      Depth: OpenGL stores 0..1 but its NDC z is -1..1, so depth * 2 - 1 (Godot/Vulkan uses 0..1 directly).
      Matrices: this engine multiplies vector * matrix, so the order is reversed from Godot's matrix * vector.
      Uniforms -> constants (page defaults).
*/

/** Depth of field, the width of focal plane in world units
 */
const float DoF = 5.0;
/** Maximum amount of blur based off of distance from focal plane (mip levels)
 */
const float blur_cap = 2.0;
/** How quickly blur occurs away from focal plane
 * Bigger number is slower, smaller number is faster
 */
const float blur_rate = 2.0;
/** Multiples y vector of focal plane to make it less or more vertical
 * Value of 1.0 is no change (focal plane is perpendicular to camera), 0.0 will make focal plane vertical regardless of camera angle.
 */
const float vertical_bias = 1.0;

float PlanePointDist(vec3 pn, vec3 pp, vec3 p){
	float d = -(pn.x * pp.x + pn.y * pp.y + pn.z * pp.z);
	float a = abs((pn.x * p.x + pn.y * p.y + pn.z * p.z + d));
    float b = sqrt(pn.x * pn.x + pn.y * pn.y + pn.z * pn.z);
	return a/b;
}

void main() {
    vec2 uv = gl_FragCoord.xy / iResolution.xy;

	float depth = textureLod(iDepth, uv, 0.0).r;
	vec4 upos = vec4(uv * 2.0 - 1.0, depth * 2.0 - 1.0, 1.0) * iInvProjection;
	vec4 world = upos * iInvView;
	vec3 world_position = world.xyz / world.w;

	vec3 focal_plane_normal = iFocus - iCameraPos;
	focal_plane_normal.y *= vertical_bias;
	float dist_to_plane = PlanePointDist(focal_plane_normal, iFocus, world_position);
	float blur_amount = clamp((dist_to_plane-DoF)/blur_rate, 0.0, blur_cap);

	vec4 color = textureLod(iChannel0, uv, blur_amount);
	outColour = vec4(color.rgb, 1.0);
}
