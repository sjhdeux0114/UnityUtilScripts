using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace UnusedAudioTools
{
    public class UnusedAudioCleanerWindow : EditorWindow
    {
        private enum AudioCategory
        {
            Unused,
            ProtectedCodeOrResources,
            UsedByAssetGuid
        }

        private class AudioEntry
        {
            public string AssetPath;      // e.g., Assets/sound/foo.mp3
            public string FullPath;
            public string FileName;
            public string BaseName;
            public string Guid;
            public long FileSizeBytes;
            public AudioCategory Category;
            public List<string> References = new List<string>();
            public bool Selected = true;
        }

        private List<AudioEntry> _allEntries = new List<AudioEntry>();
        private List<AudioEntry> _unusedEntries = new List<AudioEntry>();
        private List<AudioEntry> _protectedEntries = new List<AudioEntry>();
        private List<AudioEntry> _usedEntries = new List<AudioEntry>();

        private int _selectedTab = 0; // 0: Unused, 1: Protected, 2: Used
        private Vector2 _scrollPos;
        private string _searchFilter = "";
        private string _targetFolderName = "NotUseSound";
        private bool _hasScanned = false;
        private long _unusedTotalBytes = 0;

        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".ogg", ".wav", ".aiff", ".aif", ".flac"
        };

        private static readonly HashSet<string> SkipBinaryExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".ogg", ".wav", ".aiff", ".aif", ".flac",
            ".png", ".jpg", ".jpeg", ".tga", ".psd", ".bmp", ".gif", ".tif", ".exr",
            ".fbx", ".obj", ".bik", ".bk2", ".mp4", ".avi", ".mov",
            ".dll", ".so", ".a", ".lib", ".exe", ".ttf", ".otf", ".woff",
            ".zip", ".7z", ".rar", ".pdf", ".cubemap", ".meta"
        };

        private static readonly HashSet<string> CodeAndDataExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".json", ".csv", ".txt", ".xml", ".yaml", ".bytes", ".js", ".shader", ".cginc"
        };

        private static readonly HashSet<string> CommonIgnoredWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sound", "audio", "play", "stop", "effect", "bgm", "true", "false", "null", "void",
            "music", "clip", "loop", "mute", "volume", "pitch", "start", "end", "test"
        };

        [MenuItem("Tools/Unused Audio Cleaner")]
        public static void ShowWindow()
        {
            var window = GetWindow<UnusedAudioCleanerWindow>("Unused Audio Cleaner");
            window.minSize = new Vector2(720, 520);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Unity Unused Audio Cleaner", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "프로젝트 내 모든 씬, 프리팹, ScriptableObject, 애니메이션 등의 GUID 참조(파일 크기 제한 없음)와\n" +
                "C# 코드/데이터 파일 내 문자열 및 Resources 폴더 경로를 정밀 분석하여 미사용 오디오를 안전하게 분리합니다.",
                MessageType.Info);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                _targetFolderName = EditorGUILayout.TextField("분리 폴더명 (프로젝트 루트)", _targetFolderName);
                if (GUILayout.Button("정밀 분석 시작", GUILayout.Width(160), GUILayout.Height(28)))
                {
                    EditorApplication.delayCall += RunAnalysis;
                }
            }

            if (_hasScanned)
            {
                EditorGUILayout.Space(6);
                DrawSummaryAndTabs();
                DrawFilterBar();
                DrawList();
                DrawBottomActions();
            }
            else
            {
                EditorGUILayout.Space(12);
                DrawRestoreOnlySection();
            }
        }

        private void DrawRestoreOnlySection()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string logPath = Path.Combine(projectRoot, _targetFolderName, "move_log.json");
            if (File.Exists(logPath))
            {
                EditorGUILayout.HelpBox($"이전 이동 기록이 발견되었습니다: {_targetFolderName}/move_log.json", MessageType.None);
                if (GUILayout.Button($"{_targetFolderName}에서 모두 원래 위치로 복원", GUILayout.Height(28)))
                {
                    EditorApplication.delayCall += RestoreFromBackup;
                }
            }
        }

        private void DrawSummaryAndTabs()
        {
            string sizeStr = EditorUtility.FormatBytes(_unusedTotalBytes);
            string[] tabLabels =
            {
                $"미사용 ({_unusedEntries.Count}개 / {sizeStr})",
                $"주의/코드·리소스 ({_protectedEntries.Count}개)",
                $"사용 중 ({_usedEntries.Count}개)"
            };
            _selectedTab = GUILayout.Toolbar(_selectedTab, tabLabels, GUILayout.Height(26));
        }

        private void DrawFilterBar()
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("검색:", GUILayout.Width(40));
                _searchFilter = EditorGUILayout.TextField(_searchFilter);

                if (_selectedTab == 0)
                {
                    if (GUILayout.Button("전체 선택", GUILayout.Width(80)))
                        foreach (var e in _unusedEntries) e.Selected = true;
                    if (GUILayout.Button("전체 해제", GUILayout.Width(80)))
                        foreach (var e in _unusedEntries) e.Selected = false;
                }
            }
        }

        private void DrawList()
        {
            List<AudioEntry> currentList = _selectedTab == 0 ? _unusedEntries :
                                           _selectedTab == 1 ? _protectedEntries : _usedEntries;

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, EditorStyles.helpBox);

            string filterLower = string.IsNullOrWhiteSpace(_searchFilter) ? null : _searchFilter.Trim().ToLowerInvariant();

            int shown = 0;
            foreach (var entry in currentList)
            {
                if (filterLower != null && !entry.AssetPath.ToLowerInvariant().Contains(filterLower))
                    continue;

                shown++;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (_selectedTab == 0)
                    {
                        entry.Selected = EditorGUILayout.Toggle(entry.Selected, GUILayout.Width(20));
                    }

                    if (GUILayout.Button("찾기", GUILayout.Width(45)))
                    {
                        var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(entry.AssetPath);
                        if (obj != null)
                        {
                            Selection.activeObject = obj;
                            EditorGUIUtility.PingObject(obj);
                        }
                    }

                    EditorGUILayout.LabelField(entry.AssetPath, GUILayout.MinWidth(300));
                    EditorGUILayout.LabelField(EditorUtility.FormatBytes(entry.FileSizeBytes), GUILayout.Width(75));

                    if (entry.References.Count > 0)
                    {
                        string refPreview = entry.References[0];
                        if (entry.References.Count > 1)
                            refPreview += $" (+{entry.References.Count - 1})";
                        EditorGUILayout.LabelField(refPreview, EditorStyles.miniLabel, GUILayout.Width(220));
                    }
                }

                if (shown >= 500)
                {
                    EditorGUILayout.HelpBox("성능을 위해 최대 500개까지만 표시합니다. 검색어를 입력해 필터링하세요.", MessageType.Info);
                    break;
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawBottomActions()
        {
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_selectedTab == 0)
                {
                    int selectedCount = _unusedEntries.Count(e => e.Selected);
                    GUI.enabled = selectedCount > 0;
                    if (GUILayout.Button($"선택한 {selectedCount}개 파일을 '{_targetFolderName}' 폴더로 이동 (백업)", GUILayout.Height(32)))
                    {
                        if (EditorUtility.DisplayDialog(
                            "미사용 사운드 이동 확인",
                            $"선택한 {selectedCount}개의 오디오 파일과 .meta 파일을 프로젝트 루트의 '{_targetFolderName}' 폴더로 이동합니다.\n\n언제든 복원할 수 있습니다. 진행하시겠습니까?",
                            "이동하기", "취소"))
                        {
                            EditorApplication.delayCall += MoveSelectedUnused;
                        }
                    }
                    GUI.enabled = true;
                }

                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string logPath = Path.Combine(projectRoot, _targetFolderName, "move_log.json");
                if (File.Exists(logPath))
                {
                    if (GUILayout.Button("이동된 파일 복원", GUILayout.Width(150), GUILayout.Height(32)))
                    {
                        EditorApplication.delayCall += RestoreFromBackup;
                    }
                }
            }
            EditorGUILayout.Space(4);
        }

        private void RunAnalysis()
        {
            _allEntries.Clear();
            _unusedEntries.Clear();
            _protectedEntries.Clear();
            _usedEntries.Clear();
            _unusedTotalBytes = 0;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string assetsDir = Application.dataPath;

            try
            {
                EditorUtility.DisplayProgressBar("Unused Audio Cleaner", "오디오 파일 및 GUID 수집 중...", 0.1f);

                // 1. Collect all audio files
                var guidMap = new Dictionary<string, AudioEntry>(StringComparer.OrdinalIgnoreCase);
                var nameMap = new Dictionary<string, List<AudioEntry>>(StringComparer.OrdinalIgnoreCase);

                string[] allAssetFiles = Directory.GetFiles(assetsDir, "*.*", SearchOption.AllDirectories);
                foreach (string fullPath in allAssetFiles)
                {
                    string ext = Path.GetExtension(fullPath);
                    if (!AudioExtensions.Contains(ext))
                        continue;

                    string relAssetPath = "Assets" + fullPath.Substring(assetsDir.Length).Replace('\\', '/');
                    string guid = AssetDatabase.AssetPathToGUID(relAssetPath);
                    long size = new FileInfo(fullPath).Length;

                    var entry = new AudioEntry
                    {
                        AssetPath = relAssetPath,
                        FullPath = fullPath,
                        FileName = Path.GetFileName(fullPath),
                        BaseName = Path.GetFileNameWithoutExtension(fullPath),
                        Guid = guid,
                        FileSizeBytes = size,
                        Category = AudioCategory.Unused
                    };

                    // Protect Resources & StreamingAssets automatically
                    if (relAssetPath.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        relAssetPath.IndexOf("/StreamingAssets/", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        entry.Category = AudioCategory.ProtectedCodeOrResources;
                        entry.References.Add("Resources/StreamingAssets 특수 폴더");
                    }

                    _allEntries.Add(entry);
                    if (!string.IsNullOrEmpty(guid))
                        guidMap[guid] = entry;

                    if (!nameMap.TryGetValue(entry.BaseName, out var list))
                    {
                        list = new List<AudioEntry>();
                        nameMap[entry.BaseName] = list;
                    }
                    list.Add(entry);
                }

                // 2. Scan ALL files in Assets and ProjectSettings (NO file size limit)
                var scanTargets = new List<string>();
                foreach (string f in allAssetFiles)
                {
                    string ext = Path.GetExtension(f);
                    if (!SkipBinaryExtensions.Contains(ext))
                        scanTargets.Add(f);
                }

                string projectSettingsDir = Path.Combine(projectRoot, "ProjectSettings");
                if (Directory.Exists(projectSettingsDir))
                {
                    foreach (string f in Directory.GetFiles(projectSettingsDir, "*.*", SearchOption.AllDirectories))
                    {
                        string ext = Path.GetExtension(f);
                        if (!SkipBinaryExtensions.Contains(ext))
                            scanTargets.Add(f);
                    }
                }

                Regex guidRegex = new Regex(@"guid:\s*([a-fA-F0-9]{32})", RegexOptions.Compiled);
                Regex literalRegex = new Regex(@"""([^""\\]*(?:\\.[^""\\]*)*)""", RegexOptions.Compiled);
                Regex wordRegex = new Regex(@"[a-zA-Z0-9_가-힣]+", RegexOptions.Compiled);

                int total = scanTargets.Count;
                for (int i = 0; i < total; i++)
                {
                    string file = scanTargets[i];
                    if (i % 50 == 0)
                    {
                        float progress = 0.2f + 0.75f * ((float)i / Mathf.Max(1, total));
                        if (EditorUtility.DisplayCancelableProgressBar("Unused Audio Cleaner", $"파일 분석 중 ({i}/{total}): {Path.GetFileName(file)}", progress))
                        {
                            EditorUtility.ClearProgressBar();
                            return;
                        }
                    }

                    string relTarget = file.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)
                        ? file.Substring(projectRoot.Length + 1).Replace('\\', '/')
                        : file;

                    string fExt = Path.GetExtension(file);
                    bool isCodeOrData = CodeAndDataExtensions.Contains(fExt);

                    if (!isCodeOrData)
                    {
                        // Stream line-by-line for Unity YAML assets (fast & low memory even for 40MB+ scenes)
                        try
                        {
                            foreach (string line in File.ReadLines(file))
                            {
                                if (line.IndexOf("guid:", StringComparison.Ordinal) < 0)
                                    continue;

                                foreach (Match m in guidRegex.Matches(line))
                                {
                                    string foundGuid = m.Groups[1].Value;
                                    if (guidMap.TryGetValue(foundGuid, out var entry))
                                    {
                                        entry.Category = AudioCategory.UsedByAssetGuid;
                                        if (!entry.References.Contains(relTarget))
                                            entry.References.Add(relTarget);
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                    else
                    {
                        string content;
                        try
                        {
                            content = File.ReadAllText(file);
                        }
                        catch
                        {
                            continue;
                        }

                        // Check GUID matches in code/data if any
                        if (content.IndexOf("guid:", StringComparison.Ordinal) >= 0)
                        {
                            foreach (Match m in guidRegex.Matches(content))
                            {
                                string foundGuid = m.Groups[1].Value;
                                if (guidMap.TryGetValue(foundGuid, out var entry))
                                {
                                    entry.Category = AudioCategory.UsedByAssetGuid;
                                    if (!entry.References.Contains(relTarget))
                                        entry.References.Add(relTarget);
                                }
                            }
                        }

                        // Check Code/Data literal & identifier matches
                        foreach (Match m in literalRegex.Matches(content))
                        {
                            string lit = m.Groups[1].Value.Trim();
                            if (string.IsNullOrEmpty(lit)) continue;

                            // Safe basename extraction without Path.GetFileNameWithoutExtension (avoids Illegal characters in path)
                            string litBase = ExtractBaseNameSafe(lit);
                            if (string.IsNullOrEmpty(litBase)) continue;

                            if (nameMap.TryGetValue(litBase, out var matchedEntries))
                            {
                                foreach (var entry in matchedEntries)
                                {
                                    if (entry.Category == AudioCategory.Unused)
                                        entry.Category = AudioCategory.ProtectedCodeOrResources;
                                    string refMsg = $"{relTarget}: \"{lit}\"";
                                    if (!entry.References.Contains(refMsg))
                                        entry.References.Add(refMsg);
                                }
                            }
                        }

                        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (Match m in wordRegex.Matches(content))
                            words.Add(m.Value);

                        foreach (string word in words)
                        {
                            if (word.Length <= 2 || CommonIgnoredWords.Contains(word))
                                continue;

                            if (nameMap.TryGetValue(word, out var matchedEntries))
                            {
                                foreach (var entry in matchedEntries)
                                {
                                    if (entry.Category == AudioCategory.Unused)
                                        entry.Category = AudioCategory.ProtectedCodeOrResources;
                                    string refMsg = $"{relTarget}: {word}";
                                    if (!entry.References.Contains(refMsg))
                                        entry.References.Add(refMsg);
                                }
                            }
                        }
                    }
                }

                // 3. Sort into categories
                foreach (var entry in _allEntries)
                {
                    switch (entry.Category)
                    {
                        case AudioCategory.Unused:
                            _unusedEntries.Add(entry);
                            _unusedTotalBytes += entry.FileSizeBytes;
                            break;
                        case AudioCategory.ProtectedCodeOrResources:
                            _protectedEntries.Add(entry);
                            break;
                        case AudioCategory.UsedByAssetGuid:
                            _usedEntries.Add(entry);
                            break;
                    }
                }

                _hasScanned = true;
                Repaint();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static string ExtractBaseNameSafe(string raw)
        {
            int slashIdx = raw.LastIndexOfAny(new[] { '/', '\\' });
            string filePart = slashIdx >= 0 ? raw.Substring(slashIdx + 1) : raw;
            int dotIdx = filePart.LastIndexOf('.');
            return dotIdx > 0 ? filePart.Substring(0, dotIdx) : filePart;
        }

        [Serializable]
        private class MoveRecordList
        {
            public List<MoveRecord> records = new List<MoveRecord>();
        }

        [Serializable]
        private class MoveRecord
        {
            public string srcFile;
            public string dstFile;
        }

        private void MoveSelectedUnused()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string targetRoot = Path.Combine(projectRoot, _targetFolderName);
            string logPath = Path.Combine(targetRoot, "move_log.json");

            MoveRecordList logList = new MoveRecordList();
            if (File.Exists(logPath))
            {
                try
                {
                    var existing = JsonUtility.FromJson<MoveRecordList>(File.ReadAllText(logPath));
                    if (existing != null && existing.records != null)
                        logList = existing;
                }
                catch { }
            }

            int movedCount = 0;
            foreach (var entry in _unusedEntries)
            {
                if (!entry.Selected) continue;

                string relSubPath = entry.AssetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    ? entry.AssetPath.Substring("Assets/".Length)
                    : entry.AssetPath;

                string dstFile = Path.Combine(targetRoot, relSubPath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dstFile));

                if (File.Exists(entry.FullPath))
                {
                    if (File.Exists(dstFile)) File.Delete(dstFile);
                    File.Move(entry.FullPath, dstFile);

                    string srcMeta = entry.FullPath + ".meta";
                    string dstMeta = dstFile + ".meta";
                    if (File.Exists(srcMeta))
                    {
                        if (File.Exists(dstMeta)) File.Delete(dstMeta);
                        File.Move(srcMeta, dstMeta);
                    }

                    logList.records.Add(new MoveRecord
                    {
                        srcFile = entry.FullPath,
                        dstFile = dstFile
                    });
                    movedCount++;
                }
            }

            Directory.CreateDirectory(targetRoot);
            File.WriteAllText(logPath, JsonUtility.ToJson(logList, true));

            AssetDatabase.Refresh();
            Debug.Log($"[UnusedAudioCleaner] {movedCount}개의 미사용 오디오 파일을 '{_targetFolderName}' 폴더로 이동했습니다.");
            RunAnalysis();
        }

        private void RestoreFromBackup()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string targetRoot = Path.Combine(projectRoot, _targetFolderName);
            string logPath = Path.Combine(targetRoot, "move_log.json");

            if (!File.Exists(logPath))
            {
                EditorUtility.DisplayDialog("오류", "복원 기록 파일(move_log.json)을 찾을 수 없습니다.", "확인");
                return;
            }

            var logList = JsonUtility.FromJson<MoveRecordList>(File.ReadAllText(logPath));
            if (logList == null || logList.records == null) return;

            int restored = 0;
            foreach (var rec in logList.records)
            {
                if (File.Exists(rec.dstFile))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(rec.srcFile));
                    if (!File.Exists(rec.srcFile))
                        File.Move(rec.dstFile, rec.srcFile);

                    string dstMeta = rec.dstFile + ".meta";
                    string srcMeta = rec.srcFile + ".meta";
                    if (File.Exists(dstMeta) && !File.Exists(srcMeta))
                        File.Move(dstMeta, srcMeta);

                    restored++;
                }
            }

            File.Delete(logPath);
            AssetDatabase.Refresh();
            Debug.Log($"[UnusedAudioCleaner] {restored}개의 오디오 파일을 원래 위치로 복원했습니다.");
            if (_hasScanned) RunAnalysis();
        }
    }
}
