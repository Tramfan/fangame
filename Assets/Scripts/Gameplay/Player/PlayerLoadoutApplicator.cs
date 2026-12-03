using UnityEngine;

[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
public sealed class PlayerLoadoutApplicator :
    MonoBehaviour
{
    [Header("Player Components")]
    [SerializeField]
    private SpriteRenderer playerRenderer;

    [SerializeField]
    private PlayerController playerController;

    [SerializeField]
    private PlayerShooter playerShooter;
    
[SerializeField]
private PlayerOptionController playerOptionController;
    [Header("Direct Scene Play")]
    [SerializeField]
    private CharacterDefinition fallbackCharacter;

    [SerializeField]
    private ShotTypeDefinition fallbackShotType;

    private void Awake()
    {
        FindMissingComponents();
if (playerOptionController == null)
{
    playerOptionController =
        GetComponent<PlayerOptionController>();
}
        if (!ValidateComponents())
        {
            enabled = false;
            return;
        }

        CharacterDefinition character =
            GameRunContext.SelectedCharacter != null
                ? GameRunContext.SelectedCharacter
                : fallbackCharacter;

        ShotTypeDefinition shotType =
            GameRunContext.SelectedShotType != null
                ? GameRunContext.SelectedShotType
                : fallbackShotType;

        if (character == null ||
            shotType == null)
        {
            Debug.LogError(
                "Player has neither a selected " +
                "nor a fallback loadout.",
                this
            );

            enabled = false;
            return;
        }

        if (!CharacterContainsShotType(
                character,
                shotType))
        {
            Debug.LogError(
                $"Shot type {shotType.Id} does not " +
                $"belong to character {character.Id}.",
                this
            );

            enabled = false;
            return;
        }

if (shotType.ShootingEnabled &&
    shotType.UnfocusedPattern == null &&
    shotType.BulletPrefab == null)
{
    Debug.LogError(
        $"Shot type {shotType.Id} has neither " +
        $"a shot pattern nor a legacy bullet.",
        shotType
    );

    playerShooter.SetShootingEnabled(false);
    enabled = false;
    return;
}
  PlayerState playerState = GetComponent<PlayerState>();

        if (playerState != null)
        {
            playerState.ConfigureDefense(character.UsesReflectShield);
        }
        ApplyCharacter(character);
        ApplyShotType(shotType);

        Debug.Log(
            $"Applied player loadout: " +
            $"{character.Id}, {shotType.Id}",
            this
        );
    }

    private void FindMissingComponents()
    {
        if (playerRenderer == null)
        {
            playerRenderer =
                GetComponent<SpriteRenderer>();
        }

        if (playerController == null)
        {
            playerController =
                GetComponent<PlayerController>();
        }

        if (playerShooter == null)
        {
            playerShooter =
                GetComponentInChildren<PlayerShooter>(
                    true
                );
        }
    }

    private bool ValidateComponents()
    {
        if (playerRenderer == null)
        {
            Debug.LogError(
                "Player Loadout Applicator has no " +
                "Sprite Renderer.",
                this
            );

            return false;
        }

        if (playerController == null)
        {
            Debug.LogError(
                "Player Loadout Applicator has no " +
                "Player Controller.",
                this
            );

            return false;
        }

        if (playerShooter == null)
        {
            Debug.LogError(
                "Player Loadout Applicator has no " +
                "Player Shooter.",
                this
            );

            return false;
        }
if (playerOptionController == null)
{
    Debug.LogError(
        "Player Loadout Applicator has no " +
        "Player Option Controller.",
        this
    );

    return false;
}
        return true;
    }

     private void ApplyCharacter(
        CharacterDefinition character
    )
    {
        if (character.PlayerSprite != null)
        {
            playerRenderer.sprite = character.PlayerSprite;
        }

        PlayerSpriteAnimator spriteAnimator =
            playerRenderer.GetComponent<PlayerSpriteAnimator>();

        if (spriteAnimator != null)
        {
            spriteAnimator.Configure(character, playerRenderer);
        }

        playerController.ConfigureMovement(
            character.NormalSpeed,
            character.FocusSpeed
        );
    }

private void ApplyShotType(
    ShotTypeDefinition shotType
)
{
    playerOptionController.Configure(
        shotType.OptionFormation
    );

    if (shotType.UsesShotPatterns)
    {
        playerShooter.Configure(
            shotType.UnfocusedPattern,
            shotType.FocusedPattern,
            shotType.ShootingEnabled
        );

        return;
    }

    playerShooter.Configure(
        shotType.BulletPrefab,
        shotType.FireIntervalTicks,
        shotType.ShootingEnabled
    );
}
    private static bool CharacterContainsShotType(
        CharacterDefinition character,
        ShotTypeDefinition shotType
    )
    {
        ShotTypeDefinition[] availableShotTypes =
            character.ShotTypes;

        if (availableShotTypes == null)
        {
            return false;
        }

        foreach (ShotTypeDefinition available
                 in availableShotTypes)
        {
            if (available == shotType)
            {
                return true;
            }
        }

        return false;
    }
}