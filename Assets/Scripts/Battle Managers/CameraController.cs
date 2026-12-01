using UnityEngine;
using System.Collections;
using System.Collections.Generic;
public class CameraController : MonoBehaviour
{
    [SerializeField] Camera main;
    int centerAxis = 0;

    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }

    public void SetStartRoundAxis(BattleChar user)
    {
        float axis = user is PjController ? -3 : 3;
        StartCoroutine(ChangeAxis(axis, .4f));
    }

    public void SetEndRoundAxis()
    {
        StartCoroutine(ChangeAxis(0, .4f));
    }

    public void SetIntentionPresset(Transform user, List<Transform> targets)
    {
        Vector3 targetAvaragePos = Vector3.zero;
        float endCameraAxis = 0;
        foreach(Transform t in targets)
        {
            targetAvaragePos += t.position;
        }
        targetAvaragePos /= targets.Count;
        endCameraAxis = ((user.position.x * (1f / 3f)) + targetAvaragePos.x) / 2;
        StartCoroutine(ChangeAxis(endCameraAxis, .4f));
        Debug.Log(targetAvaragePos);
    }

    IEnumerator ChangeAxis(float Axis, float time, float startProgress = 0)
    {
        float t = startProgress * time;
        float progress = 0f;
        float startAxis = main.transform.eulerAngles.y; // Guarda o ponto de partida fixo

        while (t < time)
        {
            progress = Mathf.Clamp01(t / time);

            // Use float para suavidade e LerpAngle para evitar giros errados ao cruzar 0/360°
            float currentAxis = Mathf.LerpAngle(startAxis, Axis, progress);

            main.transform.eulerAngles = new Vector3(
                main.transform.eulerAngles.x,
                currentAxis,
                main.transform.eulerAngles.z
            );

            t += Time.deltaTime;
            yield return null;
        }

        // Garante que ao final do tempo a câmera crava exatamente no destino
        main.transform.eulerAngles = new Vector3(
            main.transform.eulerAngles.x,
            Axis,
            main.transform.eulerAngles.z
        );
    }
}
