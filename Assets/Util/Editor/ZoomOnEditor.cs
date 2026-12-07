using UnityEngine;
using UnityEditor;

/// <summary>
/// ZoomOn 전용 커스텀 인스펙터.
/// Play 모드뿐만 아니라 Edit 모드에서도 정방향 / 역재생 / 왕복(Play & Backward) / 정지 / 초기화 / 원점 재캡처를
/// 버튼으로 바로 미리보기할 수 있다.
/// </summary>
[CustomEditor(typeof(ZoomOn))]
public class ZoomonEditor : Editor
{
    private ZoomOn script = null;
    private bool bPlay = false;
    private float lastEditorTime = 0f;

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        script = (ZoomOn)target;
        if (script == null)
            return;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("테스트 컨트롤 (Edit / Play 모드 지원)", EditorStyles.boldLabel);

        // 1행: 재생 버튼들
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("PLAY (정방향)", GUILayout.Height(26)))
        {
            script.EnsureInit();
            script.PlayForward(script._ActionName);
            StartEditorPreview();
        }
        if (GUILayout.Button("PLAY-Back (역재생)", GUILayout.Height(26)))
        {
            script.EnsureInit();
            script.PlayBackward(script._ActionName);
            StartEditorPreview();
        }
        if (GUILayout.Button("PLAY & Back (왕복)", GUILayout.Height(26)))
        {
            script.EnsureInit();
            script.PlayAndBackward(script.autoBackwardDelay, script._ActionName);
            StartEditorPreview();
        }
        EditorGUILayout.EndHorizontal();

        // 2행: 정지 / 리셋 / 원점 재캡처
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("STOP", GUILayout.Height(24)))
        {
            bPlay = false;
            script.Stop();
            EditorUtility.SetDirty(script);
        }
        if (GUILayout.Button("RESET", GUILayout.Height(24)))
        {
            bPlay = false;
            script.Stop();
            script._Reset();
            EditorUtility.SetDirty(script);
            SceneView.RepaintAll();
        }
        if (GUILayout.Button("Init / 원점 재캡처", GUILayout.Height(24)))
        {
            bPlay = false;
            script.RecaptureOrigin();
            EditorUtility.SetDirty(script);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void StartEditorPreview()
    {
        if (!EditorApplication.isPlaying)
        {
            lastEditorTime = Time.realtimeSinceStartup;
            bPlay = true;
        }
    }

    protected virtual void OnEnable()
    {
        lastEditorTime = Time.realtimeSinceStartup;
        EditorApplication.update += OnEditorUpdate;
    }

    protected virtual void OnDisable()
    {
        bPlay = false;
        EditorApplication.update -= OnEditorUpdate;
    }

    protected virtual void OnEditorUpdate()
    {
        if (EditorApplication.isPlaying)
        {
            bPlay = false;
            return;
        }

        if (script == null)
        {
            bPlay = false;
            return;
        }

        float now = Time.realtimeSinceStartup;
        float delta = Mathf.Clamp(now - lastEditorTime, 0f, 0.05f);
        lastEditorTime = now;

        if (bPlay)
        {
            script._Update(delta);
            EditorUtility.SetDirty(script);
            SceneView.RepaintAll();
        }
    }
}
