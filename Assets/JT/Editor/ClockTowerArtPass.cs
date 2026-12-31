#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JT.EditorTools
{
    /// <summary>Clock tower art direction. Changes renderers only; no collision or gameplay objects.</summary>
    public static class ClockTowerArtPass
    {
        const string ScenePath = "Assets/JT/Scenes/Act1_ClockTower.unity";
        const string ArtPath = "Assets/JT/Art/Env/ClockTower_";

        // Update the existing scene without regenerating the level or any other scenes.
        public static void ApplyToSavedScene()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (scene.isDirty)
                throw new InvalidOperationException("Save pending Clock Tower edits before reapplying the art pass.");
            Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save Clock Tower scene.");
            Debug.Log("[ClockTowerArt] Saved visual pass to " + scene.path);
        }

        internal static void Apply(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var background = roots.Single(go => go.name == "Background").transform;
            var world = roots.Single(go => go.name == "World").transform;
            var camera = roots.Single(go => go.name == "Main Camera").GetComponent<Camera>();
            var tread = RequireAsset<Sprite>(ArtPath + "Tread.png");
            var fascia = RequireAsset<Sprite>(ArtPath + "Fascia.png");
            var halo = RequireAsset<Sprite>(ArtPath + "Halo.png");
            var additive = RequireAsset<Material>("Assets/JT/Materials/FX_Additive.mat");

            // Ink blue for depth; teal only in the lower haze. Keep the moving foreground readable.
            camera.backgroundColor = new Color32(18, 30, 43, 255);
            TintLayer(background, "far", new Color(0.62f, 0.74f, 0.84f, 1f));
            TintLayer(background, "mid", new Color(0.63f, 0.78f, 0.84f, 0.34f));
            TintLayer(background, "top", new Color(0.70f, 0.82f, 0.94f, 0.27f));
            TintLayer(background, "FogRoot_Fog", new Color(0.66f, 0.83f, 0.93f, 0.055f));
            TintLayer(background, "FogRoot_Behind", new Color(0.55f, 0.87f, 0.87f, 0.23f));

            foreach (Transform ground in world)
            {
                if (ground.name != "Ground") continue;
                var top = ground.Find("top")?.GetComponent<SpriteRenderer>();
                var body = ground.Find("body")?.GetComponent<SpriteRenderer>();
                if (top == null || body == null || top.drawMode != SpriteDrawMode.Tiled || body.drawMode != SpriteDrawMode.Tiled)
                    continue;
                SwapTile(top, tread);
                SwapTile(body, fascia);
                // Close the old half-unit gap between the fascia and the planks. The collider stays put.
                var offset = body.transform.localPosition;
                offset.y = top.transform.localPosition.y - top.size.y * 0.5f - body.size.y * 0.5f + 0.015f;
                body.transform.localPosition = offset;
            }

            foreach (var checkpoint in world.GetComponentsInChildren<Checkpoint>(true))
            {
                if (checkpoint.glow == null || checkpoint.bellVisual == null) continue;
                // Existing checkpoint code still owns the active bell pulse.
                checkpoint.glow.sprite = halo;
                checkpoint.glow.color = new Color(1f, 0.70f, 0.43f, 0.08f);
                checkpoint.glow.transform.localScale = new Vector3(2.55f, 2.95f, 1f);
                checkpoint.glow.transform.localPosition = checkpoint.bellVisual.localPosition + new Vector3(0, -0.32f, 0);
                AddLight(checkpoint.transform, "Art_BellHalo", halo, additive,
                    checkpoint.bellVisual.localPosition + new Vector3(0, -0.45f, 0),
                    new Vector2(5.25f, 4.15f), new Color(1f, 0.64f, 0.38f, 0.25f));
                AddLight(checkpoint.transform, "Art_Footlight", halo, additive,
                    new Vector3(checkpoint.bellVisual.localPosition.x, 0.03f, 0),
                    new Vector2(4.5f, 0.78f), new Color(1f, 0.70f, 0.44f, 0.27f));
            }
        }

        static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Missing Clock Tower art asset: " + path);
            return asset;
        }

        static void TintLayer(Transform parent, string name, Color tint)
        {
            var layer = parent.Find(name);
            if (layer == null) return;
            foreach (var sprite in layer.GetComponentsInChildren<SpriteRenderer>(true))
                sprite.color = tint;
        }

        static void SwapTile(SpriteRenderer renderer, Sprite sprite)
        {
            var size = renderer.size;
            renderer.sprite = sprite;
            renderer.size = size;
        }

        static void AddLight(Transform parent, string name, Sprite sprite, Material material, Vector3 position, Vector2 scale, Color tint)
        {
            var node = parent.Find(name);
            if (node == null)
            {
                node = new GameObject(name).transform;
                node.SetParent(parent, false);
            }
            node.localPosition = position;
            node.localScale = new Vector3(scale.x, scale.y, 1f);
            var renderer = node.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = node.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = "Behind";
            renderer.sortingOrder = 4;
            renderer.color = tint;
        }
    }
}
#endif
