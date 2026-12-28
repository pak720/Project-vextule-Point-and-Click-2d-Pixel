namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;
using Game.Entities;
using Game.Levels.Day6To8;
using Game.UI;

/// <summary>
/// Day 14 (Chapter 3-4 Bridge) — EVE OF THE RIOT: SABOTAGE & CONTRABAND (2130-01-14).
/// Bridges Chapter 2's Physical Inspection tools (Booth Weight Scale + Interactive Suitcase X-Ray)
/// into Chapter 3's Martial Law pressure (Periodic Blackout + Flashlight, Cloned IDs, Exact Date,
/// and the first Resistance contact warning about tomorrow's Finale).
/// </summary>
public partial class Day14Level : LateGameDayLevel
{
    private static readonly string[] ContrabandList =
    {
        "Detonator Core",
        "Mana Crystal",
        "Flintlock Pistol",
        "Spore Jar"
    };

    private static readonly string[] Directives =
    {
        "EXACT DATE (2130-01-14) + Country ID Prefix + Watch for CLONED IDs.",
        "X-RAY & SCALE: Deny Detonator Core, Mana Crystal, Flintlock Pistol, Spore Jar.",
        "DIPLOMAT AUDIT: FULL IMMUNITY only for FIRST class | Age >= 25.",
        "[!] SABOTAGE: Periodic blackouts active. Max 3 mistakes = SUSPENDED."
    };

    private readonly Dictionary<string, string> _seenDocumentIds = new(StringComparer.OrdinalIgnoreCase);

    private Document2D _passportDoc;
    private LuggageTicket2D _luggageTicket;
    private BorderToolkit _toolkit;
    private WeightScalePanel _scalePanel;
    private XRayWorkspaceController _xrayWorkspace;

    private WeightData _pendingWeight;
    private bool _npcActive;
    private bool _npcAtBooth;
    private float _arrivalTimer;
    private bool _warningDelivered;

