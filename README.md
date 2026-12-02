# GPR3 Balloon Hunt

GPR202 3D Graphics Programming, Assessment 3. This is an extended version of the starter project "GPR2 Balloon Hunt", built with C#, OpenTK 4.8.2 and OpenGL 3.3 core (the modern programmable pipeline).

---

## Summary of techniques

| Brief task | What was implemented |
|---|---|
| **Task 1: Landscape** | Terrain generated on the GPU (heightmap texture read in the vertex shader), normals calculated on the GPU, heightmap smoothing, terrain height changeable at runtime, ground flattened under placed buildings, 50 farm buildings from 13 models, new skybox, plane-to-terrain collision with a game over |
| **Task 2: Rendering technique** | **User interface**: a 3D balloon counter (spinning balloon models drawn over the scene with an orthographic projection) and 2D win and lose screens |
| **Task 3: Shader techniques** | **Lighting** (Phong: ambient, diffuse and specular, in linear colour space) and **Fog** (linear, exponential and exponential squared, switchable at runtime) |
| **Task 4: Quality** | New flight model (pitch, bank-to-turn, animated propeller and rudder), win, lose, restart and pause states, an engine split into reusable classes, starter-code bugs fixed, and optimisations (see below) |

---

## How to run

- **Visual Studio:** open `GPR202 Assessment 3.sln`, restore the NuGet packages (OpenTK 4.8.2, StbImageSharp 2.30.15, AssimpNet 4.1.0) and run.
- **Compiled build:** run `GPR202_A3.exe` in `bin/Debug/net8.0/`. Every file under `Resource/` is copied next to the exe when the project builds.

### Controls

| Key / input | Action |
|---|---|
| **W / S** | Nose down / nose up |
| **A / D** | Bank left / right (banking turns the plane; it levels out when released) |
| **Mouse** | Orbit the camera around the plane |
| **Scroll wheel** | Zoom the camera in and out |
| **F** | Cycle fog: off → linear → exponential → exponential squared |
| **+ / -** | Raise / lower the terrain height while playing |
| **P** | Pause / resume |
| **R** | Restart (on the win or game over screen) |
| **Esc** | Quit |

**Goal:** fly into all 8 balloons. Hitting the ground or leaving the map ends the game.

---

## Task 1: Landscape

### Terrain generation on the GPU

The starter code built the terrain on the CPU as one large mesh: one vertex per heightmap pixel (2048 × 2048), each with x, y, z, u, v, and every vertex drawn every frame.

The terrain is now generated on the GPU:

1. **The heightmap is uploaded once as a texture** (`R32F`, a single float channel per pixel) in `Terrain.UploadHeightMap()`.
2. **The mesh is a flat grid of (x, z) points only**, with no height and no UVs (`Terrain.BuildGrid()`, 512 × 512 vertices). The grid never changes once it's built.
3. **`terrain.vert` reads the height for each vertex from the heightmap texture** and multiplies it by `heightScale`. The UV is the vertex's x and z divided by the map size, so it's worked out in the shader too.
4. **Normals are calculated in the vertex shader** from the four neighbouring heights (central differences): the slope in x and z tilts the normal away from straight up. Because they're calculated each frame from the current heightmap, lighting stays correct when the terrain changes at runtime.

| | Starter code (CPU mesh) | Now (GPU heightmap) |
|---|---|---|
| Vertices | 4,194,304 (2048²) | 262,144 (512²) |
| Data per vertex | 5 floats (x, y, z, u, v) | 2 floats (x, z) |
| Vertex buffer size | ≈ 84 MB | ≈ 2 MB |
| Indices | ≈ 25.1 million | ≈ 1.57 million |
| Height and UV calculation | CPU, at load | GPU vertex shader, every frame |

The GPU's linear texture filtering blends between heightmap pixels, so the coarser grid still follows the land smoothly.

A CPU copy of the same height data (`Terrain.heights`) is kept for gameplay. `Terrain.GetHeightMapAt(x, z)` uses it for placing objects and for collision, and returns the same world height the shader draws (including `heightScale` and `OffsetY`).

### Heightmap smoothing

The heightmap is 8-bit (256 levels). At the default height scale, each level is about 4 world units, which shows up as visible terraces. The heights are smoothed once at load (`Terrain.SmoothHeights`) with a **separable box blur**:

