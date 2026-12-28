namespace Game.Levels.Day6To8;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Game.Core;

/// <summary>One item inside an entrant's suitcase for the interactive X-Ray lens.</summary>
public class LuggageItem
{
    public string Name { get; set; } = "";
    public string Shape { get; set; } = "box";
    public float X { get; set; } = -1.0f;
    public float Y { get; set; } = -1.0f;
}

/// <summary>Entrant weight measurement and expected/declared weight from scale.json.</summary>
public class WeightData
{
    public int MeasuredKg { get; set; } = 70;
    public int DeclaredKg { get; set; } = 70;
    public int ExpectedMinKg { get; set; } = 60;
    public int ExpectedMaxKg { get; set; } = 85;
    public string SpeciesLabel { get; set; } = "Human";
    public bool IsHeavy => MeasuredKg > ExpectedMaxKg || MeasuredKg > DeclaredKg;
    public int ExcessKg => Math.Max(0, MeasuredKg - DeclaredKg);
}

/// <summary>Cultural shibboleth / spy verification question from quiz.json.</summary>
public class QuizData
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public bool IsSpy { get; set; } = false;
}

/// <summary>Scripted moral dilemma or bribe event from dilemma.json.</summary>
public class DilemmaData
{
    public string Type { get; set; } = "bribe";
    public string Prompt { get; set; } = "";
    public int BribeAmount { get; set; } = 0;
    public string AcceptReply { get; set; } = "";
    public string RefuseReply { get; set; } = "";
}

/// <summary>Legacy interview POCO kept for backward compatibility.</summary>
public class InterviewData
{
    public string Purpose { get; set; } = "";
    public int StayDays { get; set; } = 0;
    public string HomeCountry { get; set; } = "";
    public Dictionary<string, string> Answers { get; set; } = new();
}

/// <summary>
/// Helpers that read extra JSON files in each NPC folder (loaded into GameManager.LoadedDocuments).
/// </summary>
public static class NpcExtraData
{
    public static bool TryGetDoc(GameManager gm, string fileName, out JsonElement root)
    {
        root = default;
        if (gm == null || gm.LoadedDocuments == null)
            return false;
        return gm.LoadedDocuments.TryGetValue(fileName.ToLowerInvariant(), out root);
    }

    public static string GetString(JsonElement root, string prop)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;
        if (root.TryGetProperty(prop, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            return value.GetString();
        return null;
    }

    public static int GetInt(JsonElement root, string prop, int fallback = 0)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(prop, out JsonElement value) &&
            value.ValueKind == JsonValueKind.Number)
        {
            return value.GetInt32();
        }
        return fallback;
    }

    public static float GetFloat(JsonElement root, string prop, float fallback = -1.0f)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(prop, out JsonElement value) &&
            value.ValueKind == JsonValueKind.Number)
        {
            return (float)value.GetDouble();
        }
        return fallback;
    }

    public static bool GetBool(JsonElement root, string prop, bool fallback = false)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(prop, out JsonElement value))
        {
            if (value.ValueKind == JsonValueKind.True) return true;
            if (value.ValueKind == JsonValueKind.False) return false;
            if (value.ValueKind == JsonValueKind.String)
                return string.Equals(value.GetString()?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }
        return fallback;
    }

    public static string GetDocString(GameManager gm, string fileName, string prop)
    {
        return TryGetDoc(gm, fileName, out JsonElement root) ? GetString(root, prop) : null;
    }

    public static string GetScannedFingerprint(GameManager gm)
    {
        string fp = GetDocString(gm, "biometrics.json", "scanned_fingerprint_id");
        return string.IsNullOrWhiteSpace(fp) ? null : fp;
    }

    public static string GetBoothSpriteOverride(GameManager gm)
    {
        string path = GetDocString(gm, "biometrics.json", "booth_sprite");
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    public static List<LuggageItem> GetLuggage(GameManager gm)
    {
        var result = new List<LuggageItem>();
        if (!TryGetDoc(gm, "luggage.json", out JsonElement root))
            return result;

        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("items", out JsonElement items) &&
            items.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                string name = GetString(item, "name");
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                result.Add(new LuggageItem
                {
                    Name = name,
                    Shape = GetString(item, "shape") ?? "box",
                    X = GetFloat(item, "x", -1.0f),
                    Y = GetFloat(item, "y", -1.0f)
                });
            }
        }
        return result;
    }

    public static WeightData GetWeight(GameManager gm)
    {
        if (!TryGetDoc(gm, "scale.json", out JsonElement root) || root.ValueKind != JsonValueKind.Object)
            return null;

        int measured = GetInt(root, "measured_kg", 70);
        int expMin = GetInt(root, "expected_min_kg", 60);
        int expMax = GetInt(root, "expected_max_kg", 85);
        int defaultDeclared = measured > expMax ? expMax : measured;
        int declared = GetInt(root, "declared_kg", defaultDeclared);

        return new WeightData
        {
            MeasuredKg = measured,
            DeclaredKg = declared,
            ExpectedMinKg = expMin,
            ExpectedMaxKg = expMax,
            SpeciesLabel = GetString(root, "species_label") ?? gm?.CurrentPassport?.Species ?? "Unknown"
        };
    }

    public static QuizData GetQuiz(GameManager gm)
    {
        if (!TryGetDoc(gm, "quiz.json", out JsonElement root) || root.ValueKind != JsonValueKind.Object)
            return null;

        return new QuizData
        {
            Question = GetString(root, "question") ?? "Name your homeland's capital or greeting.",
            Answer = GetString(root, "answer") ?? "No comment.",
            IsSpy = GetBool(root, "is_spy", false)
        };
    }

    public static DilemmaData GetDilemma(GameManager gm)
    {
        if (!TryGetDoc(gm, "dilemma.json", out JsonElement root) || root.ValueKind != JsonValueKind.Object)
            return null;

        return new DilemmaData
        {
            Type = GetString(root, "type") ?? "bribe",
            Prompt = GetString(root, "prompt") ?? "",
            BribeAmount = GetInt(root, "bribe_amount", 0),
            AcceptReply = GetString(root, "accept_reply") ?? "Pleasure doing business.",
            RefuseReply = GetString(root, "refuse_reply") ?? "You will regret this."
        };
    }

    public static InterviewData GetInterview(GameManager gm)
    {
        if (!TryGetDoc(gm, "interview.json", out JsonElement root) || root.ValueKind != JsonValueKind.Object)
            return null;

        var data = new InterviewData
        {
            Purpose = GetString(root, "purpose") ?? "",
            HomeCountry = GetString(root, "home_country") ?? "",
            StayDays = GetInt(root, "stay_days", 0)
        };

        if (root.TryGetProperty("answers", out JsonElement answers) && answers.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in answers.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                    data.Answers[prop.Name] = prop.Value.GetString();
            }
        }
        return data;
    }

    public static bool TryParseDate(string text, out DateTime date)
    {
        return DateTime.TryParseExact(text ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
