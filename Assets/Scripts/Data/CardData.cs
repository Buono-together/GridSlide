using UnityEngine;

/// <summary>
/// 카드 한 장의 데이터를 정의하는 ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "NewCard", menuName = "GridSlide/Card Data")]
public class CardData : ScriptableObject
{
    [Header("기본 정보")]
    public string cardId;
    public string cardName;
    public CardSymbol symbol;

    [Header("비용")]
    public int cost;

    [Header("점수 조건")]
    public ScoringType scoringType;

    [Tooltip("점수 계산 시 찾는 대상 심볼")]
    public CardSymbol scoringTargetSymbol;

    [Tooltip("조건 1개당 얻는 점수")]
    public int pointsPerUnit;

    [Header("확장 점수 조건 (v0.2)")]
    [Tooltip("THRESHOLD: 필요 개수")]
    public int thresholdCount = 2;

    [Tooltip("POSITION_CORNER: 모서리 보너스 점수")]
    public int positionBonus = 5;

    [Tooltip("SET_MATCH: 두 번째 타입")]
    public CardSymbol secondaryTargetSymbol;

    [Header("설명")]
    [TextArea(2, 4)]
    public string description;

    // 런타임 누적 버프 (GROWTH, Blade 퇴장 등)
    [System.NonSerialized] public int bonusPoints = 0;

    // ACCUMULATOR / EVOLUTION: 그리드 위 존재 턴 수
    [System.NonSerialized] public int turnsOnGrid = 0;

    // EVOLUTION: 변환 완료 플래그 (한번 변환되면 되돌아가지 않음)
    [System.NonSerialized] public bool evolved = false;
}
