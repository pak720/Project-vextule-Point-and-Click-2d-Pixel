namespace Game.Core;

using Godot;
using System;

public partial class DayManager : Node
{
    public const int CreditsPerProcessedNpc = 5;
    public const int FreeWarningCount = 2;
    public const int PenaltyPerExtraMistake = 5;

    public static event Action StatsUpdated;

    public static int CurrentDay { get; private set; } = 1;
    public static int TotalCredits { get; private set; } = 0;
    public static int CreditsBeforeToday { get; private set; } = 0;

    public static int ProcessedCount { get; private set; } = 0;
    public static int CorrectCount { get; private set; } = 0;
    public static int MistakeCount { get; private set; } = 0;

    public static int WarningCount => Math.Min(MistakeCount, FreeWarningCount);
    public static int PenalizedMistakeCount => Math.Max(0, MistakeCount - FreeWarningCount);
    public static int SalaryEarned => ProcessedCount * CreditsPerProcessedNpc;
    public static int PenaltyDeducted => PenalizedMistakeCount * PenaltyPerExtraMistake;
    public static int NetDayCredits => SalaryEarned - PenaltyDeducted;
    public static int ProjectedTotalCredits => _dayFinalized ? TotalCredits : CreditsBeforeToday + NetDayCredits;

    private static bool _dayFinalized = false;

    public static void ResetGame()
    {
        CurrentDay = 1;
        TotalCredits = 0;
        CreditsBeforeToday = 0;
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

    public static void StartCurrentDay()
    {
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        GD.Print($"[DayManager]: Started Day {CurrentDay} | Starting Balance = {CreditsBeforeToday} CR");
    }

    /// <summary>
    /// Records one processed entrant.
    /// Rule: +5 Credits per processed NPC (even if wrong); 1st-2nd mistake free warning, 3rd+ mistake -5 Credits.
    /// Returns the credit penalty incurred by this decision (0 or 5).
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
            if (MistakeCount > FreeWarningCount)
            {
                penalty = PenaltyPerExtraMistake;
            }
        }

        GD.Print(
            $"[DayManager]: Processed #{ProcessedCount} ({(wasCorrect ? "CORRECT" : "MISTAKE #" + MistakeCount)}) | " +
            $"Salary: +{SalaryEarned} CR | Penalty: -{PenaltyDeducted} CR | Day Net: {NetDayCredits} CR"
        );

        StatsUpdated?.Invoke();
        return penalty;
    }

    public static void FinalizeDay()
    {
        if (_dayFinalized)
            return;

        _dayFinalized = true;
        TotalCredits = CreditsBeforeToday + NetDayCredits;
        GD.Print(
            $"[DayManager]: Finalized Day {CurrentDay} | Processed: {ProcessedCount} | Mistakes: {MistakeCount} | " +
            $"Net: {NetDayCredits} CR | New Balance: {TotalCredits} CR"
        );
    }

    public static void AdvanceToNextDay()
    {
        FinalizeDay();
        CurrentDay++;
        CreditsBeforeToday = TotalCredits;
        ResetDailyCounters();
        GD.Print($"[DayManager]: Advancing to Day {CurrentDay} | Balance: {TotalCredits} CR");
    }

    private static void ResetDailyCounters()
    {
        ProcessedCount = 0;
        CorrectCount = 0;
        MistakeCount = 0;
        _dayFinalized = false;
        StatsUpdated?.Invoke();
    }
}
