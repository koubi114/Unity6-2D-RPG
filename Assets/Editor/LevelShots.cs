using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在编辑器里直接把场景渲染成 PNG（URP 用 SubmitRenderRequest，不用进 play 模式）。
/// </summary>
public static class LevelShots
{
    private const string OutDir = @"E:\Unity Save\CompleteProject\.workbuddy\shots";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Level_0.unity", OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);

        Shot("level0-pit.png", new Vector3(58f, 0.2f, 0f), 4.2f);
        Shot("level0-wide.png", new Vector3(42f, 1f, 0f), 10.5f);
        Shot("level0-line-zoom.png", new Vector3(35f, -4f, 0f), 5f);

        Debug.Log("[SHOT] DONE");
    }

    private static void Shot(string fileName, Vector3 center, float orthoSize, int w = 1600, int h = 900)
    {
        var go = new GameObject("~ShotCam");
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.transform.position = new Vector3(center.x, center.y, -10f);
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.07f, .08f, .11f, 1f);
        cam.nearClipPlane = .1f;
        cam.farClipPlane = 100f;
        go.AddComponent<UniversalAdditionalCameraData>();

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);

        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
        {
            cam.SubmitRenderRequest(request);
        }
        else
        {
            Debug.LogWarning("[SHOT] SubmitRenderRequest not supported on this camera");
        }

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var path = Path.Combine(OutDir, fileName);
        File.WriteAllBytes(path, tex.EncodeToPNG());

        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);

        Debug.Log("[SHOT] " + path);
    }
}
