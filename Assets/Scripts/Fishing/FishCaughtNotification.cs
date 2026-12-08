using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Eases a banner down from the top of the screen for every caught fish: "[Fish Name] Caught!"
/// with the name in its rarity colour, plus the fish's spinning model.
/// </summary>
public class FishCaughtNotification : MonoBehaviour
{
    [SerializeField] RectTransform panel;   // anchored top-centre, pivot (0.5, 1)
    [SerializeField] TMP_Text title;
    [SerializeField] FishModelStage modelStage;

    [Header("Timing")]
    [SerializeField] float slideDuration = 0.45f;
    [SerializeField] float holdDuration = 2.5f;
    [SerializeField] AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Layout")]
    [SerializeField] float shownMargin = 30f;   // gap below the top edge while shown
    [SerializeField] float hiddenExtra = 20f;   // extra distance above the screen while hidden

    readonly Queue<CaughtFish> pending = new Queue<CaughtFish>();
    Coroutine routine;

    void Awake()
    {
        panel.gameObject.SetActive(false);
    }

    void OnEnable() => FishEvents.FishCaught += OnFishCaught;

    void OnDisable()
    {
        FishEvents.FishCaught -= OnFishCaught;
        routine = null;
        pending.Clear();
        if (panel != null) panel.gameObject.SetActive(false);
    }

    void OnFishCaught(CaughtFish fish)
    {
        pending.Enqueue(fish);
        if (routine == null) routine = StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        panel.gameObject.SetActive(true);
        float hiddenY = panel.rect.height + hiddenExtra;
        float shownY = -shownMargin;

        while (pending.Count > 0)
        {
            CaughtFish fish = pending.Dequeue();
            FishDefinition def = fish.Definition;

            title.text = $"<color=#{def.rarity.ToHex()}>{def.DisplayName}</color> Caught!";
            modelStage.Show(def);

            yield return Slide(hiddenY, shownY);
            yield return new WaitForSecondsRealtime(holdDuration);
            yield return Slide(shownY, hiddenY);
        }

        modelStage.Clear();
        panel.gameObject.SetActive(false);
        routine = null;
    }

    IEnumerator Slide(float from, float to)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, slideDuration);
            float y = Mathf.LerpUnclamped(from, to, ease.Evaluate(Mathf.Clamp01(t)));
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, y);
            yield return null;
        }
    }
}