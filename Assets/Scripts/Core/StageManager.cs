using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 스테이지 진행 관리 (v0.2)
///
/// 한 런 = 3 스테이지, 타입 점진 개방:
///   Stage 1: 목표 45점, 기본골드 2, [Blade, Shield, Leaf] 3종
///   Stage 2: 목표 85점, 기본골드 1, [+ Scroll] 4종
///   Stage 3: 목표 110점, 기본골드 0, [+ Coin, Crystal] 6종 전부
///
/// 흐름: Stage → (클리어 시) 골드 정산 → 상점 → 해금 연출 → 다음 Stage
///        (실패 시) Game Over
///
/// TypeScript 비유:
/// const unlockedTypes: Record<number, CardSymbol[]> = {
///   0: ['Blade','Shield','Leaf'],
///   1: ['Blade','Shield','Leaf','Scroll','Coin'],
///   2: ['Blade','Shield','Leaf','Scroll','Coin','Crystal'],
/// };
/// </summary>
public class StageManager : MonoBehaviour
{
    public static StageManager Instance { get; private set; }

    // === 스테이지 설정 ===
    [Serializable]
    public struct StageConfig
    {
        public int targetScore;
        public int baseGold;
    }

    [Header("스테이지 구성")]
    [SerializeField] private StageConfig[] stages = new StageConfig[]
    {
        new StageConfig { targetScore = 45, baseGold = 5 },
        new StageConfig { targetScore = 85, baseGold = 8 },
        new StageConfig { targetScore = 110, baseGold = 12 },
    };

    // Stage별 해금 타입 정의
    private static readonly Dictionary<int, CardSymbol[]> stageUnlocks = new Dictionary<int, CardSymbol[]>
    {
        { 0, new[] { CardSymbol.Blade, CardSymbol.Shield, CardSymbol.Leaf } },
        { 1, new[] { CardSymbol.Blade, CardSymbol.Shield, CardSymbol.Leaf, CardSymbol.Scroll } },
        { 2, new[] { CardSymbol.Blade, CardSymbol.Shield, CardSymbol.Leaf, CardSymbol.Scroll, CardSymbol.Coin, CardSymbol.Crystal } },
    };

    // Stage 전환 시 새로 해금되는 타입 설명
    private struct UnlockEntry
    {
        public CardSymbol symbol;
        public string name;
        public string description;
        public Color bgColor;
    }

    private static readonly Dictionary<int, UnlockEntry[]> newUnlocksByStage = new Dictionary<int, UnlockEntry[]>
    {
        { 1, new[] {
            new UnlockEntry {
                symbol = CardSymbol.Scroll,
                name = "두루마리",
                description = "퇴장 시 덱 탑 2장 확인",
                bgColor = new Color(0.95f, 0.77f, 0.06f)   // 노란색
            },
        }},
        { 2, new[] {
            new UnlockEntry {
                symbol = CardSymbol.Coin,
                name = "동전",
                description = "퇴장 시 골드 +3",
                bgColor = new Color(0.85f, 0.65f, 0.13f)   // 금색
            },
            new UnlockEntry {
                symbol = CardSymbol.Crystal,
                name = "수정",
                description = "퇴장 시 최종 점수 \u00D71.5배!",
                bgColor = new Color(0.61f, 0.35f, 0.71f)   // 보라색
            },
        }},
    };

    // 초기 덱 카드는 런타임 생성 (Inspector 의존 제거)

    // === 상태 ===
    public int CurrentStageIndex { get; private set; } = 0;
    public int TotalStages => stages.Length;
    public StageConfig CurrentStage => stages[Mathf.Clamp(CurrentStageIndex, 0, stages.Length - 1)];
    public bool IsLastStage => CurrentStageIndex >= stages.Length - 1;

    // 해금 패널 참조 (중복 생성 방지)
    private GameObject unlockCanvas;

    // === 이벤트 ===
    public event Action<int> OnStageStart;
    public event Action<int, int> OnStageClear;
    public event Action OnGameOver;
    public event Action OnRunComplete;
    public event Action OnShopOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ============================================================
    // 타입 해금
    // ============================================================

    public CardSymbol[] GetUnlockedTypes(int stageIndex)
    {
        int clamped = Mathf.Clamp(stageIndex, 0, stageUnlocks.Count - 1);
        return stageUnlocks[clamped];
    }

    public CardSymbol[] CurrentUnlockedTypes => GetUnlockedTypes(CurrentStageIndex);

    // ============================================================
    // 런 시작
    // ============================================================

