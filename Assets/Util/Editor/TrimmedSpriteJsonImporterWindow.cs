using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public class TrimmedSpriteJsonImporterWindow : EditorWindow
{
    private Texture2D targetTexture;
    private TextAsset jsonAsset;
    private string groupName = "";
    private float defaultFps = 30f;
    private bool disableMipmaps = true;
    private TextureImporterCompression textureCompression = TextureImporterCompression.Uncompressed;
    private bool createOrUpdateGroupAsset = true;
    private bool splitGroupsByPrefix = true;

    [MenuItem("Tools/Trimmed Sprite/Setup Sprite & Group from JSON")]
    public static void ShowWindow()
    {
        var window = GetWindow<TrimmedSpriteJsonImporterWindow>("Trimmed Sprite Setup");
        window.minSize = new Vector2(420, 290);
        window.AutoFillFromSelection();
        window.Show();
    }

    [MenuItem("Assets/Create/Setup Trimmed Sprite from JSON", false, 11)]
    public static void OpenFromAssetsContext()
    {
        ShowWindow();
    }

    [MenuItem("Assets/Create/Setup Trimmed Sprite from JSON", true)]
    public static bool ValidateOpenFromAssetsContext()
    {
        foreach (var obj in Selection.objects)
        {
            if (obj is Texture2D || obj is TextAsset)
                return true;
        }
        return false;
    }

    private void AutoFillFromSelection()
    {
        Texture2D foundTex = null;
        TextAsset foundJson = null;

        foreach (var obj in Selection.objects)
        {
            if (obj is Texture2D tex && foundTex == null)
            {
                foundTex = tex;
            }
            else if (obj is Sprite spr && foundTex == null)
            {
                foundTex = spr.texture;
            }
            else if (obj is TextAsset txt && foundJson == null)
            {
                string path = AssetDatabase.GetAssetPath(txt);
                if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    foundJson = txt;
                }
            }
        }

        if (foundTex != null)
        {
            targetTexture = foundTex;
            if (foundJson == null)
                foundJson = TryFindMatchingJson(targetTexture);
        }

        if (foundJson != null)
        {
            jsonAsset = foundJson;
            if (targetTexture == null)
                targetTexture = TryFindMatchingTexture(jsonAsset);
        }

        if (targetTexture != null && string.IsNullOrEmpty(groupName))
        {
            groupName = targetTexture.name;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Trimmed Sprite JSON 자동 설정", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "빈 공간이 트림된 스프라이트 시트(PNG 등)와 JSON 파일을 지정하면:\n" +
            "1. Texture2D를 Sprite(Multiple)로 자동 설정 및 프레임 슬라이스\n" +
            "2. Canvas Image 애니메이션용 TrimmedSpriteGroup 에셋 자동 생성/갱신",
            MessageType.Info);

        EditorGUILayout.Space(8);

        EditorGUI.BeginChangeCheck();
        var newTex = (Texture2D)EditorGUILayout.ObjectField("Sprite Texture", targetTexture, typeof(Texture2D), false);
        if (EditorGUI.EndChangeCheck())
        {
            targetTexture = newTex;
            if (targetTexture != null)
            {
                groupName = targetTexture.name;
                if (jsonAsset == null)
                    jsonAsset = TryFindMatchingJson(targetTexture);
            }
        }

        EditorGUI.BeginChangeCheck();
        var newJson = (TextAsset)EditorGUILayout.ObjectField("JSON File", jsonAsset, typeof(TextAsset), false);
        if (EditorGUI.EndChangeCheck())
        {
            jsonAsset = newJson;
            if (jsonAsset != null)
            {
                if (string.IsNullOrEmpty(groupName))
                    groupName = jsonAsset.name;
                if (targetTexture == null)
                    targetTexture = TryFindMatchingTexture(jsonAsset);
            }
        }

        EditorGUILayout.Space(6);

        groupName = EditorGUILayout.TextField("Animation Name", groupName);
        defaultFps = EditorGUILayout.FloatField("Default FPS", defaultFps);
        if (defaultFps <= 0f) defaultFps = 1f;

        disableMipmaps = EditorGUILayout.Toggle("Disable Mipmaps (UI 권장)", disableMipmaps);
        textureCompression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Compression (원본 화질=Uncompressed)", textureCompression);
        createOrUpdateGroupAsset = EditorGUILayout.Toggle("TrimmedSpriteGroup 자동 생성", createOrUpdateGroupAsset);
        if (createOrUpdateGroupAsset)
        {
            EditorGUI.indentLevel++;
            splitGroupsByPrefix = EditorGUILayout.Toggle("애니메이션 이름별 Group 자동 분리", splitGroupsByPrefix);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(12);

        using (new EditorGUI.DisabledScope(targetTexture == null || jsonAsset == null))
        {
            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Sprite 자동 설정 및 Group 생성", GUILayout.Height(34)))
            {
                SetupSpriteAndGroup();
            }
            GUI.backgroundColor = Color.white;
        }
    }

    private static TextAsset TryFindMatchingJson(Texture2D tex)
    {
        if (tex == null) return null;
        string texPath = AssetDatabase.GetAssetPath(tex);
        if (string.IsNullOrEmpty(texPath)) return null;

        string jsonPath = Path.ChangeExtension(texPath, ".json");
        return AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
    }

    private static Texture2D TryFindMatchingTexture(TextAsset json)
    {
        if (json == null) return null;
        string jsonPath = AssetDatabase.GetAssetPath(json);
        if (string.IsNullOrEmpty(jsonPath)) return null;

        string[] exts = { ".png", ".tga", ".jpg", ".jpeg", ".psd" };
        foreach (string ext in exts)
        {
            string texPath = Path.ChangeExtension(jsonPath, ext);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) return tex;
        }
        return null;
    }

    private void SetupSpriteAndGroup()
    {
        if (ApplySpriteAndGroupFromJson(
            targetTexture,
            jsonAsset.text,
            groupName,
            defaultFps,
            disableMipmaps,
            createOrUpdateGroupAsset,
            out List<string> createdGroupPaths,
            out int frameCount,
            out int texWidth,
            out int texHeight,
            out string errorMessage,
            textureCompression,
            splitGroupsByPrefix))
        {
            string message = $"총 {frameCount}개의 프레임 슬라이스가 완료되었습니다.\n(텍스처 크기: {texWidth}x{texHeight})";
            if (createdGroupPaths != null && createdGroupPaths.Count > 0)
            {
                message += $"\n\n생성/갱신된 TrimmedSpriteGroup ({createdGroupPaths.Count}개):\n" + string.Join("\n", createdGroupPaths);
            }

            Debug.Log($"[TrimmedSpriteJsonImporter] {message}");
            EditorUtility.DisplayDialog("완료", message, "확인");
        }
        else if (!string.IsNullOrEmpty(errorMessage))
        {
            EditorUtility.DisplayDialog("오류", errorMessage, "확인");
        }
    }

    /// <summary>
    /// Texture2D와 JSON 텍스트를 이용해 Sprite(Multiple) 슬라이스 및 TrimmedSpriteGroup 에셋을 자동 생성/갱신합니다.
    /// 여러 애니메이션이 하나의 아틀라스에 섞여 있으면 splitGroupsByPrefix=true일 때 애니메이션별로 Group을 분리 생성합니다.
    /// </summary>
    public static bool ApplySpriteAndGroupFromJson(
        Texture2D texture,
        string jsonText,
        string animName,
        float fps,
        bool disableMipmaps,
        bool createOrUpdateGroupAsset,
        out List<string> createdGroupPaths,
        out int frameCount,
        out int texWidth,
        out int texHeight,
        out string errorMessage,
        TextureImporterCompression textureCompression = TextureImporterCompression.Uncompressed,
        bool splitGroupsByPrefix = true)
    {
        createdGroupPaths = new List<string>();
        frameCount = 0;
        texWidth = 0;
        texHeight = 0;
        errorMessage = null;

        if (texture == null)
        {
            errorMessage = "유효한 Texture2D 에셋이 아닙니다.";
            return false;
        }

        string texPath = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(texPath))
        {
            errorMessage = "유효한 Texture2D 에셋 경로를 찾을 수 없습니다.";
            return false;
        }

        TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer == null)
        {
            errorMessage = "TextureImporter를 가져올 수 없습니다.";
            return false;
        }

        List<ParsedFrame> parsedFrames;
        Vector2Int metaSize;
        try
        {
            parsedFrames = ParseAtlasJson(jsonText, out metaSize);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[TrimmedSpriteJsonImporter] JSON 파싱 실패: {ex.Message}\n{ex.StackTrace}");
            errorMessage = $"JSON 파일을 파싱하는 중 오류가 발생했습니다.\n{ex.Message}";
            return false;
        }

        if (parsedFrames == null || parsedFrames.Count == 0)
        {
            errorMessage = "JSON에서 유효한 프레임 정보를 찾지 못했습니다.";
            return false;
        }

        // 파일명 기준 Natural Sort 정렬 (예: Idle_00000, Idle_00001, ..., Idle_00023)
        parsedFrames.Sort((a, b) => NaturalSortComparer.Compare(a.spriteName, b.spriteName));

        // 실제 원본 텍스처 해상도 조회
        importer.GetSourceTextureWidthAndHeight(out texWidth, out texHeight);
        if (texWidth <= 0 || texHeight <= 0)
        {
            texWidth = metaSize.x > 0 ? metaSize.x : texture.width;
            texHeight = metaSize.y > 0 ? metaSize.y : texture.height;
        }

        // 1. TextureImporter 기본 설정 적용 (원본 화질 유지)
        bool needsPreReimport = (importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Multiple);

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.sRGBTexture = true;
        importer.crunchedCompression = false;
        importer.textureCompression = textureCompression;
        importer.filterMode = FilterMode.Bilinear;
        if (disableMipmaps)
        {
            importer.mipmapEnabled = false;
        }
