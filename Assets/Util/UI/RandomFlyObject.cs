using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum FlyDir
{
    None,
    Left,
    Right,
    Down,
    Up,
}

[Serializable]
public class RandomFlyObjectData
{
    public GameObject obj;
    public FlyDir flyDir;
    public float MoveSpeed;
    public float SpeedMin;
    public float SpeedMax;

    [NonSerialized] public Vector3 basePos;
    [NonSerialized] public float sinValue;
    [NonSerialized] public float waveTimer;
    [NonSerialized] public float speedRate = 1.0f;
    [NonSerialized] public RectTransform rectTransform;
}

public class RandomFlyObject : MonoBehaviour
{
    public GameObject[] Obj_Left;
    public float L_SpeedMin = 0.01f;
    public float L_SpeedMax = 0.02f;
    public GameObject[] Obj_Right;
    public float R_SpeedMin = 0.01f;
    public float R_SpeedMax = 0.02f;
    public GameObject[] Obj_Down;
    public float D_SpeedMin = 0.01f;
    public float D_SpeedMax = 0.02f;
    public GameObject[] Obj_Up;
    public float U_SpeedMin = 0.01f;
    public float U_SpeedMax = 0.02f;

    public List<RandomFlyObjectData> randomFlyObjects = new List<RandomFlyObjectData>();

    public int MakeCnt = 5;
    public Rect ScreenSize = new Rect(0, 0, Screen.width, Screen.height);
    public float SpeedScale = 1.0f;
    public bool bPlaying = false;
    public bool AwakePlay = true;
    public float minMakeTime = 0.05f;
    public float maxMakeTime = 0.3f;
    public int FirstBurst = 10;
    float MakeTime = 0;

    [Header("Movement Settings")]
    public float margin = 0f;
    public float sinFrequency = 3.0f;

