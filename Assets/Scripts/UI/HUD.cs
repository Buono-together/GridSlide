using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Canvas + UI 요소를 전부 코드로 동적 생성하는 HUD
/// 프리팹/Inspector 연결 불필요 — GameManager가 자동으로 찾거나 생성
///
/// 레이아웃:
/// ┌─────────────────────────────────────────────────┐
/// │  Score 15/30    Phase: Slide    Turn 3/6        │  ← 상단 바
/// │            화살표를 클릭하여 밀어넣으세요            │
/// └─────────────────────────────────────────────────┘
/// ┌──────────────┐
/// │  Next Card   │
/// │  Knight      │  ← 좌측 드로우 카드 패널
/// │  Blade       │
/// │  Row Blade×3 │
/// └──────────────┘
///                          [그리드]
///
///              [다시하기]  ← 라운드 끝에만 표시
/// </summary>
public class HUD : MonoBehaviour
{
    // 한글 폰트 (GridManager에서 공유)
    private TMP_FontAsset hudFont;

    // 상단 바 텍스트
    private TextMeshProUGUI scoreText;
    private TextMeshProUGUI turnText;
    private TextMeshProUGUI phaseText;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI stageGoldText;

    // 퇴장 효과 누적 패널
    private TextMeshProUGUI exitSummaryText;

    // 보유 유물 표시
    private TextMeshProUGUI relicText;

    // 드로우 카드 패널 (하단)
    private GameObject drawCardPanel;
    private Image drawCardBg;
    private TextMeshProUGUI drawCardTitle;
    private TextMeshProUGUI drawCardName;
    private TextMeshProUGUI drawCardSymbol;
    private TextMeshProUGUI drawCardCondition;
    // 2번째 카드 (그 다음)
    private TextMeshProUGUI nextCardLabel;
    private TextMeshProUGUI nextCardName;

    // 스킵 버튼
    private Button skipButton;
    private TextMeshProUGUI skipButtonText;

    // 퇴장 효과 텍스트
    private TextMeshProUGUI exitEffectText;

    // 화살표 hover 미리보기
    private TextMeshProUGUI previewText;

    // 결과 + 다시하기
    private GameObject resultPanel;
    private TextMeshProUGUI resultText;
    private Button retryButton;

    private Canvas canvas;

    // ============================================================
    // 라이프사이클
    // ============================================================

    private void Awake()
    {
        CreateCanvasAndUI();

        // 이벤트 구독을 Awake에서 — Start에서 하면 같은 프레임에
        // GameManager.StartRound()가 먼저 실행되어 이벤트를 놓침
        // TypeScript 비유: useEffect 대신 constructor에서 addEventListener
    }

    private void Start()
    {
        // 폰트 적용
        if (GridManager.Instance != null)
        {
            hudFont = GridManager.Instance.GetFont();
            if (hudFont != null) ApplyFontToAll();
        }

        // 이벤트 구독 — Awake 시점에 GameManager.Instance가 없을 수 있으므로
        // Start에서 구독하되, 현재 상태를 수동으로 동기화
        SubscribeEvents();
        SyncCurrentState();
    }

