namespace Game.Levels.Day6To8;

using Godot;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Game.Core;
using Game.Entities;
using Game.Levels;
using Game.UI;

/// <summary>
/// Shared base class for Days 6, 7 and 8.
/// Coordinates the floating BorderToolkit, Weight Scale, Interactive Suitcase X-Ray,
/// BOLO Corkboard, Cultural Spy Quiz, Live Shortwave Radio, Moral Dilemmas, Power Flicker,
/// English citation normalization, and Bribe/Moral gameplay effects.
/// </summary>
public partial class Day6to8LevelBase : BaseDayLevel
{
    protected virtual bool UseWeightScale => false;
    protected virtual bool UseXRay => false;
    protected virtual bool UseBoloBoard => false;
    protected virtual bool UseSpyQuiz => false;
    protected virtual bool UseRadio => false;
    protected virtual bool UseDilemmas => false;
    protected virtual bool CheckTicketDate => false;

    protected virtual string[] BannedItems => Array.Empty<string>();

    protected virtual IEnumerable<BoloEntry> GetBoloEntries()
    {
        yield break;
    }

    protected virtual IEnumerable<RadioBroadcast> GetRadioBroadcasts()
    {
        yield break;
    }

    protected virtual IEnumerable<(string text, bool isNew)> GetBulletinRules()
    {
        yield break;
    }

    private GameManager _gameManager;
    private Document2D _passportDoc;
    private LuggageTicket2D _luggageTicket;
    private BorderToolkit _toolkit;
    private BulletinPanel _bulletinPanel;
    private WeightScalePanel _scalePanel;
    private XRayWorkspaceController _xrayWorkspace;
    private BoloBoardPanel _boloPanel;
    private SpyQuizPanel _quizPanel;
    private RadioPanel _radioPanel;
    private DilemmaPanel _dilemmaPanel;

    private readonly List<BoloEntry> _boloEntries = new();
    private readonly List<RadioBroadcast> _scheduledBroadcasts = new();
    private readonly List<RadioBroadcast> _activeBroadcasts = new();

    private WeightData _pendingWeight;
    private DilemmaData _pendingDilemma;
    private bool _npcActive = false;
    private bool _npcAtBooth = false;
    private float _arrivalTimer = 0.0f;

