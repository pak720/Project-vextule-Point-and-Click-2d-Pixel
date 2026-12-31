namespace Game.Core;

using Godot;
using System;

public partial class DayManager : Node
{
    public const int CreditsPerProcessedNpc = 5;
    public const int FreeWarningCount = 2;
    public const int PenaltyPerExtraMistake = 5;
    public const int StagesPerChapter = 5;
    public const int TotalChapters = 3;
    private const string SaveFilePath = "user://vexatule_progress.cfg";

    public static event Action StatsUpdated;

    private static bool _progressLoaded = false;
    public static bool HasSavedProgress { get; private set; } = false;
    public static int SavedDay { get; private set; } = 1;
    public static int SavedTotalCredits { get; private set; } = 0;
    public static int HighestUnlockedDay { get; private set; } = 1;

    public static int CurrentDay { get; private set; } = 1;
    public static int CurrentChapter => ((Math.Max(1, CurrentDay) - 1) / StagesPerChapter) + 1;
    public static int StageInChapter => ((Math.Max(1, CurrentDay) - 1) % StagesPerChapter) + 1;
    public static bool IsChapterFinale => StageInChapter == StagesPerChapter;

    public static string GetChapterTitle(int chapterNumber) => chapterNumber switch
    {
        1 => "FRAGILE ORDER",
        2 => "UNDERGROUND NETWORK",
        3 => "MARTIAL LAW",
        _ => $"CHAPTER {chapterNumber}"
    };

    public static string CurrentChapterTitle => GetChapterTitle(CurrentChapter);
    public static int TotalCredits { get; private set; } = 0;
    public static int CreditsBeforeToday { get; private set; } = 0;

    // Luật kinh tế & phạt có thể tùy biến theo từng ngày (mặc định bằng hằng số chuẩn)
    public static int ActiveCreditsPerNpc { get; private set; } = CreditsPerProcessedNpc;
    public static int ActiveFreeWarningCount { get; private set; } = FreeWarningCount;
    public static int ActivePenaltyPerMistake { get; private set; } = PenaltyPerExtraMistake;

    public static int ProcessedCount { get; private set; } = 0;
    public static int CorrectCount { get; private set; } = 0;
    public static int MistakeCount { get; private set; } = 0;
    public static bool EndedByTimeout { get; private set; } = false;

    // Trạng thái Game Over (ví dụ: cho lọt tội phạm truy nã ở Day 5)
    public static bool IsGameOver { get; private set; } = false;
    public static string GameOverTitle { get; private set; } = "";
    public static string GameOverReason { get; private set; } = "";
    public static string GameOverOffender { get; private set; } = "";

    public static int WarningCount => Math.Min(MistakeCount, ActiveFreeWarningCount);
    public static int PenalizedMistakeCount => Math.Max(0, MistakeCount - ActiveFreeWarningCount);
    public static int SalaryEarned => ProcessedCount * ActiveCreditsPerNpc;
    public static int PenaltyDeducted => PenalizedMistakeCount * ActivePenaltyPerMistake;
    public static int NetDayCredits => SalaryEarned - PenaltyDeducted;
    public static int ProjectedTotalCredits => _dayFinalized ? TotalCredits : CreditsBeforeToday + NetDayCredits;

    private static bool _dayFinalized = false;

    public static void EnsureProgressLoaded()
    {
        if (_progressLoaded)
            return;

        _progressLoaded = true;
        var cfg = new ConfigFile();
        Error err = cfg.Load(SaveFilePath);
        if (err != Error.Ok)
        {
            HasSavedProgress = false;
            SavedDay = 1;
            SavedTotalCredits = 0;
            HighestUnlockedDay = 1;
            return;
        }

        HasSavedProgress = (bool)cfg.GetValue("progress", "has_save", false);
        SavedDay = Math.Max(1, (int)cfg.GetValue("progress", "current_day", 1));
        SavedTotalCredits = (int)cfg.GetValue("progress", "total_credits", 0);
        HighestUnlockedDay = Math.Max(SavedDay, (int)cfg.GetValue("progress", "highest_unlocked_day", SavedDay));
    }

    public static void SaveProgress()
    {
        EnsureProgressLoaded();
        HasSavedProgress = true;
        SavedDay = Math.Max(1, CurrentDay);
        SavedTotalCredits = TotalCredits;
        HighestUnlockedDay = Math.Max(HighestUnlockedDay, SavedDay);

        var cfg = new ConfigFile();
        cfg.SetValue("progress", "has_save", HasSavedProgress);
        cfg.SetValue("progress", "current_day", SavedDay);
        cfg.SetValue("progress", "total_credits", SavedTotalCredits);
        cfg.SetValue("progress", "highest_unlocked_day", HighestUnlockedDay);
        cfg.Save(SaveFilePath);
    }

    public static void ClearSavedProgress()
    {
        _progressLoaded = true;
        HasSavedProgress = false;
        SavedDay = 1;
        SavedTotalCredits = 0;
        HighestUnlockedDay = 1;

        var cfg = new ConfigFile();
        cfg.SetValue("progress", "has_save", false);
        cfg.SetValue("progress", "current_day", 1);
        cfg.SetValue("progress", "total_credits", 0);
        cfg.SetValue("progress", "highest_unlocked_day", 1);
        cfg.Save(SaveFilePath);
        GD.Print("[DayManager]: Cleared saved progress.");
    }