    public void StartNewRun()
    {
        CurrentStageIndex = 0;
        GameManager.Instance.Gold = 0;
        if (RelicManager.Instance != null)
            RelicManager.Instance.ResetForNewRun();

        BuildInitialDeck();
        // bonusPoints는 런 전체 영구 유지 — 리셋 없음
        // (새 런은 BuildInitialDeck에서 fresh CardData 인스턴스 생성)

        Debug.Log("[StageManager] === 새 런 시작 ===");
        StartCurrentStage();
    }

    private void BuildInitialDeck()
    {
        if (DeckManager.Instance == null) return;

        List<CardData> initialDeck = new List<CardData>();

        for (int i = 0; i < 4; i++)
            initialDeck.Add(MakeDeckCard("swordsman", "검사", CardSymbol.Blade,
                ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 4, "같은 행 ♠ 1개당 4점"));

        for (int i = 0; i < 4; i++)
            initialDeck.Add(MakeDeckCard("shieldman", "방패병", CardSymbol.Shield,
                ScoringType.CROSS_COUNT, CardSymbol.Shield, 2, "행+열 카드당 2점"));

        for (int i = 0; i < 4; i++)
            initialDeck.Add(MakeDeckCard("farmer", "농부", CardSymbol.Leaf,
                ScoringType.ACCUMULATOR, CardSymbol.Leaf, 2, "존재 턴당 2점"));

        DeckManager.Instance.CardPool.Clear();
        DeckManager.Instance.CardPool.AddRange(initialDeck);

        Debug.Log($"[StageManager] 초기 덱 구성: {initialDeck.Count}장 (Blade×4, Shield×4, Leaf×4)");
    }

