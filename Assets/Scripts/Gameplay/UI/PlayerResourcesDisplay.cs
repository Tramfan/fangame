using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlayerResourcesDisplay : MonoBehaviour
{
    [SerializeField] private PlayerState playerState;

    [Header("Lives")]
    [SerializeField] private RectTransform livesIcons;
    [SerializeField] private Image lifeIconPrefab;

    [Header("Bombs")]
    [SerializeField] private GameObject bombRow;
    [SerializeField] private RectTransform bombsIcons;
    [SerializeField] private Image bombIconPrefab;

    private readonly List<Image> lifeIcons = new();
    private readonly List<Image> bombIcons = new();

    private void OnEnable()
    {
        if (playerState == null ||
            livesIcons == null || lifeIconPrefab == null ||
            bombRow == null || bombsIcons == null || bombIconPrefab == null)
        {
            Debug.LogError(
                "Player Resources Display: assign Player State, icon containers, icon prefabs and Bomb Row.",
                this
            );

            enabled = false;
            return;
        }

        playerState.ResourcesChanged += Refresh;
        Refresh();
    }

    private void Start()
    {
        // На момент Start усі Awake у сцені вже відпрацювали.
        Refresh();
    }

    private void OnDisable()
    {
        if (playerState != null)
        {
            playerState.ResourcesChanged -= Refresh;
        }
    }

    private void Refresh()
    {
        int spareLives = Mathf.Max(0, playerState.Lives - 1);
UpdateIcons(lifeIcons, livesIcons, lifeIconPrefab, spareLives);

        bool showBombs = !playerState.UsesReflectShield;
        bombRow.SetActive(showBombs);

        if (showBombs)
        {
            UpdateIcons(bombIcons, bombsIcons, bombIconPrefab, playerState.Bombs);
        }
    }

    private static void UpdateIcons(
        List<Image> icons,
        RectTransform container,
        Image prefab,
        int count)
    {
        while (icons.Count < count)
        {
            icons.Add(Instantiate(prefab, container, false));
        }

        for (int i = 0; i < icons.Count; i++)
        {
            icons[i].gameObject.SetActive(i < count);
        }
    }
}