    void Awake()
    {
        if (ScreenSize.width == 0 && ScreenSize.height == 0)
        {
            ScreenSize = new Rect(0, 0, Screen.width, Screen.height);
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        InitList();
    }

    private void OnEnable()
    {
        if (AwakePlay)
        {
            Play();
        }
    }

    public void All_Hide()
    {
        bPlaying = true;
        SpeedScale = 5.0f;

    }

    bool Play()
    {
        if (bPlaying) return false;
        bPlaying = true;
        SpeedScale = 1.0f;
        MakeTime = UnityEngine.Random.Range(minMakeTime, maxMakeTime);
        for (int i = 0; i < FirstBurst; i++)
        {
            MakeObject();
        }
        return true;
    }

    bool isLoad = false;

    void InitList()
    {
        if (isLoad) return;
        isLoad = true;

        if (Obj_Left != null)
        {
            foreach (var obj in Obj_Left)
            {
                if (obj == null) continue;
                for (int i = 0; i < MakeCnt; i++)
                {
                    GameObject g = Instantiate(obj, transform);
                    g.name = obj.name;
                    g.SetActive(false);
                    randomFlyObjects.Add(new RandomFlyObjectData
                    {
                        obj = g,
                        flyDir = FlyDir.Left,
                        SpeedMin = L_SpeedMin,
                        SpeedMax = L_SpeedMax,
                        rectTransform = g.GetComponent<RectTransform>()
                    });
                }
                obj.SetActive(false);
            }
        }

        if (Obj_Right != null)
        {
            foreach (var obj in Obj_Right)
            {
                if (obj == null) continue;
                for (int i = 0; i < MakeCnt; i++)
                {
                    GameObject g = Instantiate(obj, transform);
                    g.name = obj.name;
                    g.SetActive(false);
                    randomFlyObjects.Add(new RandomFlyObjectData
                    {
                        obj = g,
                        flyDir = FlyDir.Right,
                        SpeedMin = R_SpeedMin,
                        SpeedMax = R_SpeedMax,
                        rectTransform = g.GetComponent<RectTransform>()
                    });
                }
                obj.SetActive(false);
            }
        }

        if (Obj_Down != null)
        {
            foreach (var obj in Obj_Down)
            {
                if (obj == null) continue;
                for (int i = 0; i < MakeCnt; i++)
                {
                    GameObject g = Instantiate(obj, transform);
                    g.name = obj.name;
                    g.SetActive(false);
                    randomFlyObjects.Add(new RandomFlyObjectData
                    {
                        obj = g,
                        flyDir = FlyDir.Down,
                        SpeedMin = D_SpeedMin,
                        SpeedMax = D_SpeedMax,
                        rectTransform = g.GetComponent<RectTransform>()
                    });
                }
                obj.SetActive(false);
            }
        }

        if (Obj_Up != null)
        {
            foreach (var obj in Obj_Up)
            {
                if (obj == null) continue;
                for (int i = 0; i < MakeCnt; i++)
                {
                    GameObject g = Instantiate(obj, transform);
                    g.name = obj.name;
                    g.SetActive(false);
                    randomFlyObjects.Add(new RandomFlyObjectData
                    {
                        obj = g,
                        flyDir = FlyDir.Up,
                        SpeedMin = U_SpeedMin,
                        SpeedMax = U_SpeedMax,
                        rectTransform = g.GetComponent<RectTransform>()
                    });
                }
                obj.SetActive(false);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (bPlaying)
        {
            MakeTime -= Time.deltaTime;

            if (MakeTime <= 0)
            {
                MakeTime = UnityEngine.Random.Range(minMakeTime, maxMakeTime);
                MakeObject();
            }
        }

        UpdateFlyingObjects();
    }

    void MakeObject()
    {
        if (!isLoad)
        {
            InitList();
        }

        List<RandomFlyObjectData> inactiveList = new List<RandomFlyObjectData>();
        for (int i = 0; i < randomFlyObjects.Count; i++)
        {
            if (randomFlyObjects[i].obj != null && !randomFlyObjects[i].obj.activeSelf)
            {
                inactiveList.Add(randomFlyObjects[i]);
            }
        }

        if (inactiveList.Count == 0) return;

        int idx = UnityEngine.Random.Range(0, inactiveList.Count);
        RandomFlyObjectData data = inactiveList[idx];

        data.speedRate = ParseSpeedRate(data.obj.name);
        data.MoveSpeed = UnityEngine.Random.Range(data.SpeedMin, data.SpeedMax) * data.speedRate;
        data.sinValue = ParseSinValue(data.obj.name);
        data.waveTimer = 0f;

        GetScreenBounds(out float minX, out float maxX, out float minY, out float maxY);

        Vector2 size = GetObjSize(data);
        Vector2 pivot = GetObjPivot(data);

        float leftOffset = size.x * pivot.x;
        float rightOffset = size.x * (1f - pivot.x);
        float bottomOffset = size.y * pivot.y;
        float topOffset = size.y * (1f - pivot.y);

        float spawnMinY = minY + bottomOffset;
        float spawnMaxY = maxY - topOffset;
        if (spawnMinY > spawnMaxY)
        {
            spawnMinY = minY;
            spawnMaxY = maxY;
        }

        float spawnMinX = minX + leftOffset;
        float spawnMaxX = maxX - rightOffset;
        if (spawnMinX > spawnMaxX)
        {
            spawnMinX = minX;
            spawnMaxX = maxX;
        }

        Vector3 spawnPos = Vector3.zero;

        switch (data.flyDir)
        {
            case FlyDir.Left:
                // 왼쪽 화면 밖에서 오른쪽으로 날아감
                spawnPos.x = minX - rightOffset - margin;
                spawnPos.y = UnityEngine.Random.Range(spawnMinY, spawnMaxY);
                break;

            case FlyDir.Right:
                // 오른쪽 화면 밖에서 왼쪽으로 날아감
                spawnPos.x = maxX + leftOffset + margin;
                spawnPos.y = UnityEngine.Random.Range(spawnMinY, spawnMaxY);
                break;

            case FlyDir.Down:
                // 아래쪽 화면 밖에서 위쪽으로 날아감
                spawnPos.x = UnityEngine.Random.Range(spawnMinX, spawnMaxX);
                spawnPos.y = minY - topOffset - margin;
                break;

            case FlyDir.Up:
                // 위쪽 화면 밖에서 아래쪽으로 날아감
                spawnPos.x = UnityEngine.Random.Range(spawnMinX, spawnMaxX);
                spawnPos.y = maxY + bottomOffset + margin;
                break;
        }

        data.basePos = spawnPos;
        SetPosition(data, spawnPos);
        data.obj.SetActive(true);
    }

    void UpdateFlyingObjects()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        GetScreenBounds(out float minX, out float maxX, out float minY, out float maxY);

        for (int i = 0; i < randomFlyObjects.Count; i++)
        {
            RandomFlyObjectData data = randomFlyObjects[i];
            if (data == null || data.obj == null || !data.obj.activeSelf) continue;

            float moveDelta = data.MoveSpeed * SpeedScale * dt;

            switch (data.flyDir)
            {
                case FlyDir.Left:
                    data.basePos.x += moveDelta;
                    break;
                case FlyDir.Right:
                    data.basePos.x -= moveDelta;
                    break;
                case FlyDir.Down:
                    data.basePos.y += moveDelta;
                    break;
                case FlyDir.Up:
                    data.basePos.y -= moveDelta;
                    break;
            }

            Vector3 curPos = data.basePos;

            if (data.sinValue > 0f)
            {
                data.waveTimer += dt * SpeedScale * sinFrequency;
                float sinOffset = Mathf.Sin(data.waveTimer) * data.sinValue;

                if (data.flyDir == FlyDir.Left || data.flyDir == FlyDir.Right)
                {
                    curPos.y = data.basePos.y + sinOffset;
                }
                else
                {
                    curPos.x = data.basePos.x + sinOffset;
                }
            }

            SetPosition(data, curPos);

            Vector2 size = GetObjSize(data);
            Vector2 pivot = GetObjPivot(data);

            float leftOffset = size.x * pivot.x;
            float rightOffset = size.x * (1f - pivot.x);
            float bottomOffset = size.y * pivot.y;
            float topOffset = size.y * (1f - pivot.y);

            bool isOut = false;
            switch (data.flyDir)
            {
                case FlyDir.Left:
                    // 오른쪽으로 비행: 오브젝트 왼쪽 끝이 화면 오른쪽 밖으로 완전히 벗어남
                    if (curPos.x - leftOffset > maxX + margin) isOut = true;
                    break;
                case FlyDir.Right:
                    // 왼쪽으로 비행: 오브젝트 오른쪽 끝이 화면 왼쪽 밖으로 완전히 벗어남
                    if (curPos.x + rightOffset < minX - margin) isOut = true;
                    break;
                case FlyDir.Down:
                    // 위쪽으로 비행: 오브젝트 아래쪽 끝이 화면 위쪽 밖으로 완전히 벗어남
                    if (curPos.y - bottomOffset > maxY + margin) isOut = true;
                    break;
                case FlyDir.Up:
                    // 아래쪽으로 비행: 오브젝트 위쪽 끝이 화면 아래쪽 밖으로 완전히 벗어남
                    if (curPos.y + topOffset < minY - margin) isOut = true;
                    break;
            }

            if (isOut)
            {
                data.obj.SetActive(false);
            }
        }
    }

    public void GetScreenBounds(out float minX, out float maxX, out float minY, out float maxY)
    {
        float width = ScreenSize.width;
        float height = ScreenSize.height;

        if (width <= 0f || height <= 0f)
        {
            RectTransform myRt = GetComponent<RectTransform>();
            if (myRt != null && myRt.rect.width > 0f && myRt.rect.height > 0f)
            {
                width = myRt.rect.width;
                height = myRt.rect.height;
            }
            else
            {
                width = Screen.width;
                height = Screen.height;
            }
        }

        // 사용자가 명시적으로 음수 좌표(xMin, yMin)를 입력한 경우가 아니면
        // 현재 오브젝트 (0,0)을 화면 중심으로 보고 좌우 대칭으로 영역을 계산
        if (ScreenSize.x < 0f || ScreenSize.y < 0f)
        {
            minX = ScreenSize.xMin;
            maxX = ScreenSize.xMax;
            minY = ScreenSize.yMin;
            maxY = ScreenSize.yMax;
        }
        else
        {
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            minX = ScreenSize.x - halfW;
            maxX = ScreenSize.x + halfW;
            minY = ScreenSize.y - halfH;
            maxY = ScreenSize.y + halfH;
        }
    }

    Vector2 GetObjSize(RandomFlyObjectData data)
    {
        if (data.rectTransform != null)
        {
            return new Vector2(Mathf.Abs(data.rectTransform.sizeDelta.x), Mathf.Abs(data.rectTransform.sizeDelta.y));
        }
        return Vector2.zero;
    }

    Vector2 GetObjPivot(RandomFlyObjectData data)
    {
        if (data.rectTransform != null)
        {
            return data.rectTransform.pivot;
        }
        return new Vector2(0.5f, 0.5f);
    }

    float ParseSinValue(string name)
    {
        int idx = name.IndexOf("_SIN_");
        if (idx != -1)
        {
            string sub = name.Substring(idx + 5);
            string numStr = "";
            for (int i = 0; i < sub.Length; i++)
            {
                if (char.IsDigit(sub[i]) || sub[i] == '.')
                    numStr += sub[i];
                else
                    break;
            }

            if (float.TryParse(numStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float result))
            {
                return result;
            }
        }
        return 0f;
    }

    float ParseSpeedRate(string name)
    {
        int idx = name.IndexOf("_SP_");
        if (idx != -1)
        {
            string sub = name.Substring(idx + 4);
            string numStr = "";
            for (int i = 0; i < sub.Length; i++)
            {
                if (char.IsDigit(sub[i]) || sub[i] == '.')
                    numStr += sub[i];
                else
                    break;
            }

            if (float.TryParse(numStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float result))
            {
                return result / 100f;
            }
        }
        return 1.0f;
    }

    void SetPosition(RandomFlyObjectData data, Vector3 pos)
    {
        if (data.rectTransform != null)
        {
            data.rectTransform.anchoredPosition = pos;
        }
        else if (data.obj != null)
        {
            data.obj.transform.localPosition = pos;
        }
    }
}

