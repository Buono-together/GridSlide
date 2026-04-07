using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// 그리드 주변 12개 화살표 버튼을 코드로 동적 생성, 클릭 시 GameManager.PlayerSlide() 호출
/// 프리팹 불필요 — Play만 누르면 화살표가 그리드 주변에 표시됨
///
/// 배치도 (3×3 그리드 기준):
///
///          ↓[0]  ↓[1]  ↓[2]      ← FromTop, lineIndex 0~2
///    →[0]  [0,0] [0,1] [0,2]  ←[0]
///    →[1]  [1,0] [1,1] [1,2]  ←[1]
///    →[2]  [2,0] [2,1] [2,2]  ←[2]
///          ↑[0]  ↑[1]  ↑[2]      ← FromBottom, lineIndex 0~2
///
/// TypeScript 비유:
/// directions.flatMap(dir => [0,1,2].map(line =>
///   document.createElement("button").addEventListener("click", () => playerSlide(dir, line))
/// ));
/// </summary>
public class SlideArrowUI : MonoBehaviour
{
    [Header("화살표 설정")]
    [Tooltip("GridManager와 동일한 값 사용")]
    [SerializeField] private float cellSpacingX = 3.2f;   // GridManager와 동기화
    [SerializeField] private float cellSpacingY = 4.0f;    // GridManager와 동기화
    [SerializeField] private Vector2 gridOffset = Vector2.zero;

    [Tooltip("그리드 가장자리에서 화살표까지의 거리 (카드 밖으로 확실히 배치)")]
    [SerializeField] private float arrowDistanceX = 2.5f;
    [SerializeField] private float arrowDistanceY = 3.0f;

    [Header("화살표 비주얼")]
    [SerializeField] private float arrowSize = 0.6f;
    [SerializeField] private Color arrowColor = new Color(0.3f, 0.3f, 0.3f, 0.9f);
    [SerializeField] private Color arrowHoverColor = new Color(0.1f, 0.6f, 1f, 1f);

    // 생성된 화살표 오브젝트들 (활성/비활성용)
    private GameObject[] arrowObjects = new GameObject[12];

    // TMP 폰트 캐시
    private TMP_FontAsset defaultFont;

    // ============================================================
    // 라이프사이클
    // ============================================================

