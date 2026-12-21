using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShakeObject : MonoBehaviour {
    public Vector3 Rotate_Value;
    public AnimationCurve _Value;
    public float Def_Pow = 1;
    public float Def_Time = 0.5f;
    public bool Loop = false;
    bool bPlay = false;
    public bool bTest = false;
    public Animator _StopAni;

    Coroutine activeRoutine;
    bool isRotating = false;
    bool hasOrgState = false;
    Vector3 orgPos;
    Vector3 orgEuler;

	// Use this for initialization
	void Start () {

		
	}

    private void OnDisable()
    {
        if (bPlay)
            Stop();
    }

    public void ShakeObj()
    {
        if (!bPlay)
        {
            bPlay = true;
            isRotating = false;
            orgPos = transform.position;
            hasOrgState = true;
            activeRoutine = StartCoroutine(ShakeProc(Def_Time, Def_Pow));
        }

    }

    public void Shake(float t,float power)
    {
        if (!bPlay)
        {
            bPlay = true;
            isRotating = false;
            orgPos = transform.position;
            hasOrgState = true;
            activeRoutine = StartCoroutine(ShakeProc(t, power));
        }

    }

    public void ShakeRotate(float t, float power)
    {
        if (!bPlay)
        {
            bPlay = true;
            isRotating = true;
            orgEuler = transform.localEulerAngles;
            hasOrgState = true;
            activeRoutine = StartCoroutine(ShakeRotateProc(t, power));
        }

    }

    public void Stop()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }

        if (hasOrgState)
        {
            if (isRotating)
                transform.localEulerAngles = orgEuler;
            else
                transform.position = orgPos;

            hasOrgState = false;
        }

        if (_StopAni)
            _StopAni.enabled = true;

        bPlay = false;
    }

    IEnumerator ShakeProc(float t,float p)
    {
        if (_StopAni)
            _StopAni.enabled = false;

        float invDuration = t > 0f ? 1.0f / t : 1f;
        Vector3 Org = orgPos;

        do
        {
            float times = 0;
            while (times < 1)
            {
                times += Time.deltaTime * invDuration;

                if (times >= 1) times = 1;
                float tmp = _Value.Evaluate(times);

                transform.position = Org + p * Rotate_Value * tmp;

                yield return new WaitForEndOfFrame();
            }
        } while (Loop);

        activeRoutine = null;
        hasOrgState = false;
        if (_StopAni)
            _StopAni.enabled = true;
        transform.position = Org;
        bPlay = false;
    }
    IEnumerator ShakeRotateProc(float t, float p)
    {
        if (_StopAni)
            _StopAni.enabled = false;

        float invDuration = t > 0f ? 1.0f / t : 1f;
        Vector3 Org = orgEuler;

        do
        {
            float times = 0;
            while (times < 1)
            {
                times += Time.deltaTime * invDuration;

                if (times >= 1) times = 1;
                float tmp = _Value.Evaluate(times);

                transform.localEulerAngles = Org + p * Rotate_Value * tmp;

                yield return new WaitForEndOfFrame();
            }
        } while (Loop);

        activeRoutine = null;
        hasOrgState = false;
        if (_StopAni)
            _StopAni.enabled = true;
        transform.localEulerAngles = Org;
        bPlay = false;
    }

    // Update is called once per frame
    void Update () {

        if (bTest)
        {
            bTest = false;
            ShakeObj();
        }


    }
}
