using UnityEngine;

namespace DungeonDelver.Gameplay
{
    /// <summary>
    /// Entry point. The project runs from a completely empty scene: this
    /// creates the camera, light and game object in code, so there are no
    /// scene files, prefabs or imported assets to go stale.
    /// </summary>
    public static class DungeonBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindObjectOfType<DungeonView>() != null) return;

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 16.5f;
            camera.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Slight tilt so wall cubes read as 3D; grid X -> world X,
            // grid Y -> world -Z (so north is up-screen).
            cameraObject.transform.position = new Vector3(21.5f, 34f, -30f);
            cameraObject.transform.rotation = Quaternion.Euler(52f, 0f, 0f);

            var lightObject = new GameObject("Directional Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            lightObject.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.35f, 0.36f, 0.45f);

            new GameObject("Dungeon Delver").AddComponent<DungeonView>();
        }
    }
}
