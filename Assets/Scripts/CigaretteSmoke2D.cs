using UnityEngine;

/// <summary>
/// Cigarette smoke particle effect for Unity 2D, with an optional pixel-art mode.
///
/// Setup: create an empty child GameObject (e.g. "SmokePoint") DIRECTLY under the object
/// that has the character's SpriteRenderer, place it at the cigarette tip, and attach this script.
///
/// Flipping: if the character flips with SpriteRenderer.flipX, this script mirrors its own
/// local X position so the smoke follows the cigarette to the other side.
/// Flipping with a negative transform scale also works.
///
/// Smoke is simulated in world space, so it leaves a natural trail when the character moves.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class CigaretteSmoke2D : MonoBehaviour
{
    [Header("Pixel Art")]
    [Tooltip("Chunky pixel smoke: point-filtered sprite sheet, stepped fade, no rotation.")]
    public bool pixelArt = true;
    [Tooltip("Must match the Pixels Per Unit of your character sprites.")]
    public float pixelsPerUnit = 16f;
    [Tooltip("Width of one smoke particle in game pixels at its largest frame.")]
    [Range(4, 16)] public int pixelParticleSize = 6;
    [Tooltip("Number of animation frames (small blob -> big blob -> dissolving).")]
    [Range(3, 8)] public int pixelFrames = 5;
    [Tooltip("Number of discrete opacity steps while fading out.")]
    [Range(2, 6)] public int alphaSteps = 4;

    [Header("Appearance")]
    [Tooltip("Smoke tint (opacity is controlled by Max Alpha).")]
    public Color smokeColor = new Color(0.85f, 0.85f, 0.88f, 1f);
    [Range(0f, 1f)] public float maxAlpha = 0.6f;
    [Tooltip("Smooth mode only: size when a particle spawns (min, max), in world units.")]
    public Vector2 startSize = new Vector2(0.06f, 0.12f);
    [Tooltip("Smooth mode only: how many times larger a particle grows over its lifetime.")]
    public float growMultiplier = 4f;
    [Tooltip("Optional custom smoke material. Leave empty to auto-generate one.")]
    public Material customMaterial;

    [Header("Motion")]
    [Tooltip("Particles emitted per second.")]
    public float emissionRate = 8f;
    public Vector2 lifetime = new Vector2(1.8f, 2.8f);
    [Tooltip("Initial upward speed (min, max).")]
    public Vector2 riseSpeed = new Vector2(0.25f, 0.45f);
    [Tooltip("Horizontal wind force. Positive = right, negative = left.")]
    public float wind = 0.08f;
    [Tooltip("Turbulence strength. Higher = more twisted smoke.")]
    public float turbulence = 0.25f;
    public float turbulenceFrequency = 0.6f;

    [Header("Following a Moving Character")]
    [Tooltip("Fraction of the emitter's movement velocity passed to new particles " +
             "(0 = smoke stays where it was emitted and forms a trail).")]
    [Range(0f, 1f)] public float inheritVelocity = 0.15f;
    [Tooltip("Extra particles emitted per world unit travelled, so the smoke " +
             "stays continuous when the character moves fast.")]
    public float emissionPerDistance = 12f;

    [Header("Flipping")]
    [Tooltip("SpriteRenderer whose flipX is followed. Auto-detected from the parent if empty.")]
    public SpriteRenderer flipSource;
    [Tooltip("Enable if the character sprite faces right when flipX is false.")]
    public bool spriteFacesRight = true;

    [Header("Sorting (2D)")]
    public string sortingLayerName = "Default";
    public int sortingOrder = 10;

    [Header("Puff()")]
    public int puffCount = 12;
    public float puffSpeed = 0.9f;

    ParticleSystem ps;
    Vector3 unflippedLocalPos;
    bool lastFlipX;
    bool restoreDistanceEmission;

    static Material smoothMaterial;
    static Material pixelMaterial;
    static int pixelMaterialKey = -1;

    /// <summary>+1 if the character currently faces right, -1 if it faces left.</summary>
    public float FacingSign
    {
        get
        {
            float s = spriteFacesRight ? 1f : -1f;
            if (flipSource != null && flipSource.flipX) s = -s;
            return s * Mathf.Sign(transform.lossyScale.x);
        }
    }

    void Awake()
    {
        if (flipSource == null && transform.parent != null)
            flipSource = transform.parent.GetComponentInParent<SpriteRenderer>();

        // The position set in the editor corresponds to the current flip state.
        lastFlipX = flipSource != null && flipSource.flipX;
        unflippedLocalPos = transform.localPosition;
        if (lastFlipX) unflippedLocalPos.x = -unflippedLocalPos.x;

        Configure();
        ps.Play();
    }

    void LateUpdate()
    {
        if (restoreDistanceEmission)
        {
            var em = ps.emission;
            em.rateOverDistance = emissionPerDistance;
            restoreDistanceEmission = false;
        }

        if (flipSource == null) return;

        bool flip = flipSource.flipX;
        Vector3 p = unflippedLocalPos;
        if (flip) p.x = -p.x;
        transform.localPosition = p;

        if (flip != lastFlipX)
        {
            // The emitter just jumped to the other side. Pause distance-based emission
            // for one frame so no line of smoke is drawn across the character.
            var em = ps.emission;
            em.rateOverDistance = 0f;
            restoreDistanceEmission = true;
            lastFlipX = flip;
        }
    }

#if UNITY_EDITOR
    // Re-apply settings live when Inspector values change during Play mode.
    void OnValidate()
    {
        if (Application.isPlaying && ps != null) Configure();
    }
#endif

    /// <summary>Applies all current settings to the particle system.</summary>
    public void Configure()
    {
        ps = GetComponent<ParticleSystem>();

        // ---------- Main ----------
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed.x, riseSpeed.y);
        main.startColor = new Color(smokeColor.r, smokeColor.g, smokeColor.b, 1f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // leaves a trail when moving
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 500;

        if (pixelArt)
        {
            // One particle = exactly pixelParticleSize game pixels, never rotated.
            main.startSize = pixelParticleSize / pixelsPerUnit;
            main.startRotation = 0f;
        }
        else
        {
            main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); // radians
        }

        // ---------- Emission ----------
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = emissionRate;
        emission.rateOverDistance = emissionPerDistance; // only works in world space

        // ---------- Inherit a little of the character's movement ----------
        var inherit = ps.inheritVelocity;
        inherit.enabled = inheritVelocity > 0f;
        inherit.mode = ParticleSystemInheritVelocityMode.Initial;
        inherit.curve = inheritVelocity;

        // ---------- Shape: narrow cone pointing up (+Y) ----------
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 4f;
        shape.radius = 0.01f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // ---------- Slow down as it rises ----------
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0f; vel.y = 0f; vel.z = 0f;
        vel.speedModifier = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f)));

        // ---------- Wind + slight buoyancy from hot air ----------
        var force = ps.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.World;
        force.x = wind;
        force.y = 0.02f;
        force.z = 0f;

        // ---------- Turbulence: straight near the tip, more chaotic over time ----------
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(turbulence,
            AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f));
        noise.frequency = turbulenceFrequency;
        noise.scrollSpeed = 0.4f;
        noise.damping = true;
        noise.octaveCount = 2;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        // ---------- Size / rotation / sprite-sheet animation ----------
        var sol = ps.sizeOverLifetime;
        var rol = ps.rotationOverLifetime;
        var tsa = ps.textureSheetAnimation;

        if (pixelArt)
        {
            // Growth comes from the sprite-sheet frames, so texels stay pixel-exact.
            sol.enabled = false;
            rol.enabled = false;

            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = pixelFrames;
            tsa.numTilesY = 1;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            tsa.cycleCount = 1;
        }
        else
        {
            tsa.enabled = false;

            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(growMultiplier,
                new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(1f, 1f)));

            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-30f * Mathf.Deg2Rad, 30f * Mathf.Deg2Rad);
        }

        // ---------- Fade ----------
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(pixelArt ? BuildSteppedFade() : BuildSmoothFade());

        // ---------- Renderer ----------
        var r = GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = ParticleSystemRenderSpace.View;
        r.sortingLayerName = sortingLayerName;
        r.sortingOrder = sortingOrder;
        if (customMaterial != null) r.sharedMaterial = customMaterial;
        else r.sharedMaterial = pixelArt ? GetPixelMaterial(pixelParticleSize, pixelFrames) : GetSmoothMaterial();
    }

    Gradient BuildSmoothFade()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(0.8f, 0.8f, 0.82f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(maxAlpha, 0.12f),
                new GradientAlphaKey(maxAlpha * 0.6f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    /// <summary>Opacity drops in hard steps instead of a smooth fade (pixel-art look).</summary>
    Gradient BuildSteppedFade()
    {
        var g = new Gradient { mode = GradientMode.Fixed };
        int steps = Mathf.Clamp(alphaSteps, 2, 7); // Gradient supports max 8 alpha keys
        var alphas = new GradientAlphaKey[steps + 1];
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 1f) / (steps + 1f);           // key time (end of this step)
            float a = maxAlpha * (1f - (float)i / steps); // full -> lower
            alphas[i] = new GradientAlphaKey(a, t);
        }
        alphas[steps] = new GradientAlphaKey(0f, 1f);

        g.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0.5f),
                new GradientColorKey(new Color(0.78f, 0.78f, 0.82f), 1f)
            },
            alphas);
        return g;
    }

    /// <summary>Turns continuous smoking on or off (e.g. SetSmoking(false) when the cigarette is put out).</summary>
    public void SetSmoking(bool on)
    {
        var emission = ps.emission;
        emission.enabled = on;
    }

    /// <summary>Blows a puff of smoke in the given world direction.</summary>
    public void Puff(Vector2 direction)
    {
        Vector2 dir = direction.sqrMagnitude < 0.0001f ? Vector2.up : direction.normalized;
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < puffCount; i++)
        {
            Vector2 v = dir * puffSpeed * Random.Range(0.6f, 1.2f) + Random.insideUnitCircle * 0.15f;
            ep.velocity = v;
            if (!pixelArt) ep.startSize = Random.Range(startSize.x, startSize.y) * 1.8f;
            ep.startLifetime = Random.Range(lifetime.x, lifetime.y) * 0.8f;
            ps.Emit(ep, 1);
        }
    }

    /// <summary>Puffs in the direction the character currently faces (respects flipX and negative scale).</summary>
    public void PuffForward()
    {
        Puff(new Vector2(FacingSign, 0.3f));
    }

    /// <summary>Call on teleport / respawn to remove smoke left at the old position.</summary>
    public void ClearSmoke()
    {
        ps.Clear();
    }

    // ================= Auto-generated materials & textures =================

    static Shader FindSpriteShader()
    {
        // Sprites/Default works in both Built-in and URP and is always included in builds.
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        return shader;
    }

    static Material GetSmoothMaterial()
    {
        if (smoothMaterial != null) return smoothMaterial;
        smoothMaterial = new Material(FindSpriteShader()) { name = "CigaretteSmoke Smooth (Generated)" };
        smoothMaterial.mainTexture = CreateSmoothTexture(64);
        return smoothMaterial;
    }

    static Material GetPixelMaterial(int cellSize, int frames)
    {
        int key = cellSize * 100 + frames;
        if (pixelMaterial != null && pixelMaterialKey == key) return pixelMaterial;
        pixelMaterial = new Material(FindSpriteShader()) { name = "CigaretteSmoke Pixel (Generated)" };
        pixelMaterial.mainTexture = CreatePixelSheet(cellSize, frames);
        pixelMaterialKey = key;
        return pixelMaterial;
    }

    /// <summary>Soft round falloff + Perlin noise, which reads as a wisp of smoke.</summary>
    static Texture2D CreateSmoothTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "SmokePuff (Generated)"
        };

        var pixels = new Color[size * size];
        float seed = Random.Range(0f, 100f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / size * 2f - 1f;
                float py = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(px * px + py * py);

                float falloff = Mathf.Clamp01(1f - d);
                falloff = falloff * falloff * (3f - 2f * falloff); // smoothstep

                float n = Mathf.PerlinNoise(x * 0.12f + seed, y * 0.12f + seed) * 0.6f + 0.4f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, falloff * n);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>
    /// Horizontal sprite sheet of pixel blobs: a small dot that grows into a round puff,
    /// then breaks apart with a dither pattern. Point-filtered, fully opaque texels.
    /// </summary>
    static Texture2D CreatePixelSheet(int cell, int frames)
    {
        int w = cell * frames;
        var tex = new Texture2D(w, cell, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
            name = "PixelSmokeSheet (Generated)"
        };

        var pixels = new Color[w * cell];
        float center = (cell - 1) / 2f;
        float maxR = cell / 2f;

        for (int f = 0; f < frames; f++)
        {
            float t = frames == 1 ? 1f : (float)f / (frames - 1);
            // Grow quickly in the first half, then stay large while dissolving.
            float radius = Mathf.Lerp(1.0f, maxR, Mathf.Clamp01(t * 1.8f));
            // 0 = solid, 1 = almost gone.
            float dissolve = Mathf.Clamp01((t - 0.5f) * 2f);

            for (int y = 0; y < cell; y++)
            {
                for (int x = 0; x < cell; x++)
                {
                    float dx = x - center, dy = y - center;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool inside = d <= radius - 0.25f;
                    bool edge = d > radius - 1.25f;

                    if (inside)
                    {
                        bool checker = ((x + y) & 1) == 0;
                        // Outer ring becomes dithered once the puff starts to dissolve.
                        if (edge && dissolve > 0f && !checker) inside = false;
                        // Interior breaks up with a stable pseudo-random pattern.
                        if (inside && dissolve > 0f && Hash(x, y, f) < dissolve * 0.75f) inside = false;
                    }

                    pixels[y * w + f * cell + x] = inside ? Color.white : Color.clear;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    static float Hash(int x, int y, int f)
    {
        unchecked
        {
            int h = x * 73856093 ^ y * 19349663 ^ f * 83492791;
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0xFFFF) / 65535f;
        }
    }
}