    private void Start()
    {
        // TMP 기본 폰트 로드
        defaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (defaultFont == null)
        {
            defaultFont = TMP_Settings.defaultFontAsset;
        }

        CreateArrows();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStateChanged += HandleStateChanged;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStateChanged -= HandleStateChanged;
        }
    }

    // ============================================================
    // 화살표 생성 (코드로 직접)
    // ============================================================

    /// <summary>
    /// 12개 진입점 화살표를 그리드 주변에 배치
    /// </summary>
    private void CreateArrows()
    {
        int index = 0;

        // FromLeft: 그리드 왼쪽, 각 행 → 방향
        for (int row = 0; row < 3; row++)
        {
            Vector3 pos = GetArrowPosition(row, -1);
            arrowObjects[index++] = CreateArrow(pos, SlideDirection.FromLeft, row, ">");
        }

        // FromRight: 그리드 오른쪽, 각 행 ← 방향
        for (int row = 0; row < 3; row++)
        {
            Vector3 pos = GetArrowPosition(row, 3);
            arrowObjects[index++] = CreateArrow(pos, SlideDirection.FromRight, row, "<");
        }

        // FromTop: 그리드 위쪽, 각 열 ↓ 방향
        for (int col = 0; col < 3; col++)
        {
            Vector3 pos = GetArrowPosition(-1, col);
            arrowObjects[index++] = CreateArrow(pos, SlideDirection.FromTop, col, "v");
        }

        // FromBottom: 그리드 아래쪽, 각 열 ↑ 방향
        for (int col = 0; col < 3; col++)
        {
            Vector3 pos = GetArrowPosition(3, col);
            arrowObjects[index++] = CreateArrow(pos, SlideDirection.FromBottom, col, "^");
        }

        Debug.Log("[SlideArrowUI] 화살표 12개 생성 완료 (코드 기반)");
    }

    /// <summary>
    /// 개별 화살표 오브젝트를 코드로 생성
    /// TypeScript 비유:
    /// const btn = document.createElement("button");
    /// btn.textContent = ">";
    /// btn.style.cssText = "background: #333; border-radius: 50%; cursor: pointer";
    /// btn.addEventListener("click", () => playerSlide(dir, line));
    /// </summary>
    private GameObject CreateArrow(Vector3 position, SlideDirection direction, int lineIndex, string label)
    {
        GameObject arrow = new GameObject($"Arrow_{direction}_{lineIndex}");
        arrow.transform.parent = transform;
        arrow.transform.position = position;

        // 배경 원형 스프라이트
        SpriteRenderer sr = arrow.AddComponent<SpriteRenderer>();
        sr.sprite = CreateCircleSprite();
        sr.color = arrowColor;
        sr.sortingOrder = 5;
        arrow.transform.localScale = new Vector3(arrowSize, arrowSize, 1f);

        // 화살표 텍스트 (자식 오브젝트)
        GameObject textObj = new GameObject("Label");
        textObj.transform.parent = arrow.transform;
        textObj.transform.localPosition = Vector3.zero;
        textObj.transform.localScale = Vector3.one;
        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        if (defaultFont != null) tmp.font = defaultFont;
        tmp.text = label;
        tmp.fontSize = 6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.sortingOrder = 6;
        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1f, 1f);

        // 클릭 감지용 Collider2D
        BoxCollider2D collider = arrow.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(1f, 1f);

        // 클릭 핸들러
        ArrowClickHandler handler = arrow.AddComponent<ArrowClickHandler>();
        handler.Setup(direction, lineIndex, sr, arrowColor, arrowHoverColor);

        return arrow;
    }

    // ============================================================
    // 스프라이트 유틸리티
    // ============================================================

    /// <summary>
    /// 원형 스프라이트를 코드로 생성 (화살표 배경용)
    /// TypeScript 비유: Canvas API로 원 그리기
    /// ctx.arc(16, 16, 16, 0, Math.PI * 2); ctx.fill();
    /// </summary>
    private static Sprite cachedCircleSprite;
    private static Sprite CreateCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;

        int size = 32;
        Texture2D tex = new Texture2D(size, size);
        float center = size / 2f;
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (dist < radius)
                    tex.SetPixel(x, y, Color.white);
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }

        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;

        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleSprite;
    }

    // ============================================================
    // 위치 계산
    // ============================================================

    /// <summary>
    /// 그리드 바깥 좌표에 화살표 위치 계산
    /// </summary>
    private Vector3 GetArrowPosition(int row, int col)
    {
        float x, y;

        if (col < 0) // 왼쪽 바깥
        {
            x = (0 - 1) * cellSpacingX - arrowDistanceX + gridOffset.x;
            y = (1 - row) * cellSpacingY + gridOffset.y;
        }
        else if (col >= 3) // 오른쪽 바깥
        {
            x = (2 - 1) * cellSpacingX + arrowDistanceX + gridOffset.x;
            y = (1 - row) * cellSpacingY + gridOffset.y;
        }
        else if (row < 0) // 위쪽 바깥
        {
            x = (col - 1) * cellSpacingX + gridOffset.x;
            y = (1 - 0) * cellSpacingY + arrowDistanceY + gridOffset.y;
        }
        else // 아래쪽 바깥
        {
            x = (col - 1) * cellSpacingX + gridOffset.x;
            y = (1 - 2) * cellSpacingY - arrowDistanceY + gridOffset.y;
        }

        return new Vector3(x, y, 0f);
    }

    // ============================================================
    // 상태별 활성/비활성
    // ============================================================

    /// <summary>
    /// WaitingForSlide 상태에서만 화살표 활성화
    /// TypeScript 비유: disabled={state !== "WaitingForSlide"}
    /// </summary>
    private void HandleStateChanged(GameState state)
    {
        bool active = state == GameState.WaitingForSlide || state == GameState.BonusTurn;

        foreach (GameObject arrow in arrowObjects)
        {
            if (arrow != null)
                arrow.SetActive(active);
        }

        // 화살표 잠금 상태 갱신 (매 상태 전환 시 리셋)
        if (active && GridManager.Instance != null)
        {
            bool hasLocks = GridManager.Instance.HasLocks;
            foreach (GameObject arrow in arrowObjects)
            {
                if (arrow == null) continue;
                ArrowClickHandler handler = arrow.GetComponent<ArrowClickHandler>();
                if (handler == null) continue;

                if (hasLocks && GridManager.Instance.IsLineLocked(handler.Direction, handler.LineIndex))
                {
                    SpriteRenderer sr = arrow.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.color = new Color(0.35f, 0.35f, 0.35f, 0.3f);
                    handler.SetLocked(true);
                }
                else
                {
                    // 잠금 해제 — 색상 + 상태 복원
                    SpriteRenderer sr = arrow.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.color = arrowColor;
                    handler.SetLocked(false);
                }
            }
        }
    }
}

/// <summary>
/// 개별 화살표에 붙는 클릭 핸들러 + 호버 효과
/// TypeScript 비유:
/// btn.addEventListener("click", () => playerSlide(dir, line));
/// btn.addEventListener("mouseenter", () => btn.style.background = hoverColor);
/// btn.addEventListener("mouseleave", () => btn.style.background = normalColor);
/// </summary>
public class ArrowClickHandler : MonoBehaviour
{
    private SlideDirection direction;
    private int lineIndex;
    private SpriteRenderer spriteRenderer;
    private Color normalColor;
    private Color hoverColor;
    private bool isLocked;

    public SlideDirection Direction => direction;
    public int LineIndex => lineIndex;

