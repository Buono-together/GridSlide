using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 심볼 종류 (6종)
/// </summary>
public enum CardSymbol
{
    Blade,
    Shield,
    Crystal,
    Leaf,
    Scroll,
    Coin
}

/// <summary>
/// 점수 계산 방식 (3종)
/// - ROW_TYPE_COUNT:  같은 행에 특정 심볼이 몇 장 있는지 세기
/// - COLUMN_VARIETY:  같은 열에 서로 다른 심볼이 몇 종류인지 세기
/// - ADJACENT_COUNT:  상하좌우 인접 칸에 특정 심볼이 몇 장 있는지 세기
/// </summary>
public enum ScoringType
{
    // === v0.1 기본 ===
    ROW_TYPE_COUNT,     // 같은 행 특정 심볼 수 × N점
    COLUMN_VARIETY,     // 같은 열 서로 다른 타입 수 × N점
    ADJACENT_COUNT,     // 인접 카드 수 × N점
    GRID_SYMBOL_COUNT,  // 그리드 내 특정 심볼 수 × N점
    GOLD_BASED,         // 보유 골드 ÷ N당 1점

    // === v0.2 패치 추가 ===
    CROSS_COUNT,        // 행+열 총 카드 수(자신 제외 중복 -1) × N점
    POSITION_CORNER,    // 모서리면 positionBonus점, 아니면 1점
    MISSING_TYPES,      // 그리드에 없는 타입 수 × N점
    THRESHOLD,          // targetSymbol이 thresholdCount개 이상이면 N점, 미만이면 0
    COPY_ADJACENT,      // 인접 카드 중 최고 점수 복사
    COLUMN_TYPE_COUNT,  // 같은 열 특정 심볼 수 × N점
    SET_MATCH,          // min(target수, secondary수) × N점
    GROWTH,             // 기본 N점 + bonusPoints (누적 성장)

    // === v0.2 패치 4 추가 ===
    EXIT_COUNT,         // 이번 라운드 퇴장 카드 수 × N점
    ISOLATION,          // 인접에 같은 타입 없으면 N점, 있으면 0
    ACCUMULATOR,        // 그리드 존재 턴 수 × N점
    EVOLUTION,          // turnsOnGrid < 3이면 2점, ≥3이면 N점 (변환)
}

/// <summary>
/// 심볼/스코어링 관련 유틸리티 — ASCII 약자, 한글명, 설명 자동 생성
/// 특수 기호 대신 ASCII [약자]를 사용하여 어떤 폰트에서든 깨지지 않음
/// </summary>
public static class CardSymbolUtil
{
    // 심볼별 유니코드 기호 (카드 상단에 크게 표시)
    // Noto Sans KR에 포함된 기호들 — Dynamic TMP에서 자동 렌더링
    // NotoSansKR에 확실히 포함된 기호만 사용
    // (⚔ U+2694는 NotoSansKR에 없어서 □로 표시됨)
    private static readonly Dictionary<CardSymbol, string> Glyphs = new Dictionary<CardSymbol, string>
    {
        { CardSymbol.Blade,   "\u2660" },  // ♠ Spade (검)
        { CardSymbol.Shield,  "\u2666" },  // ♦ Diamond (방패)
        { CardSymbol.Crystal, "\u25C7" },  // ◇ White Diamond (수정)
        { CardSymbol.Leaf,    "\u2663" },  // ♣ Club (잎)
        { CardSymbol.Scroll,  "\u2606" },  // ☆ White Star (두루마리)
        { CardSymbol.Coin,    "\u2665" },  // ♥ Heart (동전)
    };

    // 심볼별 한글 풀네임
    private static readonly Dictionary<CardSymbol, string> KoreanNames = new Dictionary<CardSymbol, string>
    {
        { CardSymbol.Blade,   "검" },
        { CardSymbol.Shield,  "방패" },
        { CardSymbol.Crystal, "수정" },
        { CardSymbol.Leaf,    "잎" },
        { CardSymbol.Scroll,  "두루마리" },
        { CardSymbol.Coin,    "동전" },
    };

