using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RandomPosition : MonoBehaviour
{
    public Vector3 Pos_Min;
    public Vector3 Pos_Max;
    [Header("LoopTime 이 0보다 크면 반복한다. -1 반복안함")]
    public float LoopTime = 10;

    // Use this for initialization
    void OnEnable()
    {
        ChangePosition();


    }

    // Update is called once per frame
    void Update()
    {

    }

    public void ChangePosition()
    {
        Vector3 reslut = new Vector3(Random.Range(Pos_Min.x, Pos_Max.x), Random.Range(Pos_Min.y, Pos_Max.y), Random.Range(Pos_Min.z, Pos_Max.z));
        transform.localPosition = reslut;
        if (LoopTime > 0)
            Invoke("ChangePosition", LoopTime);

    }
}
