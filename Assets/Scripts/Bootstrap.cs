using UnityEngine;

// 씬에 아무것도 없어도 게임 시작 시 카메라와 GameManager를 코드로 만든다.
public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        if (Object.FindAnyObjectByType<GameManager>() != null) return;

        Application.targetFrameRate = 60;

        var cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 8f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.16f, 0.14f);
        cam.transform.position = new Vector3(0f, 1f, -10f);

        new GameObject("GameManager").AddComponent<GameManager>();
    }
}