    public void Setup(SlideDirection direction, int lineIndex, SpriteRenderer sr, Color normal, Color hover)
    {
        this.direction = direction;
        this.lineIndex = lineIndex;
        this.spriteRenderer = sr;
        this.normalColor = normal;
        this.hoverColor = hover;
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
    }

    private void OnMouseDown()
    {
        // 잠금 시 흔들림 효과로 피드백
        if (isLocked || (GridManager.Instance != null && GridManager.Instance.IsLineLocked(direction, lineIndex)))
        {
            StartCoroutine(ShakeEffect());
            return;
        }

        // 프리뷰 해제 후 실행 확정 (DR-001)
        if (SlidePreviewManager.Instance != null)
            SlidePreviewManager.Instance.HidePreview();

        HUD hud = FindAnyObjectByType<HUD>();
        if (hud != null) hud.ClearPreviewText();
        GameManager.Instance.PlayerSlide(direction, lineIndex);
    }

    /// <summary>잠금 차단 시 좌우 흔들림 효과 (0.3초)</summary>
    private IEnumerator ShakeEffect()
    {
        Vector3 origin = transform.position;
        float duration = 0.3f;
        float elapsed = 0f;
        float magnitude = 0.15f;

        while (elapsed < duration)
        {
            float x = Mathf.Sin(elapsed * 40f) * magnitude * (1f - elapsed / duration);
            transform.position = origin + new Vector3(x, 0f, 0f);
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = origin;
    }

    // 이동 가이드 오버레이
    private List<GameObject> guideArrows = new List<GameObject>();

    private void OnMouseEnter()
    {
        if (isLocked)
        {
            HUD hud = FindAnyObjectByType<HUD>();
            if (hud != null) hud.SetPreviewText("\u26D4 잠금으로 진입 불가");
            return;
        }

        if (spriteRenderer != null) spriteRenderer.color = hoverColor;

        // 이동 가이드 표시
        ShowSlideGuide();

        // Slide 프리뷰 표시 (DR-001)
        if (SlidePreviewManager.Instance != null)
            SlidePreviewManager.Instance.ShowPreview(direction, lineIndex);

        // HUD 미리보기
        if (GridManager.Instance == null) return;
        CardData exitCard = GridManager.Instance.PeekExitCard(direction, lineIndex);

        string text;
        if (exitCard == null)
        {
            text = "\u25B6 빈 칸에 배치";
        }
        else
        {
            string glyph = CardSymbolUtil.GetGlyph(exitCard.symbol);
            string effect = CardSymbolUtil.GetExitEffectDescription(exitCard.symbol);
            text = $"\u25B6 {glyph}{exitCard.cardName} 퇴장 \u2192 {effect}";
        }

        HUD hud2 = FindAnyObjectByType<HUD>();
        if (hud2 != null) hud2.SetPreviewText(text);
    }

    private void OnMouseExit()
    {
        if (!isLocked && spriteRenderer != null) spriteRenderer.color = normalColor;
        ClearSlideGuide();

        // Slide 프리뷰 해제 (DR-001)
        if (SlidePreviewManager.Instance != null)
            SlidePreviewManager.Instance.HidePreview();

        HUD hud = FindAnyObjectByType<HUD>();
        if (hud != null) hud.ClearPreviewText();
    }

    /// <summary>해당 행/열 각 칸에 방향 화살표 오버레이 표시</summary>
    private void ShowSlideGuide()
    {
        ClearSlideGuide();
        if (GridManager.Instance == null) return;

        bool isHorizontal = direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight;
        string arrow;
        switch (direction)
        {
            case SlideDirection.FromLeft:   arrow = "\u25B6"; break; // ▶
            case SlideDirection.FromRight:  arrow = "\u25C0"; break; // ◀
            case SlideDirection.FromTop:    arrow = "\u25BC"; break; // ▼
            case SlideDirection.FromBottom: arrow = "\u25B2"; break; // ▲
            default: arrow = "\u25B6"; break;
        }

        for (int i = 0; i < GridManager.GRID_SIZE; i++)
        {
            int r = isHorizontal ? lineIndex : i;
            int c = isHorizontal ? i : lineIndex;
            Vector3 pos = GridManager.Instance.GridToWorldPosition(r, c);

            GameObject guideObj = new GameObject($"Guide_{r}_{c}");
            guideObj.transform.position = pos;

            TMPro.TextMeshPro tmp = guideObj.AddComponent<TMPro.TextMeshPro>();
            tmp.text = arrow;
            tmp.fontSize = 4f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 1f, 1f, 0.2f);
            tmp.sortingOrder = 3;
            tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(2f, 2f);

            guideArrows.Add(guideObj);
        }
    }

    private void ClearSlideGuide()
    {
        foreach (GameObject g in guideArrows)
            if (g != null) Destroy(g);
        guideArrows.Clear();
    }
}
