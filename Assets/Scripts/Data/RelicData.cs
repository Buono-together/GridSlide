/// <summary>
/// 유물 타입 — 각 유물의 효과 분류
/// </summary>
public enum RelicType
{
    BLADE_EXIT_BOOST,    // 검 퇴장 효과 강화 (+3 → +5)
    SHIELD_LOCK_EXTEND,  // 방패 잠금 2턴 유지
    CRYSTAL_MULT_BOOST,  // 수정 배율 x1.5 → x1.7
    LEAF_BUFF_BOOST,     // 잎 퇴장 시 +1 → +2
    SCROLL_PEEK_EXTEND,  // 두루마리 2장 → 3장 확인
    COIN_GOLD_BOOST,     // 동전 골드 +3 → +5
    ECHO,                // 퇴장 이펙트 2회 발동 (라운드당 1회)
    EXTRA_SLIDE,         // 슬라이드 턴 +1
    DECK_THIN,           // 매 라운드 시작 시 카드 1장 자동 제거
}

/// <summary>
/// 유물 데이터 — 이름, 설명, 타입, 가격, 등장 스테이지
/// </summary>
public class RelicData
{
    public string relicName;
    public string description;
    public RelicType type;
    public int cost;
    public int minStage; // 이 스테이지 클리어 후 상점에 등장 (0=Stage1, 1=Stage2, 2=Stage3)

    public RelicData(string name, string desc, RelicType type, int cost, int minStage = 1)
    {
        this.relicName = name;
        this.description = desc;
        this.type = type;
        this.cost = cost;
        this.minStage = minStage;
    }
}