    private static CardData MakeDeckCard(string id, string name, CardSymbol symbol,
        ScoringType scoring, CardSymbol target, int points, string desc)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = 0;
        card.scoringType = scoring;
        card.scoringTargetSymbol = target;
        card.pointsPerUnit = points;
        card.description = desc;
        card.name = $"Deck_{id}";
        return card;
    }

    // ============================================================
    // 스테이지 시작 — 새 타입이 있으면 해금 연출 후 라운드 시작
    // ============================================================

    public void StartCurrentStage()
    {
        StageConfig config = CurrentStage;

        Debug.Log($"[StageManager] Stage {CurrentStageIndex + 1}/{TotalStages} 시작 — 목표: {config.targetScore}점, 기본골드: {config.baseGold}");

        GameManager.Instance.SetTargetScore(config.targetScore);
        OnStageStart?.Invoke(CurrentStageIndex);

        // 새 해금 타입이 있으면 연출 패널 표시, 없으면 바로 시작
        if (newUnlocksByStage.ContainsKey(CurrentStageIndex))
        {
            ShowUnlockPanel(newUnlocksByStage[CurrentStageIndex]);
        }
        else
        {
            GameManager.Instance.StartRound();
        }
    }

    // ============================================================
    // 라운드 결과 처리
    // ============================================================

    public void ProcessRoundResult(bool isClear, int finalScore)
    {
        if (!isClear)
        {
            Debug.Log("[StageManager] === GAME OVER ===");
            WriteBalanceLog(false, finalScore, CurrentStage, 0, 0, 0);
            OnGameOver?.Invoke();
            return;
        }

        StageConfig config = CurrentStage;
        int overScore = Mathf.Max(0, finalScore - config.targetScore);
        int convertedGold = Mathf.FloorToInt(overScore / 3f); // 초과 3점 = 1골드
        int earnedGold = config.baseGold + convertedGold;
        GameManager.Instance.Gold += earnedGold;

        Debug.Log($"[StageManager] Stage {CurrentStageIndex + 1} 클리어!");
        Debug.Log($"  초과 점수: {overScore} ÷ 3 = {convertedGold}G + 기본골드: {config.baseGold} = {earnedGold}G");
        Debug.Log($"  총 골드: {GameManager.Instance.Gold}G");

        // 밸런싱 로그
        WriteBalanceLog(true, finalScore, config, overScore, convertedGold, earnedGold);

        OnStageClear?.Invoke(earnedGold, GameManager.Instance.Gold);

        if (IsLastStage)
        {
            Debug.Log("[StageManager] === RUN COMPLETE! ===");
            OnRunComplete?.Invoke();
        }
        else
        {
            OnShopOpen?.Invoke();
        }
    }

    public void AdvanceToNextStage()
    {
        CurrentStageIndex++;
        Debug.Log($"[StageManager] 다음 스테이지로 진행: Stage {CurrentStageIndex + 1}");
        StartCurrentStage();
    }

    // ============================================================
    // 밸런싱 로그
    // ============================================================

    private void WriteBalanceLog(bool isClear, int finalScore, StageConfig config,
        int overScore, int convertedGold, int earnedGold)
    {
        GameManager gm = GameManager.Instance;
        int stage = CurrentStageIndex + 1;
        int deckSize = DeckManager.Instance != null ? DeckManager.Instance.CardPool.Count : 0;
        int exitCount = gm.ExitCountThisRound;
        int maxChain = gm.MaxChainThisRound;

        string relicNames = "없음";
        if (RelicManager.Instance != null && RelicManager.Instance.OwnedRelics.Count > 0)
        {
            List<string> names = new List<string>();
            foreach (RelicData r in RelicManager.Instance.OwnedRelics)
                names.Add(r.relicName);
            relicNames = string.Join(", ", names);
        }

        string result = isClear ? "CLEAR" : "FAIL";

        // 콘솔 로그
        Debug.Log($"[BALANCE] === Stage {stage} {result} ===");
        Debug.Log($"[BALANCE] 점수: {finalScore}/{config.targetScore} (초과: {overScore})");
        Debug.Log($"[BALANCE] 골드: 기본 {config.baseGold} + 변환 {convertedGold} = {earnedGold}");
        Debug.Log($"[BALANCE] 퇴장 횟수: {exitCount}");
        Debug.Log($"[BALANCE] 덱 크기: {deckSize}");
        Debug.Log($"[BALANCE] 연쇄 최대: {maxChain}");
        Debug.Log($"[BALANCE] 유물: {relicNames}");

        // 파일 로그
        try
        {
            string path = Path.Combine(Application.persistentDataPath, "balance_log.txt");
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string line = $"[{timestamp}] Stage{stage} {result} | " +
                $"Score:{finalScore}/{config.targetScore} Excess:{overScore} | " +
                $"Gold:+{earnedGold}(base{config.baseGold}+conv{convertedGold}) | " +
                $"Exits:{exitCount} MaxChain:{maxChain} Deck:{deckSize} | " +
                $"Relics:{relicNames}\n";
            File.AppendAllText(path, line);
            Debug.Log($"[BALANCE] 로그 저장: {path}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[BALANCE] 로그 저장 실패: {e.Message}");
        }
    }

    // ============================================================
    // 해금 연출 패널 (코드로 동적 생성)
    // ============================================================

    private void ShowUnlockPanel(UnlockEntry[] entries)
    {
        if (unlockCanvas != null) Destroy(unlockCanvas);

        bool isFinal = CurrentStageIndex >= TotalStages - 1;
        string title = isFinal ? "최종 타입 해금!" : "새로운 타입 해금!";

        Debug.Log($"[StageManager] 해금 연출: {title} ({entries.Length}종)");

        // === Canvas ===
        unlockCanvas = new GameObject("UnlockCanvas");
        Canvas canvas = unlockCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250; // Shop(200) 위, Flash(300) 아래

        CanvasScaler scaler = unlockCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        unlockCanvas.AddComponent<GraphicRaycaster>();

        // === 배경 오버레이 (반투명 검정) ===
        GameObject bg = MakeRect(unlockCanvas.transform, "Background");
        RectTransform bgRect = bg.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0.05f, 0.07f, 0.12f, 0.92f);

        // === 중앙 컨테이너 ===
        // 카드 수에 따라 높이 계산: 제목(80) + 카드(140 × n) + 간격(20 × n) + 버튼(100) + 여백(80)
        float panelHeight = 80 + entries.Length * 160 + 100 + 80;

        GameObject panel = MakeRect(bg.transform, "Panel");
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(800, panelHeight);

        // === 제목 ===
        float yOffset = panelHeight * 0.5f - 50;
        MakeLabel(panel.transform, "Title",
            new Vector2(0, yOffset), new Vector2(700, 60),
            title, 34, Color.white);

        // === 해금 카드 목록 ===
        yOffset -= 80;
        for (int i = 0; i < entries.Length; i++)
        {
            CreateUnlockCard(panel.transform, entries[i], yOffset);
            yOffset -= 160;
        }

        // === 확인 버튼 ===
        yOffset -= 20;
        GameObject btnObj = MakeRect(panel.transform, "ConfirmBtn");
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = new Vector2(0, yOffset);
        btnRect.sizeDelta = new Vector2(280, 65);

        Image btnBg = btnObj.AddComponent<Image>();
        btnBg.color = new Color(0.2f, 0.55f, 0.85f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnBg;
        btn.onClick.AddListener(OnUnlockConfirm);

        // 버튼 라벨
        GameObject btnLabel = MakeRect(btnObj.transform, "Label");
        RectTransform lblRect = btnLabel.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = Vector2.zero;
        lblRect.offsetMax = Vector2.zero;

        TextMeshProUGUI lblTmp = btnLabel.AddComponent<TextMeshProUGUI>();
        ApplyFont(lblTmp);
        lblTmp.text = "확인";
        lblTmp.fontSize = 26;
        lblTmp.alignment = TextAlignmentOptions.Center;
        lblTmp.color = Color.white;

        Canvas.ForceUpdateCanvases();
    }

    /// <summary>
    /// 해금 카드 1개 생성 — 아이콘 + 이름 + 설명 + 컬러 배경
    /// </summary>
    private void CreateUnlockCard(Transform parent, UnlockEntry entry, float yPos)
    {
        // 카드 배경 (컬러)
        GameObject card = MakeRect(parent, $"Unlock_{entry.symbol}");
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = new Vector2(0, yPos);
        cardRect.sizeDelta = new Vector2(700, 130);

        Image cardBg = card.AddComponent<Image>();
        cardBg.color = new Color(entry.bgColor.r * 0.35f, entry.bgColor.g * 0.35f, entry.bgColor.b * 0.35f, 0.95f);

        // 좌측: 심볼 아이콘 (밝은 원형 배경 + 글리프)
        GameObject iconBg = MakeRect(card.transform, "IconBg");
        RectTransform iconRect = iconBg.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0, 0.5f);
        iconRect.anchorMax = new Vector2(0, 0.5f);
        iconRect.pivot = new Vector2(0, 0.5f);
        iconRect.anchoredPosition = new Vector2(20, 0);
        iconRect.sizeDelta = new Vector2(90, 90);

        Image iconImg = iconBg.AddComponent<Image>();
        iconImg.color = new Color(entry.bgColor.r, entry.bgColor.g, entry.bgColor.b, 0.7f);

        // 글리프
        string glyph = CardSymbolUtil.GetGlyph(entry.symbol);
        MakeLabel(iconBg.transform, "Glyph",
            Vector2.zero, new Vector2(90, 90),
            glyph, 40, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

        // 우측: 이름 + 설명
        MakeLabel(card.transform, "Name",
            new Vector2(130, 15), new Vector2(520, 40),
            entry.name, 26, Color.white,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f));

        MakeLabel(card.transform, "Desc",
            new Vector2(130, -25), new Vector2(520, 36),
            entry.description, 20,
            new Color(1f, 0.92f, 0.6f),
            new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            TextAlignmentOptions.Left);
    }

    /// <summary>확인 버튼 클릭 → 패널 제거 → 라운드 시작</summary>
    private void OnUnlockConfirm()
    {
        Debug.Log("[StageManager] 해금 연출 확인 → 라운드 시작");

        if (unlockCanvas != null)
        {
            Destroy(unlockCanvas);
            unlockCanvas = null;
        }

        GameManager.Instance.StartRound();
    }

    // ============================================================
    // UI 유틸리티 — ShopManager와 동일한 안전 패턴
    // ============================================================

    /// <summary>RectTransform 먼저 생성 후 parent에 부착</summary>
    private static GameObject MakeRect(Transform parent, string name)
    {
        GameObject obj = new GameObject(name);
        obj.AddComponent<RectTransform>();
        obj.transform.SetParent(parent, false);
        return obj;
    }

    /// <summary>
    /// 텍스트 라벨 생성 (기본: top-center 앵커, center 정렬)
    /// </summary>
    private TextMeshProUGUI MakeLabel(Transform parent, string name,
        Vector2 position, Vector2 size, string text, float fontSize, Color color,
        Vector2? anchor = null, Vector2? pivot = null,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        Vector2 a = anchor ?? new Vector2(0.5f, 1);
        Vector2 p = pivot ?? new Vector2(0.5f, 1);

        GameObject obj = MakeRect(parent, name);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = a;
        rect.anchorMax = a;
        rect.pivot = p;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        ApplyFont(tmp);
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;

        return tmp;
    }

    /// <summary>GridManager에서 한글 폰트 가져와 적용</summary>
    private static void ApplyFont(TextMeshProUGUI tmp)
    {
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
    }
}
