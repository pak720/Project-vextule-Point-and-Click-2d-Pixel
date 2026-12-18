namespace Game.Core;

using Godot;
using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using Game.Entities;
using Game.Levels;

public partial class GameManager : Node2D
{
    public static GameManager Instance { get; private set; }
    public BaseDayLevel ActiveLevel { get; private set; }

    [ExportGroup("Cấu hình Dự phòng (Khi không nạp được Levels/DayX)")]
    [Export(PropertyHint.Dir)]
    private string[] _npcFolders = new string[] 
    {
        "res://Data/Characters/Arthur Pendelton 1",
        "res://Data/Characters/Aleksei Volkov 3",
        "res://Data/Characters/Elena Vasquez 2",
        "res://Data/Characters/Lila Moonwhisper 6",
        "res://Data/Characters/Seraphina Swiftpaw 10"
    };
    
    [ExportGroup("Ngày hiện tại trong Game (Để kiểm tra hạn giấy tờ)")]
    [Export] private string _currentGameDate = "2130-01-01";
    public string CurrentGameDate => _currentGameDate;
    
    [ExportGroup("Tham chiếu Thực thể trong Scene")]
    [Export] private Sprite2D _npcVisual;                  // Node TEST3 (hiển thị NPC đứng quầy)
    [Export] private Document2D _passportDocument;         // Node Document2D (Hộ chiếu trên bàn)
    [Export] private TrainTicket2D _trainTicketDocument;   // Node TrainTicket2D (Vé tàu trên bàn)
    [Export] private AsylumPaper2D _asylumPaperDocument;   // Node AsylumPaper2D (Đơn tị nạn trên bàn)
    [Export] private DiplomaticAuth2D _diplomaticAuthDocument; // Node DiplomaticAuth2D (Giấy ngoại giao trên bàn)
    [Export] private NPCBooth _npcBoothController;         // Node điều khiển NPC đi vào / rời quầy
    [Export] private CitationPrinter _citationPrinter;     // Máy in biên bản vi phạm (Citation Printer)
    
    // Dữ liệu JSON của NPC hiện tại
    public PassportJsonData CurrentPassport { get; private set; }
    public TrainTicketJsonData CurrentTicket { get; private set; }
    public AsylumPaperJsonData CurrentAsylumPaper { get; private set; }
    public DiplomatAuthJsonData CurrentDiplomatAuth { get; private set; }
    public Dictionary<string, JsonElement> LoadedDocuments { get; private set; } = new();
    
    // Kết quả sau khi chạy đối chiếu chéo
    public bool IsCurrentNPCValid { get; private set; } = true;
    public List<string> DiscrepancyErrors { get; private set; } = new();
    
    // Lưu trạng thái con dấu người chơi đã đóng lên hộ chiếu (null = chưa đóng dấu, true = Approved, false = Denied)
    public bool? PlayerStampDecision { get; private set; } = null;
    
    [ExportGroup("Chuyển Scene Kết thúc Ngày")]
    [Export] private string _dayResultScenePath = "res://Scenes/UI/DayResult.tscn";
    [Export] private float _endOfDayFadeDuration = 0.7f;

    // Biến quản lý luồng NPC
    private Queue<string> _characterFoldersQueue = new Queue<string>();
    private Timer _nextNpcTimer;
    private int _currentNpcIndex = -1;
    private bool _hasReturnedCurrentNpc = false;
    private bool _isDayEnding = false;

    public override void _EnterTree()
    {
        Instance = this;
    }
    