    /// <summary>
    /// GameManager 이벤트 구독
    /// </summary>
    private void SubscribeEvents()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogWarning("[HUD] GameManager를 찾을 수 없음");
            return;
        }

        gm.OnTurnChanged += HandleTurnChanged;
        gm.OnCardRevealed += HandleCardRevealed;
        gm.OnScoreCalculated += HandleScoreCalculated;
        gm.OnRoundEnd += HandleRoundEnd;
        gm.OnStateChanged += HandleStateChanged;
        gm.OnCascadeCard += HandleCascadeCard;
        gm.OnBonusGold += HandleBonusGold;

        // 퇴장 효과 이벤트
        if (ExitEffectManager.Instance != null)
            ExitEffectManager.Instance.OnExitEffect += HandleExitEffect;
    }

    /// <summary>
    /// HUD 생성이 늦어서 놓친 이벤트를 현재 GameManager 상태에서 수동 동기화
    /// TypeScript 비유: 컴포넌트 마운트 후 현재 store 상태를 한 번 읽어오는 것
    /// </summary>
    private void SyncCurrentState()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // 현재 상태 반영
        HandleStateChanged(gm.CurrentState);
        HandleTurnChanged(gm.CurrentTurn, gm.TurnsPerRound);

        // 현재 점수
        if (ScoreCalculator.Instance != null)
        {
            int liveScore = ScoreCalculator.Instance.CalculateTotalScore() + gm.ExitBonus;
            HandleScoreCalculated(liveScore, gm.TargetScore);
        }

        // 현재 공개된 카드가 있으면 표시
        if (gm.CurrentCard != null)
        {
            HandleCardRevealed(gm.CurrentCard);
        }

        UpdateStageGoldText();
    }

    /// <summary>
    /// 로드된 한글 폰트를 모든 UGUI 텍스트에 적용
    /// </summary>
    private void ApplyFontToAll()
    {
        TextMeshProUGUI[] allTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (TextMeshProUGUI t in allTexts)
        {
            t.font = hudFont;
        }
        Debug.Log($"[HUD] 폰트 적용: {hudFont.name} ({allTexts.Length}개 텍스트)");
    }

    private void OnDisable()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        gm.OnTurnChanged -= HandleTurnChanged;
        gm.OnCardRevealed -= HandleCardRevealed;
        gm.OnScoreCalculated -= HandleScoreCalculated;
        gm.OnRoundEnd -= HandleRoundEnd;
        gm.OnStateChanged -= HandleStateChanged;
        gm.OnCascadeCard -= HandleCascadeCard;
        gm.OnBonusGold -= HandleBonusGold;
    }

    // ============================================================
    // Canvas + UI 동적 생성
    // ============================================================

    private void CreateCanvasAndUI()
    {
        // === Canvas ===
        GameObject canvasObj = new GameObject("HUD_Canvas");
        canvasObj.transform.SetParent(transform);
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); // 세로형 모바일
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // ============================================================
        // 상단 바 — Stage | Score | Turn | Gold | Phase
        // ============================================================
        GameObject topBar = CreatePanel(canvasObj.transform, "TopBar",
            new Vector2(0, 1), new Vector2(1, 1),
            new Color(0, 0, 0, 0.7f), 100f);

        // 좌측: Stage 번호
        stageGoldText = CreateText(topBar.transform, "StageGoldText",
            new Vector2(20, -10), new Vector2(280, 30),
            "Stage 1 | Gold 0", 20, TextAlignmentOptions.Left,
            new Color(1f, 0.85f, 0.3f));

        // 중앙: 점수 (크게)
        scoreText = CreateText(topBar.transform, "ScoreText",
            new Vector2(0, -8), new Vector2(400, 34),
            "0 / 45", 24, TextAlignmentOptions.Center, Color.white);
        SetAnchor(scoreText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        // 중앙 아래: 턴
        turnText = CreateText(topBar.transform, "TurnText",
            new Vector2(0, -42), new Vector2(300, 26),
            "Turn 0 / 6", 18, TextAlignmentOptions.Center, new Color(0.75f, 0.75f, 0.8f));
        SetAnchor(turnText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        // 우상단: Phase 라벨 (색상으로 구분)
        phaseText = CreateText(topBar.transform, "PhaseText",
            new Vector2(-20, -10), new Vector2(200, 30),
            "Cascade", 20, TextAlignmentOptions.Right, new Color(0.5f, 0.8f, 1f));
        SetAnchor(phaseText, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1));

        // 우상단 아래: 배율
        CreateText(topBar.transform, "MultText",
            new Vector2(-20, -42), new Vector2(200, 24),
            "", 16, TextAlignmentOptions.Right, new Color(0.8f, 0.6f, 1f));

        // 하단 중앙: 상태 메시지
        statusText = CreateText(topBar.transform, "StatusText",
            new Vector2(0, -72), new Vector2(800, 24),
            "라운드 시작!", 16, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.5f));
        SetAnchor(statusText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        // ============================================================
        // 드로우 카드 패널 (하단 — 2장 미리보기)
        // ============================================================
        drawCardPanel = CreatePanel(canvasObj.transform, "DrawCardPanel",
            new Vector2(0, 0), new Vector2(1, 0),
            new Color(0.12f, 0.14f, 0.2f, 0.92f), 160f);
        RectTransform dcRect = drawCardPanel.GetComponent<RectTransform>();
        dcRect.anchorMin = new Vector2(0, 0);
        dcRect.anchorMax = new Vector2(1, 0);
        dcRect.pivot = new Vector2(0.5f, 0);
        dcRect.anchoredPosition = new Vector2(0, 0);
        dcRect.sizeDelta = new Vector2(0, 160);
        drawCardBg = drawCardPanel.GetComponent<Image>();

        // --- 1번째 카드 (다음) ---
        drawCardTitle = CreateText(drawCardPanel.transform, "Title",
            new Vector2(20, -8), new Vector2(200, 22),
            "다음 카드", 16, TextAlignmentOptions.Left, new Color(0.6f, 0.6f, 0.6f));

        drawCardName = CreateText(drawCardPanel.transform, "CardName",
            new Vector2(20, -32), new Vector2(420, 40),
            "", 32, TextAlignmentOptions.Left, Color.white);

        drawCardSymbol = CreateText(drawCardPanel.transform, "Symbol",
            new Vector2(20, -72), new Vector2(420, 24),
            "", 18, TextAlignmentOptions.Left, new Color(0.8f, 0.8f, 0.8f));

        drawCardCondition = CreateText(drawCardPanel.transform, "Condition",
            new Vector2(20, -98), new Vector2(420, 36),
            "", 18, TextAlignmentOptions.Left, new Color(1f, 0.9f, 0.5f));

        // --- 2번째 카드 (그 다음) --- 우측에 작게
        nextCardLabel = CreateText(drawCardPanel.transform, "NextLabel",
            new Vector2(-220, -8), new Vector2(180, 22),
            "그 다음", 14, TextAlignmentOptions.Left, new Color(0.5f, 0.5f, 0.55f));
        SetAnchor(nextCardLabel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1));

        nextCardName = CreateText(drawCardPanel.transform, "NextCardName",
            new Vector2(-220, -32), new Vector2(180, 60),
            "", 20, TextAlignmentOptions.Left, new Color(1f, 1f, 1f, 0.7f));
        SetAnchor(nextCardName, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1));

        drawCardPanel.SetActive(false);

        // ============================================================
        // SKIP 버튼 (드로우 패널 우하단, 동적 텍스트)
        // ============================================================
        skipButton = CreateButton(canvasObj.transform, "SkipButton",
            new Vector2(-15, 15), new Vector2(200, 50),
            "SKIP", 16, new Color(0.6f, 0.2f, 0.2f));
        RectTransform skipRect = skipButton.GetComponent<RectTransform>();
        skipRect.anchorMin = new Vector2(1, 0);
        skipRect.anchorMax = new Vector2(1, 0);
        skipRect.pivot = new Vector2(1, 0);
        skipButton.onClick.AddListener(OnSkipClicked);
        skipButton.gameObject.SetActive(false);
        // SKIP 버튼 텍스트 참조 저장
        skipButtonText = skipButton.GetComponentInChildren<TextMeshProUGUI>();

        // ============================================================
        // 퇴장 효과 텍스트 (상단 바 바로 아래)
        // ============================================================
        exitEffectText = CreateText(canvasObj.transform, "ExitEffectText",
            new Vector2(0, -115), new Vector2(800, 35),
            "", 20, TextAlignmentOptions.Center, new Color(1f, 0.8f, 0.3f));
        SetAnchor(exitEffectText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        // ============================================================
        // 화살표 hover 미리보기 (상단 바 아래, 퇴장효과 아래)
        // ============================================================
        GameObject previewPanel = CreatePanel(canvasObj.transform, "PreviewPanel",
            new Vector2(0, 1), new Vector2(1, 1),
            new Color(0.15f, 0.2f, 0.3f, 0.85f), 40f);
        RectTransform ppRect = previewPanel.GetComponent<RectTransform>();
        ppRect.anchorMin = new Vector2(0, 1);
        ppRect.anchorMax = new Vector2(1, 1);
        ppRect.offsetMin = new Vector2(0, -155);
        ppRect.offsetMax = new Vector2(0, -115);
        previewPanel.SetActive(true);

        previewText = CreateText(previewPanel.transform, "PreviewText",
            new Vector2(0, -5), new Vector2(900, 30),
            "", 19, TextAlignmentOptions.Center, new Color(0.7f, 0.85f, 1f));
        SetAnchor(previewText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        // ============================================================
        // 퇴장 효과 누적 패널 (우측)
        // ============================================================
        exitSummaryText = CreateText(canvasObj.transform, "ExitSummary",
            new Vector2(-15, -160), new Vector2(280, 200),
            "", 15, TextAlignmentOptions.Right, new Color(0.75f, 0.75f, 0.85f));
        SetAnchor(exitSummaryText, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1));

        // ============================================================
        // 보유 유물 표시 (좌하단)
        // ============================================================
        relicText = CreateText(canvasObj.transform, "RelicText",
            new Vector2(15, 170), new Vector2(350, 140),
            "", 14, TextAlignmentOptions.Left, new Color(0.75f, 0.6f, 1f));
        SetAnchor(relicText, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0));

        // ============================================================
        // 결과 패널 + 다시하기 버튼 (화면 중앙 하단)
        // ============================================================
        resultPanel = CreatePanel(canvasObj.transform, "ResultPanel",
            new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Color(0, 0, 0, 0.85f), 120f);
        RectTransform rpRect = resultPanel.GetComponent<RectTransform>();
        rpRect.pivot = new Vector2(0.5f, 0);
        rpRect.anchoredPosition = new Vector2(0, 30);
        rpRect.sizeDelta = new Vector2(400, 120);

        resultText = CreateText(resultPanel.transform, "ResultText",
            new Vector2(0, -10), new Vector2(380, 40),
            "", 26, TextAlignmentOptions.Center, Color.white);
        SetAnchor(resultText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));

        retryButton = CreateButton(resultPanel.transform, "RetryButton",
            new Vector2(0, -70), new Vector2(180, 42),
            "다시하기", 20, new Color(0.2f, 0.6f, 0.3f));
        SetAnchor(retryButton.GetComponent<RectTransform>(),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));
        retryButton.onClick.AddListener(OnRetryClicked);

        resultPanel.SetActive(false);
    }

    // ============================================================
    // UI 팩토리
    // ============================================================

    private GameObject CreatePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax,
        Color bgColor, float height)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2(0, -height);
        rect.offsetMax = Vector2.zero;

        Image bg = panel.AddComponent<Image>();
        bg.color = bgColor;
        bg.raycastTarget = false;

        return panel;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name,
        Vector2 position, Vector2 size,
        string text, float fontSize, TextAlignmentOptions alignment,
        Color color)
    {
        GameObject textObj = new GameObject(name);
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        // 생성 즉시 폰트 할당 — LiberationSans 경고 방지
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        tmp.richText = true;

        return tmp;
    }

    private Button CreateButton(Transform parent, string name,
        Vector2 position, Vector2 size,
        string label, float fontSize, Color bgColor)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(parent, false);

        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image bg = btnObj.AddComponent<Image>();
        bg.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.highlightedColor = new Color(bgColor.r + 0.1f, bgColor.g + 0.1f, bgColor.b + 0.1f);
        colors.pressedColor = new Color(bgColor.r - 0.1f, bgColor.g - 0.1f, bgColor.b - 0.1f);
        btn.colors = colors;

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = label;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;

        return btn;
    }

    private void SetAnchor(Component comp, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
    {
        RectTransform rect = comp.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
    }

    // ============================================================
    // 이벤트 핸들러
    // ============================================================

    private void HandleTurnChanged(int current, int max)
    {
        if (turnText != null)
            turnText.text = $"Turn {current} / {max}";
    }

    private void HandleCardRevealed(CardData card)
    {
        // 드로우 카드 패널 업데이트
        if (drawCardPanel != null)
        {
            drawCardPanel.SetActive(true);
            Color symColor = CardUI.GetSymbolColor(card.symbol);
            string hex = ColorUtility.ToHtmlStringRGB(symColor);
            string glyph = CardSymbolUtil.GetGlyph(card.symbol);

            if (drawCardTitle != null) drawCardTitle.text = "다음 카드";
            if (drawCardName != null) drawCardName.text = $"<color=#{hex}>{glyph} {card.cardName}</color>";
            if (drawCardSymbol != null) drawCardSymbol.text = CardSymbolUtil.GetKoreanName(card.symbol);

            string desc = !string.IsNullOrEmpty(card.description)
                ? card.description
                : CardSymbolUtil.GenerateDescription(card);
            if (drawCardCondition != null) drawCardCondition.text = desc;

            if (drawCardBg != null)
                drawCardBg.color = new Color(symColor.r * 0.3f, symColor.g * 0.3f, symColor.b * 0.3f, 0.9f);

            // 2번째 카드 표시
            UpdateNextCardPreview();
        }

        if (statusText != null)
            statusText.text = "화살표를 클릭하여 카드를 밀어넣으세요";

        // SKIP 버튼 — 타입별 동적 텍스트
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(true);
            if (skipButtonText != null)
                skipButtonText.text = GetSkipLabel(card.symbol);
        }
    }

    private void HandleScoreCalculated(int total, int target)
    {
        if (scoreText != null)
        {
            string color = total >= target ? "#2ECC71" : "#FFFFFF";
            scoreText.text = $"<color={color}>{total}</color> / {target}";
        }
        UpdateStageGoldText();
    }

    private void UpdateStageGoldText()
    {
        if (stageGoldText == null) return;
        GameManager gm = GameManager.Instance;
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStageIndex + 1 : 1;
        stageGoldText.text = $"Stage {stage} | {gm.Gold}G";
        if (gm.ScoreMultiplier > 1f)
            stageGoldText.text += $" | x{gm.ScoreMultiplier:F1}";

        UpdateRelicDisplay();
    }

    private void UpdateRelicDisplay()
    {
        if (relicText == null || RelicManager.Instance == null) return;
        var relics = RelicManager.Instance.OwnedRelics;
        if (relics.Count == 0) { relicText.text = ""; return; }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("<color=#9B59B6>\u2605 유물</color>");
        foreach (RelicData r in relics)
            sb.AppendLine($"  \u2605 {r.relicName}");
        relicText.text = sb.ToString().TrimEnd();
    }

    private void HandleRoundEnd(bool isClear, int finalScore)
    {
        // 드로우 패널 숨김
        if (drawCardPanel != null) drawCardPanel.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        // 결과 패널 표시
        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            if (resultText != null)
            {
                resultText.text = isClear
                    ? $"<color=#2ECC71>CLEAR!</color>  {finalScore}pts"
                    : $"<color=#E74C3C>FAIL</color>  {finalScore}pts";
            }
        }

        // 클리어 시 골드 정산 과정 표시
        if (isClear && statusText != null && StageManager.Instance != null)
        {
            var config = StageManager.Instance.CurrentStage;
            int overScore = Mathf.Max(0, finalScore - config.targetScore);
            int convertedGold = Mathf.FloorToInt(overScore / 3f);
            int earnedGold = config.baseGold + convertedGold;

            string breakdown = config.baseGold > 0
                ? $"초과 {overScore}점 ÷ 3 = {convertedGold}G + 기본 {config.baseGold}G = <color=#F1C40F>{earnedGold}G</color>"
                : $"초과 {overScore}점 ÷ 3 = <color=#F1C40F>{convertedGold}G</color>";
            statusText.text = breakdown;
        }
        else if (statusText != null)
        {
            statusText.text = "";
        }

        UpdateStageGoldText();
    }

    private void HandleStateChanged(GameState state)
    {
        // Phase 표시
        if (phaseText != null)
        {
            switch (state)
            {
                case GameState.CascadePhase:
                    phaseText.text = "CASCADE";
                    phaseText.color = new Color(0.4f, 0.7f, 1f);   // 파랑
                    break;
                case GameState.WaitingForSlide:
                case GameState.ProcessingSlide:
                    phaseText.text = "SLIDE";
                    phaseText.color = new Color(0.3f, 0.9f, 0.5f);  // 초록
                    break;
                case GameState.BonusTurn:
                    phaseText.text = "BONUS";
                    phaseText.color = new Color(1f, 0.85f, 0.2f);   // 금색
                    break;
                case GameState.ScorePhase:
                    phaseText.text = "SCORE";
                    phaseText.color = new Color(1f, 0.9f, 0.3f);    // 노랑
                    break;
                case GameState.RoundClear:
                    phaseText.text = "CLEAR!";
                    phaseText.color = new Color(0.3f, 1f, 0.5f);
                    break;
                case GameState.RoundFail:
                    phaseText.text = "FAIL";
                    phaseText.color = new Color(1f, 0.3f, 0.3f);
                    break;
                default:
                    phaseText.text = state.ToString();
                    phaseText.color = new Color(0.6f, 0.6f, 0.7f);
                    break;
            }
        }

        switch (state)
        {
            case GameState.RoundStart:
                if (scoreText != null) scoreText.text = $"0 / {GameManager.Instance.TargetScore}";
                if (turnText != null) turnText.text = $"Turn 0 / {GameManager.Instance.TurnsPerRound}";
                if (statusText != null) statusText.text = "라운드 시작!";
                if (exitSummaryText != null) exitSummaryText.text = "";
                if (drawCardPanel != null) drawCardPanel.SetActive(false);
                if (resultPanel != null) resultPanel.SetActive(false);
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                if (exitEffectText != null) exitEffectText.text = "";
                break;

            case GameState.BonusTurn:
                if (statusText != null) statusText.text = "BONUS! 추가 점수 → 골드 | SKIP으로 종료";
                if (skipButton != null) skipButton.gameObject.SetActive(true);
                break;

            case GameState.CascadePhase:
                if (statusText != null) statusText.text = "Cascade — 자동 Slide 중...";
                // 드로우 패널을 Cascade 모드로
                if (drawCardPanel != null)
                {
                    drawCardPanel.SetActive(true);
                    if (drawCardTitle != null) drawCardTitle.text = "CASCADE";
                    if (drawCardName != null) drawCardName.text = "자동 Slide 중...";
                    if (drawCardSymbol != null) drawCardSymbol.text = "";
                    if (drawCardCondition != null) drawCardCondition.text = "";
                    if (drawCardBg != null) drawCardBg.color = new Color(0.15f, 0.15f, 0.2f, 0.9f);
                }
                break;
        }
    }

    private void HandleCascadeCard(CardData card, int index, int total)
    {
        if (scoreText != null)
        {
            int liveScore = ScoreCalculator.Instance.CalculateTotalScore();
            scoreText.text = $"Score {liveScore} / {GameManager.Instance.TargetScore}";
        }

        if (drawCardPanel != null)
        {
            Color symColor = CardUI.GetSymbolColor(card.symbol);
            string hex = ColorUtility.ToHtmlStringRGB(symColor);
            string glyph = CardSymbolUtil.GetGlyph(card.symbol);

            if (drawCardTitle != null) drawCardTitle.text = $"CASCADE ({index+1}/{total})";
            if (drawCardName != null) drawCardName.text = $"<color=#{hex}>{glyph} {card.cardName}</color>";
            if (drawCardSymbol != null) drawCardSymbol.text = "Auto Slide";

            string desc = !string.IsNullOrEmpty(card.description)
                ? card.description
                : CardSymbolUtil.GenerateDescription(card);
            if (drawCardCondition != null) drawCardCondition.text = desc;
        }
    }

    private void OnRetryClicked()
    {
        Debug.Log("[HUD] 다시하기 클릭");
        GameManager.Instance.StartRound();
    }

    private void OnSkipClicked()
    {
        Debug.Log("[HUD] SKIP 클릭");
        if (skipButton != null) skipButton.gameObject.SetActive(false);
        GameManager.Instance.SkipCurrentCard();
    }

    /// <summary>덱에서 2번째 카드(그 다음) 미리보기 갱신</summary>
    private void UpdateNextCardPreview()
    {
        if (nextCardName == null || DeckManager.Instance == null) return;

        List<CardData> peek = DeckManager.Instance.PeekTopCards(1);
        if (peek.Count > 0)
        {
            CardData next = peek[0];
            Color sc = CardUI.GetSymbolColor(next.symbol);
            string hex = ColorUtility.ToHtmlStringRGB(sc);
            string glyph = CardSymbolUtil.GetGlyph(next.symbol);
            if (nextCardLabel != null) nextCardLabel.text = "그 다음";
            nextCardName.text = $"<color=#{hex}>{glyph} {next.cardName}</color>";
        }
        else
        {
            if (nextCardLabel != null) nextCardLabel.text = "";
            nextCardName.text = "";
        }
    }

    /// <summary>SKIP 버튼 동적 라벨</summary>
    private string GetSkipLabel(CardSymbol symbol)
    {
        switch (symbol)
        {
            case CardSymbol.Blade:   return "SKIP \u2192 행 선택 +3";
            case CardSymbol.Shield:  return "SKIP \u2192 십자 잠금";
            case CardSymbol.Crystal: return "SKIP \u2192 \u00D71.5";
            case CardSymbol.Leaf:    return "SKIP \u2192 잎 버프";
            case CardSymbol.Scroll:  return "SKIP \u2192 덱 확인";
            case CardSymbol.Coin:    return "SKIP \u2192 +3골드";
            default:                 return "SKIP";
        }
    }

    private void HandleBonusGold(int gold)
    {
        if (statusText != null)
            statusText.text = $"BONUS! +{gold}G (3점=1G)";
        UpdateStageGoldText();
    }

    private void HandleExitEffect(string effectMsg)
    {
        if (exitEffectText != null)
            exitEffectText.text = effectMsg;

        UpdateExitSummary();
    }

    /// <summary>퇴장 효과 누적 요약 갱신</summary>
    private void UpdateExitSummary()
    {
        if (exitSummaryText == null) return;

        ExitEffectManager eem = ExitEffectManager.Instance;
        if (eem == null) { exitSummaryText.text = ""; return; }

        // 해금된 타입 확인
        HashSet<CardSymbol> unlocked = new HashSet<CardSymbol>();
        if (StageManager.Instance != null)
            unlocked = new HashSet<CardSymbol>(StageManager.Instance.CurrentUnlockedTypes);

        System.Text.StringBuilder sb = new System.Text.StringBuilder();

        if (eem.RoundBladeExitCount > 0 && unlocked.Contains(CardSymbol.Blade))
            sb.AppendLine($"<color=#E74C3C>\u2660</color> Blade: 행 +{eem.RoundBladeBuffPerCard} ({eem.RoundBladeExitCount}회)");
        if (eem.RoundShieldBuffTotal > 0 && unlocked.Contains(CardSymbol.Shield))
            sb.AppendLine($"<color=#3498DB>\u2666</color> Shield: 십자 +{eem.RoundShieldBuffTotal}");
        if (eem.RoundLeafExitCount > 0 && unlocked.Contains(CardSymbol.Leaf))
            sb.AppendLine($"<color=#2ECC71>\u2663</color> Leaf: 영구 +{eem.RoundLeafBuffPerCard} ({eem.RoundLeafExitCount}회)");
        if (unlocked.Contains(CardSymbol.Crystal) && GameManager.Instance.ScoreMultiplier > 1f)
            sb.AppendLine($"<color=#9B59B6>\u25C7</color> Crystal \uBC30\uC728: \u00D7{GameManager.Instance.ScoreMultiplier:F1}");
        if (eem.RoundCoinGoldTotal > 0 && unlocked.Contains(CardSymbol.Coin))
            sb.AppendLine($"<color=#D4A421>\u2665</color> Coin \uACE8\uB4DC: +{eem.RoundCoinGoldTotal}");
        if (eem.RoundScrollCount > 0 && unlocked.Contains(CardSymbol.Scroll))
            sb.AppendLine($"<color=#F1C40F>\u2606</color> Scroll PEEK: {eem.RoundScrollCount}\uD68C");

        // 연쇄 퇴장 표시
        GameManager gm = GameManager.Instance;
        if (gm.ConsecutiveExitCount >= 2)
        {
            string chainColor = gm.ConsecutiveExitCount >= 4 ? "#E74C3C" :
                                gm.ConsecutiveExitCount == 3 ? "#E67E22" : "#F1C40F";
            string glyph = CardSymbolUtil.GetGlyph(gm.ConsecutiveExitType);
            sb.AppendLine($"<color={chainColor}>{glyph} x{gm.ConsecutiveExitCount} CHAIN (x{gm.GetChainMultiplier():F1})</color>");
        }

        exitSummaryText.text = sb.ToString().TrimEnd();
    }

    /// <summary>
    /// 화살표 hover 시 ArrowClickHandler에서 호출 — 미리보기 텍스트 갱신
    /// </summary>
    public void SetPreviewText(string text)
    {
        if (previewText != null)
            previewText.text = text;
    }

    public void ClearPreviewText()
    {
        if (previewText != null)
            previewText.text = "";
    }
}
