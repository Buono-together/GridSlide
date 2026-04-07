using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 타입별 퇴장 효과 — 로직 + 시각 이펙트 (코루틴 + Color.Lerp)
///
///   Blade  → 같은 행 +3점 버프 + 빨간 펄스 + "+3" 팝업
///   Shield → 칸 1턴 잠금 + 파란 오버레이 + "LOCK"
///   Crystal → 점수 x1.5 + 보라 전체 플래시 + "x1.5"
///   Leaf   → Leaf 영구 +1 + 초록 펄스 + "+1" 팝업
///   Scroll → 덱 탑 2장 교체 + "PEEK" 미리보기
///   Coin   → 골드 +3 + "+3G" 팝업
///
/// TypeScript 비유:
/// const exitEffects: Record<CardSymbol, (ctx) => { logic(); visual(); }> = { ... }
/// </summary>
public class ExitEffectManager : MonoBehaviour
{
    public static ExitEffectManager Instance { get; private set; }

    public event Action<string> OnExitEffect;

    // 라운드 퇴장 통계 (HUD 누적 표시용)
    public int RoundBladeBuffPerCard { get; private set; }
    public int RoundBladeExitCount { get; private set; }
    public int RoundShieldBuffTotal { get; private set; }
    public int RoundLeafBuffPerCard { get; private set; }
    public int RoundLeafExitCount { get; private set; }
    public int RoundCoinGoldTotal { get; private set; }
    public int RoundScrollCount { get; private set; }

    public void ResetRoundStats()
    {
        RoundBladeBuffPerCard = 0;
        RoundBladeExitCount = 0;
        RoundShieldBuffTotal = 0;
        RoundLeafBuffPerCard = 0;
        RoundLeafExitCount = 0;
        RoundCoinGoldTotal = 0;
        RoundScrollCount = 0;
    }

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
    // 메인 진입점
    // ============================================================

    public void ProcessExitEffect(CardData exitedCard, SlideDirection direction, int lineIndex)
    {
        // 연쇄 배율
        float chainMult = GameManager.Instance != null ? GameManager.Instance.GetChainMultiplier() : 1f;
        int chainCount = GameManager.Instance != null ? GameManager.Instance.ConsecutiveExitCount : 0;

        Debug.Log($"[퇴장] {exitedCard.cardName} ({exitedCard.symbol}) 퇴장 효과 발동 (연쇄 {chainCount}회, x{chainMult})");
        ExecuteExitEffect(exitedCard, direction, lineIndex, chainMult);

        // 연쇄 시각 표시 (2연속 이상)
        if (chainCount >= 2)
            ShowChainVisual(chainCount, direction, lineIndex);

        // ECHO 유물: 2회 발동 (라운드당 1회)
        RelicManager rm = RelicManager.Instance;
        if (rm != null && rm.HasRelic(RelicType.ECHO) && !rm.EchoUsedThisRound)
        {
            rm.EchoUsedThisRound = true;
            Debug.Log("[퇴장] ECHO 유물 발동! 이펙트 2회째");
            ExecuteExitEffect(exitedCard, direction, lineIndex, chainMult);
        }
    }

