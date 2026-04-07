using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// 카드 ScriptableObject를 자동 생성하는 에디터 도구
/// 메뉴: GridSlide > Generate All Cards
/// 초기 덱 6장 + 상점 Stage1 6장 + 상점 Stage2 8장 = 총 20장
/// </summary>
public class CardFactory : EditorWindow
{
    [MenuItem("GridSlide/Generate All Cards")]
    public static void GenerateAllCards()
    {
        // 폴더 생성
        EnsureFolder("Assets/ScriptableObjects/Cards/Deck");
        EnsureFolder("Assets/ScriptableObjects/Cards/Shop_Stage1");
        EnsureFolder("Assets/ScriptableObjects/Cards/Shop_Stage2");

        int created = 0;

        // === 초기 덱 (6종 × 2장 = 12장) ===
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/swordsman_1.asset",
            "swordsman", "검사", CardSymbol.Blade, 3,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 3,
            "같은 행 ♠ 1개당 3점");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/swordsman_2.asset",
            "swordsman", "검사", CardSymbol.Blade, 3,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 3,
            "같은 행 ♠ 1개당 3점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/shieldman_1.asset",
            "shieldman", "방패병", CardSymbol.Shield, 3,
            ScoringType.ADJACENT_COUNT, CardSymbol.Shield, 2,
            "인접 카드당 2점");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/shieldman_2.asset",
            "shieldman", "방패병", CardSymbol.Shield, 3,
            ScoringType.ADJACENT_COUNT, CardSymbol.Shield, 2,
            "인접 카드당 2점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/apprentice_1.asset",
            "apprentice", "견습 마법사", CardSymbol.Crystal, 3,
            ScoringType.ADJACENT_COUNT, CardSymbol.Crystal, 2,
            "인접 카드당 2점");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/apprentice_2.asset",
            "apprentice", "견습 마법사", CardSymbol.Crystal, 3,
            ScoringType.ADJACENT_COUNT, CardSymbol.Crystal, 2,
            "인접 카드당 2점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/farmer_1.asset",
            "farmer", "농부", CardSymbol.Leaf, 2,
            ScoringType.GROWTH, CardSymbol.Leaf, 3,
            "기본 3점 + 성장");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/farmer_2.asset",
            "farmer", "농부", CardSymbol.Leaf, 2,
            ScoringType.GROWTH, CardSymbol.Leaf, 3,
            "기본 3점 + 성장");

        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/scribe_1.asset",
            "scribe", "서기", CardSymbol.Scroll, 3,
            ScoringType.COLUMN_VARIETY, CardSymbol.Scroll, 2,
            "같은 열 종류당 2점");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/scribe_2.asset",
            "scribe", "서기", CardSymbol.Scroll, 3,
            ScoringType.COLUMN_VARIETY, CardSymbol.Scroll, 2,
            "같은 열 종류당 2점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/peddler_1.asset",
            "peddler", "행상인", CardSymbol.Coin, 2,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Coin, 2,
            "같은 행 ♥ 1개당 2점");
        created += CreateCard("Assets/ScriptableObjects/Cards/Deck/peddler_2.asset",
            "peddler", "행상인", CardSymbol.Coin, 2,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Coin, 2,
            "같은 행 ♥ 1개당 2점");

        // === 상점 Stage 1 (비용 3~6) ===
        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage1/knight.asset",
            "knight", "기사", CardSymbol.Blade, 5,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 4,
            "같은 행 ♠ 1개당 4점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage1/rampart.asset",
            "rampart", "성벽", CardSymbol.Shield, 4,
            ScoringType.CROSS_COUNT, CardSymbol.Shield, 1,
            "행+열 카드당 1점");

        created += CreateCardEx("Assets/ScriptableObjects/Cards/Shop_Stage1/mirror.asset",
            "mirror", "수정 거울", CardSymbol.Crystal, 5,
            ScoringType.COPY_ADJACENT, CardSymbol.Crystal, 0,
            "인접 최고 점수 복사");

        created += CreateCardPosition("Assets/ScriptableObjects/Cards/Shop_Stage1/seed.asset",
            "seed", "씨앗", CardSymbol.Leaf, 3,
            ScoringType.POSITION_CORNER, 5,
            "모서리 5점 / 기본 1점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage1/tome.asset",
            "tome", "고서", CardSymbol.Scroll, 4,
            ScoringType.MISSING_TYPES, CardSymbol.Scroll, 3,
            "없는 타입당 3점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage1/vault.asset",
            "vault", "금고", CardSymbol.Coin, 4,
            ScoringType.COLUMN_TYPE_COUNT, CardSymbol.Coin, 4,
            "같은 열 ♥ 1개당 4점");

        // === 상점 Stage 2+ (비용 7~12) ===
        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage2/blademaster.asset",
            "blademaster", "검성", CardSymbol.Blade, 10,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Blade, 6,
            "같은 행 ♠ 1개당 6점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage2/fortress.asset",
            "fortress", "요새", CardSymbol.Shield, 8,
            ScoringType.CROSS_COUNT, CardSymbol.Shield, 2,
            "행+열 카드당 2점");

        created += CreateCardThreshold("Assets/ScriptableObjects/Cards/Shop_Stage2/alchemist.asset",
            "alchemist", "연금술사", CardSymbol.Crystal, 9,
            CardSymbol.Crystal, 12, 2,
            "수정 2개 이상이면 12점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage2/worldtree.asset",
            "worldtree", "세계수", CardSymbol.Leaf, 8,
            ScoringType.GROWTH, CardSymbol.Leaf, 2,
            "기본 2점 + 성장 2배");

        created += CreateCardSetMatch("Assets/ScriptableObjects/Cards/Shop_Stage2/prophet.asset",
            "prophet", "예언자", CardSymbol.Scroll, 8,
            CardSymbol.Scroll, CardSymbol.Blade, 5,
            "☆+♠ 1쌍당 5점");

        created += CreateCard("Assets/ScriptableObjects/Cards/Shop_Stage2/banker.asset",
            "banker", "은행가", CardSymbol.Coin, 7,
            ScoringType.ROW_TYPE_COUNT, CardSymbol.Coin, 4,
            "같은 행 ♥ 1개당 4점");

        created += CreateCardEx("Assets/ScriptableObjects/Cards/Shop_Stage2/doppel.asset",
            "doppel", "도플갱어", CardSymbol.Crystal, 12,
            ScoringType.COPY_ADJACENT, CardSymbol.Crystal, 0,
            "인접 최고 점수 복사");

        created += CreateCardPosition("Assets/ScriptableObjects/Cards/Shop_Stage2/watchtower.asset",
            "watchtower", "망루", CardSymbol.Shield, 7,
            ScoringType.POSITION_CORNER, 8,
            "모서리 8점 / 기본 2점");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Card Factory",
            $"카드 {created}장 생성/갱신 완료!\n\n" +
            "초기 덱: Assets/ScriptableObjects/Cards/Deck/\n" +
            "상점 S1: Assets/ScriptableObjects/Cards/Shop_Stage1/\n" +
            "상점 S2: Assets/ScriptableObjects/Cards/Shop_Stage2/",
            "OK");
    }

    // === 기본 카드 생성 ===
    private static int CreateCard(string path, string id, string name,
        CardSymbol symbol, int cost, ScoringType scoring,
        CardSymbol target, int points, string desc)
    {
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<CardData>();
            AssetDatabase.CreateAsset(card, path);
        }
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = scoring;
        card.scoringTargetSymbol = target;
        card.pointsPerUnit = points;
        card.description = desc;
        EditorUtility.SetDirty(card);
        return 1;
    }

    // === COPY_ADJACENT 등 특수 카드 ===
    private static int CreateCardEx(string path, string id, string name,
        CardSymbol symbol, int cost, ScoringType scoring,
        CardSymbol target, int points, string desc)
    {
        return CreateCard(path, id, name, symbol, cost, scoring, target, points, desc);
    }

    // === POSITION_CORNER 카드 ===
    private static int CreateCardPosition(string path, string id, string name,
        CardSymbol symbol, int cost, ScoringType scoring,
        int posBonus, string desc)
    {
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<CardData>();
            AssetDatabase.CreateAsset(card, path);
        }
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = scoring;
        card.scoringTargetSymbol = symbol;
        card.pointsPerUnit = posBonus; // positionBonus와 동일 용도
        card.positionBonus = posBonus;
        card.description = desc;
        EditorUtility.SetDirty(card);
        return 1;
    }

    // === THRESHOLD 카드 ===
    private static int CreateCardThreshold(string path, string id, string name,
        CardSymbol symbol, int cost, CardSymbol target,
        int points, int threshold, string desc)
    {
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<CardData>();
            AssetDatabase.CreateAsset(card, path);
        }
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = ScoringType.THRESHOLD;
        card.scoringTargetSymbol = target;
        card.pointsPerUnit = points;
        card.thresholdCount = threshold;
        card.description = desc;
        EditorUtility.SetDirty(card);
        return 1;
    }

    // === SET_MATCH 카드 ===
    private static int CreateCardSetMatch(string path, string id, string name,
        CardSymbol symbol, int cost, CardSymbol target,
        CardSymbol secondary, int points, string desc)
    {
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<CardData>();
            AssetDatabase.CreateAsset(card, path);
        }
        card.cardId = id;
        card.cardName = name;
        card.symbol = symbol;
        card.cost = cost;
        card.scoringType = ScoringType.SET_MATCH;
        card.scoringTargetSymbol = target;
        card.secondaryTargetSymbol = secondary;
        card.pointsPerUnit = points;
        card.description = desc;
        EditorUtility.SetDirty(card);
        return 1;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace("\\", "/");
        string folder = Path.GetFileName(path);

        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, folder);
    }
}
