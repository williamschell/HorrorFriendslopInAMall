using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// the alien's ultrasound, driven by its voice. talking sends out a scan (at most once every Cooldown seconds),
// which gives the alien a reason to make noise.
//
// the scan is a snapshot, not a live view: rays go out in every direction the moment the scan fires, and each
// hit becomes a dot that appears when the expanding scan line reaches it. the dot stays where the thing WAS,
// so a human who runs off leaves a frozen red ghost behind. the dots fade out over DotLife seconds.
//
// local alien only (added in AlienMovement.OnStartLocalPlayer). nobody else sees any of this.
public class AlienUltrasound : MonoBehaviour
{
    [Tooltip("seconds between scans while you keep talking")]
    public float cooldown = 4f;
    [Tooltip("how fast the scan line travels (meters per second)")]
    public float scanSpeed = 12f;
    [Tooltip("how far the scan reaches (meters)")]
    public float scanRange = 60f;
    [Tooltip("rays per scan. more = denser picture, but costs more")]
    public int raysPerScan = 10000;
    [Tooltip("how long a captured dot stays visible after the line reaches it (seconds)")]
    public float dotLife = 6f;
    [Tooltip("dot size on screen (pixels, radius)")]
    public float dotPixels = 2.5f;
    public float dotBrightness = 0.9f;
    [Tooltip("far dots are dimmer by this much per meter")]
    public float dotDistanceDim = 0.03f;
    public Color dotTint = new Color(0.749f, 0.949f, 0.94f);
    public Color characterColor = new Color(1f, 0.3f, 0.25f); // same red as the alien accent on the role intro screen

    // scans kept in the buffer at once. dots outlive the cooldown, so keep enough for the old ones to finish fading
    const int ScansKept = 3;

    // keep in sync with the Dot struct in AlienScanDots.shader
    struct Dot
    {
        public Vector4 positionAndRevealTime;
        public Vector4 info;
    }

    static readonly int DotsId = Shader.PropertyToID("_Dots");
    static readonly int ScanNowId = Shader.PropertyToID("_ScanNow");
    static readonly int DotLifeId = Shader.PropertyToID("_DotLife");
    static readonly int DotPixelsId = Shader.PropertyToID("_DotPixels");
    static readonly int DotBrightnessId = Shader.PropertyToID("_DotBrightness");
    static readonly int DotDistanceDimId = Shader.PropertyToID("_DotDistanceDim");
    static readonly int DotTintId = Shader.PropertyToID("_DotTint");
    static readonly int DotCharacterColorId = Shader.PropertyToID("_DotCharacterColor");
    // read by the Ultrasound full screen shader to draw the travelling scan line
    static readonly int ScanAgeId = Shader.PropertyToID("_AlienScanAge");
    static readonly int ScanSpeedId = Shader.PropertyToID("_AlienScanSpeed");

    Camera eyes;
    Material dotMaterial;
    GraphicsBuffer dotBuffer;
    Dot[] scanDots;
    Vector3[] directions;
    int rayCount;
    int scanIndex;
    float lastScanTime = -9999f;
    DotsPass pass;
    readonly Dictionary<Collider, bool> characterCache = new Dictionary<Collider, bool>();

    void Start()
    {
        eyes = GetComponentInChildren<Camera>(true);
        Shader shader = Resources.Load<Shader>("AlienScanDots");
        if (eyes == null || shader == null)
        {
            Debug.LogWarning($"AlienUltrasound: missing {(eyes == null ? "camera" : "AlienScanDots shader")}, scans disabled");
            enabled = false;
            return;
        }

        rayCount = Mathf.Max(100, raysPerScan);
        directions = new Vector3[rayCount];
        // evenly spread over a sphere (fibonacci spiral)
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < rayCount; i++)
        {
            float y = 1f - (i + 0.5f) / rayCount * 2f;
            float radius = Mathf.Sqrt(1f - y * y);
            float theta = golden * i;
            directions[i] = new Vector3(Mathf.Cos(theta) * radius, y, Mathf.Sin(theta) * radius);
        }

