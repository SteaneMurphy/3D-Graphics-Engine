using OpenTK.Mathematics;

/*
    Collision checks between the plane and the world. Static because it holds no state:
    everything it needs comes from the plane's position and the terrain's height data.
*/
public static class Collision
{
    const float planeGroundClearance = 0f;          // distance from the plane's centre to its model, set to zero in testing

    /*
        True if the plane has hit the ground or left the map. Leaving the map counts as a
        crash, which also stops GetHeightMapAt reading outside the heights array.
    */
    public static bool PlaneHitGround(Vector3 planePosition)
    {
        int groundX = (int)planePosition.X;
        int groundZ = (int)planePosition.Z;

        bool outOfBounds = groundX < 0 || groundX >= Terrain.width || groundZ < 0 || groundZ >= Terrain.length;
        if (outOfBounds)
        {
            return true;
        }

        float groundHeight = Terrain.GetHeightMapAt(groundX, groundZ);
        return planePosition.Y < groundHeight + planeGroundClearance;
    }
}

/*
    References

    Heightmap. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Heightmap

    Paone, J. (2021). Height map. LearnOpenGL.
        https://learnopengl.com/Guest-Articles/2021/Tessellation/Height-map

    Torrens University Australia. (2025). GPR2 Balloon Hunt [Starter project, GPR202 Assessment 3]. Unpublished course material.
*/
