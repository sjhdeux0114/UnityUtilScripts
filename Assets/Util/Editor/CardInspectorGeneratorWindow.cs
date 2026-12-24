using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 선택한 MonoBehaviour / ScriptableObject 스크립트의 직렬화 필드를 분석하여
/// CardInspectorEditor 기반 커스텀 인스펙터 코드를 자동 생성하는 도구입니다.
/// 메뉴: Tools > Card Inspector Generator
/// 또는 스크립트 우클릭 > Create > Card Inspector Editor
/// </summary>
public class CardInspectorGeneratorWindow : EditorWindow
{
    private MonoScript _targetScript;
    private bool _includeJsonPreset = true;
    private bool _autoDetectPercent = true;
    private bool _useHeaderGrouping = true;
    private bool _overwriteIfExists = false;

    [MenuItem("Tools/Card Inspector Generator")]
    public static void OpenWindow()
    {
        GetWindow<CardInspectorGeneratorWindow>("Card Inspector Gen");
    }

    [MenuItem("Assets/Create/Card Inspector Editor", priority = 81)]
    private static void CreateFromSelectedScript()
    {
        MonoScript script = Selection.activeObject as MonoScript;
        if (script == null)
        {
            OpenWindow();
            return;
        }

        Type targetType = script.GetClass();
        if (!IsSupportedType(targetType))
        {
            EditorUtility.DisplayDialog(
                "Card Inspector Generator",
                "MonoBehaviour 또는 ScriptableObject 스크립트를 선택해주세요.",
                "확인");
            return;
        }

        GenerateEditorScript(script, targetType, true, true, true, false);
    }

    [MenuItem("Assets/Create/Card Inspector Editor", true)]
    private static bool ValidateCreateFromSelectedScript()
    {
        MonoScript script = Selection.activeObject as MonoScript;
        return script != null && IsSupportedType(script.GetClass());
    }

    private static bool IsSupportedType(Type type)
    {
        if (type == null || type.IsAbstract) return false;
        return typeof(MonoBehaviour).IsAssignableFrom(type) || typeof(ScriptableObject).IsAssignableFrom(type);
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Card Inspector Editor 생성기", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "대상 MonoBehaviour 또는 ScriptableObject 스크립트를 넣으면 [Header], [Tooltip], [Range(0,1)] 정보를 읽어 " +
            "CardInspectorEditor 상속 에디터 스크립트를 Editor/ 폴더에 자동 생성합니다.",
            MessageType.Info);

        EditorGUILayout.Space(6);
        _targetScript = (MonoScript)EditorGUILayout.ObjectField("대상 스크립트", _targetScript, typeof(MonoScript), false);

        EditorGUILayout.Space(4);
        _useHeaderGrouping = EditorGUILayout.Toggle("Header 기준으로 그룹 나누기", _useHeaderGrouping);
        _autoDetectPercent = EditorGUILayout.Toggle("Range(0~1) float 자동 % 표시", _autoDetectPercent);
        _includeJsonPreset = EditorGUILayout.Toggle("JSON 기본값 저장/로드 포함", _includeJsonPreset);
        _overwriteIfExists = EditorGUILayout.Toggle("기존 파일 덮어쓰기", _overwriteIfExists);

        Type targetType = _targetScript != null ? _targetScript.GetClass() : null;
        bool valid = _targetScript != null && IsSupportedType(targetType);

        if (_targetScript != null && !valid)
        {
            EditorGUILayout.HelpBox("MonoBehaviour 또는 ScriptableObject를 상속한 클래스여야 합니다.", MessageType.Warning);
        }