        scanDots = new Dot[rayCount];
        dotBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, rayCount * ScansKept, sizeof(float) * 8);
        Dot[] empty = new Dot[rayCount * ScansKept];
        for (int i = 0; i < empty.Length; i++) empty[i].positionAndRevealTime.w = -99999f; // never shows
        dotBuffer.SetData(empty);

        dotMaterial = new Material(shader);
        dotMaterial.SetBuffer(DotsId, dotBuffer);

        pass = new DotsPass { material = dotMaterial, instanceCount = rayCount * ScansKept };
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        Shader.SetGlobalFloat(ScanAgeId, 9999f);
        dotBuffer?.Release();
        if (dotMaterial != null) Destroy(dotMaterial);
    }

    void Update()
    {
        // talking is what sends the scan out
        if (ProximityChat.IsTransmitting && Time.time >= lastScanTime + cooldown) Scan();

        Shader.SetGlobalFloat(ScanAgeId, Time.time - lastScanTime);
        Shader.SetGlobalFloat(ScanSpeedId, scanSpeed);

        dotMaterial.SetFloat(ScanNowId, Time.time);
        dotMaterial.SetFloat(DotLifeId, dotLife);
        dotMaterial.SetFloat(DotPixelsId, dotPixels);
        dotMaterial.SetFloat(DotBrightnessId, dotBrightness);
        dotMaterial.SetFloat(DotDistanceDimId, dotDistanceDim);
        dotMaterial.SetColor(DotTintId, dotTint);
        dotMaterial.SetColor(DotCharacterColorId, characterColor);
    }

    // fires every ray at once, right now. each hit is stored with the time the scan line will reach it,
    // so the picture fills in outward but shows the world exactly as it was at this instant
    void Scan()
    {
        lastScanTime = Time.time;
        Vector3 origin = eyes.transform.position;
        Quaternion spin = Random.rotation; // different pattern every scan so the gaps don't line up

        var commands = new NativeArray<RaycastCommand>(rayCount, Allocator.TempJob);
        var hits = new NativeArray<RaycastHit>(rayCount, Allocator.TempJob);
        var query = new QueryParameters(Physics.DefaultRaycastLayers, false, QueryTriggerInteraction.Ignore, false);
        for (int i = 0; i < rayCount; i++)
            commands[i] = new RaycastCommand(origin, spin * directions[i], query, scanRange);
        RaycastCommand.ScheduleBatch(commands, hits, 64, 1).Complete();

        characterCache.Clear();
        for (int i = 0; i < rayCount; i++)
        {
            RaycastHit hit = hits[i];
            Collider col = hit.collider;
            if (col == null || col.transform.IsChildOf(transform))
            {
                scanDots[i].positionAndRevealTime = new Vector4(0f, 0f, 0f, -99999f);
                continue;
            }

            Vector3 dir = commands[i].direction;
            float facing = Mathf.Clamp01(-Vector3.Dot(hit.normal, dir));
            scanDots[i].positionAndRevealTime = new Vector4(hit.point.x, hit.point.y, hit.point.z,
                                                            lastScanTime + hit.distance / Mathf.Max(0.1f, scanSpeed));
            scanDots[i].info = new Vector4(IsCharacter(col) ? 1f : 0f, facing, hit.distance, 0f);
        }
        commands.Dispose();
        hits.Dispose();

        int slot = scanIndex % ScansKept;
        dotBuffer.SetData(scanDots, 0, slot * rayCount, rayCount);
        scanIndex++;
    }

    bool IsCharacter(Collider col)
    {
        if (!characterCache.TryGetValue(col, out bool result))
        {
            result = col.gameObject.layer == AlienScanHighlight.CharacterLayer
                  || col.GetComponentInParent<NetworkGetAround>() != null
                  || col.GetComponentInParent<HumanCocoon>() != null
                  || IsRagdollBody(col.transform);
            characterCache[col] = result;
        }
        return result;
    }

    // knocked-out humans' bodies get unparented from the player while ragdolled, so check each human's model
    static bool IsRagdollBody(Transform t)
    {
        foreach (HumanCocoon human in HumanCocoon.All)
        {
            if (human == null || !human.TryGetComponent(out HumanKnockout knockout) || knockout.model == null) continue;
            if (t.IsChildOf(knockout.model)) return true;
        }
        return false;
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if (cam != eyes) return;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null && data.scriptableRenderer != null) data.scriptableRenderer.EnqueuePass(pass);
    }

    // draws every dot as a little screen-facing disc, right after the Ultrasound full screen effect
    class DotsPass : ScriptableRenderPass
    {
        public Material material;
        public int instanceCount;

        class PassData
        {
            public Material material;
            public int instanceCount;
        }

        public DotsPass()
        {
            // the full screen Ultrasound effect runs at AfterRenderingPostProcessing, so go right after it
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 1;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (material == null || !resources.cameraDepthTexture.IsValid()) return;

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Alien Scan Dots", out PassData data))
            {
                data.material = material;
                data.instanceCount = instanceCount;
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 6, d.instanceCount));
            }
        }
    }
}
