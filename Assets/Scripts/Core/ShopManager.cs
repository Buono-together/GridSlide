using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 상점 시스템 (v0.2)
/// 스테이지 클리어 후 열리는 상점 — 카드 구매, 카드 제거
/// ScriptableObject 파일 의존 없이 런타임에 CardData를 동적 생성
///
/// Stage별 해금 타입만 상점에 등장:
///   Stage 1 클리어 후: 기사(8G), 성벽(7G), 정찰병(5G), 폭풍(6G), 고독(6G), 뿌리(6G), 씨앗(5G)
///   Stage 2 클리어 후: + 고서(8G), 금고(7G)
///   Stage 3: + 수정거울(10G), 연금술사(15G)
///
/// TypeScript 비유:
/// const shopCatalog: CardDef[] = [
///   { name: '기사', symbol: 'Blade', cost: 5, ... },
///   ...
/// ];
/// const available = shopCatalog.filter(c => unlockedTypes.includes(c.symbol));
/// const market = shuffle(available).slice(0, 3);
/// </summary>
public class ShopManager : MonoBehaviour
{
    public static ShopManager Instance { get; private set; }

    [Header("비용")]
    [SerializeField] private int removeCardCost = 3;
    [SerializeField] private int maxRemovesPerShop = 2;
    private int removesUsedThisShop = 0;

    // 런타임 생성된 상점 카드 카탈로그
    private List<CardData> shopCatalog = new List<CardData>();

    // 상점 UI 참조
    private GameObject shopCanvas;
    private TextMeshProUGUI goldText;
    private Transform marketContainer;
    private Transform removeContainer;
    private Transform relicContainer;

    // 현재 진열 카드 / 유물
    private List<CardData> currentMarket = new List<CardData>();
    private List<RelicData> currentRelics = new List<RelicData>();

