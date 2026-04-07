using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// 카드를 밀어넣는 4방향
/// </summary>
public enum SlideDirection
{
    FromLeft,
    FromRight,
    FromTop,
    FromBottom
}

/// <summary>
/// 3×3 그리드를 관리하는 핵심 매니저
/// 프리팹 없이 코드로 슬롯과 카드를 동적 생성
/// 카드 비율 3:4 (세로가 긴 직사각형)
/// </summary>
public class GridManager : MonoBehaviour
{
    // === Singleton ===
    public static GridManager Instance { get; private set; }

    [Header("그리드 설정")]
    [SerializeField] private float cellSpacingX = 3.2f;    // 가로 간격
    [SerializeField] private float cellSpacingY = 4.0f;     // 세로 간격
    [SerializeField] private Vector2 gridOffset = Vector2.zero;

    [Header("슬롯 비주얼 (3:4 비율)")]
    [SerializeField] private Color slotColor = new Color(0.85f, 0.85f, 0.85f, 0.3f);
    [SerializeField] private float slotWidth = 2.8f;
    [SerializeField] private float slotHeight = 3.6f;

    [Header("카드 비주얼 (3:4 비율, 1.1x)")]
    [SerializeField] private float cardWidth = 2.97f;
    [SerializeField] private float cardHeight = 3.74f;
    [SerializeField] private float fontSize = 5.5f;

    [Header("폰트")]
    [Tooltip("Assets/Fonts/NotoSansKR-Regular.ttf를 드래그하여 할당 (선택사항 — 비워두면 자동 탐색)")]
    [SerializeField] private Font koreanSourceFont;

    // Dynamic TMP 폰트 에셋 (런타임 생성)
    private TMP_FontAsset koreanFont;

    // === 이벤트 ===
    public event Action<CardData> OnCardExited;
    public event Action<CardData, int, int> OnCardPlaced;
    public event Action OnGridChanged;

    // === 내부 상태 ===
    public const int GRID_SIZE = 3;
    private CardData[,] grid = new CardData[GRID_SIZE, GRID_SIZE];

    // Shield 퇴장 효과: 잠긴 칸 (벽 역할 — 움직이지 않음, 1턴 유지)
    private HashSet<Vector2Int> lockedPositions = new HashSet<Vector2Int>();
    private List<GameObject> lockOverlays = new List<GameObject>();
    private Coroutine lockPulseCoroutine;

    // 비주얼 참조
    private GameObject[,] slotObjects = new GameObject[GRID_SIZE, GRID_SIZE];
    private GameObject[,] cardObjects = new GameObject[GRID_SIZE, GRID_SIZE];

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