#if UNITY_2022_2_OR_NEWER
        importer.ignoreMipmapLimit = true;
#endif

        // 트림된 스프라이트는 이미 타이트하게 잘려 있으므로 FullRect 사용
        TextureImporterSettings tiSettings = new TextureImporterSettings();
        importer.ReadTextureSettings(tiSettings);
        tiSettings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(tiSettings);

        int requiredMaxSize = GetNextValidMaxTextureSize(Mathf.Max(texWidth, texHeight));
        if (importer.maxTextureSize < requiredMaxSize)
        {
            importer.maxTextureSize = requiredMaxSize;
        }

        // Default 및 오버라이드된 플랫폼 설정에도 화질/최대크기 동기화
        ApplyPlatformQualitySettings(importer, requiredMaxSize, textureCompression);

        if (needsPreReimport)
        {
            importer.SaveAndReimport();
        }

        // 2. ISpriteEditorDataProvider로 SpriteRect 슬라이스 설정
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider == null)
        {
            errorMessage = "SpriteEditorDataProvider를 초기화할 수 없습니다.";
            return false;
        }

        dataProvider.InitSpriteEditorDataProvider();

        // 기존 스프라이트 GUID 보존 (재임포트 시 참조 깨짐 방지)
        var existingIdMap = new Dictionary<string, GUID>(StringComparer.Ordinal);
        SpriteRect[] existingRects = dataProvider.GetSpriteRects();
        if (existingRects != null)
        {
            foreach (var sr in existingRects)
            {
                if (!string.IsNullOrEmpty(sr.name) && !existingIdMap.ContainsKey(sr.name))
                {
                    existingIdMap[sr.name] = sr.spriteID;
                }
            }
        }

        SpriteRect[] newSpriteRects = new SpriteRect[parsedFrames.Count];
        for (int i = 0; i < parsedFrames.Count; i++)
        {
            ParsedFrame pf = parsedFrames[i];

            float atlasW = pf.rotated ? pf.frame.height : pf.frame.width;
            float atlasH = pf.rotated ? pf.frame.width : pf.frame.height;

            // JSON 좌상단 기준 -> Unity 좌하단 기준 변환
            float unityY = texHeight - pf.frame.y - atlasH;
            Rect spriteRect = new Rect(pf.frame.x, unityY, atlasW, atlasH);

            // 트림 전 원본 피벗 위치를 트림된 스프라이트 기준 피벗으로 변환
            Vector2 computedPivot = new Vector2(0.5f, 0.5f);
            if (pf.sourceSize.x > 0 && pf.sourceSize.y > 0 && pf.spriteSourceSize.width > 0f && pf.spriteSourceSize.height > 0f)
            {
                float origPivotX = pf.sourceSize.x * pf.pivot.x;
                float origPivotY = pf.sourceSize.y * (1f - pf.pivot.y);

                float trimBottomLeftX = pf.spriteSourceSize.x;
                float trimBottomLeftY = pf.sourceSize.y - pf.spriteSourceSize.y - pf.spriteSourceSize.height;

                computedPivot = new Vector2(
                    (origPivotX - trimBottomLeftX) / pf.spriteSourceSize.width,
                    (origPivotY - trimBottomLeftY) / pf.spriteSourceSize.height
                );
            }

            GUID spriteId = existingIdMap.TryGetValue(pf.spriteName, out GUID savedId)
                ? savedId
                : GUID.Generate();

            newSpriteRects[i] = new SpriteRect
            {
                name = pf.spriteName,
                rect = spriteRect,
                alignment = SpriteAlignment.Custom,
                pivot = computedPivot,
                border = Vector4.zero,
                spriteID = spriteId
            };
        }

        dataProvider.SetSpriteRects(newSpriteRects);
        dataProvider.Apply();

        // SaveAndReimport로 스프라이트 서브에셋 생성
        var assetImporter = dataProvider.targetObject as AssetImporter;
        if (assetImporter != null)
        {
            assetImporter.SaveAndReimport();
        }
        else
        {
            importer.SaveAndReimport();
        }

        frameCount = parsedFrames.Count;

        // 3. TrimmedSpriteGroup 에셋 생성 또는 갱신
        if (createOrUpdateGroupAsset)
        {
            createdGroupPaths = CreateOrUpdateTrimmedSpriteGroups(texPath, texture.name, animName, fps, parsedFrames, splitGroupsByPrefix);
        }

        return true;
    }

    /// <summary>
    /// 프레임 이름에서 뒤쪽 프레임 번호와 구분자를 제거하여 애니메이션 그룹 이름을 추출합니다.
    /// 예: "DIdle_000" -> "DIdle", "Hero_Run_01" -> "Hero_Run", "Attack01" -> "Attack"
    /// </summary>
    public static string ExtractAnimationGroupName(string spriteName, string fallbackName)
    {
        if (string.IsNullOrEmpty(spriteName)) return fallbackName;

        int end = spriteName.Length;
        while (end > 0 && char.IsDigit(spriteName[end - 1]))
        {
            end--;
        }

        if (end == spriteName.Length)
        {
            return spriteName;
        }

        while (end > 0 && (spriteName[end - 1] == '_' || spriteName[end - 1] == '-' || spriteName[end - 1] == '.' || spriteName[end - 1] == ' '))
        {
            end--;
        }

        if (end <= 0)
        {
            return string.IsNullOrEmpty(fallbackName) ? spriteName : fallbackName;
        }

        return spriteName.Substring(0, end);
    }

    private static List<string> CreateOrUpdateTrimmedSpriteGroups(
        string texPath,
        string fallbackName,
        string animName,
        float fps,
        List<ParsedFrame> parsedFrames,
        bool splitGroupsByPrefix)
    {
        var createdPaths = new List<string>();
        var createdObjects = new List<UnityEngine.Object>();

        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(texPath);
        var spriteMap = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        foreach (var obj in subAssets)
        {
            if (obj is Sprite spr)
            {
                spriteMap[spr.name] = spr;
            }
        }

        string dir = Path.GetDirectoryName(texPath);
        string defaultGroupName = string.IsNullOrEmpty(animName) ? fallbackName : animName.Trim();

        // 애니메이션 그룹별로 프레임 묶기
        var groupedFrames = new Dictionary<string, List<ParsedFrame>>(StringComparer.OrdinalIgnoreCase);
        var groupOrder = new List<string>();

        if (splitGroupsByPrefix)
        {
            foreach (var pf in parsedFrames)
            {
                string key = ExtractAnimationGroupName(pf.spriteName, defaultGroupName);
                if (!groupedFrames.TryGetValue(key, out List<ParsedFrame> list))
                {
                    list = new List<ParsedFrame>();
                    groupedFrames[key] = list;
                    groupOrder.Add(key);
                }
                list.Add(pf);
            }
        }
        else
        {
            groupedFrames[defaultGroupName] = parsedFrames;
            groupOrder.Add(defaultGroupName);
        }

        // 그룹이 1개뿐이면 사용자가 입력한 animName을 우선 사용
        bool isSingleGroup = (groupOrder.Count == 1);

        foreach (string key in groupOrder)
        {
            List<ParsedFrame> groupList = groupedFrames[key];
            if (groupList == null || groupList.Count == 0) continue;

            groupList.Sort((a, b) => NaturalSortComparer.Compare(a.spriteName, b.spriteName));

            string finalName = isSingleGroup ? defaultGroupName : key;
            string assetPath = Path.Combine(dir ?? "Assets", $"{finalName}_TrimmedGroup.asset").Replace("\\", "/");

            TrimmedSpriteGroup group = AssetDatabase.LoadAssetAtPath<TrimmedSpriteGroup>(assetPath);
            bool isNew = (group == null);
            if (isNew)
            {
                group = ScriptableObject.CreateInstance<TrimmedSpriteGroup>();
                group._fps = fps > 0f ? fps : 30f;
            }

            group._Name = finalName;
            group.sourceSize = groupList[0].sourceSize;

            TrimmedSpriteFrame[] frameArray = new TrimmedSpriteFrame[groupList.Count];
            for (int i = 0; i < groupList.Count; i++)
            {
                ParsedFrame pf = groupList[i];
                spriteMap.TryGetValue(pf.spriteName, out Sprite spr);

                frameArray[i] = new TrimmedSpriteFrame
                {
                    frameName = pf.spriteName,
                    sprite = spr,
                    spriteSourceSize = pf.spriteSourceSize,
                    sourceSize = pf.sourceSize,
                    rotated = pf.rotated
                };
            }

            group.frames = frameArray;

            if (isNew)
            {
                AssetDatabase.CreateAsset(group, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(group);
            }

            createdPaths.Add(assetPath);
            createdObjects.Add(group);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (createdObjects.Count > 0)
        {
            EditorUtility.FocusProjectWindow();
            Selection.objects = createdObjects.ToArray();
        }

        return createdPaths;
    }

    private static void ApplyPlatformQualitySettings(TextureImporter importer, int requiredMaxSize, TextureImporterCompression compression)
    {
        var defaultSettings = importer.GetDefaultPlatformTextureSettings();
        defaultSettings.maxTextureSize = Mathf.Max(defaultSettings.maxTextureSize, requiredMaxSize);
        defaultSettings.textureCompression = compression;
        defaultSettings.crunchedCompression = false;
        defaultSettings.format = (compression == TextureImporterCompression.Uncompressed)
            ? TextureImporterFormat.RGBA32
            : TextureImporterFormat.Automatic;
        importer.SetPlatformTextureSettings(defaultSettings);

        string[] platforms = { "Standalone", "WebGL", "Android", "iPhone" };
        foreach (string platform in platforms)
        {
            var ps = importer.GetPlatformTextureSettings(platform);
            if (ps != null && ps.overridden)
            {
                ps.maxTextureSize = Mathf.Max(ps.maxTextureSize, requiredMaxSize);
                ps.textureCompression = compression;
                ps.crunchedCompression = false;
                if (compression == TextureImporterCompression.Uncompressed)
                {
                    ps.format = TextureImporterFormat.RGBA32;
                }
                importer.SetPlatformTextureSettings(ps);
            }
        }
    }

    private static int GetNextValidMaxTextureSize(int maxDim)
    {
        int[] validSizes = { 256, 512, 1024, 2048, 4096, 8192 };
        foreach (int size in validSizes)
        {
            if (size >= maxDim) return size;
        }
        return 8192;
    }

    #region JSON Parsing

    private class ParsedFrame
    {
        public string spriteName;
        public Rect frame;
        public Rect spriteSourceSize;
        public Vector2Int sourceSize;
        public Vector2 pivot;
        public bool rotated;
    }

    private static List<ParsedFrame> ParseAtlasJson(string jsonText, out Vector2Int metaSize)
    {
        metaSize = Vector2Int.zero;
        object rootObj = MiniJson.Deserialize(jsonText);
        if (!(rootObj is Dictionary<string, object> root))
        {
            throw new Exception("JSON 루트가 오브젝트 형태가 아닙니다.");
        }

        if (root.TryGetValue("meta", out object metaObj) && metaObj is Dictionary<string, object> metaDict)
        {
            if (metaDict.TryGetValue("size", out object sizeObj) && sizeObj is Dictionary<string, object> sizeDict)
            {
                metaSize = new Vector2Int(
                    Mathf.RoundToInt(GetFloat(sizeDict, "w")),
                    Mathf.RoundToInt(GetFloat(sizeDict, "h"))
                );
            }
        }

        if (!root.TryGetValue("frames", out object framesObj) || framesObj == null)
        {
            throw new Exception("'frames' 필드를 찾을 수 없습니다.");
        }

        var result = new List<ParsedFrame>();

        // 1) JSON-Hash 포맷: { "frames": { "Idle_00000.png": { ... } } }
        if (framesObj is Dictionary<string, object> framesDict)
        {
            foreach (var kv in framesDict)
            {
                if (kv.Value is Dictionary<string, object> entry)
                {
                    result.Add(ParseFrameEntry(kv.Key, entry));
                }
            }
        }
        // 2) JSON-Array 포맷: { "frames": [ { "filename": "Idle_00000.png", ... } ] }
        else if (framesObj is List<object> framesList)
        {
            foreach (var item in framesList)
            {
                if (item is Dictionary<string, object> entry)
                {
                    string fileName = entry.TryGetValue("filename", out object fnObj) ? Convert.ToString(fnObj) : "";
                    result.Add(ParseFrameEntry(fileName, entry));
                }
            }
        }
        else
        {
            throw new Exception("'frames' 필드가 지원되지 않는 형식입니다.");
        }

        return result;
    }

    private static ParsedFrame ParseFrameEntry(string rawKey, Dictionary<string, object> entry)
    {
        string cleanName = Path.GetFileNameWithoutExtension(rawKey);
        if (string.IsNullOrEmpty(cleanName)) cleanName = rawKey;

        var pf = new ParsedFrame
        {
            spriteName = cleanName,
            rotated = GetBool(entry, "rotated"),
            pivot = new Vector2(0.5f, 0.5f)
        };

        if (entry.TryGetValue("frame", out object frameObj) && frameObj is Dictionary<string, object> frameDict)
        {
            pf.frame = new Rect(
                GetFloat(frameDict, "x"),
                GetFloat(frameDict, "y"),
                GetFloat(frameDict, "w"),
                GetFloat(frameDict, "h")
            );
        }

        if (entry.TryGetValue("spriteSourceSize", out object sssObj) && sssObj is Dictionary<string, object> sssDict)
        {
            pf.spriteSourceSize = new Rect(
                GetFloat(sssDict, "x"),
                GetFloat(sssDict, "y"),
                GetFloat(sssDict, "w"),
                GetFloat(sssDict, "h")
            );
        }
        else
        {
            pf.spriteSourceSize = new Rect(0f, 0f, pf.frame.width, pf.frame.height);
        }

        if (entry.TryGetValue("sourceSize", out object ssObj) && ssObj is Dictionary<string, object> ssDict)
        {
            pf.sourceSize = new Vector2Int(
                Mathf.RoundToInt(GetFloat(ssDict, "w")),
                Mathf.RoundToInt(GetFloat(ssDict, "h"))
            );
        }
        else
        {
            pf.sourceSize = new Vector2Int(
                Mathf.RoundToInt(pf.frame.width),
                Mathf.RoundToInt(pf.frame.height)
            );
        }

        if (entry.TryGetValue("pivot", out object pivotObj) && pivotObj is Dictionary<string, object> pivotDict)
        {
            pf.pivot = new Vector2(
                GetFloat(pivotDict, "x", 0.5f),
                GetFloat(pivotDict, "y", 0.5f)
            );
        }

        return pf;
    }

    private static float GetFloat(Dictionary<string, object> dict, string key, float defaultValue = 0f)
    {
        if (dict != null && dict.TryGetValue(key, out object val) && val != null)
        {
            return Convert.ToSingle(val, CultureInfo.InvariantCulture);
        }
        return defaultValue;
    }

    private static bool GetBool(Dictionary<string, object> dict, string key, bool defaultValue = false)
    {
        if (dict != null && dict.TryGetValue(key, out object val) && val != null)
        {
            return Convert.ToBoolean(val, CultureInfo.InvariantCulture);
        }
        return defaultValue;
    }

    /// <summary>
    /// 외부 패키지(Newtonsoft.Json 등) 의존성 없이 TexturePacker JSON을 파싱하는 경량 파서
    /// </summary>
    private static class MiniJson
    {
        public static object Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int index = 0;
            return ParseValue(json, ref index);
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length) return null;

            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't' && MatchKeyword(s, ref i, "true")) return true;
            if (c == 'f' && MatchKeyword(s, ref i, "false")) return false;
            if (c == 'n' && MatchKeyword(s, ref i, "null")) return null;
            return ParseNumber(s, ref i);
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var dict = new Dictionary<string, object>();
            i++; // '{'
            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length) throw new Exception("예기치 않은 JSON 종료 (Object)");
                if (s[i] == '}') { i++; return dict; }

                string key = ParseString(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new Exception($"':' 기호가 필요합니다. 위치: {i}");
                i++; // ':'

                dict[key] = ParseValue(s, ref i);

                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return dict; }
                throw new Exception($"',' 또는 '}}'가 필요합니다. 위치: {i}");
            }
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            var list = new List<object>();
            i++; // '['
            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length) throw new Exception("예기치 않은 JSON 종료 (Array)");
                if (s[i] == ']') { i++; return list; }

                list.Add(ParseValue(s, ref i));

                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return list; }
                throw new Exception($"',' 또는 ']'가 필요합니다. 위치: {i}");
            }
        }

        private static string ParseString(string s, ref int i)
        {
            if (s[i] != '"') throw new Exception($"문자열 시작('\"')이 필요합니다. 위치: {i}");
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i < s.Length)
                {
                    char esc = s[i++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 <= s.Length)
                            {
                                string hex = s.Substring(i, 4);
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                i += 4;
                            }
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            throw new Exception("닫히지 않은 문자열입니다.");
        }

        private static double ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "0123456789+-.eE".IndexOf(s[i]) != -1) i++;
            string numStr = s.Substring(start, i - start);
            if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                return val;
            throw new Exception($"잘못된 숫자 형식: '{numStr}'");
        }

        private static bool MatchKeyword(string s, ref int i, string keyword)
        {
            if (i + keyword.Length <= s.Length && string.Compare(s, i, keyword, 0, keyword.Length, StringComparison.Ordinal) == 0)
            {
                i += keyword.Length;
                return true;
            }
            return false;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }

    #endregion
}
