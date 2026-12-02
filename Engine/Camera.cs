using OpenTK.Mathematics;

/*
    Camera from the starter project. Holds the camera's angles and builds the projection matrix.

    The game uses it as an orbit camera around the plane: the mouse changes Yaw and Pitch,
    and Game.OnRenderFrame turns those angles plus a distance into a position around the plane,
    then aims at the plane with Matrix4.LookAt.

    The Front / Right / Up vectors and GetViewMatrix are the free-fly camera version of the same
    idea (look along Front from Position); they're kept from the starter code.
*/
public class Camera
{
    // free-fly camera vectors, rebuilt from Pitch and Yaw in UpdateVertices
    public Vector3 Position;
    private Vector3 front = -Vector3.UnitZ;                 // the way the camera looks
    public Vector3 Front => front;
    public Vector3 Direction => (Position + Front);         // a point one unit in front of the camera
    private Vector3 up = Vector3.UnitY;                     // the camera's own up (tilts with pitch)
    public Vector3 Up => up;
    private Vector3 right = Vector3.UnitX;                  // the camera's own right
    public Vector3 Right => right;

    public float cameraDepthDistance = 2000;                // far plane: anything further away isn't drawn

    private int _fov = 65;                                  // field of view used by the projection, in degrees

    // Up / down angle in degrees. Clamped just short of straight up / down: at exactly 90
    // LookAt can't tell which way is up and the view flips.
    private float _pitch;
    public float Pitch
    {
        get => _pitch;
        set
        {
            if (value > 89.0f)
            {
                _pitch = 89.0f;
            }
            else if (value <= -89.0f)
            {
                _pitch = -89.0f;
            }
            else
            {
                _pitch = value;
            }
            UpdateVertices();
        }
    }

    // Left / right angle in degrees. No clamp: turning all the way round is fine.
    private float yaw;
    public float Yaw
    {
        get => yaw;
        set
        {
            yaw = value;
            UpdateVertices();
        }
    }

    public float Speed = 45;                                // free-fly movement speed
    public float Sensitivity = 1f;                          // how far the camera turns per pixel of mouse movement

    // Zoom setting from the starter code, clamped to 1-45 degrees
    private float fov = 90;
    public float Fov
    {
        get => fov;
        set
        {
            if (value >= 45)
            {
                fov = 45;
            }
            else if (value <= 1.0f)
            {
                fov = 1.0f;
            }
            else
            {
                fov = value;
            }
        }
    }

    public float AspectRatio { get; set; }                  // window width / height, so the image isn't stretched

    public Camera(Vector3 position, float viewportW, float viewportH)
    {
        Position = position;
        AspectRatio = viewportW / viewportH;
    }

    // Free-fly view: from Position, looking along Front
    public Matrix4 GetViewMatrix() =>
        Matrix4.LookAt(Position, Position + Front, Up);

    // Perspective projection: further things look smaller. Near plane 0.1, far plane cameraDepthDistance.
    public Matrix4 GetProjectionMatrix() =>
        Matrix4.CreatePerspectiveFieldOfView((float)MathHelper.DegreesToRadians(_fov), AspectRatio, 0.1f, cameraDepthDistance);

    /*
        Rebuilds Front, Right and Up from Pitch and Yaw. Called whenever either angle changes.

        Front: pitch sets how much points up (sin) versus along the ground (cos), and yaw
        splits the along-the-ground part between x (cos) and z (sin).
        Right: Front x world up gives a vector at 90 degrees to both, pointing to the side.
        Up: Right x Front gives the camera's own up, tilted to match the pitch.
    */
    private void UpdateVertices()
    {
        front.X = (float)Math.Cos(MathHelper.DegreesToRadians(Pitch)) * (float)Math.Cos(MathHelper.DegreesToRadians(Yaw));
        front.Y = (float)Math.Sin(MathHelper.DegreesToRadians(Pitch));
        front.Z = (float)Math.Cos(MathHelper.DegreesToRadians(Pitch)) * (float)Math.Sin(MathHelper.DegreesToRadians(Yaw));
        front = Vector3.Normalize(front);

        right = Vector3.Normalize(Vector3.Cross(Front, Vector3.UnitY));
        up = Vector3.Normalize(Vector3.Cross(Right, Front));
    }

    // Changes the far plane. Game pulls it in when fog is on, since everything past the fog is hidden anyway.
    public void SetCameraDepthDistance(float value)
    {
        cameraDepthDistance = value;
    }
}

/*
    References

    Cross product. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Cross_product

    de Vries, J. (n.d.-a). Camera. LearnOpenGL.
        https://learnopengl.com/Getting-started/Camera

    de Vries, J. (n.d.-b). Coordinate systems. LearnOpenGL.
        https://learnopengl.com/Getting-started/Coordinate-Systems

    OpenTK. (n.d.). Camera. OpenTK.
        https://opentk.net/learn/chapter1/9-camera.html

    Torrens University Australia. (2025). GPR2 Balloon Hunt [Starter project, GPR202 Assessment 3]. Unpublished course material.
*/
