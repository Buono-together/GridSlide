using UnityEngine;
using UnityEditor;
using TMPro;
using TMPro.EditorUtilities;

/// <summary>
/// 한글 TMP 폰트 에셋을 macOS 시스템 폰트에서 자동 생성하는 에디터 도구
///
/// 사용법: Unity 메뉴에서 GridSlide > Setup Korean Font 클릭
///
/// TypeScript 비유:
/// 빌드 스크립트(vite.config.ts)에서 @font-face를 자동 설정하는 플러그인과 유사
/// — 런타임이 아니라 빌드/에디터 타임에 실행됨
/// </summary>
public class KoreanFontSetup : EditorWindow
{
    // 생성될 폰트 에셋 경로
    // Resources 폴더 아래에 생성하여 Resources.Load()로 런타임 로드 가능
    public const string FONT_ASSET_PATH = "Assets/Resources/Fonts/AppleSDGothicNeo SDF.asset";
    private const string FONT_FOLDER = "Assets/Resources/Fonts";

    [MenuItem("GridSlide/Setup Korean Font")]
    public static void SetupFont()
    {
        // 이미 존재하면 스킵
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_ASSET_PATH);
        if (existing != null)
        {
            EditorUtility.DisplayDialog("Korean Font",
                "한글 폰트가 이미 존재합니다!\n" + FONT_ASSET_PATH,
                "OK");
            Selection.activeObject = existing;
            return;
        }

        // Resources/Fonts 폴더 생성
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder(FONT_FOLDER))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Fonts");
        }

        // macOS 시스템 폰트에서 한글 폰트 로드
        // AppleSDGothicNeo — macOS 기본 한글 폰트, 깔끔한 고딕체
        Font sourceFont = Font.CreateDynamicFontFromOSFont("AppleSDGothicNeo-Regular", 16);

        if (sourceFont == null)
        {
            // 대안: AppleGothic
            sourceFont = Font.CreateDynamicFontFromOSFont("AppleGothic", 16);
        }

        if (sourceFont == null)
        {
            EditorUtility.DisplayDialog("Korean Font",
                "한글 시스템 폰트를 찾을 수 없습니다.\n" +
                "macOS의 AppleSDGothicNeo 또는 AppleGothic이 필요합니다.",
                "OK");
            return;
        }

        // TMP 폰트 에셋 생성
        // Atlas 크기 2048, 한글 자모 + 기본 ASCII + 특수문자 포함
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,           // sampling point size
            9,            // padding
            UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
            2048,         // atlas width
            2048          // atlas height
        );

        if (fontAsset == null)
        {
            EditorUtility.DisplayDialog("Korean Font",
                "TMP 폰트 에셋 생성에 실패했습니다.",
                "OK");
            return;
        }

        fontAsset.name = "AppleSDGothicNeo SDF";

        // 에셋으로 저장
        AssetDatabase.CreateAsset(fontAsset, FONT_ASSET_PATH);

        // Atlas 텍스처도 서브 에셋으로 저장
        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = "AppleSDGothicNeo SDF Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
        }

        // Material도 서브 에셋으로 저장
        if (fontAsset.material != null)
        {
            fontAsset.material.name = "AppleSDGothicNeo SDF Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 확인
        EditorUtility.DisplayDialog("Korean Font",
            "한글 폰트 에셋이 생성되었습니다!\n" +
            FONT_ASSET_PATH + "\n\n" +
            "TMP는 Dynamic SDF 방식으로 필요한 글리프를 자동 생성합니다.\n" +
            "한글이 깨지면 Font Asset의 Atlas Population Mode를 'Dynamic'으로 확인하세요.",
            "OK");

        Selection.activeObject = fontAsset;
        Debug.Log($"[KoreanFontSetup] 한글 폰트 에셋 생성 완료: {FONT_ASSET_PATH}");
    }
}
