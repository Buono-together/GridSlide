using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 개별 카드의 점수 계산 결과
/// TypeScript 비유:
/// interface CardScoreResult {
///   card: CardData;
///   row: number;
///   col: number;
///   score: number;
///   reason: string;
/// }
/// </summary>
public struct CardScoreResult
{
    public CardData card;
    public int row;
    public int col;
    public int score;
    public string reason; // "Blade ×2 in row → 6pts" 같은 설명

    public override string ToString()
    {
        return $"[{row},{col}] {card.cardName}: {score}pts ({reason})";
    }
}

/// <summary>
/// 그리드 위 모든 카드의 점수를 계산하는 매니저
/// TypeScript 비유: 순수 함수 모음 — grid 상태를 읽기만 하고, 변경하지 않음
/// const results = calculateAllScores(grid);
/// const total = results.reduce((sum, r) => sum + r.score, 0);
/// </summary>
public class ScoreCalculator : MonoBehaviour
{
    // === Singleton ===
    public static ScoreCalculator Instance { get; private set; }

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
    // 전체 점수 계산
    // ============================================================

    /// <summary>
    /// 그리드 위 모든 카드의 점수를 계산하여 리스트로 반환
    /// TypeScript 비유: grid.flat().filter(Boolean).map(card => calculateScore(card))
    /// </summary>
    public List<CardScoreResult> CalculateAllScores()
    {
        GridManager grid = GridManager.Instance;

        // 1패스: COPY_ADJACENT 외 모든 카드 점수 계산
        List<CardScoreResult> results = new List<CardScoreResult>();
        List<(CardData card, int row, int col)> copyCards = new List<(CardData, int, int)>();

        for (int row = 0; row < GridManager.GRID_SIZE; row++)
        {
            for (int col = 0; col < GridManager.GRID_SIZE; col++)
            {
                CardData card = grid.GetCard(row, col);
                if (card == null) continue;

                if (card.scoringType == ScoringType.COPY_ADJACENT)
                {
                    copyCards.Add((card, row, col));
                }
                else
                {
                    results.Add(CalculateCardScore(card, row, col));
                }
            }
        }

        // 1패스 점수를 빠르게 조회할 수 있도록 맵 생성
        pass1Scores.Clear();
        foreach (CardScoreResult r in results)
            pass1Scores[new Vector2Int(r.row, r.col)] = r.score;

        // 2패스: COPY_ADJACENT 카드 — 인접 카드의 1패스 점수 참조
        foreach (var (card, row, col) in copyCards)
        {
            results.Add(CalcCopyAdjacentFromPass1(card, row, col));
        }

        return results;
    }

    // 1패스 점수 캐시 (2패스에서 참조)
    private Dictionary<Vector2Int, int> pass1Scores = new Dictionary<Vector2Int, int>();

    /// <summary>
    /// 모든 카드 점수의 합계
    /// TypeScript 비유: results.reduce((sum, r) => sum + r.score, 0)
    /// </summary>
    public int CalculateTotalScore()
    {
        int total = 0;
        List<CardScoreResult> results = CalculateAllScores();

        foreach (CardScoreResult result in results)
        {
            total += result.score;
        }

        return total;
    }

    // ============================================================
    // 개별 카드 점수 계산
    // ============================================================

    /// <summary>
    /// ScoringType에 따라 분기하여 점수 계산
    /// TypeScript 비유:
    /// switch (card.scoringType) {
    ///   case "ROW_TYPE_COUNT": return calcRowTypeCount(card, row, col);
    ///   case "COLUMN_VARIETY": return calcColumnVariety(card, row, col);
    ///   case "ADJACENT_COUNT": return calcAdjacentCount(card, row, col);
    /// }
    /// </summary>
    private CardScoreResult CalculateCardScore(CardData card, int row, int col)
    {
        switch (card.scoringType)
        {
            case ScoringType.ROW_TYPE_COUNT:    return CalcRowTypeCount(card, row, col);
            case ScoringType.COLUMN_VARIETY:    return CalcColumnVariety(card, row, col);
            case ScoringType.ADJACENT_COUNT:    return CalcAdjacentCount(card, row, col);
            case ScoringType.GRID_SYMBOL_COUNT: return CalcGridSymbolCount(card, row, col);
            case ScoringType.GOLD_BASED:        return CalcGoldBased(card, row, col);
            case ScoringType.CROSS_COUNT:       return CalcCrossCount(card, row, col);
            case ScoringType.POSITION_CORNER:   return CalcPositionCorner(card, row, col);
            case ScoringType.MISSING_TYPES:     return CalcMissingTypes(card, row, col);
            case ScoringType.THRESHOLD:         return CalcThreshold(card, row, col);
            case ScoringType.COPY_ADJACENT:     return CalcCopyAdjacent(card, row, col);
            case ScoringType.COLUMN_TYPE_COUNT: return CalcColumnTypeCount(card, row, col);
            case ScoringType.SET_MATCH:         return CalcSetMatch(card, row, col);
            case ScoringType.GROWTH:            return CalcGrowth(card, row, col);
            case ScoringType.EXIT_COUNT:        return CalcExitCount(card, row, col);
            case ScoringType.ISOLATION:         return CalcIsolation(card, row, col);
            case ScoringType.ACCUMULATOR:       return CalcAccumulator(card, row, col);
            case ScoringType.EVOLUTION:         return CalcEvolution(card, row, col);
            default:
                return new CardScoreResult { card = card, row = row, col = col, score = 0, reason = "?" };
        }
    }

