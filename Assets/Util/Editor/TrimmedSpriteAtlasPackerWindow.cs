using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public class TrimmedSpriteAtlasPackerWindow : EditorWindow
{
    public enum AtlasSizeMode
    {
        PowerOfTwo,
        PowerOfTwoSquare,
        Compact
    }

    private readonly List<Texture2D> sourceTextures = new List<Texture2D>();
    private string atlasName = "TrimmedAtlas";
    private string outputFolder = "Assets";
    private int maxAtlasSize = 4096;
    private int padding = 2;
    private int alphaThreshold = 0;
    private AtlasSizeMode sizeMode = AtlasSizeMode.PowerOfTwo;
    private float defaultFps = 30f;
    private bool disableMipmaps = true;
    private TextureImporterCompression textureCompression = TextureImporterCompression.Uncompressed;
    private bool exportJsonFile = true;
    private bool autoSetupSpriteAndGroup = true;
    private bool splitGroupsByPrefix = true;
    private bool prefixWithFolderName = false;
    private bool deleteOriginals = false;

    private Vector2 scrollPos;

    private static readonly int[] ValidMaxSizes = { 256, 512, 1024, 2048, 4096, 8192 };
    private static readonly string[] ValidMaxSizeLabels = { "256", "512", "1024", "2048", "4096", "8192" };

    [MenuItem("Tools/Trimmed Sprite/Pack Images to Trimmed Atlas")]
    public static void ShowWindow()
    {
        var window = GetWindow<TrimmedSpriteAtlasPackerWindow>("Trimmed Atlas Packer");
        window.minSize = new Vector2(460, 560);
        window.AddFromSelection(replaceExisting: false);
        window.Show();
    }

    [MenuItem("Assets/Create/Pack Trimmed Sprite Atlas", false, 12)]
    public static void OpenFromAssetsContext()
    {
        var window = GetWindow<TrimmedSpriteAtlasPackerWindow>("Trimmed Atlas Packer");
        window.minSize = new Vector2(460, 560);
        window.AddFromSelection(replaceExisting: true);
        window.Show();
    }

    [MenuItem("Assets/Create/Pack Trimmed Sprite Atlas", true)]
    public static bool ValidateOpenFromAssetsContext()
    {
        foreach (var obj in Selection.objects)
        {
            if (obj is Texture2D || obj is Sprite) return true;
            if (obj is DefaultAsset)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (AssetDatabase.IsValidFolder(path)) return true;
            }
        }
        return false;
    }

    private void AddFromSelection(bool replaceExisting)
    {
        var collected = new List<Texture2D>();
        string firstFolder = null;
        string suggestedName = null;

        foreach (var obj in Selection.objects)
        {
            if (obj is Texture2D tex)
            {
                collected.Add(tex);
                if (firstFolder == null)
                {
                    string p = AssetDatabase.GetAssetPath(tex);
                    firstFolder = Path.GetDirectoryName(p)?.Replace("\\", "/");
                }
            }
            else if (obj is Sprite spr && spr.texture != null)
            {
                collected.Add(spr.texture);
                if (firstFolder == null)
                {
                    string p = AssetDatabase.GetAssetPath(spr.texture);
                    firstFolder = Path.GetDirectoryName(p)?.Replace("\\", "/");
                }
            }
            else if (obj is DefaultAsset)
            {
                string folderPath = AssetDatabase.GetAssetPath(obj);
                if (AssetDatabase.IsValidFolder(folderPath))
                {
                    if (firstFolder == null)
                    {
                        firstFolder = folderPath;
                        suggestedName = Path.GetFileName(folderPath);
                    }
                    string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
                    foreach (string guid in guids)
                    {
                        string texPath = AssetDatabase.GUIDToAssetPath(guid);
                        Texture2D found = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                        if (found != null) collected.Add(found);
                    }
                }
            }
        }

        if (collected.Count == 0) return;

        if (replaceExisting)
        {
            sourceTextures.Clear();
        }

        foreach (var tex in collected)
        {
            if (tex != null && !sourceTextures.Contains(tex))
            {
                sourceTextures.Add(tex);
            }
        }

        SortTextures();

        if (!string.IsNullOrEmpty(firstFolder))
        {
            outputFolder = firstFolder;
            if (string.IsNullOrEmpty(suggestedName))
            {
                suggestedName = GuessAtlasName(sourceTextures, firstFolder);
            }
            if (!string.IsNullOrEmpty(suggestedName))
            {
                atlasName = suggestedName;
            }
        }
    }

    private static string GuessAtlasName(List<Texture2D> textures, string folderPath)
    {
        if (textures != null && textures.Count > 0 && textures[0] != null)
        {
            string first = textures[0].name;
            int idx = first.LastIndexOf('_');
            if (idx > 0)
            {
                return first.Substring(0, idx);
            }
        }

        string folderName = Path.GetFileName(folderPath);
        return string.IsNullOrEmpty(folderName) ? "TrimmedAtlas" : folderName;
    }

    private void SortTextures()
    {
        sourceTextures.RemoveAll(t => t == null);
        sourceTextures.Sort((a, b) => NaturalSortComparer.Compare(a.name, b.name));
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Trimmed Sprite Atlas Packer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "여러 개의 프레임 이미지에서 투명 빈 공간을 자동 제거(Trim)한 뒤 하나의 아틀라스로 패킹합니다.\n" +
            "PNG + JSON 생성과 동시에 Sprite(Multiple) 슬라이스 및 TrimmedSpriteGroup 에셋까지 자동 설정할 수 있습니다.",
            MessageType.Info);

        EditorGUILayout.Space(6);

        // 출력 설정
        atlasName = EditorGUILayout.TextField("Atlas Name (파일/애니 이름)", atlasName);

        EditorGUILayout.BeginHorizontal();
        outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
        if (GUILayout.Button("찾기", GUILayout.Width(52)))
        {
            string abs = EditorUtility.OpenFolderPanel("저장할 폴더 선택", Application.dataPath, "");
            if (!string.IsNullOrEmpty(abs))
            {
                abs = abs.Replace("\\", "/");
                string dataPath = Application.dataPath.Replace("\\", "/");
                if (abs.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
                {
                    outputFolder = "Assets" + abs.Substring(dataPath.Length);
                }
                else
                {
                    EditorUtility.DisplayDialog("경고", "Unity 프로젝트의 Assets 폴더 내부를 선택해 주세요.", "확인");
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        maxAtlasSize = EditorGUILayout.IntPopup("Max Atlas Size", maxAtlasSize, ValidMaxSizeLabels, ValidMaxSizes);
        sizeMode = (AtlasSizeMode)EditorGUILayout.EnumPopup("Atlas Size Mode", sizeMode);
        padding = EditorGUILayout.IntSlider("Padding (여백 px)", padding, 0, 16);
        alphaThreshold = EditorGUILayout.IntSlider("Alpha Threshold (0=완전투명만 제거)", alphaThreshold, 0, 254);

        EditorGUILayout.Space(4);

        defaultFps = EditorGUILayout.FloatField("Default FPS", defaultFps);
        if (defaultFps <= 0f) defaultFps = 1f;

        disableMipmaps = EditorGUILayout.Toggle("Disable Mipmaps (UI 권장)", disableMipmaps);
        textureCompression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Compression (원본 화질=Uncompressed)", textureCompression);
        exportJsonFile = EditorGUILayout.Toggle("JSON 파일 함께 저장 (.json)", exportJsonFile);
        autoSetupSpriteAndGroup = EditorGUILayout.Toggle("Sprite 슬라이스 & TrimmedSpriteGroup 자동 생성", autoSetupSpriteAndGroup);
        if (autoSetupSpriteAndGroup)
        {
            EditorGUI.indentLevel++;
            splitGroupsByPrefix = EditorGUILayout.Toggle("애니메이션 이름별 Group 자동 분리", splitGroupsByPrefix);
            EditorGUI.indentLevel--;
        }
        prefixWithFolderName = EditorGUILayout.Toggle("폴더명을 프레임 접두사로 붙이기", prefixWithFolderName);
        deleteOriginals = EditorGUILayout.Toggle("패킹 후 원본 이미지 삭제", deleteOriginals);

        EditorGUILayout.Space(8);

        // 목록 컨트롤 바
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"입력 이미지 목록 ({sourceTextures.Count}개)", EditorStyles.boldLabel);
        if (GUILayout.Button("선택 추가", GUILayout.Width(72)))
        {
            AddFromSelection(replaceExisting: false);
        }
        if (GUILayout.Button("이름순 정렬", GUILayout.Width(80)))
        {
            SortTextures();
        }
        if (GUILayout.Button("초기화", GUILayout.Width(58)))
        {
            sourceTextures.Clear();
        }
        EditorGUILayout.EndHorizontal();

        DrawDragAndDropArea();

        // 텍스처 리스트
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos, EditorStyles.helpBox, GUILayout.ExpandHeight(true));
        for (int i = 0; i < sourceTextures.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"#{i:00}", GUILayout.Width(30));
            sourceTextures[i] = (Texture2D)EditorGUILayout.ObjectField(sourceTextures[i], typeof(Texture2D), false);
            if (GUILayout.Button("▲", GUILayout.Width(24)) && i > 0)
            {
                var tmp = sourceTextures[i - 1];
                sourceTextures[i - 1] = sourceTextures[i];
                sourceTextures[i] = tmp;
            }
            if (GUILayout.Button("▼", GUILayout.Width(24)) && i < sourceTextures.Count - 1)
            {
                var tmp = sourceTextures[i + 1];
                sourceTextures[i + 1] = sourceTextures[i];
                sourceTextures[i] = tmp;
            }
            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                sourceTextures.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        DrawDetectedGroupsPreview();

        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(sourceTextures.Count == 0 || string.IsNullOrWhiteSpace(atlasName)))
        {
            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Trim Atlas 생성 및 자동 설정", GUILayout.Height(36)))
            {
                PackTrimmedAtlas();
            }
            GUI.backgroundColor = Color.white;
        }
    }

    private void DrawDetectedGroupsPreview()
    {
        if (sourceTextures.Count == 0 || !autoSetupSpriteAndGroup) return;

        var resolvedNames = BuildResolvedSpriteNames(sourceTextures, prefixWithFolderName);
        string fallback = string.IsNullOrWhiteSpace(atlasName) ? "TrimmedAtlas" : atlasName.Trim();

        var groupCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var groupOrder = new List<string>();

        if (splitGroupsByPrefix)
        {
            for (int i = 0; i < resolvedNames.Count; i++)
            {
                string gName = TrimmedSpriteJsonImporterWindow.ExtractAnimationGroupName(resolvedNames[i], fallback);
                if (!groupCounts.ContainsKey(gName))
                {
                    groupCounts[gName] = 0;
                    groupOrder.Add(gName);
                }
                groupCounts[gName]++;
            }
        }
        else
        {
            groupCounts[fallback] = resolvedNames.Count;
            groupOrder.Add(fallback);
        }

        if (groupOrder.Count == 0) return;

        var sb = new StringBuilder();
        sb.Append($"생성될 애니메이션 그룹 ({groupOrder.Count}개): ");
        for (int i = 0; i < groupOrder.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            string name = (groupOrder.Count == 1) ? fallback : groupOrder[i];
            sb.Append($"{name} ({groupCounts[groupOrder[i]]}f)");
        }

        EditorGUILayout.HelpBox(sb.ToString(), MessageType.None);
    }

    private static List<string> BuildResolvedSpriteNames(List<Texture2D> textures, bool forceFolderPrefix)
    {
        // 같은 파일명이 여러 폴더에 중복 존재하는지 확인 (예: Idle/000.png, Attack/000.png)
        var rawNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var tex in textures)
        {
            if (tex == null) continue;
            rawNameCounts.TryGetValue(tex.name, out int c);
            rawNameCounts[tex.name] = c + 1;
        }

        var result = new List<string>(textures.Count);
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tex in textures)
        {
            if (tex == null) continue;

            string baseName = tex.name;
            string assetPath = AssetDatabase.GetAssetPath(tex);
            string parentFolder = string.IsNullOrEmpty(assetPath)
                ? ""
                : Path.GetFileName(Path.GetDirectoryName(assetPath));

            bool isDuplicate = rawNameCounts.TryGetValue(baseName, out int count) && count > 1;
            bool isAllDigits = IsAllDigits(baseName);

            if ((forceFolderPrefix || isDuplicate || isAllDigits) && !string.IsNullOrEmpty(parentFolder))
            {
                if (!baseName.StartsWith(parentFolder + "_", StringComparison.OrdinalIgnoreCase))
                {
                    baseName = $"{parentFolder}_{baseName}";
                }
            }

            string uniqueName = baseName;
            int dup = 1;
            while (!usedNames.Add(uniqueName))
            {
                uniqueName = $"{baseName}_{dup++}";
            }

            result.Add(uniqueName);
        }

        return result;
    }

    private static bool IsAllDigits(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = 0; i < s.Length; i++)
        {
            if (!char.IsDigit(s[i])) return false;
        }
        return true;
    }

    private void DrawDragAndDropArea()
    {
        Event evt = Event.current;
        Rect dropArea = GUILayoutUtility.GetRect(0f, 48f, GUILayout.ExpandWidth(true));
        GUI.Box(dropArea, "여기에 이미지(Texture2D) 또는 폴더를 드래그 앤 드롭하세요.", EditorStyles.helpBox);

        if ((evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) && dropArea.Contains(evt.mousePosition))
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                bool addedAny = false;
                string firstFolder = null;

                foreach (UnityEngine.Object dragged in DragAndDrop.objectReferences)
                {
                    if (dragged is Texture2D tex)
                    {
                        if (!sourceTextures.Contains(tex))
                        {
                            sourceTextures.Add(tex);
                            addedAny = true;
                        }
                        if (firstFolder == null)
                            firstFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(tex))?.Replace("\\", "/");
                    }
                    else if (dragged is Sprite spr && spr.texture != null)
                    {
                        if (!sourceTextures.Contains(spr.texture))
                        {
                            sourceTextures.Add(spr.texture);
                            addedAny = true;
                        }
                        if (firstFolder == null)
                            firstFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(spr.texture))?.Replace("\\", "/");
                    }
                    else if (dragged is DefaultAsset)
                    {
                        string folderPath = AssetDatabase.GetAssetPath(dragged);
                        if (AssetDatabase.IsValidFolder(folderPath))
                        {
                            if (firstFolder == null) firstFolder = folderPath;
                            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
                            foreach (string guid in guids)
                            {
                                string texPath = AssetDatabase.GUIDToAssetPath(guid);
                                Texture2D found = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                                if (found != null && !sourceTextures.Contains(found))
                                {
                                    sourceTextures.Add(found);
                                    addedAny = true;
                                }
                            }
                        }
                    }
                }

                if (addedAny)
                {
                    SortTextures();
                    if (outputFolder == "Assets" && !string.IsNullOrEmpty(firstFolder))
                    {
                        outputFolder = firstFolder;
                    }
                    if (atlasName == "TrimmedAtlas")
                    {
                        atlasName = GuessAtlasName(sourceTextures, outputFolder);
                    }
                }
            }
            evt.Use();
        }
    }

    #region Packing Pipeline

    private class TrimmedItem
    {
        public string frameKey;      // 예: "Idle_00000.png"
        public string spriteName;    // 예: "Idle_00000"
        public string sourceAssetPath;
        public int sourceW;
        public int sourceH;
        public int trimX;            // 좌상단 기준 X
        public int trimY;            // 좌상단 기준 Y
        public int trimW;
        public int trimH;
        public bool trimmed;
        public Color32[] pixels;     // trimW * trimH (Unity 좌하단 기준 행 순서)

        // 패킹 결과 (좌상단 기준)
        public int packedX;
        public int packedY;
    }

    private void PackTrimmedAtlas()
    {
        sourceTextures.RemoveAll(t => t == null);
        if (sourceTextures.Count == 0)
        {
            EditorUtility.DisplayDialog("경고", "패킹할 이미지가 없습니다.", "확인");
            return;
        }

        if (deleteOriginals)
        {
            bool confirmDelete = EditorUtility.DisplayDialog(
                "원본 이미지 삭제 확인",
                $"패킹이 성공하면 원본 이미지 {sourceTextures.Count}개가 프로젝트에서 삭제됩니다.\n계속 진행하시겠습니까?",
                "계속", "취소");
            if (!confirmDelete) return;
        }

        string cleanName = atlasName.Trim();
        string targetFolder = string.IsNullOrWhiteSpace(outputFolder) ? "Assets" : outputFolder.Trim().Replace("\\", "/");
        if (!AssetDatabase.IsValidFolder(targetFolder))
        {
            Directory.CreateDirectory(targetFolder);
            AssetDatabase.Refresh();
        }

        var items = new List<TrimmedItem>(sourceTextures.Count);
        var resolvedNames = BuildResolvedSpriteNames(sourceTextures, prefixWithFolderName);

        try
        {
            // 1. 각 이미지 픽셀 읽기 및 알파 기준 빈 공간 트림
            for (int i = 0; i < sourceTextures.Count; i++)
            {
                Texture2D tex = sourceTextures[i];
                string assetPath = AssetDatabase.GetAssetPath(tex);
                string resolvedName = resolvedNames[i];
                EditorUtility.DisplayProgressBar("Trimmed Atlas Packer", $"이미지 분석 및 트림 중... ({i + 1}/{sourceTextures.Count}) {resolvedName}", (float)i / sourceTextures.Count * 0.45f);

                if (!ReadSourcePixels(tex, assetPath, out Color32[] srcPixels, out int srcW, out int srcH))
                {
                    throw new Exception($"픽셀을 읽을 수 없습니다: {assetPath}");
                }

                TrimmedItem item = TrimPixels(resolvedName, assetPath, srcPixels, srcW, srcH, (byte)Mathf.Clamp(alphaThreshold, 0, 254));
                items.Add(item);
            }

            // 2. MaxRects 빈 패킹으로 최소 아틀라스 크기 계산 및 배치
            EditorUtility.DisplayProgressBar("Trimmed Atlas Packer", "최적 아틀라스 배치 계산 중...", 0.55f);

            if (!TryPackItems(items, maxAtlasSize, padding, sizeMode, out int atlasW, out int atlasH))
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog(
                    "패킹 실패",
                    $"선택한 {items.Count}개의 이미지를 Max Atlas Size ({maxAtlasSize}x{maxAtlasSize}) 안에 모두 배치할 수 없습니다.\nMax Atlas Size를 늘리거나 이미지를 분할해 주세요.",
                    "확인");
                return;
            }

            // 3. 아틀라스 텍스처 합성
            EditorUtility.DisplayProgressBar("Trimmed Atlas Packer", $"아틀라스 텍스처 생성 중... ({atlasW}x{atlasH})", 0.7f);

            Color32[] atlasPixels = new Color32[atlasW * atlasH];
            for (int i = 0; i < items.Count; i++)
            {
                TrimmedItem item = items[i];
                int dstBottomY = atlasH - item.packedY - item.trimH;

                for (int row = 0; row < item.trimH; row++)
                {
                    int srcOffset = row * item.trimW;
                    int dstOffset = (dstBottomY + row) * atlasW + item.packedX;
                    Array.Copy(item.pixels, srcOffset, atlasPixels, dstOffset, item.trimW);
                }
            }

            Texture2D atlasTex = new Texture2D(atlasW, atlasH, TextureFormat.RGBA32, false);
            atlasTex.SetPixels32(atlasPixels);
            atlasTex.Apply();

            string pngAssetPath = Path.Combine(targetFolder, cleanName + ".png").Replace("\\", "/");
            string jsonAssetPath = Path.Combine(targetFolder, cleanName + ".json").Replace("\\", "/");

            byte[] pngBytes = atlasTex.EncodeToPNG();
            DestroyImmediate(atlasTex);

            File.WriteAllBytes(pngAssetPath, pngBytes);

            string jsonText = BuildTexturePackerJson(items, cleanName + ".png", atlasW, atlasH);
            if (exportJsonFile)
            {
                File.WriteAllText(jsonAssetPath, jsonText, new UTF8Encoding(false));
            }

            AssetDatabase.Refresh();

            // 4. Sprite(Multiple) 슬라이스 및 TrimmedSpriteGroup 자동 생성
            List<string> createdGroupPaths = null;
            if (autoSetupSpriteAndGroup)
            {
                EditorUtility.DisplayProgressBar("Trimmed Atlas Packer", "Sprite 슬라이스 및 TrimmedSpriteGroup 생성 중...", 0.88f);

                Texture2D savedAtlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngAssetPath);
                if (!TrimmedSpriteJsonImporterWindow.ApplySpriteAndGroupFromJson(
                    savedAtlasTex,
                    jsonText,
                    cleanName,
                    defaultFps,
                    disableMipmaps,
                    true,
                    out createdGroupPaths,
                    out _,
                    out _,
                    out _,
                    out string err,
                    textureCompression,
                    splitGroupsByPrefix))
                {
                    throw new Exception(err ?? "Sprite 자동 설정 중 오류가 발생했습니다.");
                }
            }

            // 5. 원본 삭제 옵션 처리 (생성된 아틀라스 파일 자체는 보호)
            if (deleteOriginals)
            {
                foreach (var item in items)
                {
                    if (!string.IsNullOrEmpty(item.sourceAssetPath) &&
                        !string.Equals(item.sourceAssetPath, pngAssetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        AssetDatabase.DeleteAsset(item.sourceAssetPath);
                    }
                }
                sourceTextures.Clear();
                AssetDatabase.Refresh();
            }

            EditorUtility.ClearProgressBar();

            // 절감 통계 계산
            long totalOrigPixels = 0;
            long totalTrimPixels = 0;
            foreach (var item in items)
            {
                totalOrigPixels += (long)item.sourceW * item.sourceH;
                totalTrimPixels += (long)item.trimW * item.trimH;
            }
            float trimRatio = totalOrigPixels > 0 ? (1f - (float)totalTrimPixels / totalOrigPixels) * 100f : 0f;

            var sb = new StringBuilder();
            sb.AppendLine($"트림 아틀라스 생성이 완료되었습니다!");
            sb.AppendLine($"• 프레임 수: {items.Count}개");
            sb.AppendLine($"• 아틀라스 크기: {atlasW} x {atlasH}");
            sb.AppendLine($"• 빈 공간 절감률: {trimRatio:F1}%");
            sb.AppendLine($"• PNG: {pngAssetPath}");
            if (exportJsonFile) sb.AppendLine($"• JSON: {jsonAssetPath}");
            if (createdGroupPaths != null && createdGroupPaths.Count > 0)
            {
                sb.AppendLine($"• 생성된 TrimmedSpriteGroup ({createdGroupPaths.Count}개):");
                foreach (string gp in createdGroupPaths)
                {
                    sb.AppendLine($"   - {gp}");
                }
            }

            Debug.Log($"[TrimmedSpriteAtlasPacker]\n{sb}");
            EditorUtility.DisplayDialog("완료", sb.ToString(), "확인");
        }
        catch (Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError($"[TrimmedSpriteAtlasPacker] 오류 발생: {ex.Message}\n{ex.StackTrace}");
            EditorUtility.DisplayDialog("오류", $"아틀라스 생성 중 오류가 발생했습니다.\n{ex.Message}", "확인");
        }
    }

    private static bool ReadSourcePixels(Texture2D tex, string assetPath, out Color32[] pixels, out int width, out int height)
    {
        pixels = null;
        width = 0;
        height = 0;

        // PNG / JPG는 원본 파일을 직접 로드하면 TextureImporter 재임포트 없이 빠르고 원본 해상도 그대로 읽을 수 있음
        if (!string.IsNullOrEmpty(assetPath))
        {
            string ext = Path.GetExtension(assetPath).ToLowerInvariant();
            if ((ext == ".png" || ext == ".jpg" || ext == ".jpeg") && File.Exists(assetPath))
            {
                Texture2D temp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    byte[] bytes = File.ReadAllBytes(assetPath);
                    if (temp.LoadImage(bytes, markNonReadable: false))
                    {
                        width = temp.width;
                        height = temp.height;
                        pixels = temp.GetPixels32();
                        return true;
                    }
                }
                finally
                {
                    DestroyImmediate(temp);
                }
            }
        }

        // TGA, PSD 등 기타 포맷은 TextureImporter를 임시로 Readable/Uncompressed로 변경 후 복원
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return false;

        bool origReadable = importer.isReadable;
        TextureImporterCompression origComp = importer.textureCompression;
        TextureImporterNPOTScale origNpot = importer.npotScale;
        int origMaxSize = importer.maxTextureSize;
        bool changed = false;

        try
        {
            if (!origReadable || origComp != TextureImporterCompression.Uncompressed || origNpot != TextureImporterNPOTScale.None || origMaxSize < 8192)
            {
                importer.isReadable = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 8192;
                importer.SaveAndReimport();
                changed = true;
            }

            Texture2D reloaded = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (reloaded == null) return false;

            width = reloaded.width;
            height = reloaded.height;
            pixels = reloaded.GetPixels32();
            return true;
        }
        finally
        {
            if (changed)
            {
                importer.isReadable = origReadable;
                importer.textureCompression = origComp;
                importer.npotScale = origNpot;
                importer.maxTextureSize = origMaxSize;
                importer.SaveAndReimport();
            }
        }
    }

    private static TrimmedItem TrimPixels(string name, string assetPath, Color32[] srcPixels, int srcW, int srcH, byte alphaThreshold)
    {
        int minX = srcW;
        int minY = srcH;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < srcH; y++)
        {
            int rowOffset = y * srcW;
            for (int x = 0; x < srcW; x++)
            {
                if (srcPixels[rowOffset + x].a > alphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        // 완전히 투명한 프레임인 경우 1x1 투명 픽셀로 안전 처리
        if (maxX < minX || maxY < minY)
        {
            return new TrimmedItem
            {
                spriteName = name,
                frameKey = name + ".png",
                sourceAssetPath = assetPath,
                sourceW = srcW,
                sourceH = srcH,
                trimX = 0,
                trimY = 0,
                trimW = 1,
                trimH = 1,
                trimmed = true,
                pixels = new[] { new Color32(0, 0, 0, 0) }
            };
        }

        int trimW = maxX - minX + 1;
        int trimH = maxY - minY + 1;
        Color32[] trimmedPixels = new Color32[trimW * trimH];

        for (int row = 0; row < trimH; row++)
        {
            int srcOffset = (minY + row) * srcW + minX;
            int dstOffset = row * trimW;
            Array.Copy(srcPixels, srcOffset, trimmedPixels, dstOffset, trimW);
        }

        // Unity 좌하단(minY..maxY) -> JSON 좌상단 기준 trimY 변환
        int trimYTopLeft = srcH - 1 - maxY;

        return new TrimmedItem
        {
            spriteName = name,
            frameKey = name + ".png",
            sourceAssetPath = assetPath,
            sourceW = srcW,
            sourceH = srcH,
            trimX = minX,
            trimY = trimYTopLeft,
            trimW = trimW,
            trimH = trimH,
            trimmed = (trimW != srcW || trimH != srcH),
            pixels = trimmedPixels
        };
    }

    private static bool TryPackItems(List<TrimmedItem> items, int maxSize, int pad, AtlasSizeMode mode, out int outW, out int outH)
    {
        outW = 0;
        outH = 0;

        // 패킹 효율을 위해 긴 변 내림차순, 넓이 내림차순으로 정렬된 인덱스 목록 사용 (원본 items 순서는 보존)
        var order = new List<int>(items.Count);
        long minArea = 0;
        int maxItemW = 0;
        int maxItemH = 0;

        for (int i = 0; i < items.Count; i++)
        {
            order.Add(i);
            int w = items[i].trimW + pad;
            int h = items[i].trimH + pad;
            minArea += (long)w * h;
            if (w + pad > maxItemW) maxItemW = w + pad;
            if (h + pad > maxItemH) maxItemH = h + pad;
        }

        order.Sort((a, b) =>
        {
            int maxA = Mathf.Max(items[a].trimW, items[a].trimH);
            int maxB = Mathf.Max(items[b].trimW, items[b].trimH);
            int c = maxB.CompareTo(maxA);
            if (c != 0) return c;
            int areaA = items[a].trimW * items[a].trimH;
            int areaB = items[b].trimW * items[b].trimH;
            return areaB.CompareTo(areaA);
        });

        if (mode == AtlasSizeMode.Compact)
        {
            if (TryPackIntoBin(items, order, maxSize, maxSize, pad, out int usedW, out int usedH))
            {
                outW = Mathf.Clamp(usedW, 1, maxSize);
                outH = Mathf.Clamp(usedH, 1, maxSize);
                return true;
            }
            return false;
        }

        // 후보 POT 크기 목록 생성 후 면적이 작은 순으로 시도
        var candidates = new List<Vector2Int>();
        for (int w = 64; w <= maxSize; w *= 2)
        {
            for (int h = 64; h <= maxSize; h *= 2)
            {
                if (mode == AtlasSizeMode.PowerOfTwoSquare && w != h) continue;
                if (w < maxItemW || h < maxItemH) continue;
                if ((long)w * h < minArea) continue;
                candidates.Add(new Vector2Int(w, h));
            }
        }

        candidates.Sort((a, b) =>
        {
            long areaA = (long)a.x * a.y;
            long areaB = (long)b.x * b.y;
            int c = areaA.CompareTo(areaB);
            if (c != 0) return c;
            // 같은 면적이면 정사각형에 가까운 쪽 우선
            int diffA = Mathf.Abs(a.x - a.y);
            int diffB = Mathf.Abs(b.x - b.y);
            return diffA.CompareTo(diffB);
        });

        foreach (var size in candidates)
        {
            if (TryPackIntoBin(items, order, size.x, size.y, pad, out _, out _))
            {
                outW = size.x;
                outH = size.y;
                return true;
            }
        }

        return false;
    }

    private static bool TryPackIntoBin(List<TrimmedItem> items, List<int> order, int binW, int binH, int pad, out int usedW, out int usedH)
    {
        usedW = 0;
        usedH = 0;

        int innerW = binW - pad * 2;
        int innerH = binH - pad * 2;
        if (innerW <= 0 || innerH <= 0) return false;

        var packer = new MaxRectsBinPack(innerW + pad, innerH + pad);
        var placements = new RectInt[items.Count];

        for (int i = 0; i < order.Count; i++)
        {
            int idx = order[i];
            TrimmedItem item = items[idx];

            if (!packer.InsertBestShortSideFit(item.trimW + pad, item.trimH + pad, out RectInt placed))
            {
                return false;
            }

            int px = placed.x + pad;
            int py = placed.y + pad;
            if (px + item.trimW + pad > binW || py + item.trimH + pad > binH)
            {
                return false;
            }

            placements[idx] = new RectInt(px, py, item.trimW, item.trimH);
            if (px + item.trimW + pad > usedW) usedW = px + item.trimW + pad;
            if (py + item.trimH + pad > usedH) usedH = py + item.trimH + pad;
        }

        for (int i = 0; i < items.Count; i++)
        {
            items[i].packedX = placements[i].x;
            items[i].packedY = placements[i].y;
        }

        return true;
    }

    private static string BuildTexturePackerJson(List<TrimmedItem> items, string imageFileName, int atlasW, int atlasH)
    {
        var sb = new StringBuilder(items.Count * 256);
        sb.AppendLine("{");
        sb.AppendLine("  \"frames\": {");

        for (int i = 0; i < items.Count; i++)
        {
            TrimmedItem item = items[i];
            string comma = (i < items.Count - 1) ? "," : "";

            sb.AppendLine($"    \"{EscapeJson(item.frameKey)}\": {{");
            sb.AppendLine("      \"frame\": {");
            sb.AppendLine($"        \"x\": {item.packedX},");
            sb.AppendLine($"        \"y\": {item.packedY},");
            sb.AppendLine($"        \"w\": {item.trimW},");
            sb.AppendLine($"        \"h\": {item.trimH}");
            sb.AppendLine("      },");
            sb.AppendLine("      \"rotated\": false,");
            sb.AppendLine($"      \"trimmed\": {(item.trimmed ? "true" : "false")},");
            sb.AppendLine("      \"spriteSourceSize\": {");
            sb.AppendLine($"        \"x\": {item.trimX},");
            sb.AppendLine($"        \"y\": {item.trimY},");
            sb.AppendLine($"        \"w\": {item.trimW},");
            sb.AppendLine($"        \"h\": {item.trimH}");
            sb.AppendLine("      },");
            sb.AppendLine("      \"sourceSize\": {");
            sb.AppendLine($"        \"w\": {item.sourceW},");
            sb.AppendLine($"        \"h\": {item.sourceH}");
            sb.AppendLine("      },");
            sb.AppendLine("      \"pivot\": {");
            sb.AppendLine($"        \"x\": {0.5f.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"        \"y\": {0.5f.ToString(CultureInfo.InvariantCulture)}");
            sb.AppendLine("      }");
            sb.AppendLine($"    }}{comma}");
        }

        sb.AppendLine("  },");
        sb.AppendLine("  \"meta\": {");
        sb.AppendLine("    \"app\": \"TrimmedSpriteAtlasPacker\",");
        sb.AppendLine("    \"version\": \"1.0\",");
        sb.AppendLine($"    \"image\": \"{EscapeJson(imageFileName)}\",");
        sb.AppendLine("    \"format\": \"RGBA8888\",");
        sb.AppendLine("    \"size\": {");
        sb.AppendLine($"      \"w\": {atlasW},");
        sb.AppendLine($"      \"h\": {atlasH}");
        sb.AppendLine("    },");
        sb.AppendLine("    \"scale\": 1");
        sb.AppendLine("  }");
        sb.Append("}");

        return sb.ToString();
    }

    private static string EscapeJson(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    #endregion

    #region MaxRects Bin Packing (Best Short Side Fit)

    private class MaxRectsBinPack
    {
        private readonly List<RectInt> freeRects = new List<RectInt>();

        public MaxRectsBinPack(int width, int height)
        {
            freeRects.Add(new RectInt(0, 0, width, height));
        }

        public bool InsertBestShortSideFit(int width, int height, out RectInt bestNode)
        {
            bestNode = default;
            int bestShortSideFit = int.MaxValue;
            int bestLongSideFit = int.MaxValue;
            bool found = false;

            for (int i = 0; i < freeRects.Count; i++)
            {
                RectInt free = freeRects[i];
                if (free.width >= width && free.height >= height)
                {
                    int leftoverHoriz = Math.Abs(free.width - width);
                    int leftoverVert = Math.Abs(free.height - height);
                    int shortSideFit = Math.Min(leftoverHoriz, leftoverVert);
                    int longSideFit = Math.Max(leftoverHoriz, leftoverVert);

                    if (shortSideFit < bestShortSideFit || (shortSideFit == bestShortSideFit && longSideFit < bestLongSideFit))
                    {
                        bestNode = new RectInt(free.x, free.y, width, height);
                        bestShortSideFit = shortSideFit;
                        bestLongSideFit = longSideFit;
                        found = true;
                    }
                }
            }

            if (!found) return false;

            int numRectanglesToProcess = freeRects.Count;
            for (int i = 0; i < numRectanglesToProcess; i++)
            {
                if (SplitFreeNode(freeRects[i], bestNode))
                {
                    freeRects.RemoveAt(i);
                    i--;
                    numRectanglesToProcess--;
                }
            }

            PruneFreeList();
            return true;
        }

        private bool SplitFreeNode(RectInt freeNode, RectInt usedNode)
        {
            if (usedNode.x >= freeNode.x + freeNode.width || usedNode.x + usedNode.width <= freeNode.x ||
                usedNode.y >= freeNode.y + freeNode.height || usedNode.y + usedNode.height <= freeNode.y)
            {
                return false;
            }

            if (usedNode.x < freeNode.x + freeNode.width && usedNode.x + usedNode.width > freeNode.x)
            {
                if (usedNode.y > freeNode.y && usedNode.y < freeNode.y + freeNode.height)
                {
                    freeRects.Add(new RectInt(freeNode.x, freeNode.y, freeNode.width, usedNode.y - freeNode.y));
                }
                if (usedNode.y + usedNode.height < freeNode.y + freeNode.height)
                {
                    int newY = usedNode.y + usedNode.height;
                    freeRects.Add(new RectInt(freeNode.x, newY, freeNode.width, freeNode.y + freeNode.height - newY));
                }
            }

            if (usedNode.y < freeNode.y + freeNode.height && usedNode.y + usedNode.height > freeNode.y)
            {
                if (usedNode.x > freeNode.x && usedNode.x < freeNode.x + freeNode.width)
                {
                    freeRects.Add(new RectInt(freeNode.x, freeNode.y, usedNode.x - freeNode.x, freeNode.height));
                }
                if (usedNode.x + usedNode.width < freeNode.x + freeNode.width)
                {
                    int newX = usedNode.x + usedNode.width;
                    freeRects.Add(new RectInt(newX, freeNode.y, freeNode.x + freeNode.width - newX, freeNode.height));
                }
            }

            return true;
        }

        private void PruneFreeList()
        {
            for (int i = 0; i < freeRects.Count; i++)
            {
                for (int j = i + 1; j < freeRects.Count; j++)
                {
                    if (IsContainedIn(freeRects[i], freeRects[j]))
                    {
                        freeRects.RemoveAt(i);
                        i--;
                        break;
                    }
                    if (IsContainedIn(freeRects[j], freeRects[i]))
                    {
                        freeRects.RemoveAt(j);
                        j--;
                    }
                }
            }
        }

        private static bool IsContainedIn(RectInt a, RectInt b)
        {
            return a.x >= b.x && a.y >= b.y &&
                   a.x + a.width <= b.x + b.width &&
                   a.y + a.height <= b.y + b.height;
        }
    }

    #endregion
}
