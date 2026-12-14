using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TrimmedSpriteAnimator))]
public class TrimmedSpriteAnimatorEditor : Editor
{
    private TrimmedSpriteAnimator _target => target as TrimmedSpriteAnimator;
    private InspectorParser.LayoutData _layout;
    private int _selectedTabIndex = 0;

    // 에디터(Edit Mode) 프리뷰용 상태 변수들
    private TrimmedSpriteState previewState;
    private double lastUpdateTime;
    private float previewFrameTimer;
    private int previewCurrentFrame;
    private bool isPreviewing;
    private bool previewPingPongForward = true;

    private void OnEnable()
    {
        if (target == null) return;
        _layout = InspectorParser.GetLayout(target.GetType());
        _selectedTabIndex = PlayerPrefs.GetInt($"Tab_{target.GetInstanceID()}", 0);
    }

    private void OnDisable()
    {
        if (target != null) PlayerPrefs.SetInt($"Tab_{target.GetInstanceID()}", _selectedTabIndex);
        StopPreview();
    }

    private void OnDestroy()
    {
        StopPreview();
    }

    public override void OnInspectorGUI()
    {
        if (_layout == null) OnEnable();

        serializedObject.Update();

        // 1. Script 필드 표시 (비활성화)
        SerializedProperty script = serializedObject.FindProperty("m_Script");
        if (script != null)
        {
            GUI.enabled = false;
            EditorGUILayout.PropertyField(script);
            GUI.enabled = true;
        }

        // 2. 인스펙터 커스텀 레이아웃 그리기 (ShowIf, ValueDropdown 등 유지)
        if (_layout != null && _layout.HasCustomLayout)
        {
            InspectorDrawer.DrawLayout(serializedObject, _layout, ref _selectedTabIndex);
        }
        else
        {
            DrawPropertiesExcluding(serializedObject, "m_Script");
        }

        if (_layout != null)
        {
            InspectorDrawer.DrawButtons(targets, _layout.Buttons);
        }

        serializedObject.ApplyModifiedProperties();

        // 3. 원본 크기 맞추기 버튼
        EditorGUILayout.Space(6);
        if (GUILayout.Button("Set Native Source Size (원본 크기로 RectTransform 맞추기)", GUILayout.Height(24)))
        {
            if (_target != null && _target.uiImage != null)
            {
                Undo.RecordObject(_target, "Set Native Source Size");
                Undo.RecordObject(_target.uiImage, "Set Native Source Size");
                Undo.RecordObject(_target.uiImage.rectTransform, "Set Native Source Size");
                _target.SetNativeSourceSize();
                EditorUtility.SetDirty(_target);
                EditorUtility.SetDirty(_target.uiImage);
                EditorUtility.SetDirty(_target.uiImage.rectTransform);
                SceneView.RepaintAll();
            }
        }

        // 4. 테스트 재생용 버튼 그리기 (에디트 모드/플레이 모드 모두 작동)
        DrawAnimationPlayButtons();
    }