    private void ExecuteExitEffect(CardData exitedCard, SlideDirection direction, int lineIndex, float chainMult = 1f)
    {
        // 유물 수치 조회
        bool hasRM = RelicManager.Instance != null;

        switch (exitedCard.symbol)
        {
            case CardSymbol.Blade:
            {
                int targetRow = GetExitRow(direction, lineIndex);
                int baseBuff = (hasRM && RelicManager.Instance.HasRelic(RelicType.BLADE_EXIT_BOOST)) ? 5 : 3;
                int buff = Mathf.RoundToInt(baseBuff * chainMult);
                int buffed = LogicBlade(targetRow, buff);
                StartCoroutine(VisualBlade(targetRow, buff));
                string msg = $"Blade 퇴장 — {targetRow}행 카드 {buffed}장에 +{buff}점";
                Debug.Log($"[퇴장] {msg}");
                OnExitEffect?.Invoke(msg);
                break;
            }
            case CardSymbol.Shield:
            {
                int centerR = GridManager.GRID_SIZE / 2;
                int centerC = GridManager.GRID_SIZE / 2;
                int baseShield = Mathf.RoundToInt(1 * chainMult);
                int buffed = LogicShield(centerR, centerC, baseShield);
                StartCoroutine(VisualShield(centerR, centerC));
                if (hasRM && RelicManager.Instance.HasRelic(RelicType.SHIELD_LOCK_EXTEND))
                    RelicManager.Instance.ShieldLockExtraTurns = 1;
                string msg = $"Shield 퇴장 — 중앙 십자 {buffed}장 +{baseShield} & 잠금";
                Debug.Log($"[퇴장] {msg}");
                OnExitEffect?.Invoke(msg);
                break;
            }
            case CardSymbol.Crystal:
            {
                float mult = (hasRM && RelicManager.Instance.HasRelic(RelicType.CRYSTAL_MULT_BOOST)) ? 1.7f : 1.5f;
                float multiplier = LogicCrystal(mult);
                StartCoroutine(VisualCrystal(multiplier));
                string msg = $"Crystal 퇴장 — 배율 x{multiplier:F1}";
                Debug.Log($"[퇴장] {msg}");
                OnExitEffect?.Invoke(msg);
                break;
            }
            case CardSymbol.Leaf:
            {
                int baseLeaf = (hasRM && RelicManager.Instance.HasRelic(RelicType.LEAF_BUFF_BOOST)) ? 2 : 1;
                int leafBuff = Mathf.RoundToInt(baseLeaf * chainMult);
                int buffed = LogicLeaf(leafBuff);
                StartCoroutine(VisualLeaf(leafBuff));
                string msg = $"Leaf 퇴장 — Leaf {buffed}장에 영구 +{leafBuff}";
                Debug.Log($"[퇴장] {msg}");
                OnExitEffect?.Invoke(msg);
                break;
            }
            case CardSymbol.Scroll:
            {
                int peekCount = (hasRM && RelicManager.Instance.HasRelic(RelicType.SCROLL_PEEK_EXTEND)) ? 3 : 2;
                string scrollMsg = LogicScroll(peekCount);
                Vector3 exitPos = GetExitWorldPos(direction, lineIndex);
                StartCoroutine(VisualScroll(exitPos));
                Debug.Log($"[퇴장] {scrollMsg}");
                OnExitEffect?.Invoke(scrollMsg);
                break;
            }
            case CardSymbol.Coin:
            {
                int baseCoin = (hasRM && RelicManager.Instance.HasRelic(RelicType.COIN_GOLD_BOOST)) ? 5 : 3;
                int coinGold = Mathf.RoundToInt(baseCoin * chainMult);
                int gold = LogicCoin(coinGold);
                Vector3 exitPos = GetExitWorldPos(direction, lineIndex);
                StartCoroutine(VisualCoin(exitPos));
                string msg = $"Coin 퇴장 — 골드 +{coinGold} (현재: {gold}G)";
                Debug.Log($"[퇴장] {msg}");
                OnExitEffect?.Invoke(msg);
                break;
            }
        }
    }

    // ============================================================
    // 위치 유틸리티
    // ============================================================

    private int GetExitRow(SlideDirection direction, int lineIndex)
    {
        if (direction == SlideDirection.FromLeft || direction == SlideDirection.FromRight)
            return lineIndex;
        return direction == SlideDirection.FromTop ? GridManager.GRID_SIZE - 1 : 0;
    }

