using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 상태 (상태 머신)
/// </summary>
public enum GameState
{
    RoundStart,
    CascadePhase,
    WaitingForSlide,
    ProcessingSlide,
    BonusTurn,        // 오버킬: 목표 달성 후 남은 턴 (추가 점수 → 골드)
    ScorePhase,
    RoundClear,
    RoundFail
}

/// <summary>
/// 라운드/턴 흐름을 관리하는 최상위 매니저
///
/// 흐름 (9장 = Cascade 6장 + Slide 3장):
/// RoundStart → CascadePhase(6장 랜덤 진입점 자동 Slide) → [WaitingForSlide → ProcessingSlide] ×3턴
///   → 목표 달성 시 [BonusTurn → ProcessingSlide] ×남은 턴 → RoundClear
///   → 목표 미달 시 ScorePhase → RoundClear/RoundFail
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // === 설정 ===
    [Header("라운드 설정")]
    [SerializeField] private int cascadeCount = 6;
    private int turnsPerRound = 3; // DR-002: Cascade 6 + Slide 3
    [SerializeField] private int targetScore = 30;

    [Header("퇴장 보너스")]
    [SerializeField] private int exitBonusPerCard = 2;

    // === 상태 ===
    public GameState CurrentState { get; private set; } = GameState.RoundStart;
    public int CurrentTurn { get; private set; } = 0;
    public int TurnsPerRound
    {
        get
        {
            int extra = (RelicManager.Instance != null && RelicManager.Instance.HasRelic(RelicType.EXTRA_SLIDE)) ? 1 : 0;
            return turnsPerRound + extra;
        }
    }
    public int CurrentScore { get; private set; } = 0;
    public int TargetScore => targetScore;
    public int ExitBonus { get; private set; } = 0;
    public CardData CurrentCard { get; private set; } = null;

    // v0.2: 골드 + Crystal 배율
    public int Gold { get; set; } = 0;
    public float ScoreMultiplier { get; set; } = 1f;

    // 오버킬 모드
    public bool IsBonusMode { get; private set; } = false;
    private int scoreBeforeSlide = 0;

    // 퇴장 카드 수 카운터 (EXIT_COUNT 스코어링용)
    public int ExitCountThisRound { get; private set; } = 0;

    // 연속 퇴장 보너스
    public CardSymbol ConsecutiveExitType { get; private set; }
    public int ConsecutiveExitCount { get; private set; } = 0;
    public int MaxChainThisRound { get; private set; } = 0;

    // === 이벤트 ===
    public event Action<CardData> OnCardRevealed;
    public event Action<int, int> OnTurnChanged;
    public event Action<int, int> OnScoreCalculated;
    public event Action<bool, int> OnRoundEnd;
    public event Action<GameState> OnStateChanged;
    public event Action<CardData, int, int> OnCascadeCard;
    public event Action<int> OnBonusGold;               // 보너스 턴 골드 획득

    // ============================================================
    // 라이프사이클
    // ============================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        SetupCameraForPortrait();
        EnsureComponentExists<ExitEffectManager>("ExitEffectManager");
        EnsureComponentExists<RelicManager>("RelicManager");
        EnsureComponentExists<StageManager>("StageManager");
        EnsureComponentExists<ShopManager>("ShopManager");
        EnsureComponentExists<SlidePreviewManager>("SlidePreviewManager");
        EnsureHUDExists();

        if (StageManager.Instance != null)
        {
            OnRoundEnd += StageManager.Instance.ProcessRoundResult;
            StageManager.Instance.StartNewRun();
        }
        else
        {
            StartRound();
        }
    }

    public void SetTargetScore(int score) => targetScore = score;

    private void SetupCameraForPortrait()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.orthographicSize = 9f;
        cam.backgroundColor = new Color(0.15f, 0.17f, 0.22f);
    }

    private void EnsureComponentExists<T>(string name) where T : MonoBehaviour
    {
        if (FindAnyObjectByType<T>() != null) return;
        GameObject obj = new GameObject(name);
        obj.AddComponent<T>();
    }

    private void EnsureHUDExists() => EnsureComponentExists<HUD>("HUD");

    // ============================================================
    // 점수 계산 (Crystal 배율 포함 실시간)
    // ============================================================

    private int CalcLiveScore()
    {
        int raw = ScoreCalculator.Instance.CalculateTotalScore() + ExitBonus;
        return Mathf.RoundToInt(raw * ScoreMultiplier);
    }

    // ============================================================
    // 라운드 흐름
    // ============================================================

    public void StartRound()
    {
        SetState(GameState.RoundStart);

        CurrentTurn = 0;
        CurrentScore = 0;
        ExitBonus = 0;
        CurrentCard = null;
        ScoreMultiplier = 1f;
        IsBonusMode = false;
        ExitCountThisRound = 0;
        ConsecutiveExitCount = 0;
        MaxChainThisRound = 0;

        if (ExitEffectManager.Instance != null)
            ExitEffectManager.Instance.ResetRoundStats();
        if (RelicManager.Instance != null)
            RelicManager.Instance.ResetRoundFlags();

        // 덱 카드 런타임 필드 리셋 (turnsOnGrid/evolved만 — bonusPoints는 영구 유지)
        if (DeckManager.Instance != null)
        {
            foreach (CardData card in DeckManager.Instance.CardPool)
            {
                if (card == null) continue;
                card.turnsOnGrid = 0;
                card.evolved = false;
                if (card.scoringType == ScoringType.EVOLUTION && card.cardId == "evo_seed")
                    card.cardName = "씨앗";
            }
        }

        GridManager.Instance.ClearGrid();
        DeckManager.Instance.InitializeDeck();

        Debug.Log($"[GameManager] 라운드 시작 — Cascade {cascadeCount}장(자동 Slide) + Slide {TurnsPerRound}턴(수동), 목표: {targetScore}점");
        StartCoroutine(ExecuteCascadePhase());
    }

    // ============================================================
    // Cascade Phase
    // ============================================================

    /// <summary>
    /// DR-002: Cascade Phase — 랜덤 진입점에서 자동 Slide (밀림/퇴장 발생)
    /// </summary>
    private IEnumerator ExecuteCascadePhase()
    {
        SetState(GameState.CascadePhase);

        // 12개 진입점: 4방향 × GRID_SIZE
        SlideDirection[] directions = { SlideDirection.FromLeft, SlideDirection.FromRight,
                                        SlideDirection.FromTop, SlideDirection.FromBottom };

        for (int i = 0; i < cascadeCount; i++)
        {
            CardData card = DeckManager.Instance.DrawCard();
            if (card == null) break;

            // 랜덤 진입점 선택
            SlideDirection dir = directions[UnityEngine.Random.Range(0, directions.Length)];
            int lineIndex = UnityEngine.Random.Range(0, GridManager.GRID_SIZE);

            card.turnsOnGrid = 0;
            CurrentCard = card; // HUD에서 현재 카드 표시용
            OnCascadeCard?.Invoke(card, i, cascadeCount);

            // 그리드 위 기존 카드 존재 턴 수 증가
            IncrementTurnsOnGrid();

            // 퇴장 카드 확인
            CardData exitedCard = GridManager.Instance.PeekExitCard(dir, lineIndex);

            // 자동 Slide 애니메이션
            yield return StartCoroutine(GridManager.Instance.AnimateSlide(card, dir, lineIndex));

            // 잠금 해제
            GridManager.Instance.ClearLocks();

            // 퇴장 효과 처리
            if (exitedCard != null)
            {
                ExitCountThisRound++;

                if (exitedCard.symbol == ConsecutiveExitType && ConsecutiveExitCount > 0)
                    ConsecutiveExitCount++;
                else
                {
                    ConsecutiveExitType = exitedCard.symbol;
                    ConsecutiveExitCount = 1;
                }
                if (ConsecutiveExitCount > MaxChainThisRound)
                    MaxChainThisRound = ConsecutiveExitCount;

                if (ExitEffectManager.Instance != null)
                    ExitEffectManager.Instance.ProcessExitEffect(exitedCard, dir, lineIndex);

                GridManager.Instance.RecordScores();
                GridManager.Instance.RefreshVisuals();
                GridManager.Instance.AnimateScoreChanges();
            }

            // 점수 갱신
            CurrentScore = CalcLiveScore();
            OnScoreCalculated?.Invoke(CurrentScore, targetScore);

            Debug.Log($"[Cascade] {i+1}/{cascadeCount} — {card.cardName} → {dir} line={lineIndex}" +
                      (exitedCard != null ? $" (퇴장: {exitedCard.cardName})" : ""));

            // 카드 사이 딜레이 — 결과를 구경하는 시간
            if (i < cascadeCount - 1)
                yield return new WaitForSeconds(0.5f);
        }

        CurrentCard = null;

        // 최종 비주얼 동기화
        GridManager.Instance.RefreshVisuals();
        GridManager.Instance.DebugPrintGrid();
        RevealNextCard();
    }

    // ============================================================
    // Slide Phase
    // ============================================================

    private void RevealNextCard()
    {
        CurrentCard = DeckManager.Instance.DrawCard();
        if (CurrentCard == null)
        {
            if (IsBonusMode) FinalizeRoundClear();
            else EnterScorePhase();
            return;
        }

        if (IsBonusMode)
        {
            scoreBeforeSlide = CurrentScore;
            SetState(GameState.BonusTurn);
        }
        else
        {
            SetState(GameState.WaitingForSlide);
        }

        OnCardRevealed?.Invoke(CurrentCard);
        OnTurnChanged?.Invoke(CurrentTurn, TurnsPerRound);
    }

    /// <summary>
    /// 플레이어 슬라이드 실행
    /// </summary>
    public void PlayerSlide(SlideDirection direction, int lineIndex)
    {
        if (CurrentState != GameState.WaitingForSlide && CurrentState != GameState.BonusTurn)
            return;
        if (CurrentCard == null) return;

        if (GridManager.Instance.IsLineLocked(direction, lineIndex))
        {
            Debug.Log($"[GameManager] 잠긴 라인! {direction} line={lineIndex}");
            return;
        }

        bool wasBonusTurn = CurrentState == GameState.BonusTurn;
        SetState(GameState.ProcessingSlide);

        // ClearLocks는 슬라이드 후에 호출 (벽이 작동한 뒤 해제)
        StartCoroutine(ProcessSlideAnimated(CurrentCard, direction, lineIndex, wasBonusTurn));
    }

    private IEnumerator ProcessSlideAnimated(CardData slidCard, SlideDirection direction, int lineIndex, bool wasBonusTurn)
    {
        // 슬라이드 전에 기존 그리드 카드의 존재 턴 수 증가
        // (새 카드는 아직 그리드에 없으므로 영향 없음 → 배치 후 turnsOnGrid=0)
        IncrementTurnsOnGrid();

        // 슬라이드 애니메이션 (데이터 변경 + 비주얼 전환 포함, 잠금 벽 적용)
        CardData exitedCard = GridManager.Instance.PeekExitCard(direction, lineIndex);
        yield return StartCoroutine(GridManager.Instance.AnimateSlide(slidCard, direction, lineIndex));

        // 슬라이드 완료 후 잠금 해제 (유물로 연장 가능)
        if (RelicManager.Instance != null && RelicManager.Instance.ShieldLockExtraTurns > 0)
        {
            RelicManager.Instance.ShieldLockExtraTurns--;
            Debug.Log($"[GameManager] 잠금 연장 유물 — 남은 추가 턴: {RelicManager.Instance.ShieldLockExtraTurns}");
        }
        else
        {
            GridManager.Instance.ClearLocks();
        }

        // 퇴장 효과 + 연쇄 카운터
        bool hasExitEffect = false;
        if (exitedCard != null)
        {
            ExitCountThisRound++;

            // 연속 퇴장 카운터 업데이트
            if (exitedCard.symbol == ConsecutiveExitType && ConsecutiveExitCount > 0)
                ConsecutiveExitCount++;
            else
            {
                ConsecutiveExitType = exitedCard.symbol;
                ConsecutiveExitCount = 1;
            }
            if (ConsecutiveExitCount > MaxChainThisRound)
                MaxChainThisRound = ConsecutiveExitCount;

            if (ExitEffectManager.Instance != null)
            {
                ExitEffectManager.Instance.ProcessExitEffect(exitedCard, direction, lineIndex);
                hasExitEffect = true;
            }

            // 퇴장 효과가 bonusPoints를 변경했으므로 비주얼 갱신
            GridManager.Instance.RecordScores();
            GridManager.Instance.RefreshVisuals();
            GridManager.Instance.AnimateScoreChanges();
        }

        GridManager.Instance.DebugPrintGrid();

        // 턴 진행
        CurrentTurn++;
        OnTurnChanged?.Invoke(CurrentTurn, TurnsPerRound);

        // 점수 갱신
        CurrentScore = CalcLiveScore();
        OnScoreCalculated?.Invoke(CurrentScore, targetScore);

        // 보너스 턴 골드 (초과 2점 = 1골드)
        if (wasBonusTurn)
        {
            int delta = Mathf.Max(0, CurrentScore - scoreBeforeSlide);
            int bonusGold = Mathf.FloorToInt(delta / 3f);
            if (bonusGold > 0)
            {
                Gold += bonusGold;
                OnBonusGold?.Invoke(bonusGold);
            }
        }

        // 오버킬 체크
        if (!IsBonusMode && CurrentScore >= targetScore)
        {
            IsBonusMode = true;
            Debug.Log($"[GameManager] === OVERKILL! 목표 {targetScore} 달성 ({CurrentScore}pts) ===");
        }

        // 퇴장 이펙트 딜레이 후 다음 단계
        if (hasExitEffect)
            yield return new WaitForSeconds(0.5f);

        AdvanceAfterSlide();
    }

    private void AdvanceAfterSlide()
    {
        if (CurrentTurn >= TurnsPerRound)
        {
            if (IsBonusMode)
                FinalizeRoundClear();
            else
                EnterScorePhase();
        }
        else
        {
            RevealNextCard();
        }
    }

    // ============================================================
    // 스킵
    // ============================================================

    public void SkipCurrentCard()
    {
        if (CurrentState != GameState.WaitingForSlide && CurrentState != GameState.BonusTurn)
            return;
        if (CurrentCard == null) return;

        // Blade SKIP: 행 선택 필요 → 행 선택 UI 표시
        if (CurrentCard.symbol == CardSymbol.Blade)
        {
            Debug.Log("[GameManager] Blade SKIP — 행 선택 대기");
            SetState(GameState.ProcessingSlide);
            ShowBladeRowSelection();
            return;
        }

        // 모든 타입: 퇴장 효과 발동 후 다음 카드로 진행
        ProcessSkipWithEffect();
    }

    /// <summary>SKIP 시 퇴장 효과 발동 (Blade 외)</summary>
    private void ProcessSkipWithEffect()
    {
        CardData skippedCard = CurrentCard;
        bool wasBonusTurn = CurrentState == GameState.BonusTurn;
        int scoreBeforeSkip = CurrentScore;
        SetState(GameState.ProcessingSlide);

        // 연쇄 카운터 + 퇴장 수 업데이트
        ExitCountThisRound++;
        if (skippedCard.symbol == ConsecutiveExitType && ConsecutiveExitCount > 0)
            ConsecutiveExitCount++;
        else
        {
            ConsecutiveExitType = skippedCard.symbol;
            ConsecutiveExitCount = 1;
        }
        if (ConsecutiveExitCount > MaxChainThisRound)
            MaxChainThisRound = ConsecutiveExitCount;

        // 퇴장 효과 발동 (중앙 기준)
        if (ExitEffectManager.Instance != null)
            ExitEffectManager.Instance.ProcessExitEffect(skippedCard, SlideDirection.FromLeft, 1);

        // turnsOnGrid 증가
        IncrementTurnsOnGrid();

        CurrentCard = null;
        CurrentTurn++;
        OnTurnChanged?.Invoke(CurrentTurn, TurnsPerRound);

        CurrentScore = CalcLiveScore();
        OnScoreCalculated?.Invoke(CurrentScore, targetScore);

        // 보너스 턴 골드
        if (wasBonusTurn)
        {
            int delta = Mathf.Max(0, CurrentScore - scoreBeforeSkip);
            int bonusGold = Mathf.FloorToInt(delta / 3f);
            if (bonusGold > 0)
            {
                Gold += bonusGold;
                OnBonusGold?.Invoke(bonusGold);
            }
        }

        if (!IsBonusMode && CurrentScore >= targetScore)
        {
            IsBonusMode = true;
            Debug.Log("[GameManager] === OVERKILL (스킵 중 달성) ===");
        }

        // 이펙트 딜레이 후 다음
        StartCoroutine(DelayThenAdvance(0.5f));
    }

    private IEnumerator DelayThenAdvance(float delay)
    {
        yield return new WaitForSeconds(delay);
        AdvanceAfterSlide();
    }

    // ============================================================
    // Blade SKIP — 행 선택 UI
    // ============================================================

    private GameObject bladeRowSelectionUI;

    private void ShowBladeRowSelection()
    {
        if (bladeRowSelectionUI != null) Destroy(bladeRowSelectionUI);

        // Canvas 생성
        bladeRowSelectionUI = new GameObject("BladeRowSelection");
        Canvas canvas = bladeRowSelectionUI.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        UnityEngine.UI.CanvasScaler scaler = bladeRowSelectionUI.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        bladeRowSelectionUI.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        // 반투명 배경 오버레이
        GameObject bgObj = new GameObject("Overlay");
        bgObj.AddComponent<RectTransform>();
        bgObj.transform.SetParent(bladeRowSelectionUI.transform, false);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        UnityEngine.UI.Image bgImg = bgObj.AddComponent<UnityEngine.UI.Image>();
        bgImg.color = new Color(0.05f, 0.05f, 0.1f, 0.85f);
        bgImg.raycastTarget = true; // 뒤쪽 클릭 차단

        // 제목
        CreateBladeUIText(bladeRowSelectionUI.transform, new Vector2(0, 250), new Vector2(600, 60),
            "\u2660 Blade SKIP \u2014 버프할 행을 선택하세요", 28, new Color(1f, 0.4f, 0.3f));

        // 행 1, 2, 3 버튼
        for (int row = 0; row < GridManager.GRID_SIZE; row++)
        {
            int capturedRow = row;
            float yPos = 80 - row * 140;

            // 행 내용 미리보기
            string rowPreview = "";
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData card = GridManager.Instance.GetCard(capturedRow, c);
                if (card != null) rowPreview += CardSymbolUtil.GetGlyph(card.symbol) + card.cardName + " ";
                else rowPreview += "[ ] ";
            }

            // 버튼
            GameObject btnObj = new GameObject($"RowBtn_{row}");
            btnObj.AddComponent<RectTransform>();
            btnObj.transform.SetParent(bladeRowSelectionUI.transform, false);
            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.5f);
            btnRect.anchorMax = new Vector2(0.5f, 0.5f);
            btnRect.anchoredPosition = new Vector2(0, yPos);
            btnRect.sizeDelta = new Vector2(500, 100);

            UnityEngine.UI.Image btnBg = btnObj.AddComponent<UnityEngine.UI.Image>();
            btnBg.color = new Color(0.7f, 0.15f, 0.15f, 0.95f);

            UnityEngine.UI.Button btn = btnObj.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = btnBg;
            btn.onClick.AddListener(() => OnBladeRowSelected(capturedRow));

            // 버튼 내 텍스트
            CreateBladeUIText(btnObj.transform, Vector2.zero, Vector2.zero,
                $"{row + 1}행: {rowPreview.Trim()}", 24, Color.white, true);
        }

        Debug.Log($"[GameManager] Blade 행 선택 UI 표시 완료 — sortingOrder={canvas.sortingOrder}");
    }

    /// <summary>Blade 행 선택 UI용 텍스트 헬퍼</summary>
    private void CreateBladeUIText(Transform parent, Vector2 pos, Vector2 size,
        string text, float fontSize, Color color, bool stretch = false)
    {
        GameObject obj = new GameObject("Text");
        obj.AddComponent<RectTransform>();
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();

        if (stretch)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10, 5);
            rect.offsetMax = new Vector2(-10, -5);
        }
        else
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        TMPro.TextMeshProUGUI tmp = obj.AddComponent<TMPro.TextMeshProUGUI>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
    }

    private void OnBladeRowSelected(int row)
    {
        Debug.Log($"[GameManager] Blade SKIP — {row}행 선택");

        if (bladeRowSelectionUI != null)
        {
            Destroy(bladeRowSelectionUI);
            bladeRowSelectionUI = null;
        }

        CardData skippedCard = CurrentCard;

        // 연쇄/퇴장 카운터
        ExitCountThisRound++;
        if (skippedCard.symbol == ConsecutiveExitType && ConsecutiveExitCount > 0)
            ConsecutiveExitCount++;
        else
        {
            ConsecutiveExitType = skippedCard.symbol;
            ConsecutiveExitCount = 1;
        }
        if (ConsecutiveExitCount > MaxChainThisRound)
            MaxChainThisRound = ConsecutiveExitCount;

        // 선택한 행에 Blade 효과 발동 (direction=FromLeft, lineIndex=선택 행)
        if (ExitEffectManager.Instance != null)
            ExitEffectManager.Instance.ProcessExitEffect(skippedCard, SlideDirection.FromLeft, row);

        IncrementTurnsOnGrid();

        CurrentCard = null;
        CurrentTurn++;
        OnTurnChanged?.Invoke(CurrentTurn, TurnsPerRound);

        CurrentScore = CalcLiveScore();
        OnScoreCalculated?.Invoke(CurrentScore, targetScore);

        if (!IsBonusMode && CurrentScore >= targetScore)
        {
            IsBonusMode = true;
            Debug.Log("[GameManager] === OVERKILL (Blade SKIP 달성) ===");
        }

        StartCoroutine(DelayThenAdvance(0.5f));
    }

    // ============================================================
    // Score Phase / Round End
    // ============================================================

    private void EnterScorePhase()
    {
        SetState(GameState.ScorePhase);

        CurrentScore = CalcLiveScore();

        Debug.Log($"[GameManager] === Score Phase ===");
        Debug.Log($"  총점: {CurrentScore} / 목표: {targetScore} (배율 x{ScoreMultiplier:F1})");
        ScoreCalculator.Instance.DebugPrintScores();
        OnScoreCalculated?.Invoke(CurrentScore, targetScore);

        bool isClear = CurrentScore >= targetScore;
        if (isClear) StartCoroutine(ShowClearEffect());
        SetState(isClear ? GameState.RoundClear : GameState.RoundFail);
        OnRoundEnd?.Invoke(isClear, CurrentScore);
    }

    /// <summary>오버킬/보너스 턴 완료 후 클리어 확정</summary>
    private void FinalizeRoundClear()
    {
        CurrentScore = CalcLiveScore();

        Debug.Log($"[GameManager] === Round Clear (오버킬) === 총점: {CurrentScore}, 골드: {Gold}G");
        OnScoreCalculated?.Invoke(CurrentScore, targetScore);

        StartCoroutine(ShowClearEffect());
        SetState(GameState.RoundClear);
        OnRoundEnd?.Invoke(true, CurrentScore);
    }

    /// <summary>CLEAR! 화면 중앙 큰 텍스트 + 스케일 펄스</summary>
    private IEnumerator ShowClearEffect()
    {
        if (ExitEffectManager.Instance != null)
            ExitEffectManager.Instance.SpawnClearEffect();
        yield break;
    }

    // ============================================================
    // 연속 퇴장 배율
    // ============================================================

    /// <summary>현재 연쇄 배율 반환: 1회=1.0, 2회=1.5, 3회=2.0, 4회+=3.0</summary>
    public float GetChainMultiplier()
    {
        switch (ConsecutiveExitCount)
        {
            case 0: case 1: return 1f;
            case 2: return 1.5f;
            case 3: return 2f;
            default: return 3f;
        }
    }

    // ============================================================
    // 그리드 카드 존재 턴 수 관리
    // ============================================================

    /// <summary>그리드 위 모든 카드의 turnsOnGrid를 1 증가</summary>
    private void IncrementTurnsOnGrid()
    {
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData card = GridManager.Instance.GetCard(r, c);
                if (card != null) card.turnsOnGrid++;
            }
    }

    // ============================================================
    // 상태 전환
    // ============================================================

    private void SetState(GameState newState)
    {
        CurrentState = newState;
        OnStateChanged?.Invoke(newState);
    }
}