    /// <summary>심볼 기호 반환 — ⚔, ♦, ◆, ♣, ★, ●</summary>
    public static string GetGlyph(CardSymbol symbol)
    {
        return Glyphs.TryGetValue(symbol, out string g) ? g : "?";
    }

    /// <summary>심볼의 한글 풀네임 반환</summary>
    public static string GetKoreanName(CardSymbol symbol)
    {
        return KoreanNames.TryGetValue(symbol, out string n) ? n : symbol.ToString();
    }

    /// <summary>
    /// CardData의 점수 조건을 Castle Combo 스타일로 직관적 설명 생성
    /// description 필드가 비어있을 때 사용
    ///
    /// 예:
    /// ROW_TYPE_COUNT  → "같은 줄 [검] 1개당 3점"
    /// COLUMN_VARIETY  → "같은 열 종류당 2점"
    /// ADJACENT_COUNT  → "옆 카드 1개당 2점"
    /// </summary>
    public static string GenerateDescription(CardData data)
    {
        string tg = GetGlyph(data.scoringTargetSymbol);

        switch (data.scoringType)
        {
            case ScoringType.ROW_TYPE_COUNT:
                return $"같은 행 {tg} 1개당 {data.pointsPerUnit}점";
            case ScoringType.COLUMN_VARIETY:
                return $"같은 열 종류당 {data.pointsPerUnit}점";
            case ScoringType.ADJACENT_COUNT:
                return $"인접 카드당 {data.pointsPerUnit}점";
            case ScoringType.GRID_SYMBOL_COUNT:
                return $"그리드 {tg} 1개당 {data.pointsPerUnit}점";
            case ScoringType.GOLD_BASED:
                return $"골드 {data.pointsPerUnit}당 1점";
            case ScoringType.CROSS_COUNT:
                return $"행+열 카드당 {data.pointsPerUnit}점";
            case ScoringType.POSITION_CORNER:
                return $"모서리 {data.positionBonus}점 / 기본 1점";
            case ScoringType.MISSING_TYPES:
                return $"없는 타입당 {data.pointsPerUnit}점";
            case ScoringType.THRESHOLD:
                return $"{tg} {data.thresholdCount}개 이상이면 {data.pointsPerUnit}점";
            case ScoringType.COPY_ADJACENT:
                return "인접 최고 점수 복사";
            case ScoringType.COLUMN_TYPE_COUNT:
                return $"같은 열 {tg} 1개당 {data.pointsPerUnit}점";
            case ScoringType.SET_MATCH:
                string sg = GetGlyph(data.secondaryTargetSymbol);
                return $"{tg}+{sg} 1쌍당 {data.pointsPerUnit}점";
            case ScoringType.GROWTH:
                return $"기본 {data.pointsPerUnit}점 + 성장";
            case ScoringType.EXIT_COUNT:
                return $"퇴장 카드 수당 {data.pointsPerUnit}점";
            case ScoringType.ISOLATION:
                return $"인접에 같은 타입 없으면 {data.pointsPerUnit}점";
            case ScoringType.ACCUMULATOR:
                return $"존재 턴당 {data.pointsPerUnit}점";
            case ScoringType.EVOLUTION:
                return "3턴 생존 시 14점으로 변환";
            default:
                return "";
        }
    }

    /// <summary>
    /// 퇴장 효과 설명 생성 (HUD에서 사용)
    /// </summary>
    public static string GetExitEffectDescription(CardSymbol symbol)
    {
        switch (symbol)
        {
            case CardSymbol.Blade:   return "퇴장: 같은 행 +3점";
            case CardSymbol.Shield:  return "퇴장: 십자 +1 & 1턴 잠금";
            case CardSymbol.Crystal: return "퇴장: 총점 x1.5";
            case CardSymbol.Leaf:    return "퇴장: 잎 카드 영구 +1";
            case CardSymbol.Scroll:  return "퇴장: 덱 탑 2장 확인";
            case CardSymbol.Coin:    return "퇴장: 골드 +3";
            default: return "";
        }
    }
}