- **Pass 1** averages each pixel with its neighbours along the row.
- **Pass 2** averages that result along the column.

This gives the same result as averaging the whole square around each pixel, but each pixel reads `2 × (2r + 1)` values instead of `(2r + 1)²`. At radius 5 that's 22 reads instead of 121. Edge pixels are clamped (repeated), so the border is smoothed too.

This replaces the starter code's smoothing, which had three problems: its window was lopsided (`-4 … +3`, shifting the terrain by half a pixel), it skipped a 5-pixel border (leaving a seam), and it did about 266 million reads at startup. The new version does about 92 million.

### Terrain manipulated at runtime

- **+ / -** changes `heightScale` while the game runs. The shader receives the new value every frame, and the CPU copy uses it too, so collision stays matched to what's drawn. Buildings and balloons are moved to the new ground height (`BalloonState.FixBalloonHeight`).
- **Flattening under buildings:** each building flattens a circular pad of terrain under itself (`Terrain.FlattenGeometry`), blending back into the natural ground around the edge. The pad size comes from the model's bounds.

### Populated world

- **50 farm buildings** are placed at random from 13 models (barns, silos, windmills, a water tower, fences and more), each standing on the ground at its position.
- All copies of a model **share one mesh on the GPU**: `SceneManager.AddObjectToScene` copies the node (position, rotation, scale) but not the vertex data.
- **New skybox** (six-face cubemap).

### Collision → game over

`Collision.PlaneHitGround` compares the plane's height with the terrain height under it every frame. Hitting the ground, or flying off the edge of the map, ends the game with the game over screen. The out-of-bounds check also stops the height lookup from reading outside the heightmap.

---

## Task 2: Rendering technique: User interface

All UI is drawn by `UserInterface` (`Engine/UserInterface.cs`) after the 3D scene, so it overlays everything.

**3D balloon counter:** one spinning balloon is drawn in the top-left corner for each balloon still to collect. These are the real balloon model, not sprites:

- The depth buffer is cleared first, so the counter is always in front of the scene, but each balloon still hides its own back faces.
- An **orthographic projection in pixel coordinates** (`CreateOrthographicOffCenter`) with an identity view matrix places the icons by screen position, with no shrinking from perspective.
- Fog is switched off for this pass, and each icon spins with its own offset.

**Win and lose screens:** 2D images on a textured quad, drawn with their own shader (`ui.vert` / `ui.frag`) that applies no lighting or fog. Alpha blending is on so transparent parts of the image show the scene behind. One 0–1 quad is reused and moved and sized by a model matrix.

**Sprite loading:** every `.png` in `Resource/Sprites` is loaded when the UI is created and stored by file name, so a new UI image only needs adding to that folder.

---

## Task 3: Shader techniques

### Lighting (Phong)

`shader.frag` lights every model and the terrain with one directional light (the sun):

- **Ambient** (a fixed 0.2), so faces turned away from the sun aren't black.
- **Diffuse**: `max(dot(normal, -lightDir), 0)`, brighter the more a surface faces the sun.
- **Specular**: the sun's reflection direction compared with the direction to the camera, raised to a shininess power, giving a highlight.
- **Linear colour space**: textures are converted from sRGB to linear before lighting and back to sRGB at the end, so the lighting maths gives correct brightness.

Model normals come from the OBJ files through Assimp (with smooth normals generated where missing) and turn with the model's rotation. Terrain normals are calculated on the GPU from the heightmap (see Task 1).

### Fog

Fog blends each pixel towards a sky colour based on its distance from the camera. It's calculated per pixel in the fragment shader, with the world position passed from the vertex shader (no fixed-function `glFog`). There are three modes, cycled with **F**:

| Mode | Formula | Look |
|---|---|---|
| Linear | `(distance - start) / (end - start)` | Even fade between two distances |
| Exponential | `1 - e^(-distance × density)` | Thickens quickly near the camera |
| Exponential squared | `1 - e^(-(distance × density)²)` | Clear nearby, then a sharp wall of fog |

Fog is applied in the model shader and in the terrain's shader, with all settings in one place (`SpecialEffects`). **Fog is also used as an optimisation:** when it's on, the camera's far plane is pulled in to just past where the fog is total, so geometry that would be invisible anyway is clipped.