    public static bool LoadSavedProgressForContinue()
    {
        EnsureProgressLoaded();
        if (!HasSavedProgress)
            return false;

        CurrentDay = Math.Max(1, SavedDay);
        TotalCredits = SavedTotalCredits;
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        GD.Print($"[DayManager]: Continuing from saved Day {CurrentDay} | Balance = {TotalCredits} CR");
        return true;
    }

    public static void ResetGame()
    {
        EnsureProgressLoaded();
        CurrentDay = 1;
        TotalCredits = 0;
        CreditsBeforeToday = 0;
        ActiveCreditsPerNpc = CreditsPerProcessedNpc;
        ActiveFreeWarningCount = FreeWarningCount;
        ActivePenaltyPerMistake = PenaltyPerExtraMistake;
        ResetDailyCounters();
        GD.Print("[DayManager]: Game reset to Day 1 | TotalCredits = 0");
    }

    public static void SetCurrentDay(int dayNumber)
    {
        CurrentDay = Math.Max(1, dayNumber);
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        GD.Print($"[DayManager]: Jumped directly to Day {CurrentDay} | Balance = {TotalCredits} CR");
    }

    public static void StartCurrentDay(
        int creditsPerNpc = CreditsPerProcessedNpc,
        int freeWarningCount = FreeWarningCount,
        int penaltyPerMistake = PenaltyPerExtraMistake)
    {
        ActiveCreditsPerNpc = Math.Max(1, creditsPerNpc);
        ActiveFreeWarningCount = Math.Max(0, freeWarningCount);
        ActivePenaltyPerMistake = Math.Max(0, penaltyPerMistake);
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        SaveProgress();
        GD.Print(
            $"[DayManager]: Started Day {CurrentDay} | Balance = {CreditsBeforeToday} CR | " +
            $"Pay = +{ActiveCreditsPerNpc} CR | Free Warnings = {ActiveFreeWarningCount} | Penalty = -{ActivePenaltyPerMistake} CR"
        );
    }

    /// <summary>
    /// Records one processed entrant.
    /// Rule: +ActiveCreditsPerNpc per processed NPC; first ActiveFreeWarningCount mistakes are free warnings,
    /// extra mistakes deduct ActivePenaltyPerMistake.
    /// </summary>
    public static int RecordNpcProcessed(bool wasCorrect)
    {
        ProcessedCount++;
        int penalty = 0;

        if (wasCorrect)
        {
            CorrectCount++;
        }
        else
        {
            MistakeCount++;
            if (MistakeCount > ActiveFreeWarningCount)
            {
                penalty = ActivePenaltyPerMistake;
            }
        }

        GD.Print(
            $"[DayManager]: Processed #{ProcessedCount} ({(wasCorrect ? "CORRECT" : "MISTAKE #" + MistakeCount)}) | " +
            $"Salary: +{SalaryEarned} CR | Penalty: -{PenaltyDeducted} CR | Day Net: {NetDayCredits} CR"
        );

        StatsUpdated?.Invoke();
        return penalty;
    }

    public static void MarkTimeoutEnd()
    {
        EndedByTimeout = true;
    }

    public static void TriggerGameOver(string title, string reason, string offenderName = "")
    {
        IsGameOver = true;
        GameOverTitle = string.IsNullOrWhiteSpace(title) ? "GAME OVER" : title;
        GameOverReason = reason ?? "";
        GameOverOffender = offenderName ?? "";
        GD.PrintErr($"[DayManager]: GAME OVER triggered on Day {CurrentDay} | {GameOverTitle} | {GameOverReason}");
    }

    /// <summary>
    /// Khôi phục số dư tín dụng về đầu ngày hiện tại để người chơi thử lại đúng màn vừa thua.
    /// </summary>
    public static void PrepareRetryCurrentDay()
    {
        TotalCredits = CreditsBeforeToday;
        ResetDailyCounters();
        GD.Print($"[DayManager]: Retrying Day {CurrentDay} | Restored Balance = {TotalCredits} CR");
    }

    public static void FinalizeDay()
    {
        if (_dayFinalized)
            return;

        _dayFinalized = true;
        TotalCredits = CreditsBeforeToday + NetDayCredits;
        SaveProgress();
        GD.Print(
            $"[DayManager]: Finalized Day {CurrentDay} | Processed: {ProcessedCount} | Mistakes: {MistakeCount} | " +
            $"Net: {NetDayCredits} CR | New Balance: {TotalCredits} CR | Timeout: {EndedByTimeout}"
        );
    }

    public static void AdvanceToNextDay()
    {
        FinalizeDay();
        CurrentDay++;
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        SaveProgress();
        GD.Print($"[DayManager]: Advancing to Day {CurrentDay} | Balance: {TotalCredits} CR");
    }

    /// <summary>
    /// [DEV] Nhảy thẳng đến một ngày bất kỳ để test nhanh (Day 1..5+).
    /// </summary>
    public static void JumpToDay(int targetDay)
    {
        CurrentDay = Math.Max(1, targetDay);
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        GD.Print($"[DayManager]: [DEV] Jumped directly to Day {CurrentDay} | Balance: {TotalCredits} CR");
    }

    private static void ResetDailyCounters()
    {
        ProcessedCount = 0;
        CorrectCount = 0;
        MistakeCount = 0;
        EndedByTimeout = false;
        IsGameOver = false;
        GameOverTitle = "";
        GameOverReason = "";
        GameOverOffender = "";
        _dayFinalized = false;
        StatsUpdated?.Invoke();
    }
}
