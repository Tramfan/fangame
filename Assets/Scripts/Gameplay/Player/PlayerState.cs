using System;
using UnityEngine;

[DefaultExecutionOrder(-850)]
public sealed class PlayerState : MonoBehaviour
{
    [Header("Debug")]
    [SerializeField]
    [Tooltip("Ignore damage while demonstrating or testing patterns.")]
    private bool debugInvulnerable;

    [SerializeField]
    private BattleFlowController battleState;

    [SerializeField, Min(0)]
    private int scorePerGraze = 100;

    [Header("Lives and Bombs")]
    [SerializeField, Min(1)]
    private int startingLives = 3;

    [SerializeField, Min(0)]
    private int startingBombs = 2;

    [SerializeField, Min(1)]
    private int hitProtectionTicks = 120;

    [SerializeField, Min(1)]
    private int bombProtectionTicks = 90;

    [SerializeField]
    private BulletPool bombBulletPool;

       [SerializeField] private PlayerRespawn respawn;

    private PlayerInputSource inputSource;
    private int protectionTicks;

    public event Action<int> GrazeChanged;
    public event Action ResourcesChanged;

    public int GrazeCount { get; private set; }
    public int Lives { get; private set; }
    public int Bombs { get; private set; }
 public bool UsesReflectShield { get; private set; }

    internal void ConfigureDefense(bool usesReflectShield)
    {
        if (UsesReflectShield == usesReflectShield)
        {
            return;
        }

        UsesReflectShield = usesReflectShield;
        Bombs = usesReflectShield ? 0 : Mathf.Max(0, startingBombs);
        ResourcesChanged?.Invoke();
    }
    public bool IsDefeated =>
        battleState != null &&
        battleState.Result == BattleResult.Defeated;

    private void Awake()
    {
        Lives = Mathf.Max(1, startingLives);
        Bombs = Mathf.Max(0, startingBombs);
        inputSource = GetComponentInParent<PlayerInputSource>();

        if (battleState == null)
        {
            Debug.LogError("Player has no battle flow assigned.", this);
        }
    }

    private void FixedUpdate()
    {
        if (battleState == null || !battleState.IsRunning)
        {
            return;
        }
  if (respawn != null && respawn.IsInProgress)
        {
            respawn.AdvanceTick();
            return;
        }
        if (protectionTicks > 0)
        {
            protectionTicks--;
        }

        if (inputSource != null && inputSource.IsHeld(PlayerInputButtons.Bomb))
        {
            UseBomb();
        }
    }

    public void RegisterGraze()
    {
        GrazeCount++;
        GrazeChanged?.Invoke(GrazeCount);
        GameRunContext.AddScore(scorePerGraze);
    }

     public void TakeHit()
    {
        if (debugInvulnerable || protectionTicks > 0 ||
            battleState == null || !battleState.IsRunning || Lives == 0 ||
            (respawn != null && respawn.IsInProgress))
        {
            return;
        }

        Lives--;

        if (Lives > 0)
        {
            protectionTicks = Mathf.Max(1, hitProtectionTicks);
        }

        if (respawn != null)
        {
            respawn.Begin(Lives > 0);
        }

        ResourcesChanged?.Invoke();

        if (Lives == 0)
        {
            battleState.Defeat();
        }
    }

    private void UseBomb()
    {
        if (UsesReflectShield || Bombs == 0)
        {
            return;
        }

        if (bombBulletPool == null || !bombBulletPool.isActiveAndEnabled)
        {
            Debug.LogError("Player State needs an active Bomb Bullet Pool.", this);
            return;
        }

        Bombs--;
        protectionTicks = Mathf.Max(protectionTicks, Mathf.Max(1, bombProtectionTicks));
        bombBulletPool.ClearEnemyBullets();
        ResourcesChanged?.Invoke();
    }

    public void RestartBattle()
    {
        if (battleState != null)
        {
            battleState.RestartBattle();
        }
    }

    private void OnValidate()
    {
        scorePerGraze = Mathf.Max(0, scorePerGraze);
    }
}