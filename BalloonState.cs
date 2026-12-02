using OpenTK.Mathematics;

public class BalloonState
{
    private const float DEFAULT_SCALE = 2.0f;
    private const float ROTATE_SPEED = 60.0f;           // degrees per second while idle
    private const float COLLECT_SPIN_SPEED = 3600.0f;   // degrees per second during the collect animation

    public static Random random = new Random();

    public ObjectNode node = null!;                     // this balloon's copy in the scene, created in Spawn
    public bool collected;
    public float animate;
    private float heightAboveGround;

    /*
        Position, rotation and scale live on the scene node, so changing them here moves
        what gets drawn directly - no copying across each frame. Rotation is in degrees.
        Only valid after Spawn, because that is where the node is created.
    */
    public Vector3 position
    {
        get => node.position;
        set => node.position = value;
    }

    public Vector3 rotation
    {
        get => node.rotation;
        set => node.rotation = value;
    }

    public float scale                                  // uniform scale, stored on the node as a Vector3
    {
        get => node.scale.X;
        set => node.scale = new Vector3(value);
    }

    public BalloonState()
    {
        collected = false;
        animate = 0f;
    }

    // Pick a random position in the game world, add a copy of the balloon model to the scene there, and reset the state.
    public void Spawn(SceneManager scene, ObjectNode model)
    {
        int position_x = random.Next(0, (int)Terrain.width);
        int position_z = random.Next(0, (int)Terrain.length);
        float balloon_h = random.Next(15, 65);
        heightAboveGround = balloon_h;

        Vector3 worldPos = new Vector3(position_x, Terrain.GetHeightMapAt(position_x, position_z), position_z) + new Vector3(0f, balloon_h, 0f);
        node = scene.AddObjectToScene(model, worldPos);

        rotation = new Vector3(0f, random.Next(0, 360), 0f);
        scale = DEFAULT_SCALE;
        collected = false;
        animate = 0f;
    }

    public bool Update(Vector3 playerpos, float deltaT)
    {
        if (collected == false)
        {
            rotation += new Vector3(0f, deltaT * ROTATE_SPEED, 0f);

            // Test distance between this balloon and plane. If lower than collect threshold, trigger collection.
            if (Vector3.Distance(position + new Vector3(0f, 5.0f, 0f), playerpos) < 15.0f)
            {
                collected = true;
                animate = 0.0001f;
            }
        }
        else
        {
            if (animate > 0f && animate < 1f)
            {
                animate += (deltaT * 4);
                animate = MathHelper.Clamp(animate, 0f, 1f);
                scale = MathHelper.Clamp(2f - (animate * 2), 0f, 2f);
                position += new Vector3(0f, (deltaT * 64), 0f);
                rotation += new Vector3(deltaT * COLLECT_SPIN_SPEED, 0f, deltaT * COLLECT_SPIN_SPEED);
                if (animate == 1f)
                {
                    // Return true to destroy balloon.
                    return true;
                }
                
            }
        }
        return false;
    }

    /*
        Adjust the height of the balloon once the terrain height changes
    */
    public void FixBalloonHeight()
    {
        float groundHeight = Terrain.GetHeightMapAt((int)position.X, (int)position.Z);
        position = new Vector3(position.X, groundHeight + heightAboveGround, position.Z);
    }
}

/*
    References

    Torrens University Australia. (2025). GPR2 Balloon Hunt [Starter project, GPR202 Assessment 3]. Unpublished course material.
*/
