namespace Game.Core;

using Godot;
using System;

/// <summary>
/// Centralized persistent game settings manager (saved to user://settings.cfg).
/// Applies Display (Window Mode, Resolution, V-Sync, FPS Cap, Visual FX),
/// Audio (Master/Mute, Music, SFX), and Language/System preferences immediately.
/// </summary>
public static class SettingsManager
{
    public const string ConfigPath = "user://settings.cfg";
    public const string SaveFilePath = "user://savegame.cfg";

    public static event Action SettingsChanged;

    public static readonly (string Label, Vector2I Size)[] Resolutions =
    {
        ("1280 x 720 (HD)", new Vector2I(1280, 720)),
        ("1408 x 950 (Native)", new Vector2I(1408, 950)),
        ("1600 x 900 (HD+)", new Vector2I(1600, 900)),
        ("1920 x 1080 (Full HD)", new Vector2I(1920, 1080))
    };

    public static readonly (string Label, int MaxFps)[] FpsCaps =
    {
        ("60 FPS", 60),
        ("120 FPS", 120),
        ("Unlimited", 0)
    };

    // Display
    public static int WindowMode { get; set; } = 0;       // 0 = Windowed, 1 = Borderless, 2 = Fullscreen
    public static int ResolutionIndex { get; set; } = 1;  // Default 1408x950 (Native)
    public static bool VSyncEnabled { get; set; } = true;
    public static int FpsCapIndex { get; set; } = 0;      // Default 60 FPS
    public static bool VisualFxEnabled { get; set; } = true;

    // Audio (0..100)
    public static float MasterVolume { get; set; } = 85.0f;
    public static bool MasterMuted { get; set; } = false;
    public static float MusicVolume { get; set; } = 75.0f;
    public static float SfxVolume { get; set; } = 90.0f;

    // Language ("en" | "vi")
    public static string Language { get; set; } = "vi";

    public static bool IsVietnamese => string.Equals(Language, "vi", StringComparison.OrdinalIgnoreCase);