    private (int row, int col) GetExitPosition(SlideDirection direction, int lineIndex)
    {
        switch (direction)
        {
            case SlideDirection.FromLeft:   return (lineIndex, GridManager.GRID_SIZE - 1);
            case SlideDirection.FromRight:  return (lineIndex, 0);
            case SlideDirection.FromTop:    return (GridManager.GRID_SIZE - 1, lineIndex);
            case SlideDirection.FromBottom: return (0, lineIndex);
            default: return (0, 0);
        }
    }

    private Vector3 GetExitWorldPos(SlideDirection direction, int lineIndex)
    {
        var (row, col) = GetExitPosition(direction, lineIndex);
        return GridManager.Instance.GridToWorldPosition(row, col);
    }

    // ============================================================
    // 로직 효과 (데이터 변경만, 비주얼 없음)
    // ============================================================

    private int LogicBlade(int targetRow, int buffAmount = 3)
    {
        CardData[] rowCards = GridManager.Instance.GetRow(targetRow);
        int buffed = 0;
        foreach (CardData card in rowCards)
        {
            if (card != null) { card.bonusPoints += buffAmount; buffed++; }
        }
        RoundBladeBuffPerCard = buffAmount;
        RoundBladeExitCount++;
        return buffed;
    }

    private int LogicShield(int centerRow, int centerCol, int buffAmount = 1)
    {
        // 효과 1: 중앙 십자 5칸 카드 전부 +N점
        HashSet<Vector2Int> affected = new HashSet<Vector2Int>();
        for (int c = 0; c < GridManager.GRID_SIZE; c++) affected.Add(new Vector2Int(centerRow, c));
        for (int r = 0; r < GridManager.GRID_SIZE; r++) affected.Add(new Vector2Int(r, centerCol));

        int buffed = 0;
        foreach (Vector2Int pos in affected)
        {
            CardData card = GridManager.Instance.GetCard(pos.x, pos.y);
            if (card != null) { card.bonusPoints += buffAmount; buffed++; }
        }

        // 효과 2: 중앙 행+열 잠금 1턴 (해당 행/열 Slide만 차단)
        GridManager.Instance.LockCross(centerRow, centerCol);

        RoundShieldBuffTotal += buffed;
        return buffed;
    }

    private float LogicCrystal(float mult = 1.5f)
    {
        GameManager gm = GameManager.Instance;
        gm.ScoreMultiplier *= mult;
        return gm.ScoreMultiplier;
    }

