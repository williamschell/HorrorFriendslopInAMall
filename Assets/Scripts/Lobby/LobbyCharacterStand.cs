using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// one spot outside the mall where a character stands in the menu / lobby.
//   - shows that character (its game model for now, or your posed model once you drop it into Posed Model)
//   - in the lobby: white outline when someone has picked this character, faint outline when you hover it,
//     and clicking the character picks it (same as the character buttons)
// move/rotate the stand to place the character. the blue capsule gizmo shows where they'll stand.
public class LobbyCharacterStand : MonoBehaviour
{
    public enum Character { Dave = 0, Investigator = 1, Alien = 2, Influencer = 3, SecurityGuard = 4 }

    [Header("who stands here")]
    public Character character = Character.Dave;
    [Tooltip("your posed model for this spot (a model/prefab with no scripts). leave empty to use the character's in-game model")]
    public GameObject posedModel;
    [Tooltip("animation state to hold the in-game model in (e.g. an idle). leave empty to use its default")]
    public string animationState = "";

    [Header("outline")]
    public Color selectedOutline = Color.white;
    public Color hoverOutline = new Color(1f, 1f, 1f, 0.35f);
    [Range(0f, 20f)] public float outlinePixels = 4f;
    [Tooltip("thicker outline on the character YOU picked")]
    [Range(0f, 20f)] public float yourOutlinePixels = 6f;

    const string OutlineMaterialPath = "CharacterOutline";
    static Material outlineMaterial;
    static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
    static readonly int WidthId = Shader.PropertyToID("_OutlinePixels");

    Transform body;
    readonly List<Renderer> outlineRenderers = new List<Renderer>();
    BoxCollider clickArea;
    MaterialPropertyBlock block;
    bool hovered;

    int Index => (int)character;

    void Start()
    {
        BuildBody();
    }

    void BuildBody()
    {
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);

        if (posedModel != null)
        {
            Instantiate(posedModel, body, false);
        }
        else
        {
            LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
            GameObject prefab = manager != null && Index < manager.characterPrefabs.Length ? manager.characterPrefabs[Index] : null;
            if (prefab != null) CharacterVisuals.Copy(prefab.transform, body, gameObject.layer, ShadowCastingMode.On);
        }

        // hold a specific pose/animation if asked
        if (!string.IsNullOrEmpty(animationState))
            foreach (Animator anim in body.GetComponentsInChildren<Animator>())
                anim.Play(animationState);

        BuildOutline();
        BuildClickArea();
        SetOutline(false, false, false);
    }

    // a second copy of every renderer drawn with the outline shader (all submeshes)
    void BuildOutline()
    {
        if (outlineMaterial == null) outlineMaterial = Resources.Load<Material>(OutlineMaterialPath);
        if (outlineMaterial == null)
        {
            Debug.LogWarning("LobbyCharacterStand: Resources/CharacterOutline material missing, no outlines");
            return;
        }

        block = new MaterialPropertyBlock();
        foreach (Renderer source in body.GetComponentsInChildren<Renderer>())
        {
            GameObject outline = new GameObject(source.name + " (outline)");
            outline.layer = source.gameObject.layer;
            outline.transform.SetParent(source.transform, false);

            Renderer r = null;
            if (source is SkinnedMeshRenderer skinned)
            {
                SkinnedMeshRenderer s = outline.AddComponent<SkinnedMeshRenderer>();
                s.sharedMesh = skinned.sharedMesh;
                s.bones = skinned.bones;
                s.rootBone = skinned.rootBone;
                s.localBounds = skinned.localBounds;
                s.updateWhenOffscreen = true;
                r = s;
                ApplyMaterials(r, skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 1);
            }
            else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
            {
                outline.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                r = outline.AddComponent<MeshRenderer>();
                ApplyMaterials(r, filter.sharedMesh != null ? filter.sharedMesh.subMeshCount : 1);
            }

            if (r == null)
            {
                Destroy(outline);
                continue;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            outlineRenderers.Add(r);
        }
    }

    static void ApplyMaterials(Renderer r, int count)
    {
        Material[] mats = new Material[Mathf.Max(1, count)];
        for (int i = 0; i < mats.Length; i++) mats[i] = outlineMaterial;
        r.sharedMaterials = mats;
    }

    // click target that covers the whole character
    void BuildClickArea()
    {
        Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f));
        bool first = true;
        foreach (Renderer r in renderers)
        {
            if (r.name.EndsWith("(outline)")) continue;
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
        }

        clickArea = gameObject.AddComponent<BoxCollider>();
        clickArea.isTrigger = true;
        clickArea.center = transform.InverseTransformPoint(bounds.center);
        Vector3 size = transform.InverseTransformVector(bounds.size);
        clickArea.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }

    void Update()
    {
        LobbyPlayer me = LocalLobbyPlayer();
        if (me == null)
        {
            // main menu (not in a lobby): no outlines, no clicking
            SetOutline(false, false, false);
            return;
        }

        LobbyPlayer owner = LobbyPlayer.FindOwnerOf(Index);
        hovered = IsMouseOver();

        LobbyPlayer host = LobbyPlayer.All.Find(p => p != null && p.isHostPlayer);
        bool canPick = owner == null && host != null && !host.randomAssign;

        if (hovered && canPick && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            me.CmdSelectCharacter(Index);

        SetOutline(owner != null, owner == me, hovered && canPick);
    }

    void SetOutline(bool taken, bool mine, bool hover)
    {
        bool show = taken || hover;
        if (block == null) return;

        block.SetColor(ColorId, taken ? selectedOutline : hoverOutline);
        block.SetFloat(WidthId, mine ? yourOutlinePixels : outlinePixels);
        foreach (Renderer r in outlineRenderers)
        {
            if (r == null) continue;
            r.enabled = show;
            r.SetPropertyBlock(block);
        }
    }

    bool IsMouseOver()
    {
        if (clickArea == null || Mouse.current == null) return false;
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam == null) return false;
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        return clickArea.Raycast(ray, out _, 500f);
    }

    static LobbyPlayer LocalLobbyPlayer()
    {
        NetworkIdentity local = NetworkClient.localPlayer;
        return local != null ? local.GetComponent<LobbyPlayer>() : null;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.4f));
        Gizmos.DrawLine(new Vector3(0f, 1.6f, 0f), new Vector3(0f, 1.6f, 0.6f)); // facing direction
        Gizmos.matrix = Matrix4x4.identity;
        UnityEditor.Handles.Label(transform.position + Vector3.up * 2.1f, character.ToString());
    }
#endif
}
