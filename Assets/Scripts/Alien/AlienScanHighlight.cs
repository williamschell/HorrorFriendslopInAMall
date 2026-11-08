using UnityEngine;

// characters show up orange in the alien's ultrasound view.
// Alien_Renderer's "Character Highlight" Render Objects feature redraws everything on CharacterLayer
// with the AlienScanMarker shader, and the Ultrasound shader turns those pixels orange
public static class AlienScanHighlight
{
    // layer 7, named "Player" in Tags and Layers. it has to match the feature's layer mask on Alien_Renderer
    public const int CharacterLayer = 7;

    // only moves visual meshes. anything with a working collider keeps its layer so physics and raycasts don't change
    public static void MarkVisuals(GameObject root)
    {
        foreach (Renderer body in root.GetComponentsInChildren<Renderer>(true))
        {
            if (body.TryGetComponent(out Collider col) && col.enabled) continue;
            body.gameObject.layer = CharacterLayer;
        }
    }
}
