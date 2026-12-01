#version 330 core

/*
    Full-screen triangle for post-processing, with no vertex buffer: gl_VertexID 0, 1, 2
    gives (0,0), (2,0), (0,2), which after * 2 - 1 is one triangle that covers the whole screen.
*/
void main()
{
    vec2 pos = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
    gl_Position = vec4(pos * 2.0 - 1.0, 0.0, 1.0);
}
