using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// DR-001: Slide 프리뷰 시스템
/// 진입점 호버 시 Slide 결과를 프리뷰로 표시
///
/// 전략:
/// 1. 영향받는 라인의 원본 카드들을 어둡게 처리 (dimming)
/// 2. 시뮬레이션 결과 위치에 프리뷰 카드 표시
/// 3. 퇴장될 카드에 빨간 테두리 강조
/// 4. 예상 점수 변화량 +N 표시
/// </summary>
public class SlidePreviewManager : MonoBehaviour
{
    public static SlidePreviewManager Instance { get; private set; }

    private List<GameObject> previewObjects = new List<GameObject>();
    private GameObject scoreDeltaObj;

    // 어둡게 처리한 원본 카드들의 원래 색상 복원용
    private List<(SpriteRenderer sr, Color originalColor)> dimmedCards = new List<(SpriteRenderer, Color)>();
    private List<(TextMeshPro tmp, Color originalColor)> dimmedTexts = new List<(TextMeshPro, Color)>();

    public bool IsPreviewActive { get; private set; }
    private SlideDirection previewDirection;
    private int previewLineIndex;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void ShowPreview(SlideDirection direction, int lineIndex)
    {
        if (GameManager.Instance == null || GridManager.Instance == null) return;
        if (GameManager.Instance.CurrentState == GameState.CascadePhase) return;

        CardData currentCard = GameManager.Instance.CurrentCard;
        if (currentCard == null) return;

        if (IsPreviewActive && previewDirection == direction && previewLineIndex == lineIndex)
            return;

        HidePreview();

        previewDirection = direction;
        previewLineIndex = lineIndex;
        IsPreviewActive = true;

        GridManager gm = GridManager.Instance;
        bool isHorizontal = direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight;

        // 1) 현재 그리드 데이터 백업
        CardData[,] backup = new CardData[GridManager.GRID_SIZE, GridManager.GRID_SIZE];
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
                backup[r, c] = gm.GetCard(r, c);

        // 2) 퇴장 카드 확인
        CardData exitCard = gm.PeekExitCard(direction, lineIndex);

        // 3) 현재 점수
        int currentScore = ScoreCalculator.Instance != null
            ? ScoreCalculator.Instance.CalculateTotalScore() : 0;

        // 4) 시뮬레이션
        gm.SlideCardDataOnly(currentCard, direction, lineIndex);

        // 5) 시뮬레이션 후 점수
        int previewScore = ScoreCalculator.Instance != null
            ? ScoreCalculator.Instance.CalculateTotalScore() : 0;
        int scoreDelta = previewScore - currentScore;

        // 6) 영향받는 라인의 원본 카드 비주얼을 어둡게
        DimAffectedLine(isHorizontal, lineIndex);

        // 7) 시뮬레이션 결과 위치에 프리뷰 카드 생성
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
        {
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                // 영향받는 라인만 프리뷰
                bool inLine = isHorizontal ? (r == lineIndex) : (c == lineIndex);
                if (!inLine) continue;

                CardData previewCard = gm.GetCard(r, c);
                if (previewCard != null)
                {
                    Vector3 pos = gm.GridToWorldPosition(r, c);
                    bool isNewCard = (previewCard == currentCard);
                    GameObject preview = CreatePreviewCard(previewCard, pos, isNewCard);
                    previewObjects.Add(preview);
                }
            }
        }

        // 8) 퇴장 카드 강조 (원본 위치에)
        if (exitCard != null)
        {
            for (int r = 0; r < GridManager.GRID_SIZE; r++)
            {
                for (int c = 0; c < GridManager.GRID_SIZE; c++)
                {
                    if (backup[r, c] == exitCard)
                    {
                        Vector3 pos = gm.GridToWorldPosition(r, c);
                        previewObjects.Add(CreateExitHighlight(pos));
                        goto exitFound;
                    }
                }
            }
            exitFound:;
        }

        // 9) 점수 변화량 표시
        ShowScoreDelta(scoreDelta);