    public override void _Ready()
    {
        // 1. Tự động tìm kiếm các Node nếu chưa kéo thả trên Inspector
        if (_npcVisual == null) 
            _npcVisual = GetNodeOrNull<Sprite2D>("TEST3");
        
        if (_npcBoothController == null) 
            _npcBoothController = GetNodeOrNull<NPCBooth>("TEST3");
        
        if (_passportDocument == null) 
            _passportDocument = GetNodeOrNull<Document2D>("DocumentDeskArea/Document2D");
            
        if (_trainTicketDocument == null)
            _trainTicketDocument = GetNodeOrNull<TrainTicket2D>("DocumentDeskArea/TrainTicket2D");
            
        if (_asylumPaperDocument == null)
            _asylumPaperDocument = GetNodeOrNull<AsylumPaper2D>("DocumentDeskArea/AsylumPaper2D");

        if (_diplomaticAuthDocument == null)
            _diplomaticAuthDocument = GetNodeOrNull<DiplomaticAuth2D>("DocumentDeskArea/DiplomaticAuth2D");

        if (_citationPrinter == null)
            _citationPrinter = GetNodeOrNull<CitationPrinter>("CitationPrinter");
            
        // 2. Nạp cấu hình & script riêng của ngày hiện tại từ res://Levels/Day{N}/
        ActiveLevel = LevelRegistry.LoadLevelForDay(DayManager.CurrentDay);
        if (ActiveLevel != null)
        {
            AddChild(ActiveLevel);
            _currentGameDate = ActiveLevel.CurrentGameDate;
        }

        // 3. Khởi tạo Timer chờ trước khi gọi người tiếp theo
        _nextNpcTimer = new Timer();
        _nextNpcTimer.WaitTime = ActiveLevel?.NextNpcDelaySeconds ?? 3.0f;
        _nextNpcTimer.OneShot = true;
        _nextNpcTimer.Timeout += OnNextNpcTimerTimeout;
        AddChild(_nextNpcTimer);

        // 4. Khởi tạo bộ đếm điểm & tín dụng cho ngày hiện tại
        DayManager.StartCurrentDay();

        // 5. Nạp danh sách NPC từ Level của ngày hiện tại (fallback về _npcFolders nếu thiếu)
        string[] activeFolders = ActiveLevel?.GetNpcFolders();
        if (activeFolders == null || activeFolders.Length == 0)
        {
            activeFolders = _npcFolders ?? Array.Empty<string>();
        }

        GD.Print($"[GameManager]: Nạp danh sách Day {DayManager.CurrentDay} gồm {activeFolders.Length} NPC.");
        foreach (var folder in activeFolders)
        {
            _characterFoldersQueue.Enqueue(folder);
        }

        // 6. Kích hoạt hook khởi đầu ngày riêng của Level và gọi NPC đầu tiên
        ActiveLevel?.OnDayStart(this);
        AdvanceToNextNPC();
    }
    
    /// <summary>
    /// Hàm nạp NPC tiếp theo từ hàng đợi
    /// </summary>
    private void AdvanceToNextNPC()
    {
        if (_characterFoldersQueue.Count > 0)
        {
            _currentNpcIndex++;
            string nextFolderPath = _characterFoldersQueue.Dequeue();
            ImportCharacterFolder(nextFolderPath);
            ActiveLevel?.OnBeforeNpcEnter(this, _currentNpcIndex, nextFolderPath);
            
            // Chạy thuật toán đối chiếu chéo thông tin giữa các giấy tờ
            RunCrossCheckValidation();

            // Gọi NPC bước vào quầy
            if (_npcBoothController != null)
            {
                _npcBoothController.StartWalkingWithBobbing();
            }
        }
        else
        {
            GD.Print("[GameManager]: Đã hết NPC trong danh sách (End of Day).");
            FinishDayAndShowResult();
        }
    }