    private static bool _loaded = false;

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        Load();
        ApplyAll();
    }

    public static void Load()
    {
        var cfg = new ConfigFile();
        Error err = cfg.Load(ConfigPath);
        if (err != Error.Ok)
        {
            GD.Print("[SettingsManager]: No settings.cfg found, using default configuration.");
            return;
        }

        WindowMode = Mathf.Clamp((int)cfg.GetValue("display", "window_mode", 0), 0, 2);
        ResolutionIndex = Mathf.Clamp((int)cfg.GetValue("display", "resolution_index", 1), 0, Resolutions.Length - 1);
        VSyncEnabled = (bool)cfg.GetValue("display", "vsync", true);
        FpsCapIndex = Mathf.Clamp((int)cfg.GetValue("display", "fps_cap_index", 0), 0, FpsCaps.Length - 1);
        VisualFxEnabled = (bool)cfg.GetValue("display", "visual_fx", true);

        MasterVolume = Mathf.Clamp((float)cfg.GetValue("audio", "master_volume", 85.0f), 0f, 100f);
        MasterMuted = (bool)cfg.GetValue("audio", "master_muted", false);
        MusicVolume = Mathf.Clamp((float)cfg.GetValue("audio", "music_volume", 75.0f), 0f, 100f);
        SfxVolume = Mathf.Clamp((float)cfg.GetValue("audio", "sfx_volume", 90.0f), 0f, 100f);

        string lang = (string)cfg.GetValue("system", "language", "vi");
        Language = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";

        GD.Print($"[SettingsManager]: Loaded settings (Mode={WindowMode}, Res={Resolutions[ResolutionIndex].Label}, VSync={VSyncEnabled}, FX={VisualFxEnabled}, Lang={Language}).");
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("display", "window_mode", WindowMode);
        cfg.SetValue("display", "resolution_index", ResolutionIndex);
        cfg.SetValue("display", "vsync", VSyncEnabled);
        cfg.SetValue("display", "fps_cap_index", FpsCapIndex);
        cfg.SetValue("display", "visual_fx", VisualFxEnabled);

        cfg.SetValue("audio", "master_volume", MasterVolume);
        cfg.SetValue("audio", "master_muted", MasterMuted);
        cfg.SetValue("audio", "music_volume", MusicVolume);
        cfg.SetValue("audio", "sfx_volume", SfxVolume);

        cfg.SetValue("system", "language", Language);

        Error err = cfg.Save(ConfigPath);
        if (err != Error.Ok)
            GD.PrintErr($"[SettingsManager]: Failed to save '{ConfigPath}': {err}");
    }

    public static void ApplyAll()
    {
        ApplyDisplay();
        ApplyAudio();
        SettingsChanged?.Invoke();
    }

    public static void ApplyDisplay()
    {
        // 1. Window mode
        switch (WindowMode)
        {
            case 1: // Borderless Fullscreen
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;
            case 2: // Exclusive Fullscreen
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                break;
            default: // Windowed
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                Vector2I targetSize = Resolutions[Mathf.Clamp(ResolutionIndex, 0, Resolutions.Length - 1)].Size;
                DisplayServer.WindowSetSize(targetSize);

                // Center window neatly on current screen
                int screen = DisplayServer.WindowGetCurrentScreen();
                Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
                Vector2I centered = usable.Position + (usable.Size - targetSize) / 2;
                centered.X = Math.Max(usable.Position.X, centered.X);
                centered.Y = Math.Max(usable.Position.Y, centered.Y);
                DisplayServer.WindowSetPosition(centered);
                break;
        }

        // 2. V-Sync
        DisplayServer.WindowSetVsyncMode(VSyncEnabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);

        // 3. FPS Cap
        Engine.MaxFps = FpsCaps[Mathf.Clamp(FpsCapIndex, 0, FpsCaps.Length - 1)].MaxFps;
    }

    public static void ApplyAudio()
    {
        EnsureAudioBus("Music");
        EnsureAudioBus("SFX");

        int masterIdx = AudioServer.GetBusIndex("Master");
        if (masterIdx >= 0)
        {
            AudioServer.SetBusMute(masterIdx, MasterMuted || MasterVolume <= 0.1f);
            AudioServer.SetBusVolumeDb(masterIdx, PercentToDb(MasterVolume));
        }

        int musicIdx = AudioServer.GetBusIndex("Music");
        if (musicIdx >= 0)
        {
            AudioServer.SetBusMute(musicIdx, MusicVolume <= 0.1f);
            AudioServer.SetBusVolumeDb(musicIdx, PercentToDb(MusicVolume));
        }

        int sfxIdx = AudioServer.GetBusIndex("SFX");
        if (sfxIdx >= 0)
        {
            AudioServer.SetBusMute(sfxIdx, SfxVolume <= 0.1f);
            AudioServer.SetBusVolumeDb(sfxIdx, PercentToDb(SfxVolume));
        }
    }

    public static void ResetToDefaults()
    {
        WindowMode = 0;
        ResolutionIndex = 1;
        VSyncEnabled = true;
        FpsCapIndex = 0;
        VisualFxEnabled = true;
        MasterVolume = 85.0f;
        MasterMuted = false;
        MusicVolume = 75.0f;
        SfxVolume = 90.0f;
        Language = "vi";
        ApplyAll();
        Save();
    }

    public static void ResetGameProgress()
    {
        DayManager.ClearSavedProgress();
        DayManager.ResetGame();
        if (FileAccess.FileExists(SaveFilePath))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SaveFilePath));
        }
        GD.Print("[SettingsManager]: Campaign progress and saved data cleared.");
    }

    private static void EnsureAudioBus(string busName)
    {
        if (AudioServer.GetBusIndex(busName) >= 0)
            return;

        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, busName);
        AudioServer.SetBusSend(idx, "Master");
    }

    private static float PercentToDb(float percent)
    {
        float linear = Mathf.Clamp(percent / 100.0f, 0.0001f, 1.0f);
        return Mathf.LinearToDb(linear);
    }
}