    private void DrawAnimationPlayButtons()
    {
        if (_target == null || _target.animations == null || _target.animations.Count == 0) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Play Test Animations (테스트 재생)", EditorStyles.boldLabel);

        bool isPlayMode = Application.isPlaying;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        if (!isPlayMode && isPreviewing)
        {
            GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
            if (GUILayout.Button("■ Stop Preview", GUILayout.Height(25)))
            {
                StopPreview();
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.Space();
        }

        for (int i = 0; i < _target.animations.Count; i++)
        {
            var anim = _target.animations[i];
            if (anim == null || anim.spriteGroup == null) continue;

            string animName = string.IsNullOrEmpty(anim.stateName) ? anim.spriteGroup._Name : anim.stateName;

            bool isCurrent = isPlayMode
                ? (_target.isPlaying && _target.IsCurrentState(anim))
                : (isPreviewing && previewState == anim);

            if (isCurrent)
            {
                GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
            }

            string btnLabel = isPlayMode
                ? $"▶ Play: {animName} ({anim.playMode})"
                : $"▶ Preview: {animName} ({anim.playMode})";

            if (GUILayout.Button(btnLabel, GUILayout.Height(25)))
            {
                if (isPlayMode)
                {
                    _target.Play(i);
                }
                else
                {
                    StartPreview(anim);
                }
            }

            GUI.backgroundColor = Color.white;
        }

        EditorGUILayout.EndVertical();
    }

    #region Editor Preview Logic (Edit Mode)

    private void StartPreview(TrimmedSpriteState anim)
    {
        StopPreview();

        if (anim == null || anim.spriteGroup == null || anim.spriteGroup.FrameCount == 0) return;

        previewState = anim;
        previewCurrentFrame = (anim.playMode == SpriteGroupPlayMode.Backward)
            ? anim.spriteGroup.FrameCount - 1
            : 0;
        previewFrameTimer = 0f;
        lastUpdateTime = EditorApplication.timeSinceStartup;
        isPreviewing = true;
        previewPingPongForward = true;

        EditorApplication.update += EditorUpdate;
        ApplyPreviewFrame();
    }

    private void StopPreview()
    {
        if (isPreviewing)
        {
            EditorApplication.update -= EditorUpdate;
            isPreviewing = false;
            previewState = null;
            Repaint();
        }
    }

    private void EditorUpdate()
    {
        if (!isPreviewing || previewState == null || previewState.spriteGroup == null || _target == null)
        {
            StopPreview();
            return;
        }

        double currentTime = EditorApplication.timeSinceStartup;
        double dt = currentTime - lastUpdateTime;
        lastUpdateTime = currentTime;

        int totalFrames = previewState.spriteGroup.FrameCount;
        if (totalFrames == 0)
        {
            StopPreview();
            return;
        }

        previewFrameTimer += (float)dt;
        float fps = previewState.spriteGroup._fps > 0f ? previewState.spriteGroup._fps : 30f;
        float frameDuration = 1f / fps;

        if (previewFrameTimer >= frameDuration)
        {
            int framesToAdvance = Mathf.FloorToInt(previewFrameTimer / frameDuration);
            previewFrameTimer %= frameDuration;

            AdvancePreviewFrames(framesToAdvance, totalFrames);
        }
    }

    private void AdvancePreviewFrames(int count, int totalFrames)
    {
        for (int i = 0; i < count; i++)
        {
            switch (previewState.playMode)
            {
                case SpriteGroupPlayMode.Once:
                    if (previewCurrentFrame < totalFrames - 1)
                    {
                        previewCurrentFrame++;
                    }
                    else
                    {
                        ApplyPreviewFrame();
                        StopPreview();
                        return;
                    }
                    break;

                case SpriteGroupPlayMode.Backward:
                    if (previewCurrentFrame > 0)
                    {
                        previewCurrentFrame--;
                    }
                    else
                    {
                        ApplyPreviewFrame();
                        StopPreview();
                        return;
                    }
                    break;

                case SpriteGroupPlayMode.Loop:
                    previewCurrentFrame = (previewCurrentFrame + 1) % totalFrames;
                    break;

                case SpriteGroupPlayMode.PingPong:
                    if (previewPingPongForward)
                    {
                        if (previewCurrentFrame < totalFrames - 1)
                        {
                            previewCurrentFrame++;
                        }
                        else
                        {
                            previewPingPongForward = false;
                            previewCurrentFrame = Mathf.Max(0, totalFrames - 2);
                        }
                    }
                    else
                    {
                        if (previewCurrentFrame > 0)
                        {
                            previewCurrentFrame--;
                        }
                        else
                        {
                            previewPingPongForward = true;
                            previewCurrentFrame = Mathf.Min(totalFrames - 1, 1);
                        }
                    }
                    break;
            }
        }

        ApplyPreviewFrame();
    }

    private void ApplyPreviewFrame()
    {
        if (previewState == null || previewState.spriteGroup == null || _target == null) return;

        Undo.RecordObject(_target, "Preview Trimmed Sprite Frame");
        if (_target.uiImage != null)
        {
            Undo.RecordObject(_target.uiImage, "Preview Trimmed Sprite Frame");
        }

        _target.SetPreviewFrame(previewState.spriteGroup, previewCurrentFrame);

        if (_target.uiImage != null)
        {
            EditorUtility.SetDirty(_target.uiImage);
        }

        SceneView.RepaintAll();
        Repaint();
    }

    #endregion
}

[CustomPropertyDrawer(typeof(TrimmedSpriteEvent))]
public class TrimmedSpriteEventDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        SerializedProperty eventProp = property.FindPropertyRelative("onTriggerEvent");
        float eventHeight = EditorGUI.GetPropertyHeight(eventProp, true);
        return EditorGUIUtility.singleLineHeight + 4f + eventHeight + 4f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        SerializedProperty frameIndexProp = property.FindPropertyRelative("frameIndex");
        SerializedProperty eventProp = property.FindPropertyRelative("onTriggerEvent");

