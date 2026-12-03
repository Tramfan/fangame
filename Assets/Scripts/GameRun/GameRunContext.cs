using System;

public static class GameRunContext
{
    public static int Seed
    {
        get;
        private set;
    }

public static GameDifficulty Difficulty
{
    get;
    private set;
} = GameDifficulty.Normal;

    public static string CharacterId
    {
        get;
        private set;
    } = string.Empty;

    public static string CampaignId
    {
        get;
        private set;
    } = string.Empty;

    public static string ShotTypeId
    {
        get;
        private set;
    } = string.Empty;

    public static CharacterDefinition SelectedCharacter
    {
        get;
        private set;
    }

    public static ShotTypeDefinition SelectedShotType
    {
        get;
        private set;
    }public static long CurrentScore
{
    get;
    private set;
}

public static event Action<long> ScoreChanged;
 public static int PointItemCount { get; private set; }

    public static event Action<int> PointItemCountChanged;

    public static void CollectPointItem()
    {
        PointItemCount++;
        PointItemCountChanged?.Invoke(PointItemCount);
    }
    public static bool HasDifficulty
    {
        get;
        private set;
    }

    public static bool HasCharacter
    {
        get;
        private set;
    }

    public static bool HasShotType
    {
        get;
        private set;
    }

    public static bool IsReady =>
        HasDifficulty &&
        HasCharacter &&
        HasShotType;

 public static void BeginNewRun()
    {
        Seed = CreateTimeSeed();
        ResetScore();
        Difficulty = GameDifficulty.Normal;

        ClearLoadout();
        HasDifficulty = false;
    }

    public static void ResetScore()
    {
        if (PointItemCount != 0)
        {
            PointItemCount = 0;
            PointItemCountChanged?.Invoke(PointItemCount);
        }

        SetScore(0);
    }
    public static void SelectDifficulty(
        GameDifficulty difficulty
    )
    {
        Difficulty = difficulty;
        HasDifficulty = true;

        ClearLoadout();
    }

    public static void SelectLoadout(
        CharacterDefinition character,
        ShotTypeDefinition shotType
    )
    {
        SelectedCharacter = character;
        SelectedShotType = shotType;

        CharacterId = character.Id;
        CampaignId = character.CampaignId;
        ShotTypeId = shotType.Id;

        HasCharacter = true;
        HasShotType = true;
    }
public static void AddScore(long amount)
{
    if (amount <= 0)
    {
        return;
    }

    long newScore =
        amount > long.MaxValue - CurrentScore
            ? long.MaxValue
            : CurrentScore + amount;

    SetScore(newScore);
}

private static void SetScore(long newScore)
{
    newScore = Math.Max(
        0,
        newScore
    );

    if (newScore == CurrentScore)
    {
        return;
    }

    CurrentScore = newScore;

    ScoreChanged?.Invoke(
        CurrentScore
    );
}
    private static void ClearLoadout()
    {
        CharacterId = string.Empty;
        CampaignId = string.Empty;
        ShotTypeId = string.Empty;

        SelectedCharacter = null;
        SelectedShotType = null;

        HasCharacter = false;
        HasShotType = false;
    }

    private static int CreateTimeSeed()
    {
        long ticks = DateTime.UtcNow.Ticks;

        return unchecked(
            (int)ticks ^
            (int)(ticks >> 32) ^
            Environment.TickCount
        );
    }
}