        // 폰트를 Awake에서 로드 — Start보다 먼저 실행됨
        // GameManager.Start()가 Cascade로 카드를 생성하기 전에
        // 폰트가 준비되어 있어야 함
        LoadFont();
    }

    private void Start()
    {
        CreateGridVisuals();
    }

    /// <summary>
    /// 한글 폰트 로드 — Assets/Fonts/NotoSansKR-Regular.ttf를 Dynamic 모드로 런타임 생성
    /// Font Asset Creator 불필요 — 한글 글리프가 필요할 때 자동으로 아틀라스에 추가됨
    ///
    /// TypeScript 비유:
    /// const font = new FontFace("NotoSansKR", "url(/fonts/NotoSansKR-Regular.ttf)");
    /// await font.load();  // 브라우저가 필요한 글리프를 자동 래스터라이즈
    /// </summary>
    private void LoadFont()
    {
        // 1순위: Inspector에서 할당된 .ttf 파일 (가장 확실한 방법)
        // Unity는 Assets/Fonts/*.ttf를 Font 에셋으로 임포트하므로
        // Inspector에서 NotoSansKR-Regular.ttf를 드래그하면 됨
        Font notoFont = koreanSourceFont;

        // 2순위: Inspector 미할당 시 OS 폰트로 시도
        if (notoFont == null)
        {
            notoFont = Font.CreateDynamicFontFromOSFont("NotoSansKR-Regular", 16);
        }

        if (notoFont == null)
        {
            // macOS 시스템 한글 폰트 폴백
            string[] fallbacks = { "AppleSDGothicNeo-Regular", "AppleGothic" };
            foreach (string name in fallbacks)
            {
                notoFont = Font.CreateDynamicFontFromOSFont(name, 16);
                if (notoFont != null)
                {
                    Debug.Log($"[GridManager] OS 폰트 사용: {name}");
                    break;
                }
            }
        }

        // Font → TMP_FontAsset (Dynamic 모드, 큰 아틀라스)
        if (notoFont != null)
        {
            // 아틀라스를 충분히 크게 (2048×2048), Dynamic 모드로 생성
            // 작은 아틀라스로 시작하면 글리프가 들어갈 공간이 부족하여 □로 표시됨
            koreanFont = TMP_FontAsset.CreateFontAsset(
                notoFont,
                64,           // sampling point size (높을수록 선명)
                6,            // atlas padding
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                4096,         // atlas width (큰 아틀라스 = 선명한 SDF)
                4096,         // atlas height
                AtlasPopulationMode.Dynamic
            );

            if (koreanFont != null)
            {
                koreanFont.name = "NotoSansKR Dynamic";
                koreanFont.isMultiAtlasTexturesEnabled = true;

                string preload =
                    "검방정엽서금기사학자상인수호자현자농부마법사연금술사은행가용" +
                    "같은줄열종류당옆카드개점다양그리드내성장골드기본" +
                    "밀어넣을화살표클릭하여으세요자동배치중" +
                    "라운드시작결과실패클리어다시하기목표현재남은턴점수" +
                    "퇴장행버프칸잠금총배율영구인접덱탑확교환" +
                    "상구매제거유물음스킵건너뛰기" +
                    "0123456789/.×xGStageTurnScorePhase";
                koreanFont.TryAddCharacters(preload);

                // TMP 기본 폰트로 등록 — AddComponent<TMP>() 시 자동 적용
                // 이러면 LiberationSans 경고가 사라짐
                TMP_Settings.defaultFontAsset = koreanFont;

                Debug.Log($"[GridManager] Dynamic TMP 폰트를 TMP 기본 폰트로 등록 완료");
                return;
            }
        }

        // 최종 폴백: TMP 기본 폰트
        koreanFont = TMP_Settings.defaultFontAsset;
        if (koreanFont != null)
        {
            Debug.Log($"[GridManager] TMP 기본 폰트 사용: {koreanFont.name}");
        }
        else
        {
            Debug.LogWarning("[GridManager] 폰트를 찾을 수 없음");
        }
    }

    /// <summary>
    /// 로드된 폰트를 외부에서 가져갈 수 있도록 공개 (HUD 등에서 사용)
    /// </summary>
    public TMP_FontAsset GetFont() => koreanFont;

    // ============================================================
    // 그리드 비주얼 생성
    // ============================================================

    private void CreateGridVisuals()
    {
        // 그리드 외곽선
        CreateGridOutline();

        for (int row = 0; row < GRID_SIZE; row++)
        {
            for (int col = 0; col < GRID_SIZE; col++)
            {
                Vector3 pos = GridToWorldPosition(row, col);
                slotObjects[row, col] = CreateSlot(pos, row, col);
            }
        }
        Debug.Log("[GridManager] 3×3 그리드 생성 완료 (3:4 비율)");
    }

    /// <summary>그리드 전체를 감싸는 외곽선</summary>
    private void CreateGridOutline()
    {
        Vector3 topLeft = GridToWorldPosition(0, 0);
        Vector3 bottomRight = GridToWorldPosition(GRID_SIZE - 1, GRID_SIZE - 1);
        Vector3 center = (topLeft + bottomRight) / 2f;

        float totalW = (GRID_SIZE - 1) * cellSpacingX + slotWidth + 0.4f;
        float totalH = (GRID_SIZE - 1) * cellSpacingY + slotHeight + 0.4f;
        float thick = 0.08f;
        Color outlineColor = new Color(0.5f, 0.5f, 0.55f, 0.6f);

        CreateWorldEdge("GridOutline_T", center + new Vector3(0, totalH / 2, 0), totalW, thick, outlineColor);
        CreateWorldEdge("GridOutline_B", center - new Vector3(0, totalH / 2, 0), totalW, thick, outlineColor);
        CreateWorldEdge("GridOutline_L", center - new Vector3(totalW / 2, 0, 0), thick, totalH, outlineColor);
        CreateWorldEdge("GridOutline_R", center + new Vector3(totalW / 2, 0, 0), thick, totalH, outlineColor);
    }

    private void CreateWorldEdge(string name, Vector3 pos, float w, float h, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.parent = transform;
        obj.transform.position = pos;
        obj.transform.localScale = new Vector3(w, h, 1f);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = color;
        sr.sortingOrder = 0;
    }

    /// <summary>빈 슬롯 — 연한 배경 + 테두리</summary>
    private GameObject CreateSlot(Vector3 position, int row, int col)
    {
        GameObject slot = new GameObject($"Slot_{row}_{col}");
        slot.transform.parent = transform;
        slot.transform.position = position;

        // 연한 배경 (흰색 alpha 0.05)
        SpriteRenderer sr = slot.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = new Color(1f, 1f, 1f, 0.05f);
        sr.sortingOrder = 0;
        slot.transform.localScale = new Vector3(cardWidth, cardHeight, 1f); // 카드와 동일 크기

        // 점선 느낌 테두리 — 4변을 각각 3개 대시로 분할 (흰색 alpha 0.15)
        Color dc = new Color(1f, 1f, 1f, 0.15f);
        float dt = 0.02f; // 대시 두께
        float dashLen = 0.25f;
        float gap = 0.08f;

        // 상/하변: 3개 대시
        for (int d = 0; d < 3; d++)
        {
            float dx = -dashLen - gap + d * (dashLen + gap);
            CreateCardBorder(slot.transform, new Vector3(dx, 0.5f, 0f), dashLen, dt, dc);
            CreateCardBorder(slot.transform, new Vector3(dx, -0.5f, 0f), dashLen, dt, dc);
        }
        // 좌/우변: 3개 대시
        for (int d = 0; d < 3; d++)
        {
            float dy = -dashLen - gap + d * (dashLen + gap);
            CreateCardBorder(slot.transform, new Vector3(-0.5f, dy, 0f), dt, dashLen, dc);
            CreateCardBorder(slot.transform, new Vector3(0.5f, dy, 0f), dt, dashLen, dc);
        }

        return slot;
    }

    // ============================================================
    // 카드 오브젝트 생성 (3:4 세로 카드 레이아웃)
    // ============================================================

    /// <summary>
    /// 카드 비주얼 레이아웃:
    ///
    ///  ┌─────────────┐
    ///  │          [5] │  ← 점수 배지 (우상단)
    ///  │             │
    ///  │    [검]      │  ← 심볼 약자 (크게)
    ///  │             │
    ///  │ 같은 줄 [검] │  ← 점수 조건
    ///  │ 1개당 3점    │
    ///  └─────────────┘
    /// </summary>
    private GameObject CreateCardObject(CardData data, int row, int col)
    {
        Vector3 pos = GridToWorldPosition(row, col);
        Color mainColor = CardUI.GetSymbolColor(data.symbol);

        GameObject card = new GameObject($"Card_{data.cardName}");
        card.transform.parent = transform;
        card.transform.position = pos;

        // 배경 (3:4 비율) — 메인 색상 (상단 70%)
        SpriteRenderer bg = card.AddComponent<SpriteRenderer>();
        bg.sprite = CreateSquareSprite();
        bg.color = mainColor;
        bg.sortingOrder = 1;
        card.transform.localScale = new Vector3(cardWidth, cardHeight, 1f);

        // 하단 30% 어두운 오버레이 (그라데이션 효과)
        GameObject darkStrip = new GameObject("DarkStrip");
        darkStrip.transform.SetParent(card.transform);
        darkStrip.transform.localPosition = new Vector3(0f, -0.35f, -0.01f);
        darkStrip.transform.localScale = new Vector3(1f, 0.3f, 1f);
        SpriteRenderer darkSr = darkStrip.AddComponent<SpriteRenderer>();
        darkSr.sprite = CreateSquareSprite();
        darkSr.color = new Color(0f, 0f, 0f, 0.3f);
        darkSr.sortingOrder = 1;

        // 흰색 테두리 (4변)
        float bw = 0.025f; // 테두리 두께 (localScale 기준)
        Color borderColor = new Color(1f, 1f, 1f, 0.6f);
        CreateCardBorder(card.transform, new Vector3(0f, 0.5f, -0.01f), 1f, bw, borderColor);       // 상
        CreateCardBorder(card.transform, new Vector3(0f, -0.5f, -0.01f), 1f, bw, borderColor);      // 하
        CreateCardBorder(card.transform, new Vector3(-0.5f, 0f, -0.01f), bw, 1f, borderColor);      // 좌
        CreateCardBorder(card.transform, new Vector3(0.5f, 0f, -0.01f), bw, 1f, borderColor);       // 우

        // 상단: 카드 이름
        AddCardText(card, "NameText",
            new Vector3(0f, 0.32f, 0f),
            data.cardName,
            fontSize * 0.55f, TextAlignmentOptions.Center,
            Color.white, 2,
            new Vector2(0.9f, 0.15f), true);

        // 중앙: 심볼 글리프 (크게)
        AddCardText(card, "GlyphText",
            new Vector3(0f, 0.05f, 0f),
            CardSymbolUtil.GetGlyph(data.symbol),
            fontSize * 1.5f, TextAlignmentOptions.Center,
            new Color(1f, 1f, 1f, 0.9f), 2,
            new Vector2(0.9f, 0.35f), false);

        // 하단: 점수 조건 — autoSize로 카드 안에 맞춤
        string desc = !string.IsNullOrEmpty(data.description)
            ? data.description
            : CardSymbolUtil.GenerateDescription(data);

        AddCardText(card, "DescText",
            new Vector3(0f, -0.32f, 0f),
            desc,
            fontSize * 0.42f, TextAlignmentOptions.Center,
            new Color(1f, 1f, 0.7f, 0.95f), 2,
            new Vector2(0.9f, 0.18f), true);

        // 우상단: 점수 배지
        CreateScoreBadge(card, row, col);

        // CardUI 컴포넌트
        CardUI cardUI = card.AddComponent<CardUI>();
        cardUI.Setup(data);

        return card;
    }

    /// <summary>카드 테두리 한 변 생성</summary>
    private void CreateCardBorder(Transform parent, Vector3 localPos, float w, float h, Color color)
    {
        GameObject edge = new GameObject("Border");
        edge.transform.SetParent(parent);
        edge.transform.localPosition = localPos;
        edge.transform.localScale = new Vector3(w, h, 1f);
        SpriteRenderer sr = edge.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = color;
        sr.sortingOrder = 2;
    }

    /// <summary>
    /// 카드 내부 텍스트 요소 생성 유틸리티
    /// </summary>
    private TextMeshPro AddCardText(GameObject parent, string name,
        Vector3 localPos, string text,
        float size, TextAlignmentOptions alignment,
        Color color, int sortingOrder, Vector2 rectSize,
        bool autoSize = false)
    {
        GameObject obj = new GameObject(name);
        obj.transform.parent = parent.transform;
        obj.transform.localPosition = localPos;
        obj.transform.localScale = Vector3.one;

        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        if (koreanFont != null) tmp.font = koreanFont;
        tmp.text = text;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.sortingOrder = sortingOrder;

        if (autoSize)
        {
            // Auto Size: 텍스트가 rectSize 안에 맞게 폰트 크기 자동 조절
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1f;
            tmp.fontSizeMax = size;
            tmp.textWrappingMode = TextWrappingModes.Normal;
        }
        else
        {
            tmp.fontSize = size;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
        }

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.sizeDelta = rectSize;

        return tmp;
    }

    /// <summary>
    /// 점수 배지 (우상단 원 + 숫자)
    /// </summary>
    private void CreateScoreBadge(GameObject card, int row, int col)
    {
        CardData data = grid[row, col];
        if (data == null) return;

        // --- 우상단: 점수 (총점만 표시) ---
        GameObject badge = new GameObject("ScoreBadge");
        badge.transform.parent = card.transform;
        badge.transform.localPosition = new Vector3(0.35f, 0.40f, -0.1f);
        badge.transform.localScale = new Vector3(0.25f, 0.19f, 1f);

        SpriteRenderer badgeBg = badge.AddComponent<SpriteRenderer>();
        badgeBg.sprite = CreateCircleSprite();
        badgeBg.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        badgeBg.sortingOrder = 3;

        int totalScore = 0;
        if (ScoreCalculator.Instance != null)
        {
            List<CardScoreResult> allScores = ScoreCalculator.Instance.CalculateAllScores();
            foreach (CardScoreResult r in allScores)
            {
                if (r.row == row && r.col == col) { totalScore = r.score; break; }
            }
        }

        GameObject scoreObj = new GameObject("ScoreValue");
        scoreObj.transform.parent = badge.transform;
        scoreObj.transform.localPosition = Vector3.zero;
        scoreObj.transform.localScale = Vector3.one;

        TextMeshPro scoreTmp = scoreObj.AddComponent<TextMeshPro>();
        if (koreanFont != null) scoreTmp.font = koreanFont;
        scoreTmp.text = totalScore.ToString();
        scoreTmp.fontSize = 8f;
        scoreTmp.alignment = TextAlignmentOptions.Center;
        scoreTmp.color = totalScore > 0 ? new Color(0.3f, 1f, 0.5f) : new Color(0.6f, 0.6f, 0.6f);
        scoreTmp.sortingOrder = 4;

        RectTransform scoreRect = scoreObj.GetComponent<RectTransform>();
        scoreRect.sizeDelta = new Vector2(1.8f, 1f);

        // --- 좌상단: 영구 버프 배지 (bonusPoints > 0인 모든 카드) ---
        if (data.bonusPoints > 0)
            CreateBuffBadge(card, data.bonusPoints);
    }

    /// <summary>좌상단: 영구 버프 표시 (모든 카드 타입 공통)</summary>
    private void CreateBuffBadge(GameObject card, int buff)
    {
        GameObject badge = new GameObject("BuffBadge");
        badge.transform.parent = card.transform;
        badge.transform.localPosition = new Vector3(-0.35f, 0.40f, -0.1f);
        badge.transform.localScale = new Vector3(0.22f, 0.17f, 1f);

        SpriteRenderer bg = badge.AddComponent<SpriteRenderer>();
        bg.sprite = CreateCircleSprite();
        bg.color = new Color(0.18f, 0.80f, 0.44f, 0.9f);
        bg.sortingOrder = 3;

        GameObject textObj = new GameObject("BuffText");
        textObj.transform.parent = badge.transform;
        textObj.transform.localPosition = Vector3.zero;
        textObj.transform.localScale = Vector3.one;

        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        if (koreanFont != null) tmp.font = koreanFont;
        tmp.text = $"+{buff}";
        tmp.fontSize = 7f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.sortingOrder = 4;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(1f, 1f);
    }

    /// <summary>Leaf 카드 좌하단: 초록 원 + 버프 숫자 (레거시, BuffBadge로 대체됨)</summary>
    private void CreateLeafBuffBadge(GameObject card, int buff)
    {
        GameObject badge = new GameObject("BuffBadge");
        badge.transform.parent = card.transform;
        badge.transform.localPosition = new Vector3(-0.35f, -0.40f, -0.1f);
        badge.transform.localScale = new Vector3(0.22f, 0.17f, 1f);

        SpriteRenderer bg = badge.AddComponent<SpriteRenderer>();
        bg.sprite = CreateCircleSprite();
        bg.color = new Color(0.18f, 0.80f, 0.44f, 0.9f);
        bg.sortingOrder = 3;

        GameObject textObj = new GameObject("BuffText");
        textObj.transform.parent = badge.transform;
        textObj.transform.localPosition = Vector3.zero;
        textObj.transform.localScale = Vector3.one;

        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        if (koreanFont != null) tmp.font = koreanFont;
        tmp.text = $"+{buff}";
        tmp.fontSize = 7f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.sortingOrder = 4;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(1f, 1f);

        // 버프 0이면 숨김
        badge.SetActive(buff > 0);
    }

    // ============================================================
    // 비주얼 갱신
    // ============================================================

    public void RefreshVisuals()
    {
        for (int row = 0; row < GRID_SIZE; row++)
        {
            for (int col = 0; col < GRID_SIZE; col++)
            {
                if (cardObjects[row, col] != null)
                {
                    Destroy(cardObjects[row, col]);
                    cardObjects[row, col] = null;
                }

                CardData data = grid[row, col];
                if (data != null)
                {
                    cardObjects[row, col] = CreateCardObject(data, row, col);
                }
            }
        }
    }

    // ============================================================
    // 스프라이트 유틸리티
    // ============================================================
    // 데이터 전용 조작 (비주얼 갱신 없음 — 애니메이션용)
    // ============================================================

    /// <summary>그리드에 카드 데이터만 배치 (비주얼 갱신 없음)</summary>
    public CardData PlaceCardDataOnly(CardData card, int row, int col)
    {
        CardData existing = grid[row, col];
        grid[row, col] = card;
        return existing;
    }

    /// <summary>
    /// Slide 데이터 처리 (벽/잠금 대응, 비주얼 갱신 없음)
    ///
    /// 벽 규칙: 잠긴 카드는 움직이지 않는 벽이다.
    /// 잠긴 칸을 기준으로 행/열이 분할되어 각 구간이 독립적으로 밀린다.
    /// 밀어넣는 방향에서 가장 가까운 구간만 밀기 처리.
    ///
    /// 예: [A][B🔒][C], FromLeft로 밀기
    ///   → 구간 [A] (entry~벽직전), A 퇴장, 새 카드가 entry에 배치
    ///   → 결과: [new][B🔒][C]
    /// </summary>
    public CardData SlideCardDataOnly(CardData card, SlideDirection direction, int lineIndex)
    {
        bool isHorizontal = direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight;
        bool isForward = direction == SlideDirection.FromLeft || direction == SlideDirection.FromTop;
        // forward: 진입 index 0, 스캔 방향 +1 (카드는 반대 방향으로 밀림)
        // backward: 진입 index GRID_SIZE-1, 스캔 방향 -1

        int entry = isForward ? 0 : GRID_SIZE - 1;
        int step = isForward ? 1 : -1;

        // 진입 방향에서 첫 잠금 칸 탐색
        int firstLock = -1;
        for (int pos = entry; pos >= 0 && pos < GRID_SIZE; pos += step)
        {
            int r = isHorizontal ? lineIndex : pos;
            int c = isHorizontal ? pos : lineIndex;
            if (lockedPositions.Contains(new Vector2Int(r, c)))
            {
                firstLock = pos;
                break;
            }
        }

        // 잠금 없음 → 표준 전체 라인 Slide
        if (firstLock == -1)
            return StandardSlide(card, direction, lineIndex);

        // 진입 칸이 잠금 → 불가 (호출 전에 IsLineLocked으로 체크하지만 안전장치)
        if (firstLock == entry)
            return null;

        // segment: entry ~ firstLock 직전
        int segEnd = firstLock - step; // 잠금 직전 칸 (segment의 벽 쪽 끝)

        // 퇴장 카드 = 벽 직전 칸 (segment의 벽 쪽 끝 카드)
        // 표준 slide와 동일: 진입 반대편이 퇴장, 여기서는 벽이 반대편 역할
        int exitR = isHorizontal ? lineIndex : segEnd;
        int exitC = isHorizontal ? segEnd : lineIndex;
        CardData exitedCard = grid[exitR, exitC];

        // segment 내 카드를 벽 방향으로 한 칸씩 밀기
        // (벽 직전 카드가 퇴장하고, 각 칸이 벽 방향으로 이동)
        for (int pos = segEnd; pos != entry; pos -= step)
        {
            int r = isHorizontal ? lineIndex : pos;
            int c = isHorizontal ? pos : lineIndex;
            int prevR = isHorizontal ? lineIndex : (pos - step);
            int prevC = isHorizontal ? (pos - step) : lineIndex;
            grid[r, c] = grid[prevR, prevC];
        }

        // 새 카드를 진입 칸(entry)에 배치
        int newR = isHorizontal ? lineIndex : entry;
        int newC = isHorizontal ? entry : lineIndex;
        grid[newR, newC] = card;

        if (exitedCard != null) OnCardExited?.Invoke(exitedCard);
        OnCardPlaced?.Invoke(card, newR, newC);
        OnGridChanged?.Invoke();

        return exitedCard;
    }

    /// <summary>표준 Slide (잠금 없음)</summary>
    private CardData StandardSlide(CardData card, SlideDirection direction, int lineIndex)
    {
        CardData exitedCard = null;
        switch (direction)
        {
            case SlideDirection.FromLeft:
                exitedCard = grid[lineIndex, GRID_SIZE - 1];
                for (int c = GRID_SIZE - 1; c > 0; c--) grid[lineIndex, c] = grid[lineIndex, c - 1];
                grid[lineIndex, 0] = card;
                break;
            case SlideDirection.FromRight:
                exitedCard = grid[lineIndex, 0];
                for (int c = 0; c < GRID_SIZE - 1; c++) grid[lineIndex, c] = grid[lineIndex, c + 1];
                grid[lineIndex, GRID_SIZE - 1] = card;
                break;
            case SlideDirection.FromTop:
                exitedCard = grid[GRID_SIZE - 1, lineIndex];
                for (int r = GRID_SIZE - 1; r > 0; r--) grid[r, lineIndex] = grid[r - 1, lineIndex];
                grid[0, lineIndex] = card;
                break;
            case SlideDirection.FromBottom:
                exitedCard = grid[0, lineIndex];
                for (int r = 0; r < GRID_SIZE - 1; r++) grid[r, lineIndex] = grid[r + 1, lineIndex];
                grid[GRID_SIZE - 1, lineIndex] = card;
                break;
        }

        if (exitedCard != null) OnCardExited?.Invoke(exitedCard);
        var (pr, pc) = GetEntryPosition(direction, lineIndex);
        OnCardPlaced?.Invoke(card, pr, pc);
        OnGridChanged?.Invoke();

        return exitedCard;
    }

    // ============================================================
    // Cascade 드롭 애니메이션
    // ============================================================

    /// <summary>카드가 위에서 떨어지듯 등장 (0.4초, ease-out cubic)</summary>
    public IEnumerator AnimateCascadeDrop(CardData data, int row, int col)
    {
        Vector3 targetPos = GridToWorldPosition(row, col);
        Vector3 startPos = new Vector3(targetPos.x, targetPos.y + 15f, 0f);

        // 임시 카드 비주얼 생성
        GameObject tempCard = CreateCardObject(data, row, col);
        tempCard.name = "CascadeTemp";
        tempCard.transform.position = startPos;

        // cardObjects에 등록 (Cascade 중 다른 카드가 같은 칸에 배치될 수 있으므로)
        if (cardObjects[row, col] != null) Destroy(cardObjects[row, col]);
        cardObjects[row, col] = tempCard;

        float duration = 0.4f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            t = 1f - Mathf.Pow(1f - t, 3); // ease-out cubic
            tempCard.transform.position = Vector3.Lerp(startPos, targetPos, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        tempCard.transform.position = targetPos;
    }

    // ============================================================
    // Slide 애니메이션
    // ============================================================

    /// <summary>
    /// Slide 비주얼 애니메이션 (벽/잠금 대응)
    /// pre-slide 상태 캡처 → 데이터 변경 → 차이 기반 애니메이션
    /// </summary>
    public IEnumerator AnimateSlide(CardData newCard, SlideDirection direction, int lineIndex)
    {
        bool isHorizontal = direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight;
        bool isForward = direction == SlideDirection.FromLeft || direction == SlideDirection.FromTop;
        int size = GRID_SIZE;
        float spacing = isHorizontal ? cellSpacingX : cellSpacingY;

        // 1) pre-slide 상태 캡처 (카드 + 슬롯)
        CardData[] preCards = new CardData[size];
        GameObject[] preObjs = new GameObject[size];
        GameObject[] preSlots = new GameObject[size];
        Vector3[] prePos = new Vector3[size];

        for (int i = 0; i < size; i++)
        {
            int r = isHorizontal ? lineIndex : i;
            int c = isHorizontal ? i : lineIndex;
            preCards[i] = grid[r, c];
            preObjs[i] = cardObjects[r, c];
            preSlots[i] = slotObjects[r, c];
            prePos[i] = GridToWorldPosition(r, c);
        }

        // 2) 데이터 변경
        CardData exitedCard = SlideCardDataOnly(newCard, direction, lineIndex);

        // 3) post-slide 상태 확인 → 각 카드의 이동 목표 계산
        CardData[] postCards = new CardData[size];
        for (int i = 0; i < size; i++)
        {
            int r = isHorizontal ? lineIndex : i;
            int c = isHorizontal ? i : lineIndex;
            postCards[i] = grid[r, c];
        }

        // 4) 각 pre 카드의 이동 목표 계산
        Vector3[] targetPos = new Vector3[size];
        bool[] isExiting = new bool[size];

        // 카드가 밀려나는 방향 (진입 반대편 = 퇴장 방향)
        // FromLeft → 카드는 오른쪽으로 밀림 → 퇴장도 오른쪽
        // FromTop  → 카드는 아래쪽으로 밀림 → 퇴장도 아래쪽
        Vector3 exitDirection = Vector3.zero;
        if (isHorizontal)
            exitDirection = isForward ? Vector3.right : Vector3.left;
        else
            exitDirection = isForward ? Vector3.down : Vector3.up;

        for (int i = 0; i < size; i++)
        {
            if (preCards[i] == null) { targetPos[i] = prePos[i]; continue; }

            // post에서 이 카드가 어디에 있는지 찾기
            int foundAt = -1;
            for (int j = 0; j < size; j++)
            {
                if (postCards[j] == preCards[i]) { foundAt = j; break; }
            }

            if (foundAt >= 0)
            {
                targetPos[i] = prePos[foundAt]; // 새 위치로 이동
            }
            else
            {
                // 퇴장: 진입 방향 바깥으로
                targetPos[i] = prePos[i] + exitDirection * spacing * 1.5f;
                isExiting[i] = true;
            }
        }

        // 5) 진입 카드: 새 카드가 post에서 어디에 있는지 찾기
        int newCardIdx = -1;
        for (int j = 0; j < size; j++)
        {
            if (postCards[j] == newCard) { newCardIdx = j; break; }
        }

        Vector3 entryStart = prePos[newCardIdx >= 0 ? newCardIdx : 0] - exitDirection * spacing * 1.5f;
        Vector3 entryEnd = newCardIdx >= 0 ? prePos[newCardIdx] : prePos[0];
        GameObject entryObj = CreateTempCard(newCard, entryStart);

        // 6) 애니메이션 (0.2초 이동 + 0.3초 퇴장 페이드)
        float moveDur = 0.2f;
        float fadeDur = 0.3f;
        float elapsed = 0f;

        while (elapsed < fadeDur)
        {
            float tMove = Mathf.Clamp01(elapsed / moveDur);
            float tFade = Mathf.Clamp01(elapsed / fadeDur);
            float eased = 1f - (1f - tMove) * (1f - tMove);

            for (int i = 0; i < size; i++)
            {
                // 카드 이동
                if (preObjs[i] != null)
                {
                    preObjs[i].transform.position = Vector3.Lerp(prePos[i], targetPos[i], eased);

                    if (isExiting[i])
                    {
                        SpriteRenderer sr = preObjs[i].GetComponent<SpriteRenderer>();
                        if (sr != null)
                        {
                            Color c = sr.color;
                            c.a = Mathf.Lerp(1f, 0f, tFade);
                            sr.color = c;
                        }
                        FadeCardTexts(preObjs[i], 1f - tFade);
                    }
                }

                // 빈 칸 슬롯도 같은 방향으로 이동 (행/열 전체가 밀리는 느낌)
                if (preSlots[i] != null && preCards[i] == null)
                {
                    Vector3 slotTarget = prePos[i] + exitDirection * spacing;
                    preSlots[i].transform.position = Vector3.Lerp(prePos[i], slotTarget, eased);
                    // 페이드아웃
                    SpriteRenderer slotSr = preSlots[i].GetComponent<SpriteRenderer>();
                    if (slotSr != null)
                    {
                        Color sc = slotSr.color;
                        sc.a = Mathf.Lerp(0.05f, 0f, tFade);
                        slotSr.color = sc;
                    }
                }
            }

            if (entryObj != null)
                entryObj.transform.position = Vector3.Lerp(entryStart, entryEnd, eased);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 7) 정리
        if (entryObj != null) Destroy(entryObj);
        for (int i = 0; i < size; i++)
        {
            int r = isHorizontal ? lineIndex : i;
            int c = isHorizontal ? i : lineIndex;
            if (cardObjects[r, c] != null) { Destroy(cardObjects[r, c]); cardObjects[r, c] = null; }
            // 슬롯 위치 + 알파 복원
            if (slotObjects[r, c] != null)
            {
                slotObjects[r, c].transform.position = GridToWorldPosition(r, c);
                SpriteRenderer slotSr = slotObjects[r, c].GetComponent<SpriteRenderer>();
                if (slotSr != null) slotSr.color = new Color(1f, 1f, 1f, 0.05f);
            }
        }

        RecordScores();
        RefreshVisuals();
        AnimateScoreChanges();
    }

    /// <summary>카드 비주얼 내 모든 TextMeshPro 알파 조절</summary>
    private void FadeCardTexts(GameObject cardObj, float alpha)
    {
        if (cardObj == null) return;
        TextMeshPro[] texts = cardObj.GetComponentsInChildren<TextMeshPro>();
        foreach (TextMeshPro t in texts)
        {
            Color c = t.color;
            c.a = alpha;
            t.color = c;
        }
    }

    /// <summary>애니메이션용 임시 카드 비주얼 (간단 버전)</summary>
    private GameObject CreateTempCard(CardData data, Vector3 position)
    {
        GameObject card = new GameObject($"TempCard_{data.cardName}");
        card.transform.parent = transform;
        card.transform.position = position;
        card.transform.localScale = new Vector3(cardWidth, cardHeight, 1f);

        SpriteRenderer bg = card.AddComponent<SpriteRenderer>();
        bg.sprite = CreateSquareSprite();
        bg.color = CardUI.GetSymbolColor(data.symbol);
        bg.sortingOrder = 1;

        AddCardText(card, "Glyph", new Vector3(0f, 0.08f, 0f),
            CardSymbolUtil.GetGlyph(data.symbol),
            fontSize * 1.4f, TextAlignmentOptions.Center,
            Color.white, 2, new Vector2(0.9f, 0.4f), false);

        return card;
    }

    // ============================================================
    // 점수 변동 애니메이션
    // ============================================================

    private int[,] prevScores = new int[GRID_SIZE, GRID_SIZE];

    /// <summary>현재 점수 기록 (RefreshVisuals 전에 호출)</summary>
    public void RecordScores()
    {
        for (int r = 0; r < GRID_SIZE; r++)
            for (int c = 0; c < GRID_SIZE; c++)
                prevScores[r, c] = 0;

        if (ScoreCalculator.Instance == null) return;
        List<CardScoreResult> scores = ScoreCalculator.Instance.CalculateAllScores();
        foreach (CardScoreResult s in scores)
            prevScores[s.row, s.col] = s.score;
    }

    /// <summary>RefreshVisuals 후 호출 — 변화된 배지에 펄스 애니메이션</summary>
    public void AnimateScoreChanges()
    {
        if (ScoreCalculator.Instance == null) return;
        List<CardScoreResult> scores = ScoreCalculator.Instance.CalculateAllScores();

        foreach (CardScoreResult s in scores)
        {
            int old = prevScores[s.row, s.col];
            if (s.score == old) continue;
            if (cardObjects[s.row, s.col] == null) continue;

            Transform badge = cardObjects[s.row, s.col].transform.Find("ScoreBadge");
            if (badge == null) continue;

            int delta = s.score - old;
            StartCoroutine(PulseScoreBadge(badge, s.score > old, delta));

            // 점수 변동 플로팅 텍스트 (카드 위에 +N / -N)
            if (delta != 0)
            {
                Vector3 pos = GridToWorldPosition(s.row, s.col);
                Color textColor;
                string prefix;
                if (delta > 0) { prefix = "+"; textColor = new Color(0.3f, 1f, 0.5f); }
                else { prefix = ""; textColor = new Color(1f, 0.3f, 0.3f); }

                // ACCUMULATOR/EVOLUTION 성장 이펙트: 초록 + "성장" 라벨
                if (s.card.scoringType == ScoringType.ACCUMULATOR || s.card.scoringType == ScoringType.EVOLUTION)
                    textColor = new Color(0.2f, 0.9f, 0.4f);

                if (ExitEffectManager.Instance != null)
                    ExitEffectManager.Instance.SpawnScoreChangeEffect(pos, $"{prefix}{delta}", textColor);
            }
        }
    }

    private IEnumerator PulseScoreBadge(Transform badge, bool increased, int delta)
    {
        int absDelta = Mathf.Abs(delta);
        // +10 이상: 1.5배 스케일 + 금색, +5 이상: 금색, 그 외: 기본
        float scaleMult = absDelta >= 10 ? 1.5f : 1.3f;
        Vector3 original = badge.localScale;
        Vector3 big = original * scaleMult;
        TextMeshPro text = badge.GetComponentInChildren<TextMeshPro>();

        Color flashColor;
        if (increased && absDelta >= 5)
            flashColor = new Color(1f, 0.85f, 0.2f); // 금색
        else if (increased)
            flashColor = new Color(0.3f, 1f, 0.5f);
        else
            flashColor = new Color(1f, 0.3f, 0.3f);
        Color origColor = text != null ? text.color : Color.white;

        // Scale 펄스 (0.2초)
        float half = 0.1f;
        float elapsed = 0f;
        while (elapsed < half)
        {
            if (badge == null) yield break;
            badge.localScale = Vector3.Lerp(original, big, elapsed / half);
            elapsed += Time.deltaTime;
            yield return null;
        }
        elapsed = 0f;
        while (elapsed < half)
        {
            if (badge == null) yield break;
            badge.localScale = Vector3.Lerp(big, original, elapsed / half);
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (badge != null) badge.localScale = original;

        // 색상 플래시 (0.3초)
        if (text != null)
        {
            text.color = flashColor;
            elapsed = 0f;
            while (elapsed < 0.3f)
            {
                if (text == null) yield break;
                text.color = Color.Lerp(flashColor, origColor, elapsed / 0.3f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (text != null) text.color = origColor;
        }
    }

    // ============================================================

    private static Sprite cachedSquareSprite;
    private static Sprite CreateSquareSprite()
    {
        if (cachedSquareSprite != null) return cachedSquareSprite;

        Texture2D tex = new Texture2D(4, 4);
        Color[] pixels = new Color[16];
        for (int i = 0; i < 16; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Point;

        cachedSquareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return cachedSquareSprite;
    }

    private static Sprite cachedCircleSprite;
    private static Sprite CreateCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;

        int size = 32;
        Texture2D tex = new Texture2D(size, size);
        float center = size / 2f;

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                tex.SetPixel(x, y, dist < center ? Color.white : Color.clear);
            }

        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleSprite;
    }

    // ============================================================
    // 십자 잠금 (Shield 퇴장 효과)
    // ============================================================

    /// <summary>중앙 십자 5칸 잠금 (벽 방식 — 잠긴 카드는 이동 불가)</summary>
    public void LockCross(int centerRow, int centerCol)
    {
        lockedPositions.Add(new Vector2Int(centerRow, centerCol));
        for (int c = 0; c < GRID_SIZE; c++) lockedPositions.Add(new Vector2Int(centerRow, c));
        for (int r = 0; r < GRID_SIZE; r++) lockedPositions.Add(new Vector2Int(r, centerCol));

        Debug.Log($"[GridManager] 십자 잠금(벽): 중앙({centerRow},{centerCol}) 기준 {lockedPositions.Count}칸");
        CreateLockOverlays();
    }

    /// <summary>진입 칸이 잠겨있으면 해당 방향 Slide 불가</summary>
    public bool IsLineLocked(SlideDirection direction, int lineIndex)
    {
        if (lockedPositions.Count == 0) return false;
        var (r, c) = GetEntryPosition(direction, lineIndex);
        return lockedPositions.Contains(new Vector2Int(r, c));
    }

    /// <summary>특정 칸이 잠겨있는지 확인</summary>
    public bool IsCellLocked(int row, int col)
    {
        return lockedPositions.Contains(new Vector2Int(row, col));
    }

    /// <summary>모든 잠금 해제 + 오버레이 페이드아웃 (0.3초)</summary>
    public void ClearLocks()
    {
        int count = lockedPositions.Count;
        if (count == 0) return;

        Debug.Log($"[Lock] 잠금 해제: {count}칸");
        lockedPositions.Clear();

        // 펄스 코루틴 확실히 중지
        if (lockPulseCoroutine != null)
        {
            StopCoroutine(lockPulseCoroutine);
            lockPulseCoroutine = null;
        }

        // 페이드아웃 후 제거
        foreach (GameObject overlay in lockOverlays)
            if (overlay != null) StartCoroutine(FadeLockOverlay(overlay));
        lockOverlays.Clear();
    }

    private IEnumerator FadeLockOverlay(GameObject overlay)
    {
        if (overlay == null) yield break;
        SpriteRenderer[] renderers = overlay.GetComponentsInChildren<SpriteRenderer>();
        Color[] startColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            startColors[i] = renderers[i].color;

        float elapsed = 0f;
        while (elapsed < 0.3f)
        {
            if (overlay == null) yield break;
            float t = elapsed / 0.3f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Color c = startColors[i];
                c.a = Mathf.Lerp(startColors[i].a, 0f, t);
                renderers[i].color = c;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (overlay != null) Destroy(overlay);
    }

    public bool HasLocks => lockedPositions.Count > 0;

    /// <summary>잠긴 칸에 파란 오버레이 + 펄스 테두리 생성</summary>
    private void CreateLockOverlays()
    {
        Color borderColor = new Color(0.3f, 0.6f, 1f, 0.85f);
        float borderThick = 0.15f;
        float hw = slotWidth * 0.5f;
        float hh = slotHeight * 0.5f;

        foreach (Vector2Int pos in lockedPositions)
        {
            Vector3 center = GridToWorldPosition(pos.x, pos.y);
            GameObject container = new GameObject($"LockBorder_{pos.x}_{pos.y}");
            container.transform.position = center;

            CreateBorderEdge(container.transform, new Vector3(0, hh, 0), slotWidth, borderThick, borderColor);
            CreateBorderEdge(container.transform, new Vector3(0, -hh, 0), slotWidth, borderThick, borderColor);
            CreateBorderEdge(container.transform, new Vector3(-hw, 0, 0), borderThick, slotHeight, borderColor);
            CreateBorderEdge(container.transform, new Vector3(hw, 0, 0), borderThick, slotHeight, borderColor);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(container.transform);
            fill.transform.localPosition = Vector3.zero;
            fill.transform.localScale = new Vector3(slotWidth * 0.95f, slotHeight * 0.95f, 1f);
            SpriteRenderer fillSr = fill.AddComponent<SpriteRenderer>();
            fillSr.sprite = CreateSquareSprite();
            fillSr.color = new Color(0.2f, 0.45f, 0.9f, 0.15f);
            fillSr.sortingOrder = 4;

            // 방패 아이콘 (우측 상단)
            GameObject shieldIcon = new GameObject("ShieldIcon");
            shieldIcon.transform.SetParent(container.transform);
            shieldIcon.transform.localPosition = new Vector3(hw * 0.6f, hh * 0.7f, -0.1f);
            TextMeshPro shieldTmp = shieldIcon.AddComponent<TextMeshPro>();
            if (koreanFont != null) shieldTmp.font = koreanFont;
            shieldTmp.text = "\u2666"; // ♦ (Shield 심볼)
            shieldTmp.fontSize = 3f;
            shieldTmp.alignment = TextAlignmentOptions.Center;
            shieldTmp.color = new Color(0.4f, 0.7f, 1f, 0.8f);
            shieldTmp.sortingOrder = 6;
            shieldTmp.GetComponent<RectTransform>().sizeDelta = new Vector2(1f, 1f);

            lockOverlays.Add(container);
        }

        // 테두리 펄스 애니메이션 시작
        lockPulseCoroutine = StartCoroutine(LockPulseRoutine());
    }

    /// <summary>잠금 테두리 밝기 펄스 (1초 주기)</summary>
    private IEnumerator LockPulseRoutine()
    {
        while (lockOverlays.Count > 0)
        {
            float t = (Mathf.Sin(Time.time * Mathf.PI * 2f) + 1f) * 0.5f; // 0~1 사인파
            float alpha = Mathf.Lerp(0.4f, 0.95f, t);

            foreach (GameObject overlay in lockOverlays)
            {
                if (overlay == null) continue;
                // Edge 오브젝트들만 펄스 (Fill 제외)
                foreach (Transform child in overlay.transform)
                {
                    if (child.name == "Fill") continue;
                    SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        Color c = sr.color;
                        c.a = alpha;
                        sr.color = c;
                    }
                }
            }
            yield return null;
        }
    }

    private void CreateBorderEdge(Transform parent, Vector3 localPos, float w, float h, Color color)
    {
        GameObject edge = new GameObject("Edge");
        edge.transform.SetParent(parent);
        edge.transform.localPosition = localPos;
        edge.transform.localScale = new Vector3(w, h, 1f);
        SpriteRenderer sr = edge.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = color;
        sr.sortingOrder = 5;
    }

    // ============================================================
    // 직접 배치: PlaceCardAt (Cascade Phase용)
    // ============================================================

    public CardData PlaceCardAt(CardData card, int row, int col)
    {
        if (row < 0 || row >= GRID_SIZE || col < 0 || col >= GRID_SIZE)
        {
            Debug.LogError($"[GridManager] 잘못된 좌표: [{row},{col}]");
            return null;
        }

        CardData existing = grid[row, col];
        grid[row, col] = card;

        Debug.Log($"[GridManager] 직접 배치: {card.cardName} → [{row},{col}]");
        OnCardPlaced?.Invoke(card, row, col);

        RefreshVisuals();
        OnGridChanged?.Invoke();

        return existing;
    }

    public List<(int row, int col)> GetEmptySlots()
    {
        List<(int, int)> empty = new List<(int, int)>();
        for (int row = 0; row < GRID_SIZE; row++)
            for (int col = 0; col < GRID_SIZE; col++)
                if (grid[row, col] == null) empty.Add((row, col));
        return empty;
    }

    // ============================================================
    // 핵심 메서드: SlideCard
    // ============================================================

    /// <summary>
    /// Slide 실행 없이 밀려나는 카드를 미리 확인 (벽 대응)
    /// 벽이 있으면 벽 직전 카드가 퇴장, 없으면 기존처럼 반대편 카드가 퇴장
    /// </summary>
    public CardData PeekExitCard(SlideDirection direction, int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= GRID_SIZE) return null;

        bool isHorizontal = direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight;
        bool isForward = direction == SlideDirection.FromLeft || direction == SlideDirection.FromTop;

        int entry = isForward ? 0 : GRID_SIZE - 1;
        int step = isForward ? 1 : -1;

        // 잠금 탐색
        if (lockedPositions.Count > 0)
        {
            for (int pos = entry; pos >= 0 && pos < GRID_SIZE; pos += step)
            {
                int r = isHorizontal ? lineIndex : pos;
                int c = isHorizontal ? pos : lineIndex;
                if (lockedPositions.Contains(new Vector2Int(r, c)))
                {
                    if (pos == entry) return null; // 진입 칸 잠금 = 차단
                    // 벽 있음: 벽 직전 칸 카드가 퇴장 (segment의 벽 쪽 끝)
                    int segEnd = pos - step;
                    int exitR = isHorizontal ? lineIndex : segEnd;
                    int exitC = isHorizontal ? segEnd : lineIndex;
                    return grid[exitR, exitC];
                }
            }
        }

        // 잠금 없음: 반대편 끝 카드 퇴장 (표준)
        int endR, endC;
        if (isForward) { endR = isHorizontal ? lineIndex : GRID_SIZE - 1; endC = isHorizontal ? GRID_SIZE - 1 : lineIndex; }
        else { endR = isHorizontal ? lineIndex : 0; endC = isHorizontal ? 0 : lineIndex; }
        return grid[endR, endC];
    }

    public CardData SlideCard(CardData card, SlideDirection direction, int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= GRID_SIZE)
        {
            Debug.LogError($"[GridManager] 잘못된 lineIndex: {lineIndex}");
            return null;
        }

        // 벽(잠금) 대응 Slide 로직 사용
        CardData exitedCard = SlideCardDataOnly(card, direction, lineIndex);

        if (exitedCard != null)
        {
            Debug.Log($"[GridManager] 퇴장: {exitedCard.cardName}");
            OnCardExited?.Invoke(exitedCard);
        }

        var (placedRow, placedCol) = GetEntryPosition(direction, lineIndex);
        Debug.Log($"[GridManager] 배치: {card.cardName} → [{placedRow},{placedCol}]");
        OnCardPlaced?.Invoke(card, placedRow, placedCol);

        RefreshVisuals();
        OnGridChanged?.Invoke();

        return exitedCard;
    }

    // ============================================================
    // 조회 메서드
    // ============================================================

    public CardData GetCard(int row, int col)
    {
        if (row < 0 || row >= GRID_SIZE || col < 0 || col >= GRID_SIZE) return null;
        return grid[row, col];
    }

    /// <summary>카드 비주얼 오브젝트 반환 (퇴장 이펙트용)</summary>
    public GameObject GetCardObject(int row, int col)
    {
        if (row < 0 || row >= GRID_SIZE || col < 0 || col >= GRID_SIZE) return null;
        return cardObjects[row, col];
    }

    /// <summary>슬롯 크기 반환 (오버레이 이펙트용)</summary>
    public Vector2 SlotScale => new Vector2(slotWidth, slotHeight);

    public List<CardData> GetAdjacentCards(int row, int col)
    {
        List<CardData> result = new List<CardData>();
        int[,] directions = { { -1, 0 }, { 1, 0 }, { 0, -1 }, { 0, 1 } };

        for (int i = 0; i < directions.GetLength(0); i++)
        {
            int r = row + directions[i, 0];
            int c = col + directions[i, 1];
            CardData adjacent = GetCard(r, c);
            if (adjacent != null) result.Add(adjacent);
        }
        return result;
    }

    public CardData[] GetRow(int row)
    {
        CardData[] result = new CardData[GRID_SIZE];
        for (int col = 0; col < GRID_SIZE; col++) result[col] = grid[row, col];
        return result;
    }

    public CardData[] GetColumn(int col)
    {
        CardData[] result = new CardData[GRID_SIZE];
        for (int row = 0; row < GRID_SIZE; row++) result[row] = grid[row, col];
        return result;
    }

    public (int row, int col) FindCard(CardData card)
    {
        for (int row = 0; row < GRID_SIZE; row++)
            for (int col = 0; col < GRID_SIZE; col++)
                if (grid[row, col] == card) return (row, col);
        return (-1, -1);
    }

    // ============================================================
    // 유틸리티
    // ============================================================

    /// <summary>
    /// 그리드 좌표 → 월드 좌표 (가로/세로 별도 간격)
    /// </summary>
    public Vector3 GridToWorldPosition(int row, int col)
    {
        float x = (col - 1) * cellSpacingX + gridOffset.x;
        float y = (1 - row) * cellSpacingY + gridOffset.y;
        return new Vector3(x, y, 0f);
    }

    private (int row, int col) GetEntryPosition(SlideDirection direction, int lineIndex)
    {
        switch (direction)
        {
            case SlideDirection.FromLeft:   return (lineIndex, 0);
            case SlideDirection.FromRight:  return (lineIndex, GRID_SIZE - 1);
            case SlideDirection.FromTop:    return (0, lineIndex);
            case SlideDirection.FromBottom: return (GRID_SIZE - 1, lineIndex);
            default: return (0, 0);
        }
    }

    public void ClearGrid()
    {
        for (int row = 0; row < GRID_SIZE; row++)
            for (int col = 0; col < GRID_SIZE; col++)
                grid[row, col] = null;

        ClearLocks();
        RefreshVisuals();
        Debug.Log("[GridManager] 그리드 초기화 완료");
        OnGridChanged?.Invoke();
    }

    public void DebugPrintGrid()
    {
        string output = "[GridManager] 현재 그리드:\n";
        for (int row = 0; row < GRID_SIZE; row++)
        {
            for (int col = 0; col < GRID_SIZE; col++)
            {
                CardData card = grid[row, col];
                output += card != null ? $"[{card.cardName}]" : "[  빈  ]";
                if (col < GRID_SIZE - 1) output += " ";
            }
            output += "\n";
        }
        Debug.Log(output);
    }
}
