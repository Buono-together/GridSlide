using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 덱(Draw Pile) 관리 매니저
/// TypeScript 비유: 배열을 셔플한 뒤 queue처럼 shift()로 하나씩 꺼내는 구조
///
/// const deck = shuffle([...cards]);
/// const draw = () => deck.shift();
/// const peek = () => deck[0];
/// </summary>
public class DeckManager : MonoBehaviour
{
    // === Singleton ===
    public static DeckManager Instance { get; private set; }

    [Header("덱 구성 카드 목록")]
    [Tooltip("Unity Editor에서 카드 에셋을 드래그하여 덱 구성")]
    [SerializeField] private List<CardData> cardPool = new List<CardData>();

    /// <summary>현재 덱 풀 (상점에서 추가/제거용)</summary>
    public List<CardData> CardPool => cardPool;

    // TypeScript 비유: Queue ≈ 배열을 shift()로만 소비하는 패턴
    private Queue<CardData> drawPile = new Queue<CardData>();

    /// <summary>덱에 남은 카드 수</summary>
    public int RemainingCount => drawPile.Count;

    /// <summary>덱이 비었는지</summary>
    public bool IsEmpty => drawPile.Count == 0;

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

    // ============================================================
    // 덱 초기화
    // ============================================================

    /// <summary>
    /// cardPool을 셔플하여 drawPile에 넣는다.
    /// 라운드 시작 시 호출.
    /// </summary>
    public void InitializeDeck()
    {
        // cardPool을 복사한 뒤 셔플 — 원본 리스트는 보존
        List<CardData> shuffled = new List<CardData>(cardPool);
        FisherYatesShuffle(shuffled);

        drawPile.Clear();
        foreach (CardData card in shuffled)
        {
            drawPile.Enqueue(card);
        }

        Debug.Log($"[DeckManager] 덱 초기화 완료 — {drawPile.Count}장");
    }

    /// <summary>
    /// 외부에서 카드 리스트를 직접 주입하여 덱 구성
    /// TypeScript 비유: deckManager.init(customCards) — props 대신 메서드로 주입
    /// </summary>
    public void InitializeDeck(List<CardData> cards)
    {
        List<CardData> shuffled = new List<CardData>(cards);
        FisherYatesShuffle(shuffled);

        drawPile.Clear();
        foreach (CardData card in shuffled)
        {
            drawPile.Enqueue(card);
        }

        Debug.Log($"[DeckManager] 덱 초기화 완료 (외부 주입) — {drawPile.Count}장");
    }

    // ============================================================
    // 카드 뽑기
    // ============================================================

    /// <summary>
    /// 덱 탑에서 카드 1장 뽑기 (제거됨)
    /// TypeScript 비유: deck.shift() — 배열 앞에서 꺼내기
    /// </summary>
    public CardData DrawCard()
    {
        if (IsEmpty)
        {
            Debug.LogWarning("[DeckManager] 덱이 비어있음!");
            return null;
        }

        CardData card = drawPile.Dequeue();
        Debug.Log($"[DeckManager] 드로우: {card.cardName} (남은 {drawPile.Count}장)");
        return card;
    }

    /// <summary>
    /// 덱 탑 카드 확인 (제거하지 않음)
    /// TypeScript 비유: deck[0] — 꺼내지 않고 확인만
    /// </summary>
    public CardData PeekTop()
    {
        if (IsEmpty)
        {
            Debug.LogWarning("[DeckManager] 덱이 비어있음!");
            return null;
        }

        return drawPile.Peek();
    }

    /// <summary>
    /// 카드를 덱 하단(맨 뒤)에 추가
    /// TypeScript 비유: deck.push(card) — 배열 끝에 추가
    /// Cascade 충돌 시 기존 카드를 덱 하단으로 복귀시킬 때 사용
    /// </summary>
    public void AddToBottom(CardData card)
    {
        drawPile.Enqueue(card);
        Debug.Log($"[DeckManager] 덱 하단에 복귀: {card.cardName} (총 {drawPile.Count}장)");
    }

    /// <summary>
    /// 덱 탑 N장 미리보기 (제거하지 않음) — Scroll 퇴장 효과용
    /// </summary>
    public List<CardData> PeekTopCards(int count)
    {
        List<CardData> result = new List<CardData>();
        CardData[] arr = drawPile.ToArray();
        for (int i = 0; i < Mathf.Min(count, arr.Length); i++)
            result.Add(arr[i]);
        return result;
    }

    /// <summary>
    /// 덱 탑 2장 순서 교체 — Scroll 퇴장 효과용
    /// v0.2에서는 자동 교체 (v0.3에서 UI 선택)
    /// </summary>
    public void SwapTopTwo()
    {
        if (drawPile.Count < 2) return;

        CardData[] arr = drawPile.ToArray();
        CardData temp = arr[0];
        arr[0] = arr[1];
        arr[1] = temp;

        drawPile.Clear();
        foreach (CardData c in arr) drawPile.Enqueue(c);
        Debug.Log($"[DeckManager] 덱 탑 2장 교체: {arr[0].cardName} ↔ {arr[1].cardName}");
    }

    // ============================================================
    // Fisher-Yates 셔플
    // ============================================================

    /// <summary>
    /// Fisher-Yates (Knuth) 셔플 — O(n) 균등 분포 셔플
    /// TypeScript 비유:
    /// for (let i = arr.length - 1; i > 0; i--) {
    ///   const j = Math.floor(Math.random() * (i + 1));
    ///   [arr[i], arr[j]] = [arr[j], arr[i]];
    /// }
    /// </summary>
    /// <summary>덱에 카드 추가 (상점 구매 시)</summary>
    public void AddCardToPool(CardData card)
    {
        cardPool.Add(card);
        Debug.Log($"[DeckManager] 덱에 추가: {card.cardName} (총 {cardPool.Count}장)");
    }

    /// <summary>덱에서 카드 제거 (상점 제거 시)</summary>
    public bool RemoveCardFromPool(CardData card)
    {
        bool removed = cardPool.Remove(card);
        if (removed) Debug.Log($"[DeckManager] 덱에서 제거: {card.cardName} (총 {cardPool.Count}장)");
        return removed;
    }

    private void FisherYatesShuffle(List<CardData> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1); // 0 이상 i+1 미만 (= 0~i 포함)
            // C#에는 구조분해 스왑이 없으므로 temp 사용
            CardData temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }
}