    // 이벤트
    public event Action OnShopClosed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        BuildShopCatalog();
    }

    private void Start()
    {
        if (StageManager.Instance != null)
        {
            StageManager.Instance.OnShopOpen += OpenShop;
            StageManager.Instance.OnGameOver += HandleGameOver;
            StageManager.Instance.OnRunComplete += HandleRunComplete;
            Debug.Log("[Shop:Debug] StageManager 이벤트 연결 완료");
        }
        else
        {
            Debug.LogWarning("[Shop:Debug] StageManager.Instance가 null — 이벤트 미연결!");
        }
    }

    // ============================================================
    // 상점 카탈로그 (런타임 생성)
    // ============================================================

    private void BuildShopCatalog()
    {
        shopCatalog.Clear();

        // --- Stage 1 해금 (Blade, Shield, Leaf) ---
        shopCatalog.Add(MakeCard("knight", "기사", CardSymbol.Blade, 8,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 5,
            "같은 행 ♠ 1개당 5점"));

        shopCatalog.Add(MakeCard("rampart", "성벽", CardSymbol.Shield, 7,
            ScoringType.CROSS_COUNT, CardSymbol.Shield, 3,
            "행+열 카드당 3점"));

        shopCatalog.Add(MakeCardPosition("scout", "정찰병", CardSymbol.Leaf, 5, 8,
            "모서리 8점, 기타 3점"));

        // 신규 카드 4장 (Stage 1)
        shopCatalog.Add(MakeCard("storm", "폭풍", CardSymbol.Blade, 6,
            ScoringType.EXIT_COUNT, CardSymbol.Blade, 3,
            "퇴장 카드 수당 3점"));

        shopCatalog.Add(MakeCard("solitude", "고독", CardSymbol.Shield, 6,
            ScoringType.ISOLATION, CardSymbol.Shield, 10,
            "인접에 방패 없으면 10점"));

        shopCatalog.Add(MakeCard("roots", "뿌리", CardSymbol.Leaf, 6,
            ScoringType.ACCUMULATOR, CardSymbol.Leaf, 3,
            "존재 턴당 3점"));

        shopCatalog.Add(MakeCardEvolution("evo_seed", "씨앗", CardSymbol.Leaf, 5,
            14, "3턴 생존 시 14점으로 변환"));

        // --- Stage 2 해금 (+ Scroll, Coin) ---
        shopCatalog.Add(MakeCard("tome", "고서", CardSymbol.Scroll, 8,
            ScoringType.COLUMN_VARIETY, CardSymbol.Scroll, 4,
            "같은 열 다른 타입당 4점"));

        shopCatalog.Add(MakeCard("vault", "금고", CardSymbol.Coin, 7,
            ScoringType.COLUMN_TYPE_COUNT, CardSymbol.Coin, 4,
            "같은 열 ♥ 1개당 4점"));

        // --- Stage 3 해금 (+ Crystal) ---
        shopCatalog.Add(MakeCard("mirror", "수정거울", CardSymbol.Crystal, 10,
            ScoringType.COPY_ADJACENT, CardSymbol.Crystal, 0,
            "인접 최고 점수 복사"));

        shopCatalog.Add(MakeCardThreshold("alchemist", "연금술사", CardSymbol.Crystal, 15,
            CardSymbol.Crystal, 12, 2,
            "수정 2개 이상이면 12점"));

        Debug.Log($"[Shop] 카탈로그 생성 완료: {shopCatalog.Count}종");
    }

    // ============================================================
    // CardData 런타임 팩토리 메서드
    // ============================================================

    private static CardData MakeCard(string id, string name, CardSymbol symbol, int cost,
        ScoringType scoring, CardSymbol target, int points, string desc)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = scoring;
        card.scoringTargetSymbol = target;
        card.pointsPerUnit = points;
        card.description = desc;
        card.name = $"Shop_{id}";
        return card;
    }

    private static CardData MakeCardPosition(string id, string name, CardSymbol symbol, int cost,
        int posBonus, string desc)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = ScoringType.POSITION_CORNER;
        card.scoringTargetSymbol = symbol;
        card.pointsPerUnit = posBonus;
        card.positionBonus = posBonus;
        card.description = desc;
        card.name = $"Shop_{id}";
        return card;
    }

    private static CardData MakeCardEvolution(string id, string name, CardSymbol symbol, int cost,
        int evolvedPoints, string desc)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = ScoringType.EVOLUTION;
        card.scoringTargetSymbol = symbol;
        card.pointsPerUnit = evolvedPoints; // 변환 후 점수
        card.description = desc;
        card.name = $"Shop_{id}";
        return card;
    }

    private static CardData MakeCardThreshold(string id, string name, CardSymbol symbol, int cost,
        CardSymbol target, int points, int threshold, string desc)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = ScoringType.THRESHOLD;
        card.scoringTargetSymbol = target;
        card.pointsPerUnit = points;
        card.thresholdCount = threshold;
        card.description = desc;
        card.name = $"Shop_{id}";
        return card;
    }

    // ============================================================
    // 상점 열기/닫기
    // ============================================================

    public void OpenShop()
    {
        Debug.Log("[Shop] === 상점 열림 ===");
        Debug.Log($"[Shop] 보유 골드: {GameManager.Instance.Gold}G");

        removesUsedThisShop = 0;
        GenerateMarket();
        GenerateRelicMarket();

        Debug.Log($"[Shop:Debug] GenerateMarket 완료 — currentMarket.Count={currentMarket.Count}, relics={currentRelics.Count}");

        CreateShopUI();

        Debug.Log($"[Shop:Debug] CreateShopUI 완료 — shopCanvas null? {shopCanvas == null}");
    }

    public void CloseShop()
    {
        Debug.Log("[Shop] === 상점 닫힘 ===");

        if (shopCanvas != null)
        {
            Destroy(shopCanvas);
            shopCanvas = null;
        }

        OnShopClosed?.Invoke();
        StageManager.Instance.AdvanceToNextStage();
    }

    // ============================================================
    // 카드 마켓 생성 — 해금 타입 기반 필터링
    // ============================================================

    private void GenerateMarket()
    {
        currentMarket.Clear();

        int stageIndex = StageManager.Instance != null ? StageManager.Instance.CurrentStageIndex : 0;
        int nextStage = Mathf.Min(stageIndex + 1, 2);

        HashSet<CardSymbol> unlocked = StageManager.Instance != null
            ? new HashSet<CardSymbol>(StageManager.Instance.GetUnlockedTypes(nextStage))
            : new HashSet<CardSymbol> { CardSymbol.Blade, CardSymbol.Shield, CardSymbol.Leaf };

        List<CardData> pool = shopCatalog.FindAll(c => unlocked.Contains(c.symbol));

        Debug.Log($"[Shop:Debug] 카탈로그={shopCatalog.Count}, 해금 타입={unlocked.Count}종, 필터 후 pool={pool.Count}");

        if (pool.Count == 0)
        {
            Debug.LogWarning("[Shop] 해금된 상점 카드 없음");
            return;
        }

        // Fisher-Yates 셔플 후 3장 선택
        List<CardData> shuffled = new List<CardData>(pool);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            CardData temp = shuffled[i];
            shuffled[i] = shuffled[j];
            shuffled[j] = temp;
        }

        int count = Mathf.Min(3, shuffled.Count);
        for (int i = 0; i < count; i++)
            currentMarket.Add(shuffled[i]);

        Debug.Log($"[Shop] 마켓 진열: {string.Join(", ", currentMarket.ConvertAll(c => $"{c.cardName}({c.cost}G)"))}");
    }

    // ============================================================
    // 유물 마켓 생성
    // ============================================================

    private void GenerateRelicMarket()
    {
        currentRelics.Clear();
        if (RelicManager.Instance == null) return;

        int stageIndex = StageManager.Instance != null ? StageManager.Instance.CurrentStageIndex : 0;
        int nextStage = Mathf.Min(stageIndex + 1, 2);

        // Stage 1 클리어 후(nextStage=1)부터 유물 등장
        if (nextStage < 1) return;

        currentRelics = RelicManager.Instance.PickRelicsForShop(nextStage);
        Debug.Log($"[Shop] 유물 진열: {currentRelics.Count}개");
    }

    // ============================================================
    // 카드 구매
    // ============================================================

    private void BuyCard(CardData card)
    {
        GameManager gm = GameManager.Instance;
        if (gm.Gold < card.cost)
        {
            Debug.Log($"[Shop] 골드 부족: {gm.Gold}G < {card.cost}G");
            return;
        }

        gm.Gold -= card.cost;

        // 구매한 카드의 사본을 덱에 추가 (원본 카탈로그 보존)
        CardData copy = ScriptableObject.CreateInstance<CardData>();
        copy.cardId = card.cardId;
        copy.cardName = card.cardName;
        copy.symbol = card.symbol;
        copy.cost = card.cost;
        copy.scoringType = card.scoringType;
        copy.scoringTargetSymbol = card.scoringTargetSymbol;
        copy.pointsPerUnit = card.pointsPerUnit;
        copy.thresholdCount = card.thresholdCount;
        copy.positionBonus = card.positionBonus;
        copy.secondaryTargetSymbol = card.secondaryTargetSymbol;
        copy.description = card.description;
        copy.name = card.name;

        DeckManager.Instance.AddCardToPool(copy);

        // 진열에서 제거 (한 번만 구매 가능)
        currentMarket.Remove(card);

        Debug.Log($"[Shop] 구매: {card.cardName} (-{card.cost}G, 잔액: {gm.Gold}G)");
        RefreshShopUI();
    }

    // ============================================================
    // 유물 구매
    // ============================================================

    private void BuyRelic(RelicData relic)
    {
        GameManager gm = GameManager.Instance;
        if (gm.Gold < relic.cost)
        {
            Debug.Log($"[Shop] 골드 부족: {gm.Gold}G < {relic.cost}G");
            return;
        }

        gm.Gold -= relic.cost;
        RelicManager.Instance.AddRelic(relic);
        currentRelics.Remove(relic);

        Debug.Log($"[Shop] 유물 구매: {relic.relicName} (-{relic.cost}G, 잔액: {gm.Gold}G)");
        RefreshShopUI();
    }

    // ============================================================
    // 카드 제거
    // ============================================================

    private void RemoveCard(CardData card)
    {
        GameManager gm = GameManager.Instance;
        if (removesUsedThisShop >= maxRemovesPerShop)
        {
            Debug.Log($"[Shop] 제거 횟수 초과: {removesUsedThisShop}/{maxRemovesPerShop}");
            return;
        }
        if (gm.Gold < removeCardCost)
        {
            Debug.Log($"[Shop] 골드 부족: {gm.Gold}G < {removeCardCost}G");
            return;
        }

        gm.Gold -= removeCardCost;
        removesUsedThisShop++;
        DeckManager.Instance.RemoveCardFromPool(card);

        Debug.Log($"[Shop] 제거: {card.cardName} (-{removeCardCost}G, 잔액: {gm.Gold}G, 제거 {removesUsedThisShop}/{maxRemovesPerShop})");
        RefreshShopUI();
    }

    // ============================================================
    // 상점 UI (전부 코드로 동적 생성)
    // ============================================================

    private void CreateShopUI()
    {
        // --- 1단계: 기존 캔버스 정리 ---
        if (shopCanvas != null)
        {
            Debug.Log("[Shop:Debug] 기존 shopCanvas 파괴");
            Destroy(shopCanvas);
        }

        // --- 2단계: Canvas 생성 ---
        shopCanvas = new GameObject("ShopCanvas");
        Canvas canvas = shopCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = shopCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        shopCanvas.AddComponent<GraphicRaycaster>();

        Debug.Log($"[Shop:Debug] Canvas 생성 — renderMode={canvas.renderMode}, sortingOrder={canvas.sortingOrder}, active={shopCanvas.activeSelf}");

        // --- 3단계: 전체 배경 ---
        GameObject bg = CreateRect(shopCanvas.transform, "Background");
        RectTransform bgRect = bg.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.1f, 0.14f, 0.95f);

        Debug.Log($"[Shop:Debug] Background — anchor=({bgRect.anchorMin}~{bgRect.anchorMax}), rect={bgRect.rect}, color={bgImg.color}");

        // --- 4단계: 제목 ---
        int displayStage = StageManager.Instance != null ? StageManager.Instance.CurrentStageIndex + 1 : 1;
        CreateLabel(bg.transform, "Title", new Vector2(0, -30), new Vector2(900, 80),
            $"SHOP \u2014 Stage {displayStage} Clear!", 42, Color.white);

        // --- 5단계: 골드 표시 ---
        int gold = GameManager.Instance != null ? GameManager.Instance.Gold : 0;
        goldText = CreateLabel(bg.transform, "GoldText", new Vector2(0, -105), new Vector2(500, 50),
            $"Gold: {gold}G", 34, new Color(1f, 0.85f, 0.2f));

        Debug.Log($"[Shop:Debug] Title, GoldText 생성 완료");

        // --- 6단계: 카드 마켓 섹션 ---
        CreateLabel(bg.transform, "MarketLabel", new Vector2(0, -165), new Vector2(500, 40),
            "카드 구매", 28, new Color(0.7f, 0.7f, 0.7f));

        GameObject mcObj = CreateRect(bg.transform, "MarketContainer");
        RectTransform mcRect = mcObj.GetComponent<RectTransform>();
        mcRect.anchorMin = new Vector2(0.5f, 1);
        mcRect.anchorMax = new Vector2(0.5f, 1);
        mcRect.pivot = new Vector2(0.5f, 1);
        mcRect.anchoredPosition = new Vector2(0, -210);
        mcRect.sizeDelta = new Vector2(1000, 280);
        marketContainer = mcObj.transform;

        Debug.Log($"[Shop:Debug] MarketContainer — pos={mcRect.anchoredPosition}, size={mcRect.sizeDelta}");

        // --- 7a단계: 유물 섹션 (Stage 2+) ---
        if (currentRelics.Count > 0)
        {
            CreateLabel(bg.transform, "RelicLabel", new Vector2(0, -510), new Vector2(500, 40),
                "\u2605 유물", 28, new Color(0.7f, 0.5f, 1f));

            GameObject rlObj = CreateRect(bg.transform, "RelicContainer");
            RectTransform rlRect = rlObj.GetComponent<RectTransform>();
            rlRect.anchorMin = new Vector2(0.5f, 1);
            rlRect.anchorMax = new Vector2(0.5f, 1);
            rlRect.pivot = new Vector2(0.5f, 1);
            rlRect.anchoredPosition = new Vector2(0, -555);
            rlRect.sizeDelta = new Vector2(1000, 120);
            relicContainer = rlObj.transform;
        }

        // --- 7b단계: 카드 제거 섹션 ---
        float removeY = currentRelics.Count > 0 ? -690f : -510f;
        CreateLabel(bg.transform, "RemoveLabel", new Vector2(0, removeY), new Vector2(500, 40),
            $"카드 제거 ({removeCardCost}G, 최대 {maxRemovesPerShop}회)", 28, new Color(0.7f, 0.7f, 0.7f));

        GameObject rcObj = CreateRect(bg.transform, "RemoveContainer");
        RectTransform rcRect = rcObj.GetComponent<RectTransform>();
        rcRect.anchorMin = new Vector2(0.5f, 1);
        rcRect.anchorMax = new Vector2(0.5f, 1);
        rcRect.pivot = new Vector2(0.5f, 1);
        rcRect.anchoredPosition = new Vector2(0, removeY - 45f);
        rcRect.sizeDelta = new Vector2(1000, 400);
        removeContainer = rcObj.transform;

        // --- 8단계: 다음 스테이지 버튼 ---
        GameObject nextBtnObj = CreateRect(bg.transform, "NextStageBtn");
        RectTransform nbRect = nextBtnObj.GetComponent<RectTransform>();
        nbRect.anchorMin = new Vector2(0.5f, 0);
        nbRect.anchorMax = new Vector2(0.5f, 0);
        nbRect.pivot = new Vector2(0.5f, 0);
        nbRect.anchoredPosition = new Vector2(0, 40);
        nbRect.sizeDelta = new Vector2(380, 75);

        Image nbBg = nextBtnObj.AddComponent<Image>();
        nbBg.color = new Color(0.2f, 0.5f, 0.8f);

        Button nextBtn = nextBtnObj.AddComponent<Button>();
        nextBtn.targetGraphic = nbBg;
        nextBtn.onClick.AddListener(CloseShop);

        AddButtonLabel(nextBtnObj.transform, "다음 스테이지 \u2192", 30);

        Debug.Log("[Shop:Debug] 다음 스테이지 버튼 생성 완료");

        // --- 9단계: 카드 UI 생성 ---
        PopulateMarketUI();
        PopulateRemoveUI();
        if (currentRelics.Count > 0 && relicContainer != null)
            PopulateRelicUI();

        // --- 10단계: 레이아웃 강제 갱신 ---
        Canvas.ForceUpdateCanvases();

        // --- 최종 검증 로그 ---
        Debug.Log($"[Shop:Debug] === 최종 검증 ===");
        Debug.Log($"  shopCanvas active={shopCanvas.activeSelf}, childCount={shopCanvas.transform.childCount}");
        Debug.Log($"  Canvas enabled={canvas.enabled}, sortingOrder={canvas.sortingOrder}");
        Debug.Log($"  Background rect={bgRect.rect}");
        Debug.Log($"  MarketContainer childCount={marketContainer.childCount}");
        Debug.Log($"  RemoveContainer childCount={removeContainer.childCount}");
        Debug.Log($"  Screen={Screen.width}x{Screen.height}");
    }

    private void RefreshShopUI()
    {
        if (goldText != null)
            goldText.text = $"Gold: {GameManager.Instance.Gold}G";

        if (marketContainer != null)
        {
            foreach (Transform child in marketContainer) Destroy(child.gameObject);
            PopulateMarketUI();
        }
        if (relicContainer != null)
        {
            foreach (Transform child in relicContainer) Destroy(child.gameObject);
            if (currentRelics.Count > 0) PopulateRelicUI();
        }
        if (removeContainer != null)
        {
            foreach (Transform child in removeContainer) Destroy(child.gameObject);
            PopulateRemoveUI();
        }

        Canvas.ForceUpdateCanvases();
    }

    // ============================================================
    // 카드 마켓 UI
    // ============================================================

    private void PopulateMarketUI()
    {
        Debug.Log($"[Shop:Debug] PopulateMarketUI 시작 — {currentMarket.Count}장");

        for (int i = 0; i < currentMarket.Count; i++)
        {
            CardData card = currentMarket[i];
            float xPos = (i - 1) * 320; // -320, 0, 320

            // --- 카드 컨테이너 ---
            GameObject cardObj = CreateRect(marketContainer, $"Card_{card.cardName}");
            RectTransform cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = new Vector2(xPos, 0);
            cardRect.sizeDelta = new Vector2(300, 260);

            // 구매 가능 여부
            int currentGold = GameManager.Instance != null ? GameManager.Instance.Gold : 0;
            bool canAfford = currentGold >= card.cost;

            // 카드 배경 이미지 (구매 불가 시 회색)
            Image cardBg = cardObj.AddComponent<Image>();
            Color symColor = CardUI.GetSymbolColor(card.symbol);
            Color cardColor = canAfford
                ? new Color(symColor.r * 0.4f, symColor.g * 0.4f, symColor.b * 0.4f, 0.95f)
                : new Color(0.25f, 0.25f, 0.25f, 0.8f);
            cardBg.color = cardColor;

            // Button 컴포넌트
            Button cardButton = cardObj.AddComponent<Button>();
            cardButton.targetGraphic = cardBg;
            cardButton.interactable = canAfford;
            CardData capturedCard = card;
            cardButton.onClick.AddListener(() => BuyCard(capturedCard));

            // --- 카드 내부 텍스트 ---
            Color textColor = canAfford ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            string glyph = CardSymbolUtil.GetGlyph(card.symbol);
            CreateLabel(cardObj.transform, "Glyph", new Vector2(0, -8), new Vector2(280, 50),
                glyph, 40, textColor);

            CreateLabel(cardObj.transform, "Name", new Vector2(0, -58), new Vector2(280, 40),
                card.cardName, 30, textColor);

            string desc = !string.IsNullOrEmpty(card.description)
                ? card.description
                : CardSymbolUtil.GenerateDescription(card);
            CreateLabel(cardObj.transform, "Desc", new Vector2(0, -100), new Vector2(280, 36),
                desc, 20, canAfford ? new Color(1f, 0.9f, 0.5f) : new Color(0.45f, 0.45f, 0.4f));

            CreateLabel(cardObj.transform, "Exit", new Vector2(0, -138), new Vector2(280, 32),
                CardSymbolUtil.GetExitEffectDescription(card.symbol),
                17, canAfford ? new Color(0.7f, 0.8f, 1f) : new Color(0.4f, 0.4f, 0.45f));

            // 가격 라벨
            Color priceColor = canAfford ? new Color(0.5f, 1f, 0.5f) : new Color(0.8f, 0.3f, 0.3f);
            string priceText = canAfford ? $"{card.cost}G 구매" : $"{card.cost}G (부족)";
            CreateLabel(cardObj.transform, "Price", new Vector2(0, -175), new Vector2(280, 40),
                priceText, 24, priceColor);
        }

        Debug.Log($"[Shop:Debug] PopulateMarketUI 완료 — marketContainer.childCount={marketContainer.childCount}");
    }

    // ============================================================
    // 유물 UI
    // ============================================================

    private void PopulateRelicUI()
    {
        if (relicContainer == null) return;

        for (int i = 0; i < currentRelics.Count; i++)
        {
            RelicData relic = currentRelics[i];
            float xPos = currentRelics.Count == 1 ? 0 : (i == 0 ? -200 : 200);

            int currentGold = GameManager.Instance != null ? GameManager.Instance.Gold : 0;
            bool canAfford = currentGold >= relic.cost;

            // 유물 카드 (보라색 배경)
            GameObject relicObj = CreateRect(relicContainer, $"Relic_{relic.relicName}");
            RectTransform rect = relicObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(xPos, 0);
            rect.sizeDelta = new Vector2(360, 100);

            Image relicBg = relicObj.AddComponent<Image>();
            relicBg.color = canAfford
                ? new Color(0.3f, 0.15f, 0.45f, 0.95f)
                : new Color(0.2f, 0.2f, 0.2f, 0.8f);

            Button btn = relicObj.AddComponent<Button>();
            btn.targetGraphic = relicBg;
            btn.interactable = canAfford;
            RelicData captured = relic;
            btn.onClick.AddListener(() => BuyRelic(captured));

            // 별 아이콘 + 이름
            Color textColor = canAfford ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            CreateLabel(relicObj.transform, "Name", new Vector2(0, -8), new Vector2(340, 36),
                $"\u2605 {relic.relicName}", 24, textColor);

            // 설명
            CreateLabel(relicObj.transform, "Desc", new Vector2(0, -42), new Vector2(340, 28),
                relic.description, 16, canAfford ? new Color(0.8f, 0.7f, 1f) : new Color(0.4f, 0.4f, 0.45f));

            // 가격
            Color priceColor = canAfford ? new Color(1f, 0.85f, 0.3f) : new Color(0.8f, 0.3f, 0.3f);
            CreateLabel(relicObj.transform, "Price", new Vector2(0, -72), new Vector2(340, 24),
                canAfford ? $"{relic.cost}G" : $"{relic.cost}G (부족)", 18, priceColor);
        }
    }

    // ============================================================
    // 카드 제거 UI
    // ============================================================

    private void PopulateRemoveUI()
    {
        if (DeckManager.Instance == null)
        {
            Debug.LogWarning("[Shop:Debug] DeckManager.Instance null — 제거 UI 생략");
            return;
        }

        List<CardData> deck = DeckManager.Instance.CardPool;
        Debug.Log($"[Shop:Debug] PopulateRemoveUI — 덱 {deck.Count}장");

        int perRow = 4;
        for (int i = 0; i < deck.Count; i++)
        {
            CardData card = deck[i];
            if (card == null) continue;

            float xPos = ((i % perRow) - perRow / 2f + 0.5f) * 230;
            float yPos = -(i / perRow) * 85;

            // 제거 버튼
            GameObject btn = CreateRect(removeContainer, $"Remove_{card.cardName}_{i}");
            RectTransform rect = btn.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1);
            rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(xPos, yPos);
            rect.sizeDelta = new Vector2(210, 70);

            Image btnBg = btn.AddComponent<Image>();
            Color symColor = CardUI.GetSymbolColor(card.symbol);
            btnBg.color = new Color(symColor.r * 0.5f, symColor.g * 0.5f, symColor.b * 0.5f, 0.9f);

            Button button = btn.AddComponent<Button>();
            button.targetGraphic = btnBg;
            CardData capturedCard = card;
            button.onClick.AddListener(() => RemoveCard(capturedCard));

            // 텍스트 (버튼 내부, stretch fill)
            GameObject textObj = CreateRect(btn.transform, "Text");
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5, 0);
            textRect.offsetMax = new Vector2(-5, 0);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            string glyph = CardSymbolUtil.GetGlyph(card.symbol);
            tmp.text = $"{glyph} {card.cardName}";
            tmp.fontSize = 24;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 16;
            tmp.fontSizeMax = 24;
            tmp.raycastTarget = false;

            if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
                tmp.font = GridManager.Instance.GetFont();
        }
    }

    // ============================================================
    // Game Over / Run Complete
    // ============================================================

    private void HandleGameOver()
    {
        Debug.Log("[Shop:Debug] HandleGameOver 호출");
        if (shopCanvas != null) Destroy(shopCanvas);
        shopCanvas = null;
    }

    private void HandleRunComplete()
    {
        Debug.Log("[Shop:Debug] HandleRunComplete 호출");
        if (shopCanvas != null) Destroy(shopCanvas);
        shopCanvas = null;
    }

    // ============================================================
    // UI 유틸리티 — 안전한 RectTransform 생성
    // ============================================================

    /// <summary>
    /// RectTransform을 가진 빈 GameObject 생성 후 parent에 부착
    /// AddComponent 전에 SetParent하는 기존 패턴 대신,
    /// RectTransform을 먼저 생성하여 확정적 초기화를 보장
    /// </summary>
    private GameObject CreateRect(Transform parent, string name)
    {
        GameObject obj = new GameObject(name);
        obj.AddComponent<RectTransform>();
        obj.transform.SetParent(parent, false);
        return obj;
    }

    /// <summary>
    /// top-center 앵커 기준 텍스트 라벨 생성
    /// </summary>
    private TextMeshProUGUI CreateLabel(Transform parent, string name,
        Vector2 position, Vector2 size, string text,
        float fontSize, Color color)
    {
        GameObject obj = CreateRect(parent, name);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1);
        rect.anchorMax = new Vector2(0.5f, 1);
        rect.pivot = new Vector2(0.5f, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        // 폰트를 text보다 먼저 설정 — TMP가 글리프 래스터라이즈를 올바른 폰트로 수행
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;

        return tmp;
    }

    /// <summary>
    /// 버튼 내부 라벨 (stretch fill)
    /// </summary>
    private void AddButtonLabel(Transform parent, string text, float fontSize)
    {
        GameObject obj = CreateRect(parent, "Label");
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (GridManager.Instance != null && GridManager.Instance.GetFont() != null)
            tmp.font = GridManager.Instance.GetFont();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
    }
}
