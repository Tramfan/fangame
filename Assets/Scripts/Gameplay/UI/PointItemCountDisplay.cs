using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PointItemCountDisplay : MonoBehaviour
{
    private TMP_Text counterText;

    private void Awake()
    {
        counterText = GetComponent<TMP_Text>();

        if (counterText == null)
        {
            Debug.LogError(
                "Point Item Count Display needs a TMP Text component.",
                this
            );

            enabled = false;
        }
    }

    private void OnEnable()
    {
        GameRunContext.PointItemCountChanged += Refresh;
        Refresh(GameRunContext.PointItemCount);
    }

    private void OnDisable()
    {
        GameRunContext.PointItemCountChanged -= Refresh;
    }

    private void Refresh(int count)
    {
        counterText.text = count.ToString();
    }
}