using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 현재 열린 씬 또는 프로젝트 전체 프리팹에서 깨진(Missing) 스크립트 컴포넌트를
/// 한 번에 검색하고 선택적으로 제거하는 에디터 유틸리티 창.
/// 메뉴: Tools/Util/Missing Script Cleaner
/// </summary>
public class MissingScriptCleanerWindow : EditorWindow
{
    private struct MissingEntry
    {
        public GameObject target;
        public string path;
        public int missingCount;
        public bool isPrefab;
    }

    private readonly List<MissingEntry> results = new List<MissingEntry>();
    private Vector2 scrollPos;
    private string statusMessage = "스캔 버튼을 눌러 씬 또는 프리팹의 Missing Script를 검사하세요.";

    [MenuItem("Tools/Util/Missing Script Cleaner")]
    public static void OpenWindow()
    {
        var win = GetWindow<MissingScriptCleanerWindow>("Missing Script Cleaner");
        win.minSize = new Vector2(460f, 320f);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Missing Script 검색 및 정리", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("현재 씬 스캔", GUILayout.Height(28)))
            ScanActiveScene();
        if (GUILayout.Button("프로젝트 전체 프리팹 스캔", GUILayout.Height(28)))
            ScanAllPrefabs();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(statusMessage, MessageType.Info);

        if (results.Count > 0)
        {
            EditorGUILayout.Space(4);
            GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
            if (GUILayout.Button($"검색된 {results.Count}개 오브젝트의 Missing Script 일괄 제거", GUILayout.Height(28)))
            {
                if (EditorUtility.DisplayDialog(
                    "Missing Script 일괄 제거",
                    $"총 {results.Count}개 오브젝트에서 깨진 스크립트를 제거합니다. 계속할까요?",
                    "제거", "취소"))
                {
                    CleanAllResults();
                }
            }
            GUI.backgroundColor = Color.white;
        }

        EditorGUILayout.Space(6);
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        for (int i = 0; i < results.Count; i++)
        {
            MissingEntry entry = results[i];
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            string tag = entry.isPrefab ? "[Prefab]" : "[Scene]";
            EditorGUILayout.LabelField($"{tag} {entry.path}  (Missing: {entry.missingCount}개)", EditorStyles.wordWrappedLabel);

            if (GUILayout.Button("선택", GUILayout.Width(50)))
            {
                Selection.activeGameObject = entry.target;
                EditorGUIUtility.PingObject(entry.target);
            }

            if (GUILayout.Button("제거", GUILayout.Width(50)))
            {
                CleanSingleEntry(entry);
                results.RemoveAt(i);
                i--;
                statusMessage = $"제거 완료. 남은 항목: {results.Count}개";
            }

            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void ScanActiveScene()
    {
        results.Clear();
        int totalMissing = 0;

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject go = all[i].gameObject;
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (count > 0)
                    {
                        totalMissing += count;
                        results.Add(new MissingEntry
                        {
                            target = go,
                            path = GetHierarchyPath(go.transform),
                            missingCount = count,
                            isPrefab = false
                        });
                    }
                }
            }
        }

        statusMessage = results.Count == 0
            ? "현재 씬에서 Missing Script가 발견되지 않았습니다."
            : $"현재 씬에서 {results.Count}개 오브젝트 (총 {totalMissing}개 Missing Script) 발견.";
    }

    private void ScanAllPrefabs()
    {
        results.Clear();
        int totalMissing = 0;

        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        try
        {
            for (int g = 0; g < guids.Length; g++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (g % 20 == 0)
                    EditorUtility.DisplayProgressBar("프리팹 스캔 중...", assetPath, (float)g / guids.Length);

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null) continue;

                Transform[] all = prefab.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject go = all[i].gameObject;
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (count > 0)
                    {
                        totalMissing += count;
                        results.Add(new MissingEntry
                        {
                            target = go,
                            path = $"{assetPath} -> {GetHierarchyPath(go.transform)}",
                            missingCount = count,
                            isPrefab = true
                        });
                    }
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        statusMessage = results.Count == 0
            ? $"전체 프리팹({guids.Length}개)에서 Missing Script가 발견되지 않았습니다."
            : $"프리팹에서 {results.Count}개 오브젝트 (총 {totalMissing}개 Missing Script) 발견.";
    }

    private void CleanSingleEntry(MissingEntry entry)
    {
        if (entry.target == null) return;

        Undo.RegisterCompleteObjectUndo(entry.target, "Remove Missing Scripts");
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(entry.target);
        EditorUtility.SetDirty(entry.target);

        if (entry.isPrefab)
            AssetDatabase.SaveAssets();
        else
            EditorSceneManager.MarkSceneDirty(entry.target.scene);
    }

    private void CleanAllResults()
    {
        int removedTotal = 0;
        bool touchedPrefab = false;

        for (int i = 0; i < results.Count; i++)
        {
            MissingEntry entry = results[i];
            if (entry.target == null) continue;

            Undo.RegisterCompleteObjectUndo(entry.target, "Remove Missing Scripts");
            removedTotal += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(entry.target);
            EditorUtility.SetDirty(entry.target);

            if (entry.isPrefab) touchedPrefab = true;
            else EditorSceneManager.MarkSceneDirty(entry.target.scene);
        }

        if (touchedPrefab)
            AssetDatabase.SaveAssets();

        results.Clear();
        statusMessage = $"총 {removedTotal}개의 Missing Script를 제거했습니다.";
    }

    private static string GetHierarchyPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
