using OpenTK.Mathematics;

/*
    Holds everything in the world under one root node, so the whole scene can be
    drawn with a single RenderNode call.

    Models are loaded once (in Game.models). Each object placed in the world is a copy
    of one of those models with its own position, rotation and scale. Copies share the
    loaded model's Mesh, so the vertex data is only on the GPU once however many copies
    there are.
*/
public class SceneManager
{
    ObjectNode sceneRoot = null!;

    public SceneManager()
    {
        sceneRoot = new ObjectNode("sceneRoot");
    }

    /*
        Copies a loaded model, places the copy at worldPos and adds it to the scene.
        Returns the copy so the caller can keep moving it (e.g. a balloon's Update).
    */
    public ObjectNode AddObjectToScene(ObjectNode model, Vector3 worldPos)
    {
        ObjectNode sceneObject = CopyNode(model);
        sceneObject.position = worldPos;
        sceneRoot.childNodes.Add(sceneObject);

        return sceneObject;
    }

    public void RenderSceneObjects(Dictionary<string, Texture> textures, ShaderPipeline shader, Matrix4 matrix)
    {
        sceneRoot.RenderNode(textures, shader, matrix);
    }

    /*
        Makes a new node with the same transform, part and mesh as the source, then
        does the same for each child. The new node can be moved without moving the
        source. The mesh is shared, not re-uploaded, so the loaded model owns the GPU
        data and is the one that gets cleaned up (not the copies).
    */
    private ObjectNode CopyNode(ObjectNode source)
    {
        ObjectNode copy = new ObjectNode(source.name);
        copy.position = source.position;
        copy.rotation = source.rotation;
        copy.scale = source.scale;
        copy.part = source.part;
        copy.mesh = source.mesh;

        foreach (ObjectNode child in source.childNodes)
        {
            copy.childNodes.Add(CopyNode(child));
        }

        return copy;
    }

    public void ClearScene()
    {
        sceneRoot.childNodes.Clear();
    }
}

/*
    References

    Jonathan, S. (2021, September). Scene graph. LearnOpenGL.
        https://learnopengl.com/Guest-Articles/2021/Scene/Scene-Graph
*/