        EditorGUILayout.Space(10);
        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("Editor 스크립트 생성", GUILayout.Height(32)))
            {
                GenerateEditorScript(
                    _targetScript,
                    targetType,
                    _useHeaderGrouping,
                    _autoDetectPercent,
                    _includeJsonPreset,
                    _overwriteIfExists);
            }
        }
    }

    private sealed class TempGroup
    {
        public string Key;
        public string Title;
        public List<FieldInfoData> Fields = new List<FieldInfoData>();
    }

    private sealed class FieldInfoData
    {
        public string Name;
        public string Label;
        public string Tooltip;
        public bool ShowAsPercent;
    }

    private static void GenerateEditorScript(
        MonoScript script,
        Type targetType,
        bool useHeaderGrouping,
        bool autoDetectPercent,
        bool includeJsonPreset,
        bool overwriteIfExists)
    {
        string scriptAssetPath = AssetDatabase.GetAssetPath(script);
        string scriptDir = Path.GetDirectoryName(scriptAssetPath);
        string editorDir = Path.Combine(scriptDir ?? "Assets", "Editor");
        string editorClassName = $"{targetType.Name}Editor";
        string outputAssetPath = Path.Combine(editorDir, $"{editorClassName}.cs").Replace("\\", "/");

        if (File.Exists(outputAssetPath) && !overwriteIfExists)
        {
            bool overwrite = EditorUtility.DisplayDialog(
                "파일이 이미 존재합니다",
                $"{outputAssetPath}\n\n덮어쓰시겠습니까?",
                "덮어쓰기",
                "취소");
            if (!overwrite) return;
        }

        List<TempGroup> groups = CollectGroups(targetType, useHeaderGrouping, autoDetectPercent);
        string code = BuildEditorCode(targetType, editorClassName, groups, includeJsonPreset);

        if (!Directory.Exists(editorDir))
        {
            Directory.CreateDirectory(editorDir);
        }

        File.WriteAllText(outputAssetPath, code, Encoding.UTF8);
        AssetDatabase.Refresh();

        MonoScript generatedAsset = AssetDatabase.LoadAssetAtPath<MonoScript>(outputAssetPath);
        if (generatedAsset != null)
        {
            Selection.activeObject = generatedAsset;
            EditorGUIUtility.PingObject(generatedAsset);
        }

        Debug.Log($"[CardInspectorGenerator] 생성 완료: {outputAssetPath}");
    }

    private static List<TempGroup> CollectGroups(Type targetType, bool useHeaderGrouping, bool autoDetectPercent)
    {
        var groups = new List<TempGroup>();
        TempGroup currentGroup = new TempGroup { Key = "General", Title = "기본 설정" };
        bool hasAnyFieldInDefault = false;

        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        FieldInfo[] fields = targetType.GetFields(flags);

        int groupIndex = 1;
        foreach (FieldInfo field in fields)
        {
            if (field.IsStatic || field.IsInitOnly) continue;
            if (field.GetCustomAttribute<NonSerializedAttribute>() != null) continue;
            if (field.GetCustomAttribute<HideInInspector>() != null) continue;

            bool isSerialized = field.IsPublic || field.GetCustomAttribute<SerializeField>() != null;
            if (!isSerialized) continue;

            HeaderAttribute header = field.GetCustomAttribute<HeaderAttribute>();
            if (useHeaderGrouping && header != null && !string.IsNullOrEmpty(header.header))
            {
                if (hasAnyFieldInDefault || currentGroup.Fields.Count > 0)
                {
                    groups.Add(currentGroup);
                    hasAnyFieldInDefault = false;
                }

                currentGroup = new TempGroup
                {
                    Key = $"Group_{groupIndex++}",
                    Title = header.header
                };
            }
            else if (currentGroup.Key == "General")
            {
                hasAnyFieldInDefault = true;
            }

            TooltipAttribute tooltip = field.GetCustomAttribute<TooltipAttribute>();
            RangeAttribute range = field.GetCustomAttribute<RangeAttribute>();

            bool showAsPercent = autoDetectPercent &&
                                 field.FieldType == typeof(float) &&
                                 range != null &&
                                 Mathf.Approximately(range.min, 0f) &&
                                 Mathf.Approximately(range.max, 1f);

            string label = header != null && !useHeaderGrouping ? header.header : ObjectNames.NicifyVariableName(field.Name);

            currentGroup.Fields.Add(new FieldInfoData
            {
                Name = field.Name,
                Label = label,
                Tooltip = tooltip != null ? tooltip.tooltip : string.Empty,
                ShowAsPercent = showAsPercent
            });
        }

        if (currentGroup.Fields.Count > 0)
        {
            groups.Add(currentGroup);
        }

        return groups;
    }

    private static string EscapeString(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
    }

    private static string BuildEditorCode(Type targetType, string editorClassName, List<TempGroup> groups, bool includeJsonPreset)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using UnityEditor;");
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine();
        sb.AppendLine($"[CustomEditor(typeof({targetType.FullName}))]");
        sb.AppendLine($"public class {editorClassName} : CardInspectorEditor");
        sb.AppendLine("{");
        sb.AppendLine($"    protected override string HeaderTitle => \"{EscapeString(targetType.Name)}\";");
        if (!includeJsonPreset)
        {
            sb.AppendLine("    protected override bool ShowJsonPresetSection => false;");
        }
        sb.AppendLine();
        sb.AppendLine("    // 새 변수 추가 시 원하는 그룹의 Fields 배열에 FieldEntry 한 줄만 추가하세요.");
        sb.AppendLine("    // 등록하지 않은 변수도 하단 '미분류 / 추가된 필드' 섹션에 자동 표시됩니다.");
        sb.AppendLine("    private static readonly FieldGroup[] _groups =");
        sb.AppendLine("    {");

        for (int i = 0; i < groups.Count; i++)
        {
            TempGroup g = groups[i];
            sb.AppendLine("        new FieldGroup");
            sb.AppendLine("        {");
            sb.AppendLine($"            Key = \"{EscapeString(g.Key)}\",");
            sb.AppendLine($"            Title = \"{EscapeString(g.Title)}\",");
            sb.AppendLine($"            AccentColor = DefaultPalette[{i % 6}],");
            sb.AppendLine("            // RateSumPropertyNames = new[] { \"Rate_A\", \"Rate_B\" },");
            sb.AppendLine("            Fields = new[]");
            sb.AppendLine("            {");

            foreach (FieldInfoData f in g.Fields)
            {
                string pctArg = f.ShowAsPercent ? ", showAsPercent: true" : string.Empty;
                string tooltipArg = !string.IsNullOrEmpty(f.Tooltip)
                    ? $"\"{EscapeString(f.Tooltip)}\""
                    : "\"\"";
                sb.AppendLine($"                new FieldEntry(\"{EscapeString(f.Name)}\", \"{EscapeString(f.Label)}\", {tooltipArg}{pctArg}),");
            }

            sb.AppendLine("            }");
            sb.AppendLine("        },");
        }

        sb.AppendLine("    };");
        sb.AppendLine();
        sb.AppendLine("    protected override FieldGroup[] Groups => _groups;");
        sb.AppendLine("}");

        return sb.ToString();
    }
}