### Shader management

- Every shader is a separate file in `Resource/Shaders/`, not a string in C# code.
- `ShaderPipeline` compiles and links them, reports compile errors, and **caches uniform locations** so each lookup happens once rather than every frame.
- `shader.frag` is shared: models use it with `shader.vert`, and the terrain uses it with `terrain.vert`. Lighting and fog changes therefore apply to both.

---

## Task 4: Quality

### Gameplay

- **Flight model:** W/S pitches the nose, A/D banks, and **banking is what turns the plane**, as in a real aircraft. The plane flies the way its nose points and levels out when the keys are released.
- **Animated parts:** the plane is split into a node hierarchy (`plane → roll node → parts`), so roll is applied separately from pitch and yaw. The propeller spins on its own pivot, and the rudder turns with the bank.
- **Camera:** orbits the plane with the mouse and zooms with the scroll wheel.
- **Game states:** playing, won and lost, plus pause. R restarts from either end screen. The scene is cleared and repopulated, with new balloon and building positions.

### Starter-code problems fixed

| Problem in the starter code | Fix |
|---|---|
| Heightmap colour read bug: `image.Data[i] + 1` / `+ 2` added 1 or 2 to the **red value** instead of reading the green and blue channels | Each channel is read from its own index (`p + 0`, `p + 1`, `p + 2`) |
| A 4.2-million-vertex terrain mesh built on the CPU and drawn every frame | GPU heightmap on a 512² grid (see Task 1) |
| Lopsided smoothing window, unsmoothed border, ~266M reads at load | Separable blur with clamped edges, ~92M reads |
| Heightmap texture created but never used | Heightmap is now an `R32F` texture that the vertex shader reads |
| Fixed `1/2048` UVs in the vertex data | UVs calculated in the vertex shader from the map size |
| `GL.GetUniformLocation` called for every uniform every frame | Cached in `ShaderPipeline` |
| Plane and balloon classes each had their own shader source strings and loading code | One shared shader and model loader; models are loaded once and shared |
| Model textures had no mipmaps (shimmering at a distance) | `Texture` generates mipmaps |
| Plane movement done in `OnRenderFrame` | Game logic moved to `OnUpdateFrame` |
| Skybox drawn first | Drawn last with depth `Lequal`, so the GPU skips pixels already covered |
| No win state | Win screen when all balloons are collected |
| No collision with the terrain | `Collision.PlaneHitGround`, ending in a game over |
| Balloons could spawn inside hills | Balloons spawn a set height above the ground under them |
| `.csproj` listed files that didn't exist and copied only some resources to the build | One `Resource\**\*` rule copies everything the exe needs |
| No clean-up of GPU resources on exit | Every class that creates GPU objects has a `Cleanup()`, called from `OnUnload` |
| `GameObject` base class only used by `Terrain` (for 4 buffer fields); its transform fields and the `VertexData` struct (the old CPU terrain's vertex layout) were never used | Removed; `Terrain` declares its own buffer fields |

---

## Code structure

Reusable code lives in `Engine/` and game-specific code in the project root.

```
Program.cs                  entry point, creates and runs Game
Game.cs                     GameWindow: game loop, input, game states, draw order
Plane.cs                    flight model, node hierarchy for roll, propeller and rudder
BalloonState.cs             one balloon: spawn, idle spin, collection animation

Engine/                     reusable code
├── ShaderPipeline.cs       loads, compiles and links shader files; caches uniform locations; Set* helpers
├── Mesh.cs                 VAO / VBO / EBO for one part of a model (position, normal, UV)
├── Texture.cs              2D texture loading (StbImageSharp) with mipmaps
├── CubemapTexture.cs       six-face cubemap texture
├── ObjectLoader.cs         loads .obj models through Assimp into MaterialParts
├── ObjectNode.cs           scene-graph node: position / rotation / scale, mesh, material, children
├── SceneManager.cs         root node of the world; copies models into the scene; draws everything in one traversal
├── Skybox.cs               cubemap sky, drawn last at the far plane
├── Time.cs                 stopwatch for frame time and total time
├── Terrain.cs              heightmap loading, smoothing, flattening, GPU upload, grid, draw (rewritten for the GPU)
├── Camera.cs               orbit angles and the projection matrix (FOV, far plane)
├── UserInterface.cs        3D balloon counter, win / lose screens, sprite loading
├── Collision.cs            plane-to-terrain and out-of-bounds checks
├── SpecialEffects.cs       fog settings and mode switching
└── Utility.cs              helpers (model bounds)

Resource/
├── Shaders/                shader.vert/.frag, terrain.vert, skybox.vert/.frag, ui.vert/.frag
├── Model/                  .obj / .mtl models and their textures
├── Terrain/                heightmap.png, diffuse.png
├── Skybox/                 six cubemap faces
└── Sprites/                UI images (win, lose)
```

**Draw order each frame:** scene objects → terrain → skybox (last, so the GPU skips pixels already drawn) → UI.

---

## Known issues - Ran out of time to fix

- The camera's aspect ratio isn't updated when the window is resized, so the image stretches.
- After a restart, the ground under the new buildings is flattened in the CPU height data, but the heightmap texture isn't re-uploaded. Flattened patches from the previous round also remain.

---

## Academic integrity

- The classes in `Engine/` (shader pipeline, mesh, texture, cubemap, object loader, scene graph, scene manager, skybox, time) are **my own work from GPR202 Assessment 2**, adapted for this project. The lighting in `shader.frag` also started there. The new work in this assessment is listed in the Task sections above.
- All third-party assets are listed in the references below.

---

## References

### Assets

motionforgecg. (2024, July). *Rugged terrain with rocky peaks height map* [Heightmap]. Motion Forge Pictures. https://www.motionforgepictures.com/height-maps/ (CC0 1.0)

pb-design. (2014). *P-51 Mustang* [3D model]. Free3D. https://free3d.com/3d-model/p-51-mustang-61098.html (Personal use licence)

PNGAll. (n.d.). *Game over PNG* [Image]. https://www.pngall.com/game-over-png/download/155566/

Pngtree. (n.d.). *Game winner cartoon pixel style* [Image]. https://pngtree.com/freepng/game-winner-cartoon-pixel-style_5487165.html

Quaternius. (n.d.-a). *Buildings pack* [3D models]. https://quaternius.com/packs/buildings.html (CC0)

Quaternius. (n.d.-b). *Farm buildings pack* [3D models]. https://quaternius.com/packs/farmbuildings.html (CC0)

Rosebud AI. (n.d.). *Skybox* [Cubemap images]. https://rosebud.ai/skyboxes?asset=4cc07344-18e9-44d7-87b1-b60f91bc95c8

stormsurgestudio. (2019). *Low poly hot air balloon* [3D model]. Sketchfab. https://sketchfab.com/3d-models/low-poly-hot-air-balloon-3eff436e33ce4db3a54d4d8edc43528b (CC BY 4.0)

The terrain diffuse texture (`Resource/Terrain/diffuse.png`) was provided with the starter project.

### Technical

de Vries, J. (n.d.-a). *Basic lighting*. LearnOpenGL. https://learnopengl.com/Lighting/Basic-Lighting

de Vries, J. (n.d.-b). *Blending*. LearnOpenGL. https://learnopengl.com/Advanced-OpenGL/Blending

de Vries, J. (n.d.-c). *Coordinate systems*. LearnOpenGL. https://learnopengl.com/Getting-started/Coordinate-Systems

de Vries, J. (n.d.-d). *Cubemaps*. LearnOpenGL. https://learnopengl.com/Advanced-OpenGL/Cubemaps

de Vries, J. (n.d.-e). *Gamma correction*. LearnOpenGL. https://learnopengl.com/Advanced-Lighting/Gamma-Correction

de Vries, J. (n.d.-f). *Light casters*. LearnOpenGL. https://learnopengl.com/Lighting/Light-casters

de Vries, J. (n.d.-g). *Textures*. LearnOpenGL. https://learnopengl.com/Getting-started/Textures

Khronos Group. (n.d.). *OpenGL 4 reference pages*. https://registry.khronos.org/OpenGL-Refpages/gl4/

OpenTK. (n.d.). *Basic lighting*. OpenTK. https://opentk.net/learn/chapter2/2-basic-lighting.html

Torrens University Australia. (2025). *GPR202 3D graphics programming: Assessment 3 brief and starter project* [Unpublished course materials].