    public Day14Level()
    {
        _configJsonPath = "res://Levels/Day14/day_config.json";
        _fallbackDayNumber = 14;
        _fallbackGameDate = "2130-01-14";
        _fallbackNextNpcDelay = 1.0f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        _seenDocumentIds.Clear();
        _warningDelivered = false;
        _maxAllowedMistakes = 3;
        _passportDoc = gameManager.GetNodeOrNull<Document2D>("DocumentDeskArea/Document2D");

        InitializeLateGameHud(
            gameManager,
            subtitle: "EVE OF THE RIOT",
            shiftDurationSeconds: 185f,
            enforceTimer: true,
            initialDirectives: Directives,
            highAlert: true
        );

        // Re-introduce Chapter 2's Weight Scale & Suitcase X-Ray inside Chapter 3!
        _toolkit = new BorderToolkit();
        AddChild(_toolkit);

        _scalePanel = new WeightScalePanel();
        _toolkit.AddStatusWidget(_scalePanel);

        _xrayWorkspace = new XRayWorkspaceController();
        AddChild(_xrayWorkspace);

        Node deskArea = gameManager.GetNodeOrNull<Node>("DocumentDeskArea");
        if (deskArea != null)
        {
            _luggageTicket = new LuggageTicket2D { Name = "LuggageTicket2D" };
            deskArea.AddChild(_luggageTicket);
        }

        EnablePeriodicBlackouts(minInterval: 28f, maxInterval: 40f, duration: 5.0f);
        GD.Print("[Day14Level]: Started Chapter 3-4 Bridge (Day 14: X-Ray + Blackout + Cloned IDs + Resistance Warning).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        ResetPerNpcDynamicFlags();
        UpdateQueueLabel(npcIndex + 1);

        // NPC #6 (index 5): Resistance courier slips an advance warning for Day 15 Finale
        if (npcIndex == 5 && !_warningDelivered)
        {
            _warningDelivered = true;
            ShowSecretResistanceNote(
                "[COVERT WARNING — RESISTANCE]",
                "Riots erupt tomorrow. Two critical targets are coming on Day 15:\n1) An ALIAS BOMBER carrying fingerprint FP_ORC_99 — STOP HIM AT ALL COSTS.\n2) Our agent on SEAT A-01 — decide where your loyalty lies."
            );
            ShowEmergencyBulletin("[COVERT WARNING SLIPPED UNDER THE GLASS — READ BOTTOM LEFT]", new Color(0.96f, 0.84f, 0.45f), 5.0f);
        }

        // Cloned Document ID tracking
        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        string docId = gameManager.CurrentPassport?.DocumentId?.Trim() ?? "";
        if (!string.IsNullOrEmpty(docId) && _seenDocumentIds.TryGetValue(docId, out string firstHolder)
            && !string.Equals(firstHolder, name, StringComparison.OrdinalIgnoreCase))
        {
            CurrentNpcHasClonedId = true;
            CurrentNpcClonedIdSource = firstHolder;
        }

        // Prepare Weight Scale & X-Ray luggage for this entrant
        _pendingWeight = NpcExtraData.GetWeight(gameManager);
        _scalePanel?.SetWaiting();

        if (_xrayWorkspace != null)
        {
            _xrayWorkspace.Setup(NpcExtraData.GetLuggage(gameManager), ContrabandList, _pendingWeight);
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

        _npcActive = true;
        _npcAtBooth = false;
        _arrivalTimer = 0.0f;

        // Guarantee a dramatic blackout during the heavy-luggage check at NPC #7
        if (npcIndex == 6)
        {
            TriggerBlackout(5.0f);
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (!_npcActive || _npcAtBooth)
            return;

        _arrivalTimer += (float)delta;
        bool passportVisible = _passportDoc != null && _passportDoc.Visible;
        if (passportVisible || _arrivalTimer > 2.2f)
        {
            _npcAtBooth = true;
            _scalePanel?.ShowWeight(_pendingWeight);
            _xrayWorkspace?.SetToolEnabled(true);

            if (_luggageTicket != null && _pendingWeight != null)
            {
                _luggageTicket.SpawnAsSmallOnBooth(new Vector2(210f, 520f), new Vector2(365f, 705f));
            }
        }
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDate(gameManager, discrepancies, exactTodayOnly: true);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryExpiriesAndChronology(gameManager, discrepancies, checkIssueDate: true);
        ValidateDiplomatMinimumAge(gameManager, discrepancies, minAge: 25);
        ValidateFirstClassRule(gameManager, discrepancies, banEvenForDiplomats: false);
        ValidateDiplomatSealAndImmunity(gameManager, discrepancies, requireFullImmunity: true);
        ValidateAsylumDeepCheck(gameManager, discrepancies);

        if (CurrentNpcHasClonedId)
        {
            AddUnique(discrepancies, $"Cloned Document ID: already used earlier today by '{CurrentNpcClonedIdSource}'.");
        }

        // Suitcase X-Ray contraband check
        var bannedSet = new HashSet<string>(ContrabandList, StringComparer.OrdinalIgnoreCase);
        foreach (LuggageItem item in NpcExtraData.GetLuggage(gameManager))
        {
            if (bannedSet.Contains(item.Name.Trim()))
            {
                AddUnique(discrepancies, $"Contraband detected in X-Ray: {item.Name}.");
            }
        }
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        string docId = gameManager.CurrentPassport?.DocumentId?.Trim() ?? "";
        if (!string.IsNullOrEmpty(docId) && !_seenDocumentIds.ContainsKey(docId))
        {
            _seenDocumentIds[docId] = name;
        }

        _npcActive = false;
        _npcAtBooth = false;
        _pendingWeight = null;
        _scalePanel?.SetWaiting();
        _xrayWorkspace?.ResetState();
        _luggageTicket?.ReturnAndHide(new Vector2(210f, 520f));

        if (!wasCorrect)
        {
            _dayMistakeCount++;
            if (_maxAllowedMistakes > 0 && _dayMistakeCount > _maxAllowedMistakes)
            {
                TriggerEndgameOverlay(
                    "GAME OVER — SUSPENDED",
                    $"CRITICAL INSPECTION FAILURE ({_dayMistakeCount}/{_maxAllowedMistakes} ERRORS)",
                    "On the Eve of the Riot (Day 14), exceeding 3 inspection errors results in immediate suspension.",
                    isVictory: false
                );
            }
        }
    }
}
