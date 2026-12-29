using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AbujaRush.Environment;

public static class AbujaVisualTestTool
{
    [MenuItem("Capital Racing Game/Open City Gate F1 Hub (AbujaCorridor)")]
    public static void OpenAbujaCorridorScene()
    {
        if (EditorApplication.isPlaying)
            EditorApplication.isPlaying = false;
        EditorSceneManager.OpenScene("Assets/Scenes/AbujaCorridor.unity", OpenSceneMode.Single);
    }

    public static void CapturePreview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/AbujaCorridor.unity", OpenSceneMode.Single);

        // Build the City Gate F1 Circuit
        var f1 = CityGateF1TrackBuilder.EnsureBuilt();

        // Spawn Player Supercar, Superbike, and Keke Napep side-by-side on the starting grid for visual verification
        GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
        car.name = "Preview_Supercar";
        car.transform.SetPositionAndRotation(f1.StartGridCenter + new Vector3(-3.6f, 0f, 0f), f1.StartGridRotation);
        car.transform.localScale = new Vector3(2.0f, 1.1f, 4.4f);
        SupercarMeshBuilder.Build(car.transform, new Color(0.02f, 0.68f, 0.34f), Color.white, new Color(0.05f, 1f, 0.55f), false, VehicleKind.Supercar);

        GameObject bike = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bike.name = "Preview_Superbike";
        bike.transform.SetPositionAndRotation(f1.StartGridCenter + new Vector3(0f, 0f, 2f), f1.StartGridRotation);
        bike.transform.localScale = new Vector3(2.0f, 1.1f, 4.4f);
        SupercarMeshBuilder.Build(bike.transform, new Color(0.88f, 0.12f, 0.16f), Color.white, new Color(1f, 0.25f, 0.2f), false, VehicleKind.Superbike);

        GameObject keke = GameObject.CreatePrimitive(PrimitiveType.Cube);
        keke.name = "Preview_KekeNapep";
        keke.transform.SetPositionAndRotation(f1.StartGridCenter + new Vector3(3.6f, 0f, 0f), f1.StartGridRotation);
        keke.transform.localScale = new Vector3(2.0f, 1.1f, 4.4f);
        SupercarMeshBuilder.Build(keke.transform, new Color(1.0f, 0.78f, 0.08f), new Color(0.02f, 0.56f, 0.24f), new Color(0.15f, 1f, 0.35f), false, VehicleKind.KekeNapep);

        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject camGo = new GameObject("PreviewCamera");
            cam = camGo.AddComponent<Camera>();
        }

        // Shot 1: Chase view behind the grid looking straight at Abuja City Gate Finish Line
        cam.transform.position = f1.StartGridCenter + new Vector3(0f, 4.5f, -12f);
        cam.transform.LookAt(f1.FinishLinePosition + Vector3.up * 6f);
        RenderToPng(cam, 1280, 720, "Logs/f1_citygate_preview.png");

        // Shot 2: Close-up 3/4 view of Supercar, Superbike, and Keke Napep
        cam.transform.position = f1.StartGridCenter + new Vector3(7.5f, 3.2f, 7.5f);
        cam.transform.LookAt(f1.StartGridCenter + Vector3.up * 0.6f);
        RenderToPng(cam, 1280, 720, "Logs/f1_vehicles_preview.png");

        Debug.Log("AbujaVisualTestTool: Captured Logs/f1_citygate_preview.png and Logs/f1_vehicles_preview.png");
    }

    static void RenderToPng(Camera cam, int width, int height, string path)
    {
        RenderTexture rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
