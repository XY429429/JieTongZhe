#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JT.EditorTools
{
    /// <summary>场景构建的公共工具：精灵查找、玩家骨骼、相机、视差背景。</summary>
    public static class SB
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        public static Material SprMat, AddMat, FlatMat, ScarfMat, FogReflectMat;

        public static void Init()
        {
            cache.Clear();
            SprMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/JT/Materials/Sprite_Default.mat");
            AddMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/JT/Materials/FX_Additive.mat");
            FlatMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/JT/Materials/FX_Flat.mat");
            FogReflectMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/JT/Materials/FX_FogReflect.mat");
            ScarfMat = JTBuilder.MakeMaterial("Assets/JT/Materials/Scarf.mat", "Sprites/Default");
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/JT/Art/Lan/lan_scarf.png");
            if (tex != null) { ScarfMat.mainTexture = tex; EditorUtility.SetDirty(ScarfMat); }
        }

        public static Sprite S(string name)
        {
            if (cache.TryGetValue(name, out var s)) return s;
            foreach (var g in AssetDatabase.FindAssets(name + " t:Sprite", new[] { "Assets/JT/Art" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) { s = AssetDatabase.LoadAssetAtPath<Sprite>(p); break; }
            }
            if (s == null) Debug.LogWarning("[SB] 找不到精灵 " + name);
            cache[name] = s;
            return s;
        }

        public static int L(string layer) { int i = LayerMask.NameToLayer(layer); return i < 0 ? 0 : i; }

        public static GameObject Go(string name, Transform parent, Vector3 pos, string layer = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (layer != null) go.layer = L(layer);
            return go;
        }

        public static SpriteRenderer Spr(string name, string sprite, Transform parent, Vector3 pos, string sortLayer, int order, Color? color = null, bool additive = false, Vector3? scale = null)
        {
            var go = Go(name, parent, pos);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = S(sprite);
            sr.sortingLayerName = sortLayer; sr.sortingOrder = order;
            sr.sharedMaterial = additive ? AddMat : SprMat;
            if (color.HasValue) sr.color = color.Value;
            if (scale.HasValue) go.transform.localScale = scale.Value;
            return sr;
        }

        public static BoxCollider2D Box(GameObject go, Vector2 size, Vector2 offset, bool trigger)
        {
            var b = go.AddComponent<BoxCollider2D>(); b.size = size; b.offset = offset; b.isTrigger = trigger; return b;
        }

        // ═════════ 澜 ═════════
        public static PlayerController BuildPlayer(Transform parent = null)
        {
            var root = Go("Lan", parent, Vector3.zero, "Player");
            var box = root.AddComponent<BoxCollider2D>(); box.size = new Vector2(0.56f, 1.55f); box.offset = new Vector2(0, 0.775f); box.isTrigger = true;
            var motor = root.AddComponent<PlayerMotor>(); motor.box = box;
            var eye = root.AddComponent<EyeSystem>();
            var ins = root.AddComponent<InsightSystem>();
            var combat = root.AddComponent<PlayerCombat>();
            var pc = root.AddComponent<PlayerController>();
            pc.motor = motor; pc.eye = eye; pc.insight = ins; pc.combat = combat; combat.player = pc;
            eye.player = pc;

            var vis = Go("Visual", root.transform, Vector3.zero);
            var hips = Go("Hips", vis.transform, new Vector3(0, 0.80f, 0));
            var torso = Go("Torso", hips.transform, Vector3.zero);
            var head = Go("Head", torso.transform, new Vector3(0.02f, 0.56f, 0));
            var anchor = Go("ScarfAnchor", torso.transform, new Vector3(-0.05f, 0.53f, 0));
            var armB = Go("ArmB", torso.transform, new Vector3(-0.01f, 0.46f, 0));
            var foreB = Go("ForeB", armB.transform, new Vector3(0, -0.26f, 0));
            var armF = Go("ArmF", torso.transform, new Vector3(0.02f, 0.46f, 0));
            var foreF = Go("ForeF", armF.transform, new Vector3(0, -0.26f, 0));
            var blade = Go("Blade", foreF.transform, new Vector3(0, -0.262f, 0));
            var legB = Go("LegB", hips.transform, new Vector3(-0.03f, 0, 0));
            var shinB = Go("ShinB", legB.transform, new Vector3(0, -0.41f, 0));
            var legF = Go("LegF", hips.transform, new Vector3(0.03f, 0, 0));
            var shinF = Go("ShinF", legF.transform, new Vector3(0, -0.41f, 0));

            var rs = new List<SpriteRenderer>();
            Func<GameObject, string, int, SpriteRenderer> add = (g, sp, ord) =>
            {
                var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = S(sp); sr.sortingLayerName = "Player"; sr.sortingOrder = ord; sr.sharedMaterial = SprMat; rs.Add(sr); return sr;
            };
            add(legB, "lan_thigh_b", 0); add(shinB, "lan_shin_b", 1); add(armB, "lan_uparm_b", 2); add(foreB, "lan_forearm_b", 3);
            add(torso, "lan_torso", 5); add(head, "lan_head", 6);
            add(legF, "lan_thigh", 8); add(shinF, "lan_shin", 9); add(armF, "lan_uparm", 10); add(foreF, "lan_forearm", 11); add(blade, "lan_blade", 12);

            var eyeGlow = Spr("EyeGlow", "lan_eyeglow", head.transform, new Vector3(0.104f, 0.162f, 0), "Player", 14, new Color(1, 1, 1, 0), true);
            var eyePat = Spr("EyePattern", "lan_eyepattern", head.transform, new Vector3(0.104f, 0.162f, 0), "Player", 13, new Color(1, 1, 1, 0), true);
            var bladeGlow = Spr("BladeGlow", "lan_bladeglow", blade.transform, Vector3.zero, "Player", 13, new Color(1, 1, 1, 0), true);

            var pup = root.AddComponent<LanPuppet>();
            pup.player = pc; pup.combat = combat; pup.eye = eye;
            pup.visual = vis.transform; pup.hips = hips.transform; pup.torso = torso.transform; pup.head = head.transform;
            pup.armF = armF.transform; pup.foreF = foreF.transform; pup.armB = armB.transform; pup.foreB = foreB.transform;
            pup.legF = legF.transform; pup.shinF = shinF.transform; pup.legB = legB.transform; pup.shinB = shinB.transform;
            pup.blade = blade.transform; pup.scarfAnchor = anchor.transform;
            pup.eyeGlow = eyeGlow; pup.eyePattern = eyePat; pup.bladeGlow = bladeGlow;
            pup.allRenderers = rs.ToArray();
            pc.puppet = pup;

            var sc = Go("Scarf", root.transform, Vector3.zero).AddComponent<ScarfRibbon>();
            sc.player = pc; sc.puppet = pup; sc.material = ScarfMat; sc.sortingLayer = "Player"; sc.sortingOrder = 4;
            return pc;
        }

        // ═════════ 相机 + 后处理 + 音频监听 ═════════
        public static CameraRig BuildCamera(PlayerController player, float size = 6f)
        {
            var go = new GameObject("Main Camera"); go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = size; cam.nearClipPlane = -50; cam.farClipPlane = 50;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.07f, 0.11f);
            go.transform.position = new Vector3(0, 3, -10);
            go.AddComponent<AudioListener>();
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.None;
            var rig = go.AddComponent<CameraRig>(); rig.cam = cam; rig.player = player;
            return rig;
        }

        public static Volume BuildVolume()
        {
            var go = new GameObject("PostFX Volume");
            var v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 0;
            v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/JT/Resources/JTVolume.asset");
            return v;
        }

        // ═════════ 视差背景 ═════════
        public static Transform Parallax(string name, string sprite, Transform parent, string sortLayer, int order, float fx, float fy, float y, float heightUnits, Color? tint = null, float xOffset = 0f)
        {
            var sp = S(sprite);
            var root = Go(name, parent, new Vector3(0, y, 0));
            float w = sp.bounds.size.x, h = sp.bounds.size.y;
            float scale = heightUnits / h;
            for (int i = -2; i <= 2; i++)
            {
                var sr = Spr("tile" + i, sprite, root.transform, new Vector3(i * w * scale + xOffset, 0, 0), sortLayer, order, tint, false, new Vector3(scale, scale, 1));
            }
            var pl = root.gameObject.AddComponent<ParallaxLayer>();
            pl.factorX = fx; pl.factorY = fy; pl.tileWidth = w * scale;
            return root.transform;
        }

        public static void FogSprites(Transform parent, int count, float spread, float y0, float y1, Color color, string sortLayer = "Fog", float speed = 0.35f, float factorX = 0.25f)
        {
            var rnd = new System.Random(5);
            var root = Go("FogRoot_" + sortLayer, parent, new Vector3(0, 0, 0));
            var pl = root.AddComponent<ParallaxLayer>(); pl.factorX = factorX; pl.factorY = 0.3f; pl.tileWidth = spread;
            for (int i = 0; i < count; i++)
            {
                float x = (float)(rnd.NextDouble() - 0.5) * spread;
                float y = Mathf.Lerp(y0, y1, (float)rnd.NextDouble());
                float s = 6f + (float)rnd.NextDouble() * 8f;
                var sr = Spr("fog" + i, "glow_soft", root.transform, new Vector3(x, y, 0), sortLayer, i % 3, color, false, new Vector3(s, s * 0.35f, 1));
                var dr = sr.gameObject.AddComponent<SpriteDrift>();
                dr.velocity = new Vector2(-speed * (0.5f + (float)rnd.NextDouble()), 0); dr.wrapWidth = spread; dr.bobAmp = 0.3f;
            }
        }
    }
}
#endif