    private void FinishDayAndShowResult()
    {
        if (_isDayEnding)
            return;
        _isDayEnding = true;

        ActiveLevel?.OnDayEnd(this);
        DayManager.FinalizeDay();

        // Tạo lớp phủ đen mờ dần trước khi chuyển sang màn hình tổng kết ngày
        var fadeLayer = new CanvasLayer { Layer = 100 };
        var fadeRect = new ColorRect
        {
            Color = new Color(0.05f, 0.04f, 0.04f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        fadeLayer.AddChild(fadeRect);
        AddChild(fadeLayer);

        Tween tween = CreateTween();
        tween.TweenProperty(fadeRect, "color:a", 1.0f, _endOfDayFadeDuration)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.In);
        tween.Finished += () =>
        {
            Error error = GetTree().ChangeSceneToFile(_dayResultScenePath);
            if (error != Error.Ok)
            {
                GD.PrintErr($"[GameManager]: Không thể chuyển sang màn hình tổng kết ngày '{_dayResultScenePath}'! Mã lỗi: {error}");
            }
        };
    }

    /// <summary>
    /// Sự kiện khi Timer 3 giây kết thúc
    /// </summary>
    private void OnNextNpcTimerTimeout()
    {
        AdvanceToNextNPC();
    }
    
    /// <summary>
    /// Quét thư mục nhân vật, nạp tất cả file .json và hình ảnh liên quan
    /// </summary>
    public void ImportCharacterFolder(string folderPath)
    {
        LoadedDocuments.Clear();
        CurrentPassport = null;
        CurrentTicket = null;
        CurrentAsylumPaper = null;
        CurrentDiplomatAuth = null;
        PlayerStampDecision = null;
        _hasReturnedCurrentNpc = false;

        if (_passportDocument != null) _passportDocument.Visible = false;
        if (_trainTicketDocument != null) _trainTicketDocument.Visible = false;
        if (_asylumPaperDocument != null) _asylumPaperDocument.Visible = false;
        if (_diplomaticAuthDocument != null) _diplomaticAuthDocument.Visible = false;
        
        string globalPath = ProjectSettings.GlobalizePath(folderPath);
        if (!DirAccess.DirExistsAbsolute(folderPath) && !Directory.Exists(globalPath))
        {
            GD.PrintErr($"[GameManager]: Không tìm thấy thư mục nhân vật tại '{folderPath}'!");
            return;
        }
        
        GD.Print($"[GameManager]: Bắt đầu import hồ sơ từ '{folderPath}'...");
        
        using var dir = DirAccess.Open(folderPath);
        if (dir == null) return;
        
        dir.ListDirBegin();
        string fileName = dir.GetNext();
        while (!string.IsNullOrEmpty(fileName))
        {
            if (!dir.CurrentIsDir() && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                string fullPath = folderPath.PathJoin(fileName);
                LoadJsonDocument(fileName.ToLower(), fullPath);
            }
            fileName = dir.GetNext();
        }
        dir.ListDirEnd();
    }
    
    private void LoadJsonDocument(string fileName, string fullPath)
    {
        try
        {
            using var file = Godot.FileAccess.Open(fullPath, Godot.FileAccess.ModeFlags.Read);
            string jsonText = file.GetAsText();
            using JsonDocument doc = JsonDocument.Parse(jsonText);
            LoadedDocuments[fileName] = doc.RootElement.Clone();
            
            if (fileName == "passport.json")
            {
                CurrentPassport = JsonSerializer.Deserialize<PassportJsonData>(jsonText);
                if (_passportDocument != null)
                {
                    _passportDocument.LoadPassportFromJson(fullPath);
                }
                
                // Đồng bộ ảnh NPC đứng quầy: ưu tiên booth_sprite nếu JSON khai báo (dùng cho ca mạo danh),
                // ngược lại lấy từ avatar_file của Passport (tự động fallback đồng bộ nếu chưa có sprite riêng)
                string npcImagePath = null;
                if (!string.IsNullOrEmpty(CurrentPassport.BoothSprite) && ResourceLoader.Exists(CurrentPassport.BoothSprite))
                {
                    npcImagePath = CurrentPassport.BoothSprite;
                }
                else if (!string.IsNullOrEmpty(CurrentPassport.AvatarFile))
                {
                    npcImagePath = CurrentPassport.AvatarFile.Replace("_avatar.png", ".png");
                }

                if (string.IsNullOrEmpty(npcImagePath) || !ResourceLoader.Exists(npcImagePath))
                {
                    string fallbackAvatar = Document2D.ResolveFallbackCharacterAvatar(CurrentPassport.Name, CurrentPassport.Gender);
                    npcImagePath = fallbackAvatar?.Replace("_avatar.png", ".png");
                    GD.Print($"[GameManager]: Chưa có sprite riêng cho '{CurrentPassport.Name}', dùng sprite tạm đồng bộ '{npcImagePath}'.");
                }

                if (!string.IsNullOrEmpty(npcImagePath) && ResourceLoader.Exists(npcImagePath))
                {
                    Texture2D npcTexture = GD.Load<Texture2D>(npcImagePath);
                    if (_npcBoothController != null)
                    {
                        _npcBoothController.SetCharacterTexture(npcTexture);
                    }
                    else if (_npcVisual != null)
                    {
                        _npcVisual.Texture = npcTexture;
                    }
                }
                else
                {
                    GD.PrintErr($"[GameManager]: Không tìm thấy ảnh NPC đứng quầy tại '{npcImagePath}'!");
                }
            }
            else if (fileName == "train_ticket.json")
            {
                CurrentTicket = JsonSerializer.Deserialize<TrainTicketJsonData>(jsonText);
                if (_trainTicketDocument != null)
                {
                    _trainTicketDocument.LoadTicketFromJson(fullPath);
                }
            }
            else if (fileName == "asylum_paper.json")
            {
                CurrentAsylumPaper = JsonSerializer.Deserialize<AsylumPaperJsonData>(jsonText);
                if (_asylumPaperDocument != null)
                {
                    _asylumPaperDocument.LoadAsylumFromJson(fullPath);
                }
            }
            else if (fileName == "diplomat_auth.json")
            {
                CurrentDiplomatAuth = JsonSerializer.Deserialize<DiplomatAuthJsonData>(jsonText);
                if (_diplomaticAuthDocument != null)
                {
                    _diplomaticAuthDocument.LoadDiplomatAuthFromJson(fullPath);
                }
            }
            
            GD.Print($"[GameManager]: Đã nạp thành công file '{fileName}'");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[GameManager]: Lỗi khi đọc file '{fullPath}': {ex.Message}");
        }
    }
    
    /// <summary>
    /// Logic đối chiếu chéo (Cross-Check) toàn bộ giấy tờ của NPC
    /// </summary>
    public void RunCrossCheckValidation()
    {
        DiscrepancyErrors.Clear();
        IsCurrentNPCValid = true;
        
        if (CurrentPassport == null)
        {
            AddDiscrepancy("Thiếu Hộ chiếu (Passport) bắt buộc.");
            PrintValidationSummary();
            return;
        }
        
        if (DateTime.TryParse(CurrentPassport.ExpiryDate, out DateTime expDate) &&
            DateTime.TryParse(_currentGameDate, out DateTime gameDate))
        {
            if (expDate < gameDate)
            {
                AddDiscrepancy($"Hộ chiếu đã hết hạn ({CurrentPassport.ExpiryDate} < {_currentGameDate}).");
            }
        }
        
        if (LoadedDocuments.TryGetValue("train_ticket.json", out JsonElement ticketRoot))
        {
            if (ticketRoot.TryGetProperty("passenger_name", out JsonElement ticketNameProp))
            {
                string ticketName = ticketNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, ticketName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên trên Vé tàu: '{ticketName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
        }
        
        if (LoadedDocuments.TryGetValue("asylum_paper.json", out JsonElement asylumRoot))
        {
            if (asylumRoot.TryGetProperty("applicant_name", out JsonElement asylumNameProp))
            {
                string asylumName = asylumNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, asylumName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên trên Đơn tị nạn: '{asylumName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
            if (asylumRoot.TryGetProperty("approval_code", out JsonElement codeProp))
            {
                string code = codeProp.GetString();
                string[] validCodes = { "ALPHA-992-SEC", "SACRED-771-VEX", "REBEL-041-BOOT", "BIO-442-QUAR", "CYBER-009-RAW", "SHIELD-553-SAFE" };
                if (Array.IndexOf(validCodes, code) == -1)
                {
                    AddDiscrepancy($"Mã phê duyệt tị nạn '{code}' không có trong danh mục hợp pháp.");
                }
            }
        }
        
        if (LoadedDocuments.TryGetValue("diplomat_auth.json", out JsonElement dipRoot))
        {
            if (dipRoot.TryGetProperty("diplomat_name", out JsonElement dipNameProp))
            {
                string dipName = dipNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, dipName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên Ngoại giao: '{dipName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
            if (dipRoot.TryGetProperty("issuing_authority", out JsonElement authProp))
            {
                string authority = authProp.GetString() ?? "";
                if (!authority.Contains(CurrentPassport.IssuingCountry, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Cơ quan cấp ngoại giao '{authority}' không khớp với quốc gia '{CurrentPassport.IssuingCountry}'.");
                }
            }
        }

        // Kiểm tra chéo ảnh chân dung trên Hộ chiếu với khuôn mặt NPC đang đứng ngoài quầy
        if (IsPortraitTextureMismatch(_npcVisual?.Texture, _passportDocument?.AvatarRect?.Texture))
        {
            AddDiscrepancy("Mạo danh nhân dạng: Ảnh chân dung trên Hộ chiếu không khớp với khuôn mặt hành khách tại quầy.");
        }

        // Kiểm tra cờ is_valid / error_note khai báo trong hồ sơ JSON (ví dụ: thiếu giấy tờ bắt buộc)
        foreach (var kvp in LoadedDocuments)
        {
            JsonElement docRoot = kvp.Value;
            if (docRoot.TryGetProperty("is_valid", out JsonElement validProp) && IsMarkedInvalid(validProp))
            {
                string note = null;
                if (docRoot.TryGetProperty("error_note", out JsonElement noteProp) && noteProp.ValueKind == JsonValueKind.String)
                {
                    note = noteProp.GetString();
                }

                string errorMsg = !string.IsNullOrWhiteSpace(note)
                    ? note
                    : $"Giấy tờ '{kvp.Key}' không hợp lệ theo quy định biên giới.";

                if (!DiscrepancyErrors.Contains(errorMsg))
                {
                    AddDiscrepancy(errorMsg);
                }
            }
        }

        // Cho phép từng ngày bổ sung luật kiểm tra riêng qua DayXLevel.OnValidateNpc(...)
        int countBeforeLevelRules = DiscrepancyErrors.Count;
        ActiveLevel?.OnValidateNpc(this, DiscrepancyErrors);
        if (DiscrepancyErrors.Count > countBeforeLevelRules)
        {
            IsCurrentNPCValid = false;
        }

        PrintValidationSummary();
    }

    /// <summary>
    /// So sánh texture NPC đứng quầy với ảnh Avatar trên Hộ chiếu bằng tên nhân vật chuẩn hóa
    /// (ví dụ: "ragnar_bloodtusk.png" vs "julian_thorne_avatar.png" -> true = lệch ảnh).
    /// </summary>
    public static bool IsPortraitTextureMismatch(Texture2D npcTexture, Texture2D avatarTexture)
    {
        string npcKey = ExtractCharacterKey(npcTexture);
        string avatarKey = ExtractCharacterKey(avatarTexture);

        if (string.IsNullOrEmpty(npcKey) || string.IsNullOrEmpty(avatarKey))
            return false;

        // Bỏ qua nếu avatar dùng ảnh fallback toàn trang passport.png
        if (avatarKey == "passport")
            return false;

        return !string.Equals(npcKey, avatarKey, StringComparison.OrdinalIgnoreCase);
    }

    public static string ExtractCharacterKey(Texture2D tex)
    {
        string path = tex?.ResourcePath;
        if (string.IsNullOrWhiteSpace(path))
            return "";

        string baseName = Path.GetFileNameWithoutExtension(path).Trim().ToLowerInvariant();
        if (baseName.EndsWith("_avatar"))
            baseName = baseName.Substring(0, baseName.Length - "_avatar".Length);
        return baseName;
    }

    private static bool IsMarkedInvalid(JsonElement validProp)
    {
        if (validProp.ValueKind == JsonValueKind.False)
            return true;

        if (validProp.ValueKind == JsonValueKind.String)
            return string.Equals(validProp.GetString()?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

        return false;
    }
    
    private void AddDiscrepancy(string errorMsg)
    {
        IsCurrentNPCValid = false;
        DiscrepancyErrors.Add(errorMsg);
    }
    
    private void PrintValidationSummary()
    {
        GD.Print("==================================================");
        GD.Print($"[KẾT QUẢ ĐỐI CHIẾU CHÉO - NPC: {CurrentPassport?.Name ?? "Unknown"}]");
        if (IsCurrentNPCValid)
        {
            GD.Print("=> TRẠNG THÁI: HỢP LỆ 100% (Quyết định đúng: APPROVE)");
        }
        else
        {
            GD.Print($"=> TRẠNG THÁI: KHÔNG HỢP LỆ - Phát hiện {DiscrepancyErrors.Count} lỗi (Quyết định đúng: DENIED):");
            foreach (var err in DiscrepancyErrors)
            {
                GD.Print($"   - [LỖI]: {err}");
            }
        }
        GD.Print("==================================================");
    }
    
    /// <summary>
    /// Bước 1: Ghi nhận con dấu khi dập lên Hộ chiếu (Approve = true, Denied = false).
    /// </summary>
    public void OnPassportStamped(bool isApprovedStamp)
    {
        PlayerStampDecision = isApprovedStamp;
        GD.Print($"[GameManager]: Đã đóng dấu {(isApprovedStamp ? "APPROVE" : "DENIED")} lên Hộ chiếu.");
        GD.Print("[GameManager]: Giấy tờ vẫn còn trên bàn. Hãy trả lại giấy tờ cho NPC để kết thúc lượt kiểm tra!");
    }
    
    /// <summary>
    /// Bước 2: Kích hoạt khi trả giấy tờ cho NPC (kéo thả hoặc nhấn nút trả).
    /// </summary>
    public void ReturnDocumentsToNPC()
    {
        if (_hasReturnedCurrentNpc)
            return;
        _hasReturnedCurrentNpc = true;

        // Dự phòng: Nếu chưa ghi nhận PlayerStampDecision, kiểm tra xem Hộ chiếu đã có dấu hay chưa
        bool isApproved = PlayerStampDecision ?? false;
        GD.Print($"[GameManager]: Thực hiện ReturnDocumentsToNPC với PlayerStampDecision = {PlayerStampDecision}");
        
        bool wasCorrect = isApproved == IsCurrentNPCValid;
        DayManager.RecordNpcProcessed(wasCorrect);
        ActiveLevel?.OnNpcProcessed(this, _currentNpcIndex, isApproved, wasCorrect);

        if (wasCorrect)
        {
            GD.Print("🎉 [PHÁN QUYẾT CHÍNH XÁC]: Bạn đã xử lý đúng quy định biên giới!");
        }
        else
        {
            string reason = DiscrepancyErrors.Count > 0 ? string.Join(" | ", DiscrepancyErrors) : "Hồ sơ hợp lệ nhưng bị từ chối.";
            GD.PrintErr($"🚨 [VI PHẠM QUY ĐỊNH - CITATION]: Xử lý sai! Lý do: {reason}");
            _citationPrinter?.PrintCitation(reason);
        }
        
        if (_npcBoothController != null)
        {
            _npcBoothController.TakeDocumentsAndExit(isApproved);
        }
        else
        {
            GD.PrintErr("[GameManager]: Không tìm thấy tham chiếu _npcBoothController!");
        }
    }

    /// <summary>
    /// Hàm này được gọi bởi NPCBooth khi NPC hiện tại đã rời khỏi màn hình hoàn toàn
    /// </summary>
    public void OnNPCFinishedExit()
    {
        GD.Print("[GameManager]: Bắt đầu chờ 3 giây trước khi gọi NPC tiếp theo...");
        _nextNpcTimer.Start();
    }
}