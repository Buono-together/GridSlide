using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// 카드 프리팹에 붙이는 비주얼 컴포넌트
/// TypeScript/React 비유:
/// const CardUI: FC<{ card: CardData }> = ({ card }) => (
///   <div style={{ backgroundColor: symbolColors[card.symbol] }}>
///     <h3>{card.cardName}</h3>
///     <span>{card.symbol}</span>
///     <p>{card.description}</p>
///   </div>
/// )
/// </summary>
public class CardUI : MonoBehaviour
{
    // === Inspector에서 할당 ===
    // 카드 프리팹의 자식 오브젝트들을 드래그하여 연결
    [Header("컴포넌트 참조")]
    [SerializeField] private SpriteRenderer backgroundSprite;
    [SerializeField] private TextMeshPro nameText;
    [SerializeField] private TextMeshPro symbolText;
    [SerializeField] private TextMeshPro descriptionText;

    // === 심볼별 색상 매핑 ===
    // TypeScript 비유: const symbolColors: Record<CardSymbol, string> = { Blade: "#E74C3C", ... }
    private static readonly Dictionary<CardSymbol, Color> SymbolColors = new Dictionary<CardSymbol, Color>
    {
        { CardSymbol.Blade,   new Color(0.91f, 0.30f, 0.24f) },  // 빨강 #E74C3C
        { CardSymbol.Shield,  new Color(0.20f, 0.60f, 0.86f) },  // 파랑 #3498DB
        { CardSymbol.Crystal, new Color(0.61f, 0.35f, 0.71f) },  // 보라 #9B59B6
        { CardSymbol.Leaf,    new Color(0.18f, 0.80f, 0.44f) },  // 초록 #2ECC71
        { CardSymbol.Scroll,  new Color(0.95f, 0.77f, 0.06f) },  // 노랑 #F1C40F
        { CardSymbol.Coin,    new Color(0.85f, 0.65f, 0.13f) },  // 금색 #D4A421
    };

    // 현재 표시 중인 카드 데이터
    public CardData CardData { get; private set; }

    // ============================================================
    // 초기화
    // ============================================================

    /// <summary>
    /// 카드 데이터를 받아서 비주얼 갱신
    /// TypeScript 비유: useEffect(() => { render(card) }, [card])
    /// </summary>
    public void Setup(CardData card)
    {
        CardData = card;

        if (card == null)
        {
            SetEmpty();
            return;
        }

        // 배경 색상
        if (backgroundSprite != null)
        {
            backgroundSprite.color = GetSymbolColor(card.symbol);
        }

        // 카드 이름
        if (nameText != null)
        {
            nameText.text = card.cardName;
        }

        // 심볼 표시 (이모지 대신 텍스트)
        if (symbolText != null)
        {
            symbolText.text = card.symbol.ToString();
        }

        // 설명
        if (descriptionText != null)
        {
            descriptionText.text = card.description;
        }
    }

    /// <summary>
    /// 빈 슬롯 상태로 초기화
    /// </summary>
    public void SetEmpty()
    {
        CardData = null;

        if (backgroundSprite != null)
        {
            backgroundSprite.color = new Color(0.85f, 0.85f, 0.85f, 0.5f); // 연한 회색 반투명
        }

        if (nameText != null) nameText.text = "";
        if (symbolText != null) symbolText.text = "";
        if (descriptionText != null) descriptionText.text = "";
    }

    // ============================================================
    // 유틸리티
    // ============================================================

    /// <summary>
    /// 심볼에 대응하는 색상 반환
    /// TypeScript 비유: symbolColors[symbol] ?? "#999999"
    /// </summary>
    public static Color GetSymbolColor(CardSymbol symbol)
    {
        if (SymbolColors.TryGetValue(symbol, out Color color))
        {
            return color;
        }
        return Color.gray;
    }
}
