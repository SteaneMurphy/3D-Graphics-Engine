#version 330 core
out vec4 outColour;
uniform vec3 iResolution;
uniform sampler2D iChannel0;
uniform vec4 iParams;              // x = plane roll, y = plane pitch (radians), set in Game.cs

/*
    Immersive Screen Edges
    By NaiName, godotshaders.com, CC0.
    https://godotshaders.com/shader/immersive-screen-edges-shader/

    Black cinematic bars above and below a band through the screen centre. Here they're driven
    by the plane: the band tilts with the bank.

    Ported from Godot (canvas_item overlay sprite): the original outputs transparent inside the band
    and black outside, drawn over the game. Here the scene is iChannel0, so inside = scene, outside = black.
    FRAGCOORD -> gl_FragCoord, SCREEN_PIXEL_SIZE -> 1.0 / iResolution.xy, COLOR -> outColour.
    privot was a fixed vec2(960, 500); here it's the screen centre so it works at any window size.
    rotate_angle comes from iParams (the plane's roll) instead of a fixed uniform.
*/

const float roll = 0.0;             // original uniform: slants the bar edges (0 = parallel)
const float BASE_OFFSET = 0.99;     // original default: band width; 1.0 at 16:9 = no bars when level
const float ROLL_FOLLOW = 0.1;      // added: how much of the plane's bank the bars copy (flip the sign if they tilt the wrong way)

bool is_inside(vec2 pos1, vec2 dir1, vec2 pos2, vec2 dir2, vec2 point) {
	return (dir1.x - pos1.x)*(point.y - pos1.y) - (dir1.y - pos1.y)*(point.x - pos1.x) < 0.0 &&
		   (dir2.x - pos2.x)*(point.y - pos2.y) - (dir2.y - pos2.y)*(point.x - pos2.x) > 0.0;
}

vec2 rotate(vec2 point, float angle) {
	return vec2(point.x * cos(angle) - point.y * sin(angle), point.x * sin(angle) + point.y * cos(angle));
}

void main() {
    vec2 SCREEN_PIXEL_SIZE = 1.0 / iResolution.xy;
    vec2 privot = iResolution.xy * 0.5;
    float rotate_angle = iParams.x * ROLL_FOLLOW;
    float offset = BASE_OFFSET;

    vec2 edge = vec2(0, offset * (1.0/(SCREEN_PIXEL_SIZE.x * 4.0)));
	bool inside = is_inside(privot + rotate(edge, rotate_angle), privot + rotate(edge + vec2(1, roll), rotate_angle),
	                        privot - rotate(edge, rotate_angle), privot - rotate(edge + vec2(-1, roll), rotate_angle), gl_FragCoord.xy);

    vec2 uv = gl_FragCoord.xy / iResolution.xy;
    outColour = inside ? texture(iChannel0, uv) : vec4(0.0, 0.0, 0.0, 1.0);
}