        // 10) 그리드 데이터 복원
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
                gm.PlaceCardDataOnly(backup[r, c], r, c);
    }

    public void HidePreview()
    {
        if (!IsPreviewActive) return;

        // 프리뷰 오브젝트 제거
        foreach (GameObject obj in previewObjects)
            if (obj != null) Destroy(obj);
        previewObjects.Clear();

        if (scoreDeltaObj != null)
        {
            Destroy(scoreDeltaObj);
            scoreDeltaObj = null;
        }

        // 어둡게 했던 원본 카드 색상 복원
        foreach (var (sr, originalColor) in dimmedCards)
            if (sr != null) sr.color = originalColor;
        dimmedCards.Clear();

        foreach (var (tmp, originalColor) in dimmedTexts)
            if (tmp != null) tmp.color = originalColor;
        dimmedTexts.Clear();

        IsPreviewActive = false;
    }

    /// <summary>
    /// 영향받는 라인의 원본 카드 비주얼을 어둡게 처리
    /// </summary>
    private void DimAffectedLine(bool isHorizontal, int lineIndex)
    {
        GridManager gm = GridManager.Instance;

        for (int i = 0; i < GridManager.GRID_SIZE; i++)
        {
            int r = isHorizontal ? lineIndex : i;
            int c = isHorizontal ? i : lineIndex;

            GameObject cardObj = gm.GetCardObject(r, c);
            if (cardObj == null) continue;

            // 메인 SpriteRenderer + 모든 자식 SpriteRenderer를 어둡게
            SpriteRenderer[] renderers = cardObj.GetComponentsInChildren<SpriteRenderer>();
            foreach (SpriteRenderer sr in renderers)
            {
                dimmedCards.Add((sr, sr.color));
                sr.color = new Color(sr.color.r * 0.3f, sr.color.g * 0.3f, sr.color.b * 0.3f, sr.color.a * 0.4f);
            }

            // TMP 텍스트도 어둡게
            TextMeshPro[] tmps = cardObj.GetComponentsInChildren<TextMeshPro>();
            foreach (TextMeshPro tmp in tmps)
            {
                dimmedTexts.Add((tmp, tmp.color));
                Color c2 = tmp.color;
                tmp.color = new Color(c2.r, c2.g, c2.b, c2.a * 0.2f);
            }
        }
    }

    /// <summary>
    /// 프리뷰 카드 생성 (이동 후 위치에 표시)
    /// </summary>
    private GameObject CreatePreviewCard(CardData data, Vector3 position, bool isNewEntry)
    {
        Color symbolColor = CardUI.GetSymbolColor(data.symbol);
        // 새로 진입하는 카드는 약간 밝게, 기존 카드는 일반 밝기
        float alpha = isNewEntry ? 0.85f : 0.7f;
        Color bgColor = new Color(symbolColor.r, symbolColor.g, symbolColor.b, alpha);

        GameObject card = new GameObject($"Preview_{data.cardName}");
        card.transform.parent = transform;
        card.transform.position = position;

        // 배경
        SpriteRenderer bg = card.AddComponent<SpriteRenderer>();
        bg.sprite = CreateSquareSprite();
        bg.color = bgColor;
        bg.sortingOrder = 10;
        card.transform.localScale = new Vector3(2.97f, 3.74f, 1f);

        // 테두리
        float bw = 0.025f;
        Color borderColor = isNewEntry
            ? new Color(1f, 1f, 0.5f, 0.8f)   // 새 카드: 노란 테두리
            : new Color(1f, 1f, 1f, 0.4f);     // 기존 카드: 흰 테두리
        CreateBorder(card.transform, new Vector3(0f, 0.5f, -0.01f), 1f, bw, borderColor);
        CreateBorder(card.transform, new Vector3(0f, -0.5f, -0.01f), 1f, bw, borderColor);
        CreateBorder(card.transform, new Vector3(-0.5f, 0f, -0.01f), bw, 1f, borderColor);
        CreateBorder(card.transform, new Vector3(0.5f, 0f, -0.01f), bw, 1f, borderColor);

        // 카드 이름
        AddPreviewText(card, "Name",
            new Vector3(0f, 0.32f, 0f),
            data.cardName,
            3f, new Color(1f, 1f, 1f, 0.9f));

        // 심볼 글리프
        AddPreviewText(card, "Glyph",
            new Vector3(0f, 0.05f, 0f),
            CardSymbolUtil.GetGlyph(data.symbol),
            8f, new Color(1f, 1f, 1f, 0.7f));

        return card;
    }

    /// <summary>
    /// 퇴장 카드 강조 (빨간 테두리 오버레이)
    /// </summary>
    private GameObject CreateExitHighlight(Vector3 position)
    {
        GameObject highlight = new GameObject("ExitHighlight");
        highlight.transform.parent = transform;
        highlight.transform.position = position;
        highlight.transform.localScale = new Vector3(3.1f, 3.88f, 1f); // 카드보다 살짝 크게

        // 빨간 반투명 배경
        SpriteRenderer overlay = highlight.AddComponent<SpriteRenderer>();
        overlay.sprite = CreateSquareSprite();
        overlay.color = new Color(1f, 0.15f, 0.15f, 0.3f);
        overlay.sortingOrder = 9; // 원본 카드 위, 프리뷰 카드 아래

        // 굵은 빨간 테두리
        float bw = 0.035f;
        Color redBorder = new Color(1f, 0.25f, 0.25f, 0.9f);
        CreateBorder(highlight.transform, new Vector3(0f, 0.5f, -0.01f), 1f, bw, redBorder);
        CreateBorder(highlight.transform, new Vector3(0f, -0.5f, -0.01f), 1f, bw, redBorder);
        CreateBorder(highlight.transform, new Vector3(-0.5f, 0f, -0.01f), bw, 1f, redBorder);
        CreateBorder(highlight.transform, new Vector3(0.5f, 0f, -0.01f), bw, 1f, redBorder);

        // "퇴장" 텍스트
        AddPreviewText(highlight, "ExitLabel",
            new Vector3(0f, -0.35f, -0.02f),
            "퇴장",
            2.5f, new Color(1f, 0.5f, 0.5f, 0.9f));

        return highlight;
    }

    private void ShowScoreDelta(int delta)
    {
        if (scoreDeltaObj != null)
        {
            Destroy(scoreDeltaObj);
            scoreDeltaObj = null;
        }

        GridManager gm = GridManager.Instance;
        Vector3 topRight = gm.GridToWorldPosition(0, GridManager.GRID_SIZE - 1);
        Vector3 deltaPos = topRight + new Vector3(2.5f, 1.5f, 0f);

        scoreDeltaObj = new GameObject("ScoreDelta");
        scoreDeltaObj.transform.parent = transform;
        scoreDeltaObj.transform.position = deltaPos;

        TextMeshPro tmp = scoreDeltaObj.AddComponent<TextMeshPro>();
        TMP_FontAsset font = gm.GetFont();
        if (font != null) tmp.font = font;

        if (delta > 0)
        {
            tmp.text = $"+{delta}";
            tmp.color = new Color(0.3f, 1f, 0.5f, 0.9f);
        }
        else if (delta < 0)
        {
            tmp.text = delta.ToString();
            tmp.color = new Color(1f, 0.4f, 0.4f, 0.9f);
        }
        else
        {
            tmp.text = "\u00B10";
            tmp.color = new Color(0.7f, 0.7f, 0.7f, 0.7f);
        }

        tmp.fontSize = 8f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.sortingOrder = 15;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(4f, 2f);
    }

    // ============================================================
    // 유틸리티
    // ============================================================

    private void CreateBorder(Transform parent, Vector3 localPos, float w, float h, Color color)
    {
        GameObject edge = new GameObject("Border");
        edge.transform.SetParent(parent);
        edge.transform.localPosition = localPos;
        edge.transform.localScale = new Vector3(w, h, 1f);
        SpriteRenderer sr = edge.AddComponent<SpriteRenderer>();
        sr.sprite = CreateSquareSprite();
        sr.color = color;
        sr.sortingOrder = 12;
    }

    private void AddPreviewText(GameObject parent, string name, Vector3 localPos,
        string text, float size, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.parent = parent.transform;
        obj.transform.localPosition = localPos;
        obj.transform.localScale = Vector3.one;

        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        TMP_FontAsset font = GridManager.Instance != null ? GridManager.Instance.GetFont() : null;
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.sortingOrder = 13;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(0.9f, 0.3f);
    }

    private static Sprite cachedSquareSprite;
    private static Sprite CreateSquareSprite()
    {
        if (cachedSquareSprite != null) return cachedSquareSprite;

        Texture2D tex = new Texture2D(4, 4);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        tex.filterMode = FilterMode.Point;

        cachedSquareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        return cachedSquareSprite;
    }
}
