using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SkydiveUnusedOrganizer : EditorWindow
{
    private const string UnusedRoot = "Assets/unsed/";
    private const string LogPath = "Assets/unsed/Skydive_move_log.txt";
    private const string ExcludedFoldersPrefKey = "SkydiveUnusedOrganizer_ExcludedFolders";

    // Scan options
    private bool includeBuildScenes = true;
    private bool includeOpenScenes = true;
    private bool includeAllProjectScenes = false;
    private bool includeProjectSettings = true;
    private bool includeDynamicScriptRefs = true;
    private bool ignoreShortNames = true;
    private bool checkPrefixMatch = true;

    // Excluded (unused) folders - skipped completely during scan
    private readonly List<string> excludedFolders = new List<string>();
    private DefaultAsset folderToAdd;

    // Category filters
    private bool targetTexture = true;
    private bool targetMaterial = true;
    private bool targetPrefab = true;
    private bool targetModel = true;
    private bool targetAudio = false;
    private bool targetAnimation = false;

    // Results & UI state
    private readonly List<string> candidates = new List<string>();
    private readonly List<string> dynamicProtected = new List<string>();
    private Vector2 scroll;
    private string searchFilter = "";
    private string status = "먼저 Scan 버튼을 눌러주세요.";
    private string summaryText = "";
    private bool showDynamicProtected = false;
    private bool optionsFoldout = true;

    private static readonly Regex GuidPattern = new Regex(@"[0-9a-fA-F]{32}", RegexOptions.Compiled);
    private static readonly Regex AssetPathPattern = new Regex(@"Assets/[^\r\n""'<>|\*\?]+", RegexOptions.Compiled);
    private static readonly Regex ResourcesLoadPattern = new Regex(
        @"Resources\.(?:Load|LoadAsync|LoadAll)(?:<[^>]+>)?\s*\(\s*@?""([^""]+)""",
        RegexOptions.Compiled);
    private static readonly Regex LoadScenePattern = new Regex(
        @"(?:SceneManager\.LoadScene|SceneManager\.LoadSceneAsync|Application\.LoadLevel|Application\.LoadLevelAsync)\s*\(\s*@?""([^""]+)""",
        RegexOptions.Compiled);
    private static readonly Regex AssetDbLoadPattern = new Regex(
        @"AssetDatabase\.(?:LoadAssetAtPath|LoadAllAssetsAtPath)(?:<[^>]+>)?\s*\(\s*@?""([^""]+)""",
        RegexOptions.Compiled);

    private static readonly HashSet<string> YamlGuidExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".unity", ".prefab", ".asset", ".mat", ".controller", ".overridecontroller",
        ".anim", ".playable", ".spriteatlas", ".spriteatlasv2", ".lighting", ".preset",
        ".shadervariants"
    };

    private static readonly HashSet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".json", ".xml", ".txt", ".csv", ".yaml", ".yml",
        ".shader", ".cginc", ".hlsl", ".uxml", ".uss", ".asmdef", ".asmref"
    };

    private static readonly HashSet<string> ModelExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".fbx", ".obj", ".dae", ".3ds", ".dxf", ".blend", ".max", ".mb", ".ma",
        ".stl", ".ply", ".gltf", ".glb"
    };

    private static readonly HashSet<string> ProtectedFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "resources", "streamingassets", "editor", "editor default resources", "plugins", "gizmos", "unsed"
    };

    [MenuItem("Tools/Skydive Unused Organizer")]
    static void Open()
    {
        GetWindow<SkydiveUnusedOrganizer>("Unused Organizer");
    }

    private void OnEnable()
    {
        LoadExcludedFolders();
    }

    private void LoadExcludedFolders()
    {
        excludedFolders.Clear();
        string raw = EditorPrefs.GetString(ExcludedFoldersPrefKey, UnusedRoot);
        foreach (string part in raw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string normalized = NormalizeFolderPath(part);
            if (!string.IsNullOrEmpty(normalized) && !excludedFolders.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                excludedFolders.Add(normalized);
        }
        if (!excludedFolders.Any(f => string.Equals(f, UnusedRoot, StringComparison.OrdinalIgnoreCase)))
            excludedFolders.Insert(0, UnusedRoot);
    }

    private void SaveExcludedFolders()
    {
        EditorPrefs.SetString(ExcludedFoldersPrefKey, string.Join(";", excludedFolders));
    }

    private static string NormalizeFolderPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string p = path.Trim().Replace('\\', '/');
        if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && !string.Equals(p, "Assets", StringComparison.OrdinalIgnoreCase))
            return null;
        if (!p.EndsWith("/")) p += "/";
        return p;
    }

    private bool IsInExcludedFolder(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string p = path.Replace('\\', '/');
        if (p.StartsWith(UnusedRoot, StringComparison.OrdinalIgnoreCase)) return true;
        for (int i = 0; i < excludedFolders.Count; i++)
        {
            if (p.StartsWith(excludedFolders[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "씬(Build Settings/열린 씬), ProjectSettings, Resources, StreamingAssets, AssetBundle, " +
            "YAML 내부 GUID, 스크립트 동적 로드 패턴(Resources.Load, LoadScene, Assets/... 경로, 파일명/접두사/GUID)을 " +
            "기준으로 미사용 에셋을 탐색합니다. 이동 전 목록을 클릭해 Project 창에서 확인하세요.",
            MessageType.Info);

        optionsFoldout = EditorGUILayout.Foldout(optionsFoldout, "검색 옵션", true);
        if (optionsFoldout)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("루트(사용 중 기준) 포함 항목", EditorStyles.boldLabel);
            includeBuildScenes = EditorGUILayout.ToggleLeft("Build Settings에 등록된 활성 씬 포함", includeBuildScenes);
            includeOpenScenes = EditorGUILayout.ToggleLeft("현재 열려있는 씬 포함", includeOpenScenes);
            includeAllProjectScenes = EditorGUILayout.ToggleLeft("프로젝트 내 모든 .unity 씬 포함 (더 보수적)", includeAllProjectScenes);
            includeProjectSettings = EditorGUILayout.ToggleLeft("ProjectSettings/*.asset 참조 포함 (아이콘, 셰이더 등)", includeProjectSettings);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("동적 스크립트 참조 보호", EditorStyles.boldLabel);
            includeDynamicScriptRefs = EditorGUILayout.ToggleLeft("스크립트/데이터 파일 동적 참조 검사 (.cs, .json, .txt 등)", includeDynamicScriptRefs);
            using (new EditorGUI.DisabledScope(!includeDynamicScriptRefs))
            {
                EditorGUI.indentLevel++;
                checkPrefixMatch = EditorGUILayout.ToggleLeft("번호/언더스코어 제거 접두사 매칭 (예: Card_01 → Card)", checkPrefixMatch);
                ignoreShortNames = EditorGUILayout.ToggleLeft("짧은 이름(< 4글자)은 미사용 후보에서 제외", ignoreShortNames);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("검사 대상 카테고리", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            targetTexture = EditorGUILayout.ToggleLeft("Texture/Sprite", targetTexture, GUILayout.Width(115));
            targetMaterial = EditorGUILayout.ToggleLeft("Material", targetMaterial, GUILayout.Width(75));
            targetPrefab = EditorGUILayout.ToggleLeft("Prefab", targetPrefab, GUILayout.Width(65));
            targetModel = EditorGUILayout.ToggleLeft("3D Model", targetModel, GUILayout.Width(80));
            targetAudio = EditorGUILayout.ToggleLeft("Audio", targetAudio, GUILayout.Width(60));
            targetAnimation = EditorGUILayout.ToggleLeft("Anim", targetAnimation, GUILayout.Width(55));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("검색 제외 폴더 (미사용 폴더)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            folderToAdd = (DefaultAsset)EditorGUILayout.ObjectField(folderToAdd, typeof(DefaultAsset), false);
            using (new EditorGUI.DisabledScope(folderToAdd == null))
            {
                if (GUILayout.Button("추가", GUILayout.Width(50)))
                {
                    string fPath = AssetDatabase.GetAssetPath(folderToAdd);
                    if (AssetDatabase.IsValidFolder(fPath))
                    {
                        string normalized = NormalizeFolderPath(fPath);
                        if (!string.IsNullOrEmpty(normalized) && !excludedFolders.Any(f => string.Equals(f, normalized, StringComparison.OrdinalIgnoreCase)))
                        {
                            excludedFolders.Add(normalized);
                            SaveExcludedFolders();
                        }
                    }
                    folderToAdd = null;
                }
            }
            EditorGUILayout.EndHorizontal();

            for (int i = 0; i < excludedFolders.Count; i++)
            {
                string f = excludedFolders[i];
                bool isDefaultUnused = string.Equals(f, UnusedRoot, StringComparison.OrdinalIgnoreCase);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(f, EditorStyles.miniLabel);
                if (!isDefaultUnused && GUILayout.Button("삭제", GUILayout.Width(45)))
                {
                    excludedFolders.RemoveAt(i);
                    SaveExcludedFolders();
                    i--;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }

        // Dirty scene warning
        if (includeOpenScenes && HasDirtyOpenScene())
        {
            EditorGUILayout.HelpBox("저장되지 않은 씬 변경사항이 있습니다. 정확한 결과를 위해 씬을 저장한 뒤 Scan하세요.", MessageType.Warning);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan (Read Only)", GUILayout.Height(28)))
        {
            Scan();
        }
        if (GUILayout.Button("빈 폴더 삭제", GUILayout.Width(110), GUILayout.Height(28)))
        {
            DeleteEmptyFolders();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(status, EditorStyles.boldLabel);
        if (!string.IsNullOrEmpty(summaryText))
        {
            EditorGUILayout.HelpBox(summaryText, MessageType.None);
        }

        if (candidates.Count > 0)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Move first 10 (test)", GUILayout.Height(24)))
            {
                MoveCandidates(10);
            }
            if (GUILayout.Button($"Move ALL ({candidates.Count})", GUILayout.Height(24)))
            {
                if (EditorUtility.DisplayDialog(
                    "미사용 에셋 이동 확인",
                    $"총 {candidates.Count}개 에셋을 {UnusedRoot} 폴더로 이동하시겠습니까?\n(이동 로그는 {LogPath} 에 저장됩니다.)",
                    "이동", "취소"))
                {
                    MoveCandidates(candidates.Count);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        searchFilter = EditorGUILayout.TextField("필터", searchFilter);
        if (GUILayout.Button("X", GUILayout.Width(24))) searchFilter = "";
        showDynamicProtected = EditorGUILayout.ToggleLeft($"동적 보호({dynamicProtected.Count})", showDynamicProtected, GUILayout.Width(130));
        EditorGUILayout.EndHorizontal();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        var activeList = showDynamicProtected ? dynamicProtected : candidates;
        int shown = 0;
        string filterUpper = string.IsNullOrEmpty(searchFilter) ? null : searchFilter.ToUpperInvariant();
        foreach (string p in activeList)
        {
            if (filterUpper != null && p.ToUpperInvariant().IndexOf(filterUpper, StringComparison.Ordinal) < 0)
                continue;
            if (shown >= 300)
            {
                EditorGUILayout.LabelField($"... 총 {activeList.Count}개 중 상위 300개만 표시");
                break;
            }
            shown++;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(p, EditorStyles.label))
            {
                UnityEngine.Object obj = AssetDatabase.LoadMainAssetAtPath(p);
                if (obj != null)
                {
                    EditorGUIUtility.PingObject(obj);
                    Selection.activeObject = obj;
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private bool HasDirtyOpenScene()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            var s = EditorSceneManager.GetSceneAt(i);
            if (s.isLoaded && s.isDirty) return true;
        }
        return false;
    }

    private void Scan()
    {
        candidates.Clear();
        dynamicProtected.Clear();
        summaryText = "";

        string[] allAssets = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                        && !AssetDatabase.IsValidFolder(p)
                        && !IsInExcludedFolder(p))
            .ToArray();

        // Build lookup maps
        var assetPathSet = new HashSet<string>(allAssets, StringComparer.OrdinalIgnoreCase);
        var folderAssetsMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var sceneByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var resourcesMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (string p in allAssets)
        {
            string ext = Path.GetExtension(p);
            if (string.Equals(ext, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                string sName = Path.GetFileNameWithoutExtension(p);
                AddToListMap(sceneByName, sName, p);
            }

            // Index assets under Resources/ folders by relative path (without extension)
            int resIdx = p.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase);
            if (resIdx >= 0)
            {
                string relWithExt = p.Substring(resIdx + "/Resources/".Length);
                string relNoExt = RemoveExtension(relWithExt);
                AddToListMap(resourcesMap, relNoExt, p);
                AddToListMap(resourcesMap, relWithExt, p);

                // Also map parent folders for Resources.LoadAll("Folder")
                string dir = Path.GetDirectoryName(relWithExt)?.Replace('\\', '/');
                while (!string.IsNullOrEmpty(dir))
                {
                    AddToListMap(resourcesMap, dir, p);
                    dir = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                }
            }
        }

        // Collect all root assets (reachable starting points)
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedByGraph = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();

        void EnqueueAsset(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            path = path.Replace('\\', '/');
            if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) return;
            if (IsInExcludedFolder(path)) return;

            if (AssetDatabase.IsValidFolder(path))
            {
                if (!folderAssetsMap.TryGetValue(path, out var inFolder))
                {
                    inFolder = AssetDatabase.FindAssets("", new[] { path })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .Where(fp => !string.IsNullOrEmpty(fp) && !AssetDatabase.IsValidFolder(fp) && !IsInExcludedFolder(fp))
                        .ToList();
                    folderAssetsMap[path] = inFolder;
                }
                foreach (string fp in inFolder)
                {
                    if (queued.Add(fp)) queue.Enqueue(fp);
                }
                return;
            }

            if (assetPathSet.Contains(path) && queued.Add(path))
            {
                queue.Enqueue(path);
            }
        }

        void AddRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            path = path.Replace('\\', '/');
            if (IsInExcludedFolder(path)) return;
            if (roots.Add(path))
            {
                EnqueueAsset(path);
            }
        }

        // 1) Scenes
        if (includeBuildScenes)
        {
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.enabled && !string.IsNullOrEmpty(s.path))
                    AddRoot(s.path);
            }
        }

        if (includeOpenScenes)
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var s = EditorSceneManager.GetSceneAt(i);
                if (s.isLoaded && !string.IsNullOrEmpty(s.path))
                    AddRoot(s.path);
            }
        }

        if (includeAllProjectScenes)
        {
            foreach (string p in allAssets)
            {
                if (p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    AddRoot(p);
            }
        }

        // 2) Resources, StreamingAssets, AssetBundles
        foreach (string p in allAssets)
        {
            if (IsInFolderNamed(p, "resources") || IsInFolderNamed(p, "streamingassets"))
            {
                AddRoot(p);
                continue;
            }

            if (!string.IsNullOrEmpty(AssetDatabase.GetImplicitAssetBundleName(p)))
            {
                AddRoot(p);
                continue;
            }

            var importer = AssetImporter.GetAtPath(p);
            if (importer != null && !string.IsNullOrEmpty(importer.assetBundleName))
            {
                AddRoot(p);
            }
        }

        // 3) ProjectSettings/*.asset GUID references (App Icon, Splash, Always Included Shaders, etc.)
        if (includeProjectSettings)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string psDir = Path.Combine(projectRoot, "ProjectSettings");
            if (Directory.Exists(psDir))
            {
                foreach (string psFile in Directory.GetFiles(psDir, "*.asset", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        string content = File.ReadAllText(psFile);
                        foreach (Match m in GuidPattern.Matches(content))
                        {
                            string gp = AssetDatabase.GUIDToAssetPath(m.Value);
                            if (!string.IsNullOrEmpty(gp)) AddRoot(gp);
                        }
                    }
                    catch { }
                }
            }
        }

        // 4) Build text corpus & resolve explicit dynamic load paths from scripts/data files
        var corpusBuilder = new StringBuilder(1024 * 256);
        var scriptExplicitRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            for (int i = 0; i < allAssets.Length; i++)
            {
                string p = allAssets[i];
                if (p.StartsWith(UnusedRoot, StringComparison.OrdinalIgnoreCase)) continue;

                string ext = Path.GetExtension(p);
                if (!TextExtensions.Contains(ext)) continue;

                if (i % 100 == 0 && EditorUtility.DisplayCancelableProgressBar("스크립트/텍스트 분석 중", p, (float)i / allAssets.Length))
                {
                    status = "취소됨";
                    return;
                }

                if (!File.Exists(p)) continue;
                string text = File.ReadAllText(p);

                if (includeDynamicScriptRefs)
                {
                    corpusBuilder.AppendLine(text);
                }

                // Explicit path extraction for .cs files
                if (string.Equals(ext, ".cs", StringComparison.OrdinalIgnoreCase))
                {
                    // Resources.Load / LoadAsync / LoadAll
                    foreach (Match m in ResourcesLoadPattern.Matches(text))
                    {
                        string key = m.Groups[1].Value.Trim().Replace('\\', '/').TrimStart('/');
                        if (resourcesMap.TryGetValue(key, out var list))
                        {
                            foreach (string rp in list) scriptExplicitRoots.Add(rp);
                        }
                        else if (resourcesMap.TryGetValue(RemoveExtension(key), out var listNoExt))
                        {
                            foreach (string rp in listNoExt) scriptExplicitRoots.Add(rp);
                        }
                    }

                    // SceneManager.LoadScene / LoadSceneAsync
                    foreach (Match m in LoadScenePattern.Matches(text))
                    {
                        string key = m.Groups[1].Value.Trim().Replace('\\', '/');
                        string sName = Path.GetFileNameWithoutExtension(key);
                        if (sceneByName.TryGetValue(sName, out var sList))
                        {
                            foreach (string sp in sList) scriptExplicitRoots.Add(sp);
                        }
                        else if (assetPathSet.Contains(key))
                        {
                            scriptExplicitRoots.Add(key);
                        }
                    }

                    // AssetDatabase.LoadAssetAtPath
                    foreach (Match m in AssetDbLoadPattern.Matches(text))
                    {
                        string key = m.Groups[1].Value.Trim().Replace('\\', '/');
                        if (assetPathSet.Contains(key) || AssetDatabase.IsValidFolder(key))
                            scriptExplicitRoots.Add(key);
                    }

                    // Direct "Assets/..." path literals
                    foreach (Match m in AssetPathPattern.Matches(text))
                    {
                        string key = m.Value.Trim().TrimEnd(')', ';', ',', '.', ' ');
                        if (assetPathSet.Contains(key) || AssetDatabase.IsValidFolder(key))
                            scriptExplicitRoots.Add(key);
                    }
                }
            }

            foreach (string er in scriptExplicitRoots)
            {
                AddRoot(er);
            }

            // 5) Transitive dependency closure from real roots ONLY
            int processed = 0;
            var scannedYaml = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                processed++;
                if (processed % 100 == 0 && EditorUtility.DisplayCancelableProgressBar(
                        "의존성 그래프 탐색 중", current, (float)processed / Math.Max(1, processed + queue.Count)))
                {
                    status = "취소됨";
                    return;
                }

                usedByGraph.Add(current);

                // Unity native recursive dependency graph
                string[] deps = AssetDatabase.GetDependencies(current, true);
                for (int i = 0; i < deps.Length; i++)
                {
                    string dep = deps[i];
                    if (string.IsNullOrEmpty(dep)) continue;
                    dep = dep.Replace('\\', '/');
                    if (dep.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    {
                        usedByGraph.Add(dep);
                        if (YamlGuidExtensions.Contains(Path.GetExtension(dep)) && scannedYaml.Add(dep))
                        {
                            EnqueueYamlGuids(dep, EnqueueAsset);
                        }
                    }
                }

                // Also scan YAML GUIDs of current root/asset (catches SpriteAtlas folders, custom ScriptableObject refs, etc.)
                if (YamlGuidExtensions.Contains(Path.GetExtension(current)) && scannedYaml.Add(current))
                {
                    EnqueueYamlGuids(current, EnqueueAsset);
                }
            }

            // 6) Evaluate candidates
            string upperCorpus = includeDynamicScriptRefs ? corpusBuilder.ToString().ToUpperInvariant() : string.Empty;
            int protectedCount = 0;
            int checkedCount = 0;

            foreach (string p in allAssets)
            {
                checkedCount++;
                if (checkedCount % 200 == 0 && EditorUtility.DisplayCancelableProgressBar("미사용 후보 분류 중", p, (float)checkedCount / allAssets.Length))
                {
                    status = "취소됨";
                    return;
                }

                if (usedByGraph.Contains(p)) continue;

                string category = Category(p);
                if (category == null) continue;

                if (Protected(p))
                {
                    protectedCount++;
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(p);
                string fileName = Path.GetFileName(p);
                string stem = Path.GetFileNameWithoutExtension(p);
                string prefix = stem.TrimEnd("0123456789_-".ToCharArray());

                if (ignoreShortNames && (stem.Length < 4 || (checkPrefixMatch && prefix.Length < 4)))
                {
                    protectedCount++;
                    continue;
                }

                if (includeDynamicScriptRefs && upperCorpus.Length > 0)
                {
                    bool matched = false;
                    if (!string.IsNullOrEmpty(guid) && upperCorpus.IndexOf(guid.ToUpperInvariant(), StringComparison.Ordinal) >= 0)
                        matched = true;
                    else if (fileName.Length >= 4 && upperCorpus.IndexOf(fileName.ToUpperInvariant(), StringComparison.Ordinal) >= 0)
                        matched = true;
                    else if (stem.Length >= 4 && upperCorpus.IndexOf(stem.ToUpperInvariant(), StringComparison.Ordinal) >= 0)
                        matched = true;
                    else if (checkPrefixMatch && prefix.Length >= 4 && prefix != stem &&
                             upperCorpus.IndexOf(prefix.ToUpperInvariant(), StringComparison.Ordinal) >= 0)
                        matched = true;

                    if (matched)
                    {
                        dynamicProtected.Add(p);
                        continue;
                    }
                }

                candidates.Add(p);
            }

            candidates.Sort(StringComparer.OrdinalIgnoreCase);
            dynamicProtected.Sort(StringComparer.OrdinalIgnoreCase);

            status = $"완료! 미사용 후보: {candidates.Count}개";
            summaryText =
                $"전체 에셋: {allAssets.Length} | 루트: {roots.Count} (스크립트 명시 경로: {scriptExplicitRoots.Count})\n" +
                $"그래프 사용 중(씬/리소스/빌드/설정/의존성): {usedByGraph.Count}\n" +
                $"스크립트 이름/접두사/GUID 동적 보호: {dynamicProtected.Count} | 기타 보호(폴더/짧은이름): {protectedCount}\n" +
                $"미사용 후보: {candidates.Count}";
        }
        catch (Exception e)
        {
            status = "Scan 실패: " + e.Message;
            Debug.LogException(e);
            candidates.Clear();
            dynamicProtected.Clear();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static void EnqueueYamlGuids(string assetPath, Action<string> enqueue)
    {
        if (!File.Exists(assetPath)) return;
        try
        {
            // Skip very large files only? No, keep thorough - just read text.
            string content = File.ReadAllText(assetPath);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in GuidPattern.Matches(content))
            {
                string g = m.Value;
                if (!seen.Add(g)) continue;
                string gp = AssetDatabase.GUIDToAssetPath(g);
                if (!string.IsNullOrEmpty(gp))
                {
                    enqueue(gp);
                }
            }
        }
        catch { }
    }

    private string Category(string p)
    {
        var type = AssetDatabase.GetMainAssetTypeAtPath(p);
        if (targetTexture && type != null && (typeof(Texture).IsAssignableFrom(type) || typeof(Sprite).IsAssignableFrom(type)))
            return "Texture";
        if (targetMaterial && type != null && typeof(Material).IsAssignableFrom(type))
            return "Material";
        if (targetPrefab && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            return "Prefab";
        if (targetModel && (ModelExtensions.Contains(Path.GetExtension(p)) || (type != null && typeof(Mesh).IsAssignableFrom(type))))
            return "Model";
        if (targetAudio && type != null && typeof(AudioClip).IsAssignableFrom(type))
            return "Audio";
        if (targetAnimation && type != null && (typeof(AnimationClip).IsAssignableFrom(type) || typeof(RuntimeAnimatorController).IsAssignableFrom(type)))
            return "Animation";
        return null;
    }

    private static bool IsInFolderNamed(string path, string folderName)
    {
        string[] parts = path.Split('/');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (string.Equals(parts[i], folderName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool Protected(string p)
    {
        string[] parts = p.Split('/');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (ProtectedFolderNames.Contains(parts[i]))
                return true;
        }
        if (!string.IsNullOrEmpty(AssetDatabase.GetImplicitAssetBundleName(p)))
            return true;
        var importer = AssetImporter.GetAtPath(p);
        if (importer != null && !string.IsNullOrEmpty(importer.assetBundleName))
            return true;
        return false;
    }

    private static string RemoveExtension(string path)
    {
        int dot = path.LastIndexOf('.');
        int slash = path.LastIndexOf('/');
        if (dot > slash) return path.Substring(0, dot);
        return path;
    }

    private static void AddToListMap(Dictionary<string, List<string>> map, string key, string value)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (!map.TryGetValue(key, out var list))
        {
            list = new List<string>();
            map[key] = list;
        }
        list.Add(value);
    }

    private static bool EnsureFolder(string folder)
    {
        string current = "Assets";
        foreach (string part in folder.Substring(7).Split('/'))
        {
            string next = current + "/" + part;
            if (!AssetDatabase.IsValidFolder(next))
            {
                if (File.Exists(next) || Directory.Exists(next)) return false;
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(current, part))) return false;
            }
            if (!AssetDatabase.IsValidFolder(next)) return false;
            current = next;
        }
        return true;
    }

    private void MoveCandidates(int maxCount)
    {
        var original = candidates.ToArray();
        Scan();
        if (!original.SequenceEqual(candidates))
        {
            status = "재검사 결과가 변경되어 이동을 중단했습니다. 다시 확인 후 이동하세요.";
            return;
        }

        int moved = 0, skipped = 0;
        bool failed = false;
        try
        {
            string logDir = Path.GetDirectoryName(LogPath);
            if (!string.IsNullOrEmpty(logDir) && !Directory.Exists(logDir))
                Directory.CreateDirectory(logDir);

            File.AppendAllText(LogPath, "\nBatch " + DateTime.Now.ToString("s") + "\n");
            int limit = Math.Min(maxCount, candidates.Count);
            for (int i = 0; i < limit; i++)
            {
                string p = candidates[i];
                if (EditorUtility.DisplayCancelableProgressBar("Moving", p, (float)i / Math.Max(1, limit))) break;

                string cat = Category(p);
                if (cat == null || Protected(p) || !File.Exists(p)) { skipped++; continue; }

                string dest = UnusedRoot + cat + "/" + p.Substring(7);
                string folder = dest.Substring(0, dest.LastIndexOf('/'));
                if (File.Exists(dest) || File.Exists(dest + ".meta")) { skipped++; continue; }
                if (!EnsureFolder(folder)) { skipped++; continue; }

                string guid = AssetDatabase.AssetPathToGUID(p);
                File.AppendAllText(LogPath, "planned\t" + guid + "\t" + p + "\t" + dest + "\n");
                string error = AssetDatabase.MoveAsset(p, dest);
                bool ok = string.IsNullOrEmpty(error);
                File.AppendAllText(LogPath, (ok ? "moved\t" : "failed\t") + guid + "\t" + error + "\n");
                if (ok) moved++; else skipped++;
            }
        }
        catch (Exception e)
        {
            failed = true;
            Debug.LogError(e);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
        }

        candidates.Clear();
        status = $"Moved: {moved}, skipped: {skipped}{(failed ? " (error, see Console)" : "")}. Log: {LogPath}";
    }

    private void DeleteEmptyFolders()
    {
        string assetsFullPath = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
        var allDirs = Directory.GetDirectories(Application.dataPath, "*", SearchOption.AllDirectories)
            .OrderByDescending(d => d.Length)
            .ToList();

        var emptyAssetPaths = new List<string>();
        var pendingDeletedFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string dir in allDirs)
        {
            string normFull = Path.GetFullPath(dir).Replace('\\', '/').TrimEnd('/');
            if (!normFull.StartsWith(assetsFullPath + "/", StringComparison.OrdinalIgnoreCase))
                continue;

            string relPath = "Assets/" + normFull.Substring(assetsFullPath.Length + 1);
            if (IsInExcludedFolder(relPath + "/"))
                continue;

            if (Directory.GetFiles(dir).Length > 0)
                continue;

            string[] subDirs = Directory.GetDirectories(dir);
            bool hasRemainingSubDir = false;
            for (int i = 0; i < subDirs.Length; i++)
            {
                string normSub = Path.GetFullPath(subDirs[i]).Replace('\\', '/').TrimEnd('/');
                if (!pendingDeletedFullPaths.Contains(normSub))
                {
                    hasRemainingSubDir = true;
                    break;
                }
            }

            if (!hasRemainingSubDir)
            {
                pendingDeletedFullPaths.Add(normFull);
                emptyAssetPaths.Add(relPath);
            }
        }

        if (emptyAssetPaths.Count == 0)
        {
            status = "삭제할 빈 폴더가 없습니다.";
            EditorUtility.DisplayDialog("빈 폴더 삭제", "삭제할 빈 폴더가 없습니다.", "확인");
            return;
        }

        string preview = string.Join("\n", emptyAssetPaths.Take(10));
        if (emptyAssetPaths.Count > 10)
            preview += $"\n... 외 {emptyAssetPaths.Count - 10}개";

        if (!EditorUtility.DisplayDialog(
            "빈 폴더 삭제 확인",
            $"총 {emptyAssetPaths.Count}개의 빈 폴더를 삭제하시겠습니까?\n(검색 제외 폴더는 건드리지 않습니다.)\n\n{preview}",
            "삭제", "취소"))
        {
            return;
        }

        int deleted = 0;
        int failed = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < emptyAssetPaths.Count; i++)
            {
                string p = emptyAssetPaths[i];
                if (AssetDatabase.DeleteAsset(p))
                    deleted++;
                else
                    failed++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh();
        }

        status = $"빈 폴더 삭제 완료: {deleted}개 삭제" + (failed > 0 ? $", {failed}개 실패" : "");
        Debug.Log($"[SkydiveUnusedOrganizer] {status}");
    }
}