    // ============================================================
    // ScoringType별 로직
    // ============================================================

    /// <summary>
    /// ROW_TYPE_COUNT: 같은 행에서 scoringTargetSymbol과 일치하는 카드 수 × pointsPerUnit
    /// 예: "같은 행의 Blade 수 × 3점"
    /// </summary>
    private CardScoreResult CalcRowTypeCount(CardData card, int row, int col)
    {
        CardData[] rowCards = GridManager.Instance.GetRow(row);
        int count = 0;

        foreach (CardData c in rowCards)
        {
            if (c != null && c.symbol == card.scoringTargetSymbol)
                count++;
        }

        int score = count * card.pointsPerUnit + card.bonusPoints;
        return new CardScoreResult
        {
            card = card, row = row, col = col,
            score = score, reason = $"row {card.scoringTargetSymbol} x{count} +buff{card.bonusPoints} = {score}pts"
        };
    }

    /// <summary>
    /// COLUMN_VARIETY: 같은 열에서 서로 다른 심볼 종류 수 × pointsPerUnit
    /// 예: "같은 열에 3종류 × 2점 = 6점"
    /// </summary>
    private CardScoreResult CalcColumnVariety(CardData card, int row, int col)
    {
        CardData[] colCards = GridManager.Instance.GetColumn(col);
        HashSet<CardSymbol> symbols = new HashSet<CardSymbol>();

        foreach (CardData c in colCards)
        {
            if (c != null)
                symbols.Add(c.symbol);
        }

        int variety = symbols.Count;
        int score = variety * card.pointsPerUnit + card.bonusPoints;
        return new CardScoreResult
        {
            card = card, row = row, col = col,
            score = score, reason = $"col variety {variety} +buff{card.bonusPoints} = {score}pts"
        };
    }

    /// <summary>
    /// ADJACENT_COUNT: 상하좌우 인접 칸 중 scoringTargetSymbol과 일치하는 카드 수 × pointsPerUnit
    /// 예: "인접 Shield ×2 × 4점 = 8점"
    /// </summary>
    private CardScoreResult CalcAdjacentCount(CardData card, int row, int col)
    {
        List<CardData> adjacent = GridManager.Instance.GetAdjacentCards(row, col);
        int count = adjacent.Count; // Shield: 인접 카드 수 (타입 무관)

        int score = count * card.pointsPerUnit + card.bonusPoints;
        return new CardScoreResult
        {
            card = card, row = row, col = col,
            score = score, reason = $"adj x{count} +buff{card.bonusPoints} = {score}pts"
        };
    }

    // ============================================================
    // 새 ScoringType 계산 (v0.2)
    // ============================================================

    /// <summary>
    /// GRID_SYMBOL_COUNT: 그리드 전체에서 특정 심볼 수 × pointsPerUnit (Crystal용)
    /// </summary>
    private CardScoreResult CalcGridSymbolCount(CardData card, int row, int col)
    {
        int count = 0;
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData other = GridManager.Instance.GetCard(r, c);
                if (other != null && other.symbol == card.scoringTargetSymbol)
                    count++;
            }

