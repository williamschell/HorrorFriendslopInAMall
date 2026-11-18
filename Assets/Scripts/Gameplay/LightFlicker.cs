using System.Collections;
using UnityEngine;

// makes a light cut out every so often, like an old busted fixture.
// put it on any object with a Light (e.g. "FlickerLight"). runs on its own, nothing to wire up.
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("random wait between flickers, in seconds (min, max)")]
    public Vector2 timeBetweenFlickers = new Vector2(4f, 12f);
    [Tooltip("how long the light stays off, in seconds (min, max)")]
    public Vector2 offDuration = new Vector2(0.35f, 0.6f);
    [Tooltip("chance of a couple of quick stutters before it cuts out")]
    [Range(0f, 1f)] public float stutterChance = 0.6f;

    [Tooltip("optional: other things to switch off with the light, like a glowing bulb mesh")]
    public GameObject[] alsoToggle;

    Light lightSource;

    void Awake()
    {
        lightSource = GetComponent<Light>();
    }

    void OnEnable()
    {
        StartCoroutine(FlickerLoop());
    }

    void OnDisable()
    {
        StopAllCoroutines();
        SetOn(true);
    }

    IEnumerator FlickerLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(timeBetweenFlickers.x, timeBetweenFlickers.y));

            // a few fast blinks first sells the "bad wiring" look
            if (Random.value < stutterChance)
            {
                int blinks = Random.Range(1, 4);
                for (int i = 0; i < blinks; i++)
                {
                    SetOn(false);
                    yield return new WaitForSeconds(Random.Range(0.03f, 0.08f));
                    SetOn(true);
                    yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
                }
            }

            SetOn(false);
            yield return new WaitForSeconds(Random.Range(offDuration.x, offDuration.y));
            SetOn(true);
        }
    }

    void SetOn(bool on)
    {
        if (lightSource != null) lightSource.enabled = on;
        if (alsoToggle == null) return;
        foreach (GameObject go in alsoToggle) if (go != null) go.SetActive(on);
    }
}
