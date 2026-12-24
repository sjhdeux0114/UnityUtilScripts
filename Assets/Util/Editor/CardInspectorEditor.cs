using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 카드형 섹션, 확률(% 배지 &amp; 합계 막대 그래프), 미등록 필드 자동 노출,
/// JSON 기본값 저장/로드를 손쉽게 구성할 수 있는 범용 커스텀 인스펙터 베이스 클래스입니다.
/// </summary>
public abstract class CardInspectorEditor : Editor
{
    private const string ScriptPropertyName = "m_Script";

    protected static readonly Color DefaultAccentColor = new Color(0.28f, 0.68f, 0.95f);

    protected static readonly Color[] DefaultPalette =
    {
        new Color(0.28f, 0.68f, 0.95f), // Blue
        new Color(0.32f, 0.80f, 0.56f), // Green
        new Color(0.96f, 0.72f, 0.22f), // Amber
        new Color(0.66f, 0.48f, 0.96f), // Purple
        new Color(0.92f, 0.44f, 0.52f), // Rose
        new Color(0.30f, 0.78f, 0.82f), // Teal
    };

    protected sealed class FieldEntry
    {
        public readonly string PropertyName;
        public readonly string Label;
        public readonly string Tooltip;
        public readonly bool ShowAsPercent;

        public FieldEntry(string propertyName, string label = null, string tooltip = null, bool showAsPercent = false)
        {
            PropertyName = propertyName;
            Label = label;
            Tooltip = tooltip;
            ShowAsPercent = showAsPercent;
        }
    }

    protected sealed class FieldGroup
    {
        public string Key;
        public string Title;
        public string Description;
        public Color AccentColor = DefaultAccentColor;
        public bool DefaultExpanded = true;
        /// <summary>
        /// 합계 확률 바로 시각화할 float(0~1) 필드 이름 목록 (GetRandomIndexByRate 등에 함께 전달되는 필드들)
        /// </summary>
        public string[] RateSumPropertyNames;
        public FieldEntry[] Fields;
    }

    private HashSet<string> _registeredPropertyNames;

    private GUIStyle _headerTitleStyle;
    private GUIStyle _groupTitleStyle;
    private GUIStyle _percentBadgeStyle;
    private GUIStyle _descStyle;

    // -------------------------------------------------------------------------
    // 서브클래스에서 재정의하는 설정 프로퍼티 / 훅
    // -------------------------------------------------------------------------

    /// <summary>상단 헤더에 표시할 제목</summary>
    protected virtual string HeaderTitle => target != null ? target.GetType().Name : string.Empty;

    /// <summary>상단 헤더에 강조 표시할 상태(보통 Enum) 필드명. null이면 상태 행 없이 제목만 표시.</summary>
    protected virtual string HeaderStatePropertyName => null;

    /// <summary>상단 상태 필드의 표시 라벨</summary>
    protected virtual string HeaderStateLabel => HeaderStatePropertyName;

    /// <summary>상단 상태 필드의 툴팁</summary>
    protected virtual string HeaderStateTooltip => string.Empty;

    /// <summary>상태 값에 따른 헤더 강조 색상</summary>
    protected virtual Color GetStateColor(SerializedProperty stateProp) => DefaultAccentColor;

    /// <summary>상태 배지에 표시할 텍스트</summary>
    protected virtual string GetStateBadgeText(SerializedProperty stateProp)
    {
        if (stateProp == null) return string.Empty;
        if (stateProp.propertyType == SerializedPropertyType.Enum &&
            stateProp.enumValueIndex >= 0 &&
            stateProp.enumValueIndex < stateProp.enumDisplayNames.Length)
        {
            return stateProp.enumDisplayNames[stateProp.enumValueIndex];
        }
        return stateProp.displayName;
    }

    /// <summary>인스펙터에 표시할 카드 섹션 목록</summary>
    protected virtual FieldGroup[] Groups => Array.Empty<FieldGroup>();

