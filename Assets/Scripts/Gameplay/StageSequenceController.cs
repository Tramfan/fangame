using System;
using UnityEngine;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class StageSequenceController : MonoBehaviour
{
    [SerializeField] private EnemyWaveSpawner openingWave;
    [SerializeField] private GameObject bossRoot;
    [SerializeField] private BulletPool bulletPool;

    [Header("Boss Entrance")]
    [SerializeField, Min(0)]
    [Tooltip("Pause after the last enemy bullet has disappeared.")]
    private int delayBeforeBossTicks = 60;

    [SerializeField, Min(1)]
    [Tooltip("Maximum time to wait for bullets that do not leave the screen.")]
    private int maxBulletWaitTicks = 600;

    [Header("Dialogue")]
    [SerializeField] private StageDialoguePlayer dialoguePlayer;
    [SerializeField] private StageDialogue beforeStage;
    [SerializeField] private StageDialogue beforeBoss;
    [SerializeField] private StageDialogue afterBoss;

    private int ticksUntilBoss;
    private int ticksWaitingForBullets;
    private bool waitingForBoss;

    private bool IsBossPractice =>
        PracticeRunContext.StartPoint == PracticeStart.Boss &&
        !ReplayRuntimeContext.IsPlaybackActive;

    private void Awake()
    {
        if (openingWave == null || bossRoot == null || bulletPool == null)
        {
            Debug.LogError(
                "Assign Opening Wave, Boss Root and Bullet Pool.",
                this
            );

            enabled = false;
            return;
        }

        openingWave.gameObject.SetActive(false);
        bossRoot.SetActive(false);
    }

    private void OnEnable()
    {
        if (openingWave != null)
        {
            openingWave.Completed += HandleOpeningWaveCompleted;
        }
    }

    private void OnDisable()
    {
        if (openingWave != null)
        {
            openingWave.Completed -= HandleOpeningWaveCompleted;
        }
    }

    private void Start()
    {
        if (IsBossPractice)
        {
            Debug.Log("Boss practice started.", this);
            StartBoss();
            return;
        }

        if (!TryPlayDialogue(beforeStage, StartOpeningWave))
        {
            StartOpeningWave();
        }
    }

    private void FixedUpdate()
    {
        if (!waitingForBoss)
        {
            return;
        }

        if (bulletPool.ActiveCount > 0)
        {
            ticksWaitingForBullets++;

            if (ticksWaitingForBullets < Mathf.Max(1, maxBulletWaitTicks))
            {
                return;
            }

            Debug.LogWarning(
                "Stage sequence timed out waiting for the last enemy bullets.",
                this
            );

            bulletPool.ClearActiveBullets();
        }

        if (ticksUntilBoss > 0)
        {
            ticksUntilBoss--;

            if (ticksUntilBoss > 0)
            {
                return;
            }
        }

        waitingForBoss = false;

        if (!TryPlayDialogue(beforeBoss, StartBoss))
        {
            StartBoss();
        }
    }

    public bool TryPlayAfterBoss(Action completed)
    {
        return !IsBossPractice && TryPlayDialogue(afterBoss, completed);
    }

    private bool TryPlayDialogue(StageDialogue dialogue, Action completed)
    {
        if (dialogue == null)
        {
            return false;
        }

        if (dialoguePlayer == null)
        {
            Debug.LogError("Assign Dialogue Player on Stage Sequence.", this);
            return false;
        }

        return dialoguePlayer.TryPlay(dialogue, completed);
    }

    private void StartOpeningWave()
    {
        openingWave.gameObject.SetActive(true);
        Debug.Log("Opening enemy wave started.", this);
    }

    private void HandleOpeningWaveCompleted(EnemyWaveSpawner completedWave)
    {
        completedWave.gameObject.SetActive(false);
        ticksWaitingForBullets = 0;
        ticksUntilBoss = Mathf.Max(0, delayBeforeBossTicks);
        waitingForBoss = true;

        Debug.Log("Enemy wave completed; waiting for its bullets to leave.", this);
    }

    private void StartBoss()
    {
        bossRoot.SetActive(true);
        Debug.Log("Boss encounter started.", this);
    }
}