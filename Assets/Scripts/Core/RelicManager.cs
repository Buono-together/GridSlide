using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 유물 관리 — 보유 유물 추적, 카탈로그, 유물 효과 체크
/// </summary>
public class RelicManager : MonoBehaviour
{
    public static RelicManager Instance { get; private set; }

    // 보유 유물
    private List<RelicData> ownedRelics = new List<RelicData>();
    public IReadOnlyList<RelicData> OwnedRelics => ownedRelics;

    // 유물 카탈로그 (게임 시작 시 생성)
    private List<RelicData> relicCatalog = new List<RelicData>();
    public IReadOnlyList<RelicData> RelicCatalog => relicCatalog;

    // ECHO 유물: 라운드당 1회 제한
    public bool EchoUsedThisRound { get; set; } = false;

    // SHIELD_LOCK_EXTEND: 잠금 남은 추가 턴
    public int ShieldLockExtraTurns { get; set; } = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildCatalog();
    }

    private void BuildCatalog()
    {
        relicCatalog.Clear();

        // Stage 2 상점 (minStage=1): Blade/Shield/Leaf 관련만
        relicCatalog.Add(new RelicData(
            "이중 날", "검 퇴장 시 +3 → +5",
            RelicType.BLADE_EXIT_BOOST, 10, 1));

        relicCatalog.Add(new RelicData(
            "확장 렌즈", "방패 잠금 1턴 → 2턴",
            RelicType.SHIELD_LOCK_EXTEND, 12, 1));

        relicCatalog.Add(new RelicData(
            "비옥한 땅", "잎 퇴장 시 +1 → +2",
            RelicType.LEAF_BUFF_BOOST, 10, 1));

        // Stage 3 상점 (minStage=2): 나머지 전부
        relicCatalog.Add(new RelicData(
            "증폭기", "수정 배율 ×1.5 → ×1.7",
            RelicType.CRYSTAL_MULT_BOOST, 15, 2));

        relicCatalog.Add(new RelicData(
            "수정 구슬", "두루마리 2장 → 3장 확인",
            RelicType.SCROLL_PEEK_EXTEND, 8, 2));

        relicCatalog.Add(new RelicData(
            "황금 주머니", "동전 퇴장 시 +3 → +5",
            RelicType.COIN_GOLD_BOOST, 10, 2));

        relicCatalog.Add(new RelicData(
            "메아리 부적", "퇴장 이펙트 2회 발동 (라운드당 1회)",
            RelicType.ECHO, 20, 2));

        Debug.Log($"[RelicManager] 카탈로그 생성: {relicCatalog.Count}종");
    }

    // ============================================================
    // 유물 보유 체크
    // ============================================================

    public bool HasRelic(RelicType type)
    {
        foreach (RelicData r in ownedRelics)
            if (r.type == type) return true;
        return false;
    }

    // ============================================================
    // 유물 구매 / 리셋
    // ============================================================

    public void AddRelic(RelicData relic)
    {
        ownedRelics.Add(relic);
        Debug.Log($"[RelicManager] 유물 획득: {relic.relicName}");
    }

    public void ResetForNewRun()
    {
        ownedRelics.Clear();
        EchoUsedThisRound = false;
        ShieldLockExtraTurns = 0;
    }

    public void ResetRoundFlags()
    {
        EchoUsedThisRound = false;
    }

    // ============================================================
    // 상점용: 구매 가능한 유물 필터
    // ============================================================

    /// <summary>현재 스테이지에서 구매 가능한 미보유 유물 목록</summary>
    public List<RelicData> GetAvailableRelics(int nextStageIndex)
    {
        List<RelicData> available = new List<RelicData>();
        foreach (RelicData r in relicCatalog)
        {
            if (r.minStage > nextStageIndex) continue;
            if (HasRelic(r.type)) continue;
            available.Add(r);
        }
        return available;
    }

    /// <summary>상점에 진열할 유물 선택 (Stage 2: 1개, Stage 3: 2개)</summary>
    public List<RelicData> PickRelicsForShop(int nextStageIndex)
    {
        List<RelicData> pool = GetAvailableRelics(nextStageIndex);
        int count = nextStageIndex >= 2 ? 2 : 1;
        count = Mathf.Min(count, pool.Count);

        // 셔플
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            RelicData tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
        }

        return pool.GetRange(0, count);
    }
}