    /// <summary>모두 펼치기 / 접기 툴바 표시 여부</summary>
    protected virtual bool ShowToolbar => true;

    /// <summary>하단 JSON 기본값 저장/로드 패널 표시 여부</summary>
    protected virtual bool ShowJsonPresetSection => true;

    /// <summary>저장/로드할 기본값 JSON 파일명</summary>
    protected virtual string DefaultPresetFileName =>
        target != null ? $"{target.GetType().Name}_Default.json" : "Default.json";

    /// <summary>헤더 바로 아래(그룹 목록 위)에 추가 UI를 그릴 때 재정의</summary>
    protected virtual void DrawExtraTopGUI() { }

    /// <summary>그룹 목록 아래(JSON 프리셋 위)에 추가 UI를 그릴 때 재정의</summary>
    protected virtual void DrawExtraBottomGUI() { }

    // -------------------------------------------------------------------------
    // 내부 유틸리티
    // -------------------------------------------------------------------------

    private HashSet<string> GetRegisteredPropertyNames()
    {
        if (_registeredPropertyNames != null)
            return _registeredPropertyNames;

        _registeredPropertyNames = new HashSet<string> { ScriptPropertyName };

        if (!string.IsNullOrEmpty(HeaderStatePropertyName))
            _registeredPropertyNames.Add(HeaderStatePropertyName);

        FieldGroup[] groups = Groups;
        if (groups != null)
        {
            foreach (FieldGroup group in groups)
            {
                if (group == null || group.Fields == null) continue;
                foreach (FieldEntry entry in group.Fields)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.PropertyName))
                        _registeredPropertyNames.Add(entry.PropertyName);
                }
            }
        }

        return _registeredPropertyNames;
    }

    private void EnsureStyles()
    {
        if (_headerTitleStyle == null)
        {
            _headerTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft
            };
        }

        if (_groupTitleStyle == null)
        {
            _groupTitleStyle = new GUIStyle(EditorStyles.foldout)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12
            };
        }

        if (_percentBadgeStyle == null)
        {
            _percentBadgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                fontStyle = FontStyle.Bold
            };
        }

        if (_descStyle == null)
        {
            _descStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                normal =
                {
                    textColor = EditorGUIUtility.isProSkin
                        ? new Color(0.75f, 0.75f, 0.75f)
                        : new Color(0.32f, 0.32f, 0.32f)
                }
            };
        }
    }

    private string GetFoldoutPrefKey(string groupKey)
    {
        return $"{GetType().FullName}_Foldout_{groupKey}";
    }

    private bool GetGroupExpanded(FieldGroup group)
    {
        return SessionState.GetBool(GetFoldoutPrefKey(group.Key ?? group.Title), group.DefaultExpanded);
    }

    private void SetGroupExpanded(FieldGroup group, bool expanded)
    {
        SessionState.SetBool(GetFoldoutPrefKey(group.Key ?? group.Title), expanded);
    }

    private string GetDefaultFilePath()
    {
        MonoScript script = MonoScript.FromScriptableObject(this);
        string scriptPath = AssetDatabase.GetAssetPath(script);
        string dir = Path.GetDirectoryName(scriptPath);
        if (string.IsNullOrEmpty(dir))
        {
            return Path.Combine(Application.dataPath, DefaultPresetFileName);
        }

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, dir, DefaultPresetFileName);
    }

    // -------------------------------------------------------------------------
    // GUI 렌더링
    // -------------------------------------------------------------------------

    public override void OnInspectorGUI()
    {
        EnsureStyles();
        serializedObject.Update();

        DrawScriptField();
        EditorGUILayout.Space(4);

        DrawHeaderCard();
        DrawExtraTopGUI();

        FieldGroup[] groups = Groups;
        if (ShowToolbar && groups != null && groups.Length > 0)
        {
            EditorGUILayout.Space(4);
            DrawToolbar();
        }

        EditorGUILayout.Space(4);

        if (groups != null)
        {
            foreach (FieldGroup group in groups)
            {
                if (group == null) continue;
                DrawGroup(group);
                EditorGUILayout.Space(4);
            }
        }

        DrawUnassignedProperties();

        serializedObject.ApplyModifiedProperties();

        DrawExtraBottomGUI();

        if (ShowJsonPresetSection)
        {
            EditorGUILayout.Space(8);
            DrawDefaultPresetSection();
        }
    }

    private void DrawScriptField()
    {
        SerializedProperty scriptProp = serializedObject.FindProperty(ScriptPropertyName);
        if (scriptProp == null) return;

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(scriptProp);
        }
    }

    private void DrawHeaderCard()
    {
        SerializedProperty stateProp = !string.IsNullOrEmpty(HeaderStatePropertyName)
            ? serializedObject.FindProperty(HeaderStatePropertyName)
            : null;

        Color accentColor = stateProp != null ? GetStateColor(stateProp) : DefaultAccentColor;

        Rect boxRect = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(new Rect(boxRect.x, boxRect.y + 1, 4, boxRect.height - 2), accentColor);
        }

        GUILayout.Space(2);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(8);
        EditorGUILayout.LabelField(HeaderTitle, _headerTitleStyle, GUILayout.Height(20));
        GUILayout.FlexibleSpace();

        if (stateProp != null)
        {
            string badgeText = GetStateBadgeText(stateProp);
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = accentColor;
            GUILayout.Label(badgeText, EditorStyles.miniButton, GUILayout.Width(96), GUILayout.Height(18));
            GUI.backgroundColor = oldBg;
        }

        GUILayout.Space(4);
        EditorGUILayout.EndHorizontal();

        if (stateProp != null)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.PropertyField(stateProp, new GUIContent(HeaderStateLabel, HeaderStateTooltip));
            GUILayout.Space(4);
            EditorGUILayout.EndHorizontal();
        }

        GUILayout.Space(2);
        EditorGUILayout.EndVertical();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("모두 펼치기", EditorStyles.miniButtonLeft, GUILayout.Width(80)))
        {
            SetAllGroupsExpanded(true);
        }
        if (GUILayout.Button("모두 접기", EditorStyles.miniButtonRight, GUILayout.Width(72)))
        {
            SetAllGroupsExpanded(false);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void SetAllGroupsExpanded(bool expanded)
    {
        FieldGroup[] groups = Groups;
        if (groups != null)
        {
            foreach (FieldGroup group in groups)
            {
                if (group != null)
                    SetGroupExpanded(group, expanded);
            }
        }
        SessionState.SetBool(GetFoldoutPrefKey("Unassigned"), expanded);
    }

    private void DrawGroup(FieldGroup group)
    {
        bool expanded = GetGroupExpanded(group);

        Rect cardRect = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(new Rect(cardRect.x, cardRect.y + 1, 4, cardRect.height - 2), group.AccentColor);
        }

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(12);
        bool newExpanded = EditorGUILayout.Foldout(expanded, group.Title, true, _groupTitleStyle);
        if (newExpanded != expanded)
        {
            SetGroupExpanded(group, newExpanded);
            expanded = newExpanded;
        }
        EditorGUILayout.EndHorizontal();

        if (expanded)
        {
            if (!string.IsNullOrEmpty(group.Description))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(10);
                EditorGUILayout.LabelField(group.Description, _descStyle);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space(3);
            }

            if (group.Fields != null)
            {
                foreach (FieldEntry entry in group.Fields)
                {
                    if (entry == null) continue;
                    SerializedProperty prop = serializedObject.FindProperty(entry.PropertyName);
                    if (prop == null)
                    {
                        DrawMissingPropertyWarning(entry.PropertyName);
                        continue;
                    }

                    DrawPropertyEntry(prop, entry);
                }
            }

            if (group.RateSumPropertyNames != null && group.RateSumPropertyNames.Length > 0)
            {
                EditorGUILayout.Space(4);
                DrawRateSumBar(group);
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPropertyEntry(SerializedProperty prop, FieldEntry entry)
    {
        string displayLabel = string.IsNullOrEmpty(entry.Label) ? prop.displayName : entry.Label;
        GUIContent content = new GUIContent(displayLabel, entry.Tooltip ?? string.Empty);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(10);

        if (entry.ShowAsPercent && prop.propertyType == SerializedPropertyType.Float)
        {
            EditorGUILayout.PropertyField(prop, content);
            GUILayout.Label($"{prop.floatValue * 100f:0.#}%", _percentBadgeStyle, GUILayout.Width(42));
        }
        else
        {
            EditorGUILayout.PropertyField(prop, content, true);
        }

        GUILayout.Space(2);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawRateSumBar(FieldGroup group)
    {
        float sum = 0f;
        var items = new List<(string label, float value, Color color)>();

        for (int i = 0; i < group.RateSumPropertyNames.Length; i++)
        {
            string propName = group.RateSumPropertyNames[i];
            SerializedProperty prop = serializedObject.FindProperty(propName);
            if (prop == null || prop.propertyType != SerializedPropertyType.Float)
                continue;

            float val = Mathf.Max(0f, prop.floatValue);
            sum += val;

            string label = propName;
            if (group.Fields != null)
            {
                foreach (FieldEntry entry in group.Fields)
                {
                    if (entry != null && entry.PropertyName == propName && !string.IsNullOrEmpty(entry.Label))
                    {
                        label = entry.Label;
                        break;
                    }
                }
            }

            Color segColor = DefaultPalette[i % DefaultPalette.Length];
            items.Add((label, val, segColor));
        }

        if (items.Count == 0) return;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(10);
        EditorGUILayout.BeginVertical();

        string sumStatus = sum > 1.001f
            ? $"확률 합계: {sum * 100f:0.#}% (100% 초과 — 뒤 항목이 잘립니다)"
            : (sum < 0.999f
                ? $"확률 합계: {sum * 100f:0.#}% (나머지 {(1f - sum) * 100f:0.#}%는 미발생)"
                : "확률 합계: 100%");

        GUIStyle statusStyle = new GUIStyle(EditorStyles.miniLabel);
        if (sum > 1.001f)
            statusStyle.normal.textColor = new Color(1f, 0.42f, 0.42f);
        else if (Mathf.Abs(sum - 1f) <= 0.001f)
            statusStyle.normal.textColor = new Color(0.35f, 0.82f, 0.50f);

        EditorGUILayout.LabelField(sumStatus, statusStyle);

        Rect barRect = GUILayoutUtility.GetRect(0f, 12f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(barRect, new Color(0.16f, 0.16f, 0.16f, 0.85f));

            float denom = Mathf.Max(1f, sum);
            float cursorX = barRect.x;
            foreach (var item in items)
            {
                if (item.value <= 0f) continue;
                float w = barRect.width * (item.value / denom);
                Rect segRect = new Rect(cursorX, barRect.y + 1f, Mathf.Max(1f, w - 1f), barRect.height - 2f);
                EditorGUI.DrawRect(segRect, item.color);
                cursorX += w;
            }

            if (sum > 1.001f)
            {
                float lineX = barRect.x + barRect.width * (1f / denom);
                EditorGUI.DrawRect(new Rect(lineX - 1f, barRect.y - 1f, 2f, barRect.height + 2f), Color.white);
            }
        }

        EditorGUILayout.EndVertical();
        GUILayout.Space(4);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawMissingPropertyWarning(string propertyName)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(10);
        EditorGUILayout.HelpBox(
            $"필드를 찾을 수 없습니다: {propertyName} ({GetType().Name}.cs의 Groups를 확인하세요)",
            MessageType.Warning);
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// Groups 배열에 등록되지 않은 직렬화 필드를 자동으로 찾아 하단에 표시합니다.
    /// 추후 원본 클래스에 새 변수를 추가했을 때 인스펙터에서 누락되는 것을 방지합니다.
    /// </summary>
    private void DrawUnassignedProperties()
    {
        HashSet<string> registered = GetRegisteredPropertyNames();
        var unassigned = new List<SerializedProperty>();

        SerializedProperty iterator = serializedObject.GetIterator();
        if (iterator.NextVisible(true))
        {
            do
            {
                if (!registered.Contains(iterator.name))
                {
                    unassigned.Add(iterator.Copy());
                }
            }
            while (iterator.NextVisible(false));
        }

        if (unassigned.Count == 0)
            return;

        string key = GetFoldoutPrefKey("Unassigned");
        bool expanded = SessionState.GetBool(key, true);

        Rect cardRect = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(new Rect(cardRect.x, cardRect.y + 1, 4, cardRect.height - 2), new Color(0.85f, 0.55f, 0.25f));
        }

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(12);
        bool newExpanded = EditorGUILayout.Foldout(expanded, $"미분류 / 추가된 필드 ({unassigned.Count})", true, _groupTitleStyle);
        if (newExpanded != expanded)
        {
            SessionState.SetBool(key, newExpanded);
            expanded = newExpanded;
        }
        EditorGUILayout.EndHorizontal();

        if (expanded)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(10);
            EditorGUILayout.LabelField(
                $"Groups에 등록되지 않은 새 필드가 자동으로 표시되었습니다. {GetType().Name}.cs의 Groups 배열에 추가해 정리하세요.",
                _descStyle);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(3);

            foreach (SerializedProperty prop in unassigned)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(10);
                EditorGUILayout.PropertyField(prop, true);
                GUILayout.Space(2);
                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawDefaultPresetSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("기본값 저장 / 로드 (JSON Preset)", EditorStyles.boldLabel);

        string filePath = GetDefaultFilePath();
        bool hasSavedFile = File.Exists(filePath);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save Default", GUILayout.Height(26)))
        {
            SaveDefault(target, filePath);
        }

        using (new EditorGUI.DisabledScope(!hasSavedFile))
        {
            if (GUILayout.Button("Load Default", GUILayout.Height(26)))
            {
                LoadDefault(target, filePath);
            }
        }
        EditorGUILayout.EndHorizontal();

        if (hasSavedFile)
        {
            EditorGUILayout.LabelField("파일: " + filePath, _descStyle);
        }
        else
        {
            EditorGUILayout.HelpBox("저장된 기본값 파일이 없습니다. Save Default 버튼을 눌러 저장하세요.", MessageType.None);
        }

        EditorGUILayout.EndVertical();
    }

    private void SaveDefault(UnityEngine.Object targetObj, string filePath)
    {
        if (targetObj == null) return;

        string dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = EditorJsonUtility.ToJson(targetObj, true);
        File.WriteAllText(filePath, json);
        AssetDatabase.Refresh();
        Debug.Log($"[{GetType().Name}] 기본값을 저장했습니다: {filePath}");
    }

    private void LoadDefault(UnityEngine.Object targetObj, string filePath)
    {
        if (targetObj == null || !File.Exists(filePath)) return;

        string json = File.ReadAllText(filePath);
        if (string.IsNullOrEmpty(json))
        {
            Debug.LogWarning($"[{GetType().Name}] 기본값 파일이 비어 있습니다: {filePath}");
            return;
        }

        Undo.RecordObject(targetObj, $"Load {targetObj.GetType().Name} Default Values");
        EditorJsonUtility.FromJsonOverwrite(json, targetObj);
        EditorUtility.SetDirty(targetObj);
        serializedObject.Update();
        Repaint();
        Debug.Log($"[{GetType().Name}] 기본값을 로드했습니다: {filePath}");
    }
}
