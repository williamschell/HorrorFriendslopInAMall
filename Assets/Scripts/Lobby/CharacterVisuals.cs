using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// copies only what you can SEE from a character prefab: meshes, skinned meshes (re-bound to a copied skeleton)
// and the animator. no scripts, no NetworkIdentity, no cameras or UI, so nothing runs and Mirror never notices it.
// used by the role intro screen and the lobby character stands.
public static class CharacterVisuals
{
    public static void Copy(Transform source, Transform parent, int layer, ShadowCastingMode shadowMode)
    {
        Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
        List<(SkinnedMeshRenderer from, SkinnedMeshRenderer to)> skinned = new List<(SkinnedMeshRenderer, SkinnedMeshRenderer)>();

        CopyNode(source, parent, map, skinned, true, layer, shadowMode);

        foreach ((SkinnedMeshRenderer from, SkinnedMeshRenderer to) in skinned)
        {
            Transform[] bones = from.bones;
            Transform[] newBones = new Transform[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                newBones[i] = bones[i] != null && map.TryGetValue(bones[i], out Transform b) ? b : null;
            to.bones = newBones;
            if (from.rootBone != null && map.TryGetValue(from.rootBone, out Transform root)) to.rootBone = root;
        }
    }

    static void CopyNode(Transform src, Transform parent, Dictionary<Transform, Transform> map,
        List<(SkinnedMeshRenderer, SkinnedMeshRenderer)> skinned, bool isRoot, int layer, ShadowCastingMode shadowMode)
    {
        // switched-off parts (old/backup bodies, held items) aren't part of how the character looks
        if (!isRoot && !src.gameObject.activeSelf) return;
        // first-person cameras (and the held items under them), screen UI: not part of the body
        if (src.GetComponent<Camera>() != null || src.GetComponent<Canvas>() != null) return;

        GameObject copy = new GameObject(src.name);
        copy.layer = layer;
        Transform t = copy.transform;
        t.SetParent(parent, false);
        if (isRoot)
        {
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
        }
        else
        {
            t.localPosition = src.localPosition;
            t.localRotation = src.localRotation;
        }
        t.localScale = src.localScale;
        map[src] = t;

        if (src.TryGetComponent(out MeshFilter filter) && src.TryGetComponent(out MeshRenderer meshRenderer) && meshRenderer.enabled)
        {
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer r = copy.AddComponent<MeshRenderer>();
            r.sharedMaterials = meshRenderer.sharedMaterials;
            r.shadowCastingMode = shadowMode;
            r.receiveShadows = shadowMode != ShadowCastingMode.Off;
        }

        if (src.TryGetComponent(out SkinnedMeshRenderer smr) && smr.enabled)
        {
            SkinnedMeshRenderer r = copy.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = smr.sharedMesh;
            r.sharedMaterials = smr.sharedMaterials;
            r.localBounds = smr.localBounds;
            r.updateWhenOffscreen = true;
            r.shadowCastingMode = shadowMode;
            r.receiveShadows = shadowMode != ShadowCastingMode.Off;
            skinned.Add((smr, r));
        }

        foreach (Transform child in src)
            CopyNode(child, t, map, skinned, false, layer, shadowMode);

        // added after the children exist so it binds to the copied skeleton
        if (src.TryGetComponent(out Animator animator) && animator.enabled && animator.runtimeAnimatorController != null)
        {
            Animator a = copy.AddComponent<Animator>();
            a.avatar = animator.avatar;
            a.runtimeAnimatorController = animator.runtimeAnimatorController;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }
}