    public override void OnDayStart(GameManager gameManager)
    {
        _gameManager = gameManager;
        _passportDoc = gameManager.GetNodeOrNull<Document2D>("DocumentDeskArea/Document2D");

        _boloEntries.Clear();
        _boloEntries.AddRange(GetBoloEntries());

        _scheduledBroadcasts.Clear();
        _scheduledBroadcasts.AddRange(GetRadioBroadcasts());
        _activeBroadcasts.Clear();

        // Mount the exact standard parchment Daily Directive Bulletin & Dynamic Date Board used by all other days,
        // preserving the exact rule content from GetBulletinRules() without changing any text.
        var bulletinLines = new List<string>();
        foreach (var (text, isNew) in GetBulletinRules())
        {
            bulletinLines.Add(isNew ? $"[NEW] {text}" : text);
        }
        if (Config != null && bulletinLines.Count > 0)
        {
            Config.DirectiveLines = bulletinLines.ToArray();
        }
        MountDailyWallUI(gameManager, showCountryCodesStrip: false, highAlertTheme: DayNumber == 10);
        UpdateQueueCounter(0, GetNpcFolders().Length);

        _toolkit = new BorderToolkit();
        AddChild(_toolkit);

        if (UseWeightScale)
        {
            _scalePanel = new WeightScalePanel();
            _toolkit.AddStatusWidget(_scalePanel);
        }

        if (UseXRay)
        {
            _xrayWorkspace = new XRayWorkspaceController();
            AddChild(_xrayWorkspace);

            Node deskArea = gameManager.GetNodeOrNull<Node>("DocumentDeskArea");
            if (deskArea != null)
            {
                _luggageTicket = new LuggageTicket2D { Name = "LuggageTicket2D" };
                deskArea.AddChild(_luggageTicket);
            }
        }

        if (UseBoloBoard)
        {
            _boloPanel = new BoloBoardPanel();
            _boloPanel.SetEntries(_boloEntries);
            _toolkit.AddTab("BOLO", _boloPanel);
        }

        if (UseSpyQuiz)
        {
            _quizPanel = new SpyQuizPanel();
            _toolkit.AddTab("QUIZ", _quizPanel);
        }

        if (UseRadio)
        {
            _radioPanel = new RadioPanel();
            _radioPanel.Acknowledged += () => _toolkit.SetTabAlert("RADIO", false);
            _toolkit.AddTab("RADIO", _radioPanel);
        }

        if (UseDilemmas)
        {
            _dilemmaPanel = new DilemmaPanel();
            _dilemmaPanel.ChoiceResolved += OnDilemmaChoiceResolved;
            _toolkit.AddTab("EVENT", _dilemmaPanel);
        }

        GD.Print($"[{GetType().Name}]: Started {DayTitle} ({CurrentGameDate}).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        UpdateQueueCounter(npcIndex + 1, GetNpcFolders().Length);

        if (UseRadio && _radioPanel != null)
        {
            foreach (RadioBroadcast b in _scheduledBroadcasts)
            {
                if (b.TriggerNpcIndex == npcIndex && !_activeBroadcasts.Contains(b))
                {
                    _activeBroadcasts.Add(b);
                    _radioPanel.AddBroadcast(b);
                    _toolkit.SetTabAlert("RADIO", true);
                    GD.Print($"[{GetType().Name}]: Radio broadcast triggered at NPC #{npcIndex}: {b.Headline}");
                    if (b.TriggerPowerFlicker)
                    {
                        PlayPowerFlickerEffect();
                    }
                }
            }
        }

        _pendingWeight = UseWeightScale ? NpcExtraData.GetWeight(gameManager) : null;
        _scalePanel?.SetWaiting();

        if (_xrayWorkspace != null)
        {
            _xrayWorkspace.Setup(NpcExtraData.GetLuggage(gameManager), BannedItems, _pendingWeight);
            _xrayWorkspace.SetToolEnabled(false);
        }

        if (_luggageTicket != null)
        {
            _luggageTicket.Visible = false;
            _luggageTicket.Populate(
                gameManager.CurrentPassport?.Name,
                gameManager.CurrentPassport?.DocumentId,
                _pendingWeight
            );
        }

        if (_quizPanel != null)
        {
            _quizPanel.Setup(NpcExtraData.GetQuiz(gameManager));
            _quizPanel.SetToolEnabled(false);
        }

        _pendingDilemma = UseDilemmas ? NpcExtraData.GetDilemma(gameManager) : null;
        _dilemmaPanel?.ResetCurrent();
        _toolkit?.SetTabAlert("EVENT", false);

        _npcActive = true;
        _npcAtBooth = false;
        _arrivalTimer = 0.0f;
    }

    public override void _Process(double delta)
    {
        if (!_npcActive || _npcAtBooth)
            return;

        _arrivalTimer += (float)delta;
        bool passportVisible = _passportDoc != null && _passportDoc.Visible;
        if (passportVisible || _arrivalTimer > 2.2f)
        {
            _npcAtBooth = true;
            _scalePanel?.ShowWeight(_pendingWeight);
            _xrayWorkspace?.SetToolEnabled(true);
            _quizPanel?.SetToolEnabled(true);

            if (_luggageTicket != null && _pendingWeight != null)
            {
                _luggageTicket.SpawnAsSmallOnBooth(new Vector2(210f, 520f), new Vector2(365f, 705f));
            }

            if (_pendingDilemma != null && _dilemmaPanel != null)
            {
                _dilemmaPanel.Setup(_pendingDilemma);
                _toolkit?.SetTabAlert("EVENT", true);
                _toolkit?.OpenTab("EVENT");
            }
        }
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        // Moral Shield: if the player incurred a real -5 CR fine (3rd+ mistake) and has >= 2 Moral, refund the fine!
        if (!wasCorrect && DayManager.MistakeCount > DayManager.FreeWarningCount && _dilemmaPanel != null)
        {
            if (_dilemmaPanel.TryConsumeMoralShield())
            {
                AddBonusCredits(DayManager.PenaltyPerExtraMistake);
                GD.Print($"[{GetType().Name}]: Moral Shield refunded +{DayManager.PenaltyPerExtraMistake} CR fine!");
            }
        }

        _npcActive = false;
        _npcAtBooth = false;
        _pendingWeight = null;
        _pendingDilemma = null;

        _scalePanel?.SetWaiting();
        _xrayWorkspace?.ResetState();
        _luggageTicket?.ReturnAndHide(new Vector2(210f, 520f));
        _quizPanel?.ResetState();
        _dilemmaPanel?.ResetCurrent();
        _toolkit?.SetTabAlert("EVENT", false);
    }

    public override void OnDayEnd(GameManager gameManager)
    {
        if (_dilemmaPanel != null)
        {
            if (_dilemmaPanel.MoralPoints >= 2)
            {
                AddBonusCredits(10);
                GD.Print($"[{GetType().Name}]: Honorable Guardian bonus (+10 CR) awarded!");
            }
            GD.Print($"[{GetType().Name}]: Shift Moral Summary -> Moral: {_dilemmaPanel.MoralPoints}, Bribes: {_dilemmaPanel.BribesTaken} (+{_dilemmaPanel.BribeCredits} CR), Rank: {_dilemmaPanel.GetMoralRank()}");
        }
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        // Carry over Chapter 1 Core Rules so inspections stay consistent across chapters
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: false);
        ValidateFirstClassRequiresDiplomat(gameManager, discrepancies);

        // Normalize GameManager's built-in Vietnamese citation reasons to English for Chapter 2 toolkit levels
        TranslateCoreDiscrepanciesToEnglish(discrepancies);

        bool hasGameDate = NpcExtraData.TryParseDate(gameManager.CurrentGameDate, out DateTime gameDate);

        // 1. Asylum Paper & Diplomatic Auth expiry
        if (NpcExtraData.TryGetDoc(gameManager, "asylum_paper.json", out JsonElement asylumRoot))
        {
            string expStr = NpcExtraData.GetString(asylumRoot, "expiry_date");
            if (hasGameDate && NpcExtraData.TryParseDate(expStr, out DateTime exp) && exp < gameDate)
                AddUnique(discrepancies, $"Asylum paper expired ({expStr}).");
        }

        if (NpcExtraData.TryGetDoc(gameManager, "diplomat_auth.json", out JsonElement dipRoot))
        {
            string expStr = NpcExtraData.GetString(dipRoot, "expiry_date");
            if (hasGameDate && NpcExtraData.TryParseDate(expStr, out DateTime exp) && exp < gameDate)
                AddUnique(discrepancies, $"Diplomatic auth expired ({expStr}).");
        }

        // 2. Contraband in suitcase (X-Ray)
        if (BannedItems != null && BannedItems.Length > 0)
        {
            var bannedSet = new HashSet<string>(BannedItems, StringComparer.OrdinalIgnoreCase);
            foreach (LuggageItem item in NpcExtraData.GetLuggage(gameManager))
            {
                if (bannedSet.Contains(item.Name.Trim()))
                    AddUnique(discrepancies, $"Contraband in suitcase: {item.Name}.");
            }
        }

        // 3. Train ticket travel date
        if (CheckTicketDate && NpcExtraData.TryGetDoc(gameManager, "train_ticket.json", out JsonElement ticketRoot))
        {
            string travelDate = NpcExtraData.GetString(ticketRoot, "travel_date") ?? "";
            if (!string.Equals(travelDate.Trim(), gameManager.CurrentGameDate?.Trim(), StringComparison.OrdinalIgnoreCase))
                AddUnique(discrepancies, $"Ticket not valid for today ({travelDate}).");
        }

        // 4. Wanted / BOLO Corkboard match
        if (UseBoloBoard)
        {
            foreach (BoloEntry entry in _boloEntries)
            {
                if (entry.Matches(gameManager))
                    AddUnique(discrepancies, $"Wanted / BOLO match: {entry.Title}.");
            }
        }

        // 5. Cultural Shibboleth / Spy Quiz
        if (UseSpyQuiz)
        {
            QuizData quiz = NpcExtraData.GetQuiz(gameManager);
            if (quiz != null && quiz.IsSpy)
                AddUnique(discrepancies, "Failed cultural verification (suspected spy).");
        }

        // 6. Active mid-shift Shortwave Radio directives
        if (UseRadio && _activeBroadcasts.Count > 0)
        {
            string trainId = NpcExtraData.GetDocString(gameManager, "train_ticket.json", "train_id") ?? "";
            string country = gameManager.CurrentPassport?.IssuingCountry ?? "";

            foreach (RadioBroadcast b in _activeBroadcasts)
            {
                if (!string.IsNullOrWhiteSpace(b.BanTrainId) &&
                    string.Equals(trainId.Trim(), b.BanTrainId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    AddUnique(discrepancies, $"Radio alert: train {b.BanTrainId} is quarantined.");
                }
                if (!string.IsNullOrWhiteSpace(b.BanCountry) &&
                    string.Equals(country.Trim(), b.BanCountry.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    AddUnique(discrepancies, $"Radio alert: entrants from {b.BanCountry} are barred.");
                }
            }
        }
    }

    private void OnDilemmaChoiceResolved(DilemmaData data, bool accepted)
    {
        _toolkit?.SetTabAlert("EVENT", false);
        if (!accepted || _gameManager == null)
            return;

        // Accepting a Bribe or showing Mercy clears discrepancies so stamping APPROVE lets them pass cleanly
        _gameManager.DiscrepancyErrors.Clear();
        SetCurrentNpcValid(_gameManager, true);

        bool isBribe = string.Equals(data.Type, "bribe", StringComparison.OrdinalIgnoreCase);
        if (isBribe && data.BribeAmount > 0)
        {
            AddBonusCredits(data.BribeAmount);
            GD.Print($"[{GetType().Name}]: Added +{data.BribeAmount} CR bribe to DayManager balance.");
        }
    }

    private static void SetCurrentNpcValid(GameManager gm, bool isValid)
    {
        PropertyInfo prop = typeof(GameManager).GetProperty("IsCurrentNPCValid", BindingFlags.Public | BindingFlags.Instance);
        prop?.GetSetMethod(true)?.Invoke(gm, new object[] { isValid });
    }

    private static void AddBonusCredits(int amount)
    {
        if (amount == 0)
            return;

        PropertyInfo beforeProp = typeof(DayManager).GetProperty("CreditsBeforeToday", BindingFlags.Public | BindingFlags.Static);
        if (beforeProp != null)
        {
            int current = (int)beforeProp.GetValue(null);
            beforeProp.GetSetMethod(true)?.Invoke(null, new object[] { current + amount });
        }

        PropertyInfo totalProp = typeof(DayManager).GetProperty("TotalCredits", BindingFlags.Public | BindingFlags.Static);
        if (totalProp != null)
        {
            int currentTotal = (int)totalProp.GetValue(null);
            totalProp.GetSetMethod(true)?.Invoke(null, new object[] { currentTotal + amount });
        }
    }

    private static void TranslateCoreDiscrepanciesToEnglish(List<string> discrepancies)
    {
        for (int i = 0; i < discrepancies.Count; i++)
        {
            string s = discrepancies[i];
            if (string.IsNullOrEmpty(s))
                continue;

            if (s.StartsWith("Thiếu Hộ chiếu"))
                discrepancies[i] = "Missing required Passport.";
            else if (s.StartsWith("Hộ chiếu đã hết hạn"))
                discrepancies[i] = s.Replace("Hộ chiếu đã hết hạn", "Passport expired");
            else if (s.StartsWith("Lệch tên trên Vé tàu:"))
                discrepancies[i] = s.Replace("Lệch tên trên Vé tàu:", "Ticket name mismatch:").Replace("khác với Hộ chiếu", "vs Passport");
            else if (s.StartsWith("Lệch tên trên Đơn tị nạn:"))
                discrepancies[i] = s.Replace("Lệch tên trên Đơn tị nạn:", "Asylum name mismatch:").Replace("khác với Hộ chiếu", "vs Passport");
            else if (s.StartsWith("Mã phê duyệt tị nạn"))
                discrepancies[i] = s.Replace("Mã phê duyệt tị nạn", "Invalid asylum approval code").Replace("không có trong danh mục hợp pháp.", "");
            else if (s.StartsWith("Lệch tên Ngoại giao:"))
                discrepancies[i] = s.Replace("Lệch tên Ngoại giao:", "Diplomat name mismatch:").Replace("khác với Hộ chiếu", "vs Passport");
            else if (s.StartsWith("Cơ quan cấp ngoại giao"))
                discrepancies[i] = s.Replace("Cơ quan cấp ngoại giao", "Diplomatic authority").Replace("không khớp với quốc gia", "does not match country");
        }
    }

    private void PlayPowerFlickerEffect()
    {
        var layer = new CanvasLayer { Layer = 4 };
        var rect = new ColorRect
        {
            Color = new Color(0.25f, 0.02f, 0.02f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(rect);
        AddChild(layer);

        Tween tween = CreateTween();
        tween.TweenProperty(rect, "color:a", 0.55f, 0.12f);
        tween.TweenProperty(rect, "color:a", 0.05f, 0.10f);
        tween.TweenProperty(rect, "color:a", 0.45f, 0.14f);
        tween.TweenProperty(rect, "color:a", 0.0f, 0.35f);
        tween.Finished += () =>
        {
            if (GodotObject.IsInstanceValid(layer))
                layer.QueueFree();
        };
    }

    private static void AddUnique(List<string> list, string message)
    {
        if (!list.Contains(message))
            list.Add(message);
    }
}