        Rect boxRect = new Rect(position.x - 2f, position.y - 2f, position.width + 4f, position.height - 2f);
        GUI.Box(boxRect, "", EditorStyles.helpBox);

        Rect curRect = new Rect(position.x + 4f, position.y + 4f, position.width - 8f, EditorGUIUtility.singleLineHeight);

        TrimmedSpriteGroup group = GetTrimmedSpriteGroup(property);
        if (group != null && group.FrameCount > 0)
        {
            int maxFrame = group.FrameCount - 1;
            EditorGUI.BeginChangeCheck();
            int newFrame = EditorGUI.IntSlider(curRect, new GUIContent($"Frame Index (0~{maxFrame})"), frameIndexProp.intValue, 0, maxFrame);
            if (EditorGUI.EndChangeCheck())
            {
                frameIndexProp.intValue = newFrame;

                TrimmedSpriteAnimator animator = property.serializedObject.targetObject as TrimmedSpriteAnimator;
                if (animator != null && newFrame >= 0 && newFrame < group.FrameCount)
                {
                    Undo.RecordObject(animator, "Update Event Frame Preview");
                    if (animator.uiImage != null)
                    {
                        Undo.RecordObject(animator.uiImage, "Update Event Frame Preview");
                    }

                    animator.SetPreviewFrame(group, newFrame);

                    if (animator.uiImage != null)
                    {
                        EditorUtility.SetDirty(animator.uiImage);
                    }
                    SceneView.RepaintAll();
                }
            }
            curRect.y += EditorGUIUtility.singleLineHeight + 4f;
        }
        else
        {
            EditorGUI.BeginChangeCheck();
            int newFrame = EditorGUI.IntField(curRect, new GUIContent("Frame Index"), frameIndexProp.intValue);
            if (EditorGUI.EndChangeCheck())
            {
                frameIndexProp.intValue = Mathf.Max(0, newFrame);
            }
            curRect.y += EditorGUIUtility.singleLineHeight + 4f;
        }

        float eventHeight = EditorGUI.GetPropertyHeight(eventProp, true);
        Rect eventRect = new Rect(curRect.x, curRect.y, curRect.width, eventHeight);
        EditorGUI.PropertyField(eventRect, eventProp, true);

        EditorGUI.EndProperty();
    }

    private TrimmedSpriteGroup GetTrimmedSpriteGroup(SerializedProperty property)
    {
        string path = property.propertyPath;
        int lastEventIdx = path.LastIndexOf(".frameEvents.Array.data");
        if (lastEventIdx != -1)
        {
            string parentPath = path.Substring(0, lastEventIdx);
            SerializedProperty parentProp = property.serializedObject.FindProperty(parentPath);
            if (parentProp != null)
            {
                SerializedProperty spriteGroupProp = parentProp.FindPropertyRelative("spriteGroup");
                if (spriteGroupProp != null && spriteGroupProp.objectReferenceValue is TrimmedSpriteGroup group)
                {
                    return group;
                }
            }
        }
        return null;
    }
}
