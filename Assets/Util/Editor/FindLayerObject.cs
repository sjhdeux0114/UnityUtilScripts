using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FindLayerObject : EditorWindow
{
    private int selectedLayer = 0;
    private bool includeInactive = true;
    private readonly List<GameObject> foundObjects = new List<GameObject>();
    private Vector2 scrollPosition;
    private bool hasSearched = false;
    private int lastSearchedLayer = -1;

    [MenuItem("Tools/Find Layer Object")]
    public static void ShowWindow()
    {
        GetWindow<FindLayerObject>("Find Layer Object");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("현재 씬 레이어 오브젝트 검색", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        using (new EditorGUILayout.HorizontalScope())
        {
            selectedLayer = EditorGUILayout.LayerField("Layer", selectedLayer);
            if (GUILayout.Button("찾기", GUILayout.Width(80)))
            {
                FindObjectsByLayer(selectedLayer);
            }
        }

        includeInactive = EditorGUILayout.Toggle("비활성 오브젝트 포함", includeInactive);

        EditorGUILayout.Space(6);
        DrawDivider();

        if (!hasSearched)
        {
            EditorGUILayout.HelpBox("Layer를 선택한 뒤 '찾기' 버튼을 눌러 현재 씬의 오브젝트를 검색하세요.", MessageType.Info);
            return;
        }

        // 삭제된 오브젝트 정리
        foundObjects.RemoveAll(obj => obj == null);

        string layerName = LayerMask.LayerToName(lastSearchedLayer);
        string layerLabel = string.IsNullOrEmpty(layerName)
            ? $"Layer {lastSearchedLayer}"
            : $"{layerName} ({lastSearchedLayer})";

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"검색 결과 [{layerLabel}]: {foundObjects.Count}개", EditorStyles.boldLabel);

            GUI.enabled = foundObjects.Count > 0;
            if (GUILayout.Button("모두 선택", GUILayout.Width(80)))
            {
                Selection.objects = foundObjects.ToArray();
            }
            GUI.enabled = true;
        }

        EditorGUILayout.Space(4);

        if (foundObjects.Count == 0)
        {
            EditorGUILayout.HelpBox("해당 레이어를 가진 오브젝트가 현재 씬에 없습니다.", MessageType.None);
            return;
        }

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        for (int i = 0; i < foundObjects.Count; i++)
        {
            GameObject obj = foundObjects[i];
            if (obj == null) continue;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"{i + 1}.", GUILayout.Width(30));

                EditorGUILayout.ObjectField(obj, typeof(GameObject), true, GUILayout.MinWidth(160));

                if (!obj.activeInHierarchy)
                {
                    EditorGUILayout.LabelField("(비활성)", EditorStyles.miniLabel, GUILayout.Width(50));
                }

                if (GUILayout.Button("선택", GUILayout.Width(50)))
                {
                    Selection.activeGameObject = obj;
                    EditorGUIUtility.PingObject(obj);
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void FindObjectsByLayer(int layer)
    {
        foundObjects.Clear();
        hasSearched = true;
        lastSearchedLayer = layer;

        int sceneCount = SceneManager.sceneCount;
        for (int s = 0; s < sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] transforms = roots[r].GetComponentsInChildren<Transform>(includeInactive);
                for (int t = 0; t < transforms.Length; t++)
                {
                    GameObject go = transforms[t].gameObject;
                    if (go.layer == layer)
                    {
                        foundObjects.Add(go);
                    }
                }
            }
        }
    }

    private static void DrawDivider()
    {
        Rect rect = EditorGUILayout.GetControlRect(false, 1f);
        EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 0.35f));
        EditorGUILayout.Space(4);
    }
}
