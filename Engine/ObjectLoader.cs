using OpenTK.Mathematics;
using Assimp.Configs;
using Assimp;

/*
    One part of a model (one "o" object in the .obj), with its own vertex data and material.
    Each part becomes its own ObjectNode, so it can be moved and drawn separately.
*/
public class MaterialPart
{
    public string name = "";
    public string material = "";
    public string materialPath = "";
    public Vector3 colour = Vector3.One;
    public List<float> vertices = new List<float>();
    public List<uint> indices = new List<uint>();
}

/*
    Loads a Wavefront .obj file and its .mtl material file into MaterialParts.

    Limitations: expects the file to be in the order Blender exports it, with mtllib first
    and each "o" line before its usemtl and faces. Faces must be triangles with
    position/uv/normal on every corner. Files in another order won't load.

    AI help with understanding the .obj and .mtl file structure to plan the parser
*/
public class ObjectLoader
{
    /*
        Reads the .obj line by line. Positions, normals and UVs are stored in shared lists,
        then each face corner looks them up and adds one full 8-float vertex
        (position, normal, UV) to the current part. Every corner gets its own vertex,
        so the indices just count up.

        Once loaded, the model is moved so it is centred on X/Z and sits on y = 0.
    */
    public static MaterialPart[] ParseObjectData(string path)
    {
        AssimpContext importer = new AssimpContext();
        NormalSmoothingAngleConfig config = new NormalSmoothingAngleConfig(66.0f);
        importer.SetConfig(config);

        LogStream logstream = new LogStream(delegate (String msg, String userData) {
            Console.WriteLine(msg);
        });
        logstream.Attach();

        Scene model = importer.ImportFile(path, PostProcessSteps.Triangulate | PostProcessSteps.GenerateSmoothNormals);

        List<MaterialPart> materials = new List<MaterialPart>();
        string folder = Path.GetDirectoryName(path)!;                                                                         // texture names are relative to the obj's folder

        MaterialPart currentMaterial = null!;                                                                                // the part being filled, replaced for each mesh

        // one MaterialPart per Assimp mesh (one per "o" object / material in the .obj)
        foreach (Assimp.Mesh mesh in model.Meshes)
        {
            currentMaterial = new MaterialPart();
            currentMaterial.name = mesh.Name;

            // vertices: position, normal, uv (8 floats each), read from this mesh
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                float uvX = 0f;
                float uvY = 0f;

                if (mesh.HasTextureCoords(0))
                {
                    uvX = mesh.TextureCoordinateChannels[0][i].X;
                    uvY = mesh.TextureCoordinateChannels[0][i].Y;
                }

                currentMaterial.vertices.AddRange([mesh.Vertices[i].X, mesh.Vertices[i].Y, mesh.Vertices[i].Z,
                                                  mesh.Normals[i].X, mesh.Normals[i].Y, mesh.Normals[i].Z,
                                                  uvX, uvY]
                );
            }

            Material material = model.Materials[mesh.MaterialIndex];                                                         // Assimp stores materials once on the scene; each mesh points at one by index
            currentMaterial.material = material.Name;

            if (material.HasColorDiffuse)                                                                                    // Kd in the .mtl
            {
                currentMaterial.colour = new Vector3(material.ColorDiffuse.R, material.ColorDiffuse.G, material.ColorDiffuse.B); // Color4D -> OpenTK Vector3, alpha dropped
            }

            if (material.HasTextureDiffuse)                                                                                  // map_Kd in the .mtl
            {
                currentMaterial.materialPath = Path.Combine(folder, material.TextureDiffuse.FilePath);                       // relative to the model's folder, same as the old parser
            }

            currentMaterial.indices.AddRange(mesh.GetUnsignedIndices());                                                     // 3 per triangle, pointing into this mesh's own vertex list

            materials.Add(currentMaterial);
        }

        return materials.ToArray();
    }

    /*
        Finds the model's bounding box and returns the offset that puts it at the origin:
        centre on X and Z, bottom on Y, so the model sits on the ground.
    */
    private static Vector3 CalculateObjectBounds(List<Vector3> positions)
    {
        Vector3 minValues = positions[0];
        Vector3 maxValues = positions[0];

        foreach(Vector3 position in positions)
        {
            if(position.X < minValues.X) minValues.X = position.X;
            if(position.Y < minValues.Y) minValues.Y = position.Y;
            if(position.Z < minValues.Z) minValues.Z = position.Z;
            if(position.X > maxValues.X) maxValues.X = position.X;
            if(position.Y > maxValues.Y) maxValues.Y = position.Y;
            if(position.Z > maxValues.Z) maxValues.Z = position.Z;
        }

        Vector3 offset = Vector3.Zero;

        offset.X = (minValues.X + maxValues.X) / 2;
        offset.Y = minValues.Y;
        offset.Z = (minValues.Z + maxValues.Z) / 2;

        return offset;
    }
}

/*
    References (Claude used to determine OBJ and MTL file structure)

    Anthropic. (2026). Claude [Large language model]. https://claude.ai

    Microsoft. (n.d.-a). CultureInfo.InvariantCulture property [API reference]. Microsoft Learn.
        https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo.invariantculture

    Microsoft. (n.d.-b). Single.TryParse method [API reference]. Microsoft Learn.
        https://learn.microsoft.com/en-us/dotnet/api/system.single.tryparse

    Ramey, D., Rose, L., & Tyerman, L. (1995). MTL material format (Lightwave, OBJ). Paul Bourke.
        https://paulbourke.net/dataformats/mtl/

    Wavefront Technologies. (n.d.). Object files (.obj). Paul Bourke.
        https://paulbourke.net/dataformats/obj/
*/