    private int LogicLeaf(int buffAmount = 1)
    {
        int buffed = 0;
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData card = GridManager.Instance.GetCard(r, c);
                if (card != null && card.symbol == CardSymbol.Leaf)
                {
                    card.bonusPoints += buffAmount;
                    buffed++;
                }
            }
        RoundLeafBuffPerCard = buffAmount;
        RoundLeafExitCount++;
        return buffed;
    }

    private string LogicScroll(int peekCount = 2)
    {
        RoundScrollCount++;
        List<CardData> topN = DeckManager.Instance.PeekTopCards(peekCount);
        if (topN.Count >= 2)
        {
            DeckManager.Instance.SwapTopTwo();
            return $"Scroll 퇴장 — 덱 탑 교체: {topN[0].cardName} \u2194 {topN[1].cardName} ({peekCount}장 확인)";
        }
        return "Scroll 퇴장 — 덱 부족, 교체 불가";
    }

    private int LogicCoin(int goldAmount = 3)
    {
        GameManager gm = GameManager.Instance;
        gm.Gold += goldAmount;
        RoundCoinGoldTotal += goldAmount;
        return gm.Gold;
    }

    // ============================================================
    // 시각 이펙트 — Blade: 빨간 펄스 + "+3" 팝업
    // ============================================================

    private IEnumerator VisualBlade(int targetRow, int buffAmount = 3)
    {
        Color pulseColor = new Color(1f, 0.2f, 0.15f);

        for (int col = 0; col < GridManager.GRID_SIZE; col++)
        {
            GameObject cardObj = GridManager.Instance.GetCardObject(targetRow, col);
            if (cardObj == null) continue;

            StartCoroutine(PulseCardColor(cardObj, pulseColor, 0.3f));

            Vector3 pos = GridManager.Instance.GridToWorldPosition(targetRow, col);
            SpawnFloatingText(pos, $"+{buffAmount}", pulseColor, 7f, 0.8f);
        }

        yield break;
    }

    // ============================================================
    // 시각 이펙트 — Shield: 십자 파란 라인 + "+1" 팝업
    // ============================================================

    private IEnumerator VisualShield(int centerRow, int centerCol)
    {
        Color shieldBlue = new Color(0.3f, 0.6f, 1f);

        // 중앙 십자 5칸 카드에 파란 펄스 + "+1" 팝업
        HashSet<Vector2Int> affected = new HashSet<Vector2Int>();
        for (int c = 0; c < GridManager.GRID_SIZE; c++) affected.Add(new Vector2Int(centerRow, c));
        for (int r = 0; r < GridManager.GRID_SIZE; r++) affected.Add(new Vector2Int(r, centerCol));

        foreach (Vector2Int pos in affected)
        {
            GameObject cardObj = GridManager.Instance.GetCardObject(pos.x, pos.y);
            if (cardObj != null)
                StartCoroutine(PulseCardColor(cardObj, shieldBlue, 0.4f));

            if (GridManager.Instance.GetCard(pos.x, pos.y) != null)
            {
                Vector3 worldPos = GridManager.Instance.GridToWorldPosition(pos.x, pos.y);
                SpawnFloatingText(worldPos, "+1", shieldBlue, 7f, 0.8f);
            }
        }

        yield break;
    }

    // ============================================================
    // 시각 이펙트 — Leaf: 초록 펄스 + "+1" 팝업
    // ============================================================

    private IEnumerator VisualLeaf(int buffAmount = 2)
    {
        Color pulseColor = new Color(0.3f, 1f, 0.5f);

        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData card = GridManager.Instance.GetCard(r, c);
                if (card == null || card.symbol != CardSymbol.Leaf) continue;

                GameObject cardObj = GridManager.Instance.GetCardObject(r, c);
                if (cardObj == null) continue;

                StartCoroutine(PulseCardColor(cardObj, pulseColor, 0.3f));
                Vector3 pos = GridManager.Instance.GridToWorldPosition(r, c);
                SpawnFloatingText(pos, $"+{buffAmount}", pulseColor, 7f, 0.8f);

                // 버프 배지 업데이트 + 펄스
                Transform badgeTr = cardObj.transform.Find("BuffBadge");
                if (badgeTr != null)
                {
                    badgeTr.gameObject.SetActive(true);
                    TextMeshPro tmp = badgeTr.GetComponentInChildren<TextMeshPro>();
                    if (tmp != null) tmp.text = $"+{card.bonusPoints}";
                    StartCoroutine(PulseBadgeScale(badgeTr));
                }
            }

        yield break;
    }

    /// <summary>배지 스케일 펄스 — 1.5배로 커졌다 원래로</summary>
    private IEnumerator PulseBadgeScale(Transform badge)
    {
        if (badge == null) yield break;

        Vector3 original = badge.localScale;
        Vector3 big = original * 1.5f;
        float dur = 0.25f;
        float half = dur * 0.5f;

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
    }

    // ============================================================
    // 시각 이펙트 — Scroll: "PEEK" + 덱 탑 2장 미리보기
    // ============================================================

    private IEnumerator VisualScroll(Vector3 exitPos)
    {
        List<CardData> top2 = DeckManager.Instance.PeekTopCards(2);

        // "PEEK" 텍스트
        string peekContent = "PEEK";
        if (top2.Count > 0)
        {
            peekContent += "\n";
            foreach (CardData card in top2)
            {
                string glyph = CardSymbolUtil.GetGlyph(card.symbol);
                peekContent += $"{glyph}{card.cardName} ";
            }
        }

        // 그리드 위쪽에 표시
        Vector3 displayPos = new Vector3(0f, 7f, 0f);

        GameObject peekObj = new GameObject("PeekDisplay");
        peekObj.transform.position = displayPos;

        TextMeshPro tmp = peekObj.AddComponent<TextMeshPro>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = peekContent;
        tmp.fontSize = 5;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.95f, 0.77f, 0.06f);
        tmp.sortingOrder = 10;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(8f, 3f);

        // 1.5초 표시
        yield return new WaitForSeconds(1.5f);

        // 페이드아웃
        float fadeDur = 0.3f;
        float elapsed = 0f;
        Color startColor = tmp.color;
        while (elapsed < fadeDur)
        {
            Color c = startColor;
            c.a = Mathf.Lerp(1f, 0f, elapsed / fadeDur);
            tmp.color = c;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(peekObj);
    }

    // ============================================================
    // 시각 이펙트 — Coin: "+3G" 팝업
    // ============================================================

    private IEnumerator VisualCoin(Vector3 exitPos)
    {
        SpawnFloatingText(exitPos, "+3G", new Color(0.85f, 0.65f, 0.13f), 8f, 1f);
        yield break;
    }

    // ============================================================
    // 시각 이펙트 — Crystal: 보라 전체 플래시 + "x1.5"
    // ============================================================

    private IEnumerator VisualCrystal(float multiplier)
    {
        // 1) 화면 전체 보라 플래시
        yield return StartCoroutine(ScreenFlash(new Color(0.6f, 0.2f, 0.8f, 0.6f), 0.2f));

        // 2) 배율 텍스트 크게 표시
        SpawnFloatingText(Vector3.zero, $"x{multiplier:F1}", new Color(0.8f, 0.4f, 1f), 14f, 1.2f);
    }

    // ============================================================
    // 공통 헬퍼 — 카드 배경색 펄스 (코루틴 + Color.Lerp)
    // ============================================================

    private IEnumerator PulseCardColor(GameObject cardObj, Color pulseColor, float duration)
    {
        SpriteRenderer sr = cardObj != null ? cardObj.GetComponent<SpriteRenderer>() : null;
        if (sr == null) yield break;

        Color original = sr.color;
        float half = duration * 0.5f;

        // 원래색 → 펄스색
        float elapsed = 0f;
        while (elapsed < half)
        {
            if (sr == null) yield break;
            sr.color = Color.Lerp(original, pulseColor, elapsed / half);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // 펄스색 → 원래색
        elapsed = 0f;
        while (elapsed < half)
        {
            if (sr == null) yield break;
            sr.color = Color.Lerp(pulseColor, original, elapsed / half);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (sr != null) sr.color = original;
    }

    // ============================================================
    // EVOLUTION 변환 이펙트
    // ============================================================

    /// <summary>점수 변동 이펙트 (카드 위 +N 표시)</summary>
    public void SpawnScoreChangeEffect(Vector3 worldPos, string text, Color color)
    {
        SpawnFloatingText(worldPos + Vector3.up * 0.5f, text, color, 5f, 0.6f);
    }

    /// <summary>연쇄 퇴장 시각 표시</summary>
    private void ShowChainVisual(int chainCount, SlideDirection direction, int lineIndex)
    {
        Color chainColor;
        float chainSize;
        if (chainCount >= 4) { chainColor = new Color(1f, 0.2f, 0.15f); chainSize = 12f; }
        else if (chainCount == 3) { chainColor = new Color(1f, 0.6f, 0.1f); chainSize = 10f; }
        else { chainColor = new Color(1f, 0.9f, 0.2f); chainSize = 8f; }

        Vector3 pos = new Vector3(0f, 3f, 0f); // 그리드 위쪽
        SpawnFloatingText(pos, $"x{chainCount} CHAIN!", chainColor, chainSize, 1f);
    }

    /// <summary>EVOLUTION 카드 변환 시 "진화!" 팝업</summary>
    public void SpawnEvolutionEffect(Vector3 worldPos)
    {
        SpawnFloatingText(worldPos, "진화!", new Color(0.1f, 0.9f, 0.3f), 10f, 1.2f);
    }

    /// <summary>CLEAR! 화면 중앙 큰 텍스트 + 스케일 펄스</summary>
    public void SpawnClearEffect()
    {
        StartCoroutine(ClearEffectRoutine());
    }

    private IEnumerator ClearEffectRoutine()
    {
        GameObject obj = new GameObject("ClearText");
        obj.transform.position = new Vector3(0f, 1f, 0f);

        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = "CLEAR!";
        tmp.fontSize = 20f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.2f, 1f, 0.4f);
        tmp.sortingOrder = 15;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, 4f);

        // 스케일 펄스: 0→1.2→1.0 (0.3초) → 대기 (0.7초) → 페이드 (0.3초)
        Vector3 targetScale = Vector3.one * 1.2f;
        Vector3 normalScale = Vector3.one;
        obj.transform.localScale = Vector3.zero;

        float elapsed = 0f;
        // 확대
        while (elapsed < 0.15f)
        {
            obj.transform.localScale = Vector3.Lerp(Vector3.zero, targetScale, elapsed / 0.15f);
            elapsed += Time.deltaTime;
            yield return null;
        }
        // 정상 크기로
        elapsed = 0f;
        while (elapsed < 0.15f)
        {
            obj.transform.localScale = Vector3.Lerp(targetScale, normalScale, elapsed / 0.15f);
            elapsed += Time.deltaTime;
            yield return null;
        }
        obj.transform.localScale = normalScale;

        yield return new WaitForSeconds(0.7f);

        // 페이드아웃
        elapsed = 0f;
        Color startColor = tmp.color;
        while (elapsed < 0.3f)
        {
            Color c = startColor;
            c.a = 1f - elapsed / 0.3f;
            tmp.color = c;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(obj);
    }

    // ============================================================
    // 공통 헬퍼 — 플로팅 텍스트 (위로 올라가며 페이드아웃)
    // ============================================================

    private void SpawnFloatingText(Vector3 worldPos, string text, Color color, float fontSize, float duration)
    {
        StartCoroutine(FloatingTextRoutine(worldPos, text, color, fontSize, duration));
    }

    private IEnumerator FloatingTextRoutine(Vector3 startPos, string text, Color color, float fontSize, float duration)
    {
        GameObject obj = new GameObject("FloatingText");
        obj.transform.position = startPos;

        TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.sortingOrder = 10;
        tmp.GetComponent<RectTransform>().sizeDelta = new Vector2(4f, 2f);

        Vector3 endPos = startPos + Vector3.up * 2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            obj.transform.position = Vector3.Lerp(startPos, endPos, t);
            Color c = color;
            c.a = 1f - (t * t); // ease-in fade
            tmp.color = c;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(obj);
    }

    // ============================================================
    // 공통 헬퍼 — 전체 화면 플래시 (UI Canvas 오버레이)
    // ============================================================

    private IEnumerator ScreenFlash(Color color, float duration)
    {
        // 임시 Canvas 생성 (sortingOrder 300 = 모든 UI 위에)
        GameObject canvasObj = new GameObject("FlashCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;

        // 전체 화면 이미지
        GameObject imgObj = new GameObject("FlashImage");
        imgObj.AddComponent<RectTransform>();
        imgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform rect = imgObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = imgObj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        // 페이드아웃
        float elapsed = 0f;
        float startAlpha = color.a;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            Color c = color;
            c.a = Mathf.Lerp(startAlpha, 0f, t);
            img.color = c;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(canvasObj);
    }

    // ============================================================
    // 스프라이트 캐시
    // ============================================================

    private static Sprite cachedSquareSprite;
    private static Sprite GetSquareSprite()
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
}