        int score = count * card.pointsPerUnit;
        return new CardScoreResult
        {
            card = card, row = row, col = col,
            score = score, reason = $"grid {card.scoringTargetSymbol} x{count} = {score}pts"
        };
    }

    private CardScoreResult CalcGoldBased(CardData card, int row, int col)
    {
        int gold = GameManager.Instance != null ? GameManager.Instance.Gold : 0;
        int score = card.pointsPerUnit > 0 ? gold / card.pointsPerUnit : 0;
        return R(card, row, col, score, $"gold {gold}/{card.pointsPerUnit}={score}");
    }

    // ============================================================
    // v0.2 패치 — 새 ScoringType 계산
    // ============================================================

    /// <summary>CROSS_COUNT: 행 카드 수 + 열 카드 수 - 1(자신 중복) × N</summary>
    private CardScoreResult CalcCrossCount(CardData card, int row, int col)
    {
        int rowCount = 0, colCount = 0;
        for (int c = 0; c < GridManager.GRID_SIZE; c++)
            if (GridManager.Instance.GetCard(row, c) != null) rowCount++;
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            if (GridManager.Instance.GetCard(r, col) != null) colCount++;
        int cross = rowCount + colCount - 1; // 자신 중복 제거
        int score = cross * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"cross {cross}x{card.pointsPerUnit}={score}");
    }

    /// <summary>POSITION_CORNER: 모서리면 positionBonus, 아니면 1</summary>
    private CardScoreResult CalcPositionCorner(CardData card, int row, int col)
    {
        bool isCorner = (row == 0 || row == GridManager.GRID_SIZE - 1)
                     && (col == 0 || col == GridManager.GRID_SIZE - 1);
        int score = isCorner ? card.positionBonus : 3;
        score += card.bonusPoints;
        return R(card, row, col, score, isCorner ? $"corner {score}" : $"not corner {score}");
    }

    /// <summary>MISSING_TYPES: 6 - 그리드에 존재하는 타입 수 × N</summary>
    private CardScoreResult CalcMissingTypes(CardData card, int row, int col)
    {
        HashSet<CardSymbol> present = new HashSet<CardSymbol>();
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData other = GridManager.Instance.GetCard(r, c);
                if (other != null) present.Add(other.symbol);
            }
        int missing = 6 - present.Count; // CardSymbol은 6종
        int score = missing * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"missing {missing}x{card.pointsPerUnit}={score}");
    }

    /// <summary>THRESHOLD: targetSymbol이 thresholdCount개 이상이면 N점, 아니면 0</summary>
    private CardScoreResult CalcThreshold(CardData card, int row, int col)
    {
        int count = 0;
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData other = GridManager.Instance.GetCard(r, c);
                if (other != null && other.symbol == card.scoringTargetSymbol) count++;
            }
        bool met = count >= card.thresholdCount;
        int score = met ? card.pointsPerUnit + card.bonusPoints : 0;
        return R(card, row, col, score, met ? $"threshold met({count}>={card.thresholdCount})={score}" : $"threshold not met({count}<{card.thresholdCount})");
    }

    /// <summary>COPY_ADJACENT: 인접 카드 중 최고 점수 복사. COPY끼리 인접 시 0</summary>
    private CardScoreResult CalcCopyAdjacent(CardData card, int row, int col)
    {
        List<CardData> adj = GridManager.Instance.GetAdjacentCards(row, col);
        int best = 0;
        foreach (CardData a in adj)
        {
            // COPY_ADJACENT끼리 순환 참조 방지
            if (a.scoringType == ScoringType.COPY_ADJACENT) continue;

            var (aRow, aCol) = GridManager.Instance.FindCard(a);
            if (aRow < 0) continue;
            CardScoreResult aResult = CalculateCardScore(a, aRow, aCol);
            if (aResult.score > best) best = aResult.score;
        }
        int score = best + card.bonusPoints;
        return R(card, row, col, score, $"copy best adj={score}");
    }

    /// <summary>COPY_ADJACENT 2패스: 1패스에서 계산된 인접 점수를 참조</summary>
    private CardScoreResult CalcCopyAdjacentFromPass1(CardData card, int row, int col)
    {
        List<CardData> adj = GridManager.Instance.GetAdjacentCards(row, col);
        int best = 0;
        foreach (CardData a in adj)
        {
            if (a.scoringType == ScoringType.COPY_ADJACENT) continue;
            var (aRow, aCol) = GridManager.Instance.FindCard(a);
            if (aRow < 0) continue;
            Vector2Int key = new Vector2Int(aRow, aCol);
            if (pass1Scores.TryGetValue(key, out int adjScore))
            {
                if (adjScore > best) best = adjScore;
            }
        }
        int score = best + card.bonusPoints;
        return R(card, row, col, score, $"copy(2pass) best adj={score}");
    }

    /// <summary>COLUMN_TYPE_COUNT: 같은 열 특정 심볼 수 × N</summary>
    private CardScoreResult CalcColumnTypeCount(CardData card, int row, int col)
    {
        CardData[] colCards = GridManager.Instance.GetColumn(col);
        int count = 0;
        foreach (CardData c in colCards)
            if (c != null && c.symbol == card.scoringTargetSymbol) count++;
        int score = count * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"col {card.scoringTargetSymbol} x{count}={score}");
    }

    /// <summary>SET_MATCH: min(target수, secondary수) × N</summary>
    private CardScoreResult CalcSetMatch(CardData card, int row, int col)
    {
        int targetCount = 0, secondaryCount = 0;
        for (int r = 0; r < GridManager.GRID_SIZE; r++)
            for (int c = 0; c < GridManager.GRID_SIZE; c++)
            {
                CardData other = GridManager.Instance.GetCard(r, c);
                if (other == null) continue;
                if (other.symbol == card.scoringTargetSymbol) targetCount++;
                if (other.symbol == card.secondaryTargetSymbol) secondaryCount++;
            }
        int pairs = Mathf.Min(targetCount, secondaryCount);
        int score = pairs * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"set {card.scoringTargetSymbol}:{targetCount} {card.secondaryTargetSymbol}:{secondaryCount} pairs={pairs}={score}");
    }

    /// <summary>GROWTH: 기본 pointsPerUnit + bonusPoints (누적 성장)</summary>
    private CardScoreResult CalcGrowth(CardData card, int row, int col)
    {
        int score = card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"growth {card.pointsPerUnit}+{card.bonusPoints}={score}");
    }

    // ============================================================
    // v0.2 패치 4 — 신규 카드 점수 계산
    // ============================================================

    /// <summary>EXIT_COUNT: 이번 라운드 퇴장 카드 수 × pointsPerUnit</summary>
    private CardScoreResult CalcExitCount(CardData card, int row, int col)
    {
        int exitCount = GameManager.Instance != null ? GameManager.Instance.ExitCountThisRound : 0;
        int score = exitCount * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"exits {exitCount}x{card.pointsPerUnit}={score}");
    }

    /// <summary>ISOLATION: 인접 4칸에 같은 타입이 0장이면 pointsPerUnit, 아니면 0</summary>
    private CardScoreResult CalcIsolation(CardData card, int row, int col)
    {
        List<CardData> adj = GridManager.Instance.GetAdjacentCards(row, col);
        int sameCount = 0;
        foreach (CardData a in adj)
            if (a.symbol == card.symbol) sameCount++;
        int score = sameCount == 0 ? card.pointsPerUnit + card.bonusPoints : 0;
        return R(card, row, col, score, sameCount == 0 ? $"isolated={score}" : $"not isolated(same={sameCount})");
    }

    /// <summary>ACCUMULATOR: 그리드 존재 턴 수 × pointsPerUnit</summary>
    private CardScoreResult CalcAccumulator(CardData card, int row, int col)
    {
        int score = card.turnsOnGrid * card.pointsPerUnit + card.bonusPoints;
        return R(card, row, col, score, $"turns {card.turnsOnGrid}x{card.pointsPerUnit}={score}");
    }

    /// <summary>EVOLUTION: turnsOnGrid < 3이면 2점, ≥3이면 pointsPerUnit점. 변환 시 이름 변경</summary>
    private CardScoreResult CalcEvolution(CardData card, int row, int col)
    {
        bool justEvolved = false;
        if (!card.evolved && card.turnsOnGrid >= 3)
        {
            card.evolved = true;
            card.cardName = "대수";
            justEvolved = true;
        }

        int score = card.evolved ? card.pointsPerUnit + card.bonusPoints : 2;
        string reason = card.evolved ? $"evolved! {score}" : $"growing t={card.turnsOnGrid}/3 = 2";

        // 변환 직후 시각 이펙트 (팝업)
        if (justEvolved && ExitEffectManager.Instance != null)
        {
            Vector3 pos = GridManager.Instance.GridToWorldPosition(row, col);
            ExitEffectManager.Instance.SpawnEvolutionEffect(pos);
        }

        return R(card, row, col, score, reason);
    }

    /// <summary>CardScoreResult 생성 헬퍼</summary>
    private CardScoreResult R(CardData card, int row, int col, int score, string reason)
    {
        return new CardScoreResult { card = card, row = row, col = col, score = score, reason = reason };
    }

    // ============================================================
    // 디버그
    // ============================================================

    /// <summary>
    /// 모든 카드의 점수를 콘솔에 출력
    /// </summary>
    public void DebugPrintScores()
    {
        List<CardScoreResult> results = CalculateAllScores();
        string output = "[ScoreCalculator] 점수 결과:\n";

        foreach (CardScoreResult r in results)
        {
            output += $"  {r}\n";
        }

        output += $"  총점: {CalculateTotalScore()}";
        Debug.Log(output);
    }
}
