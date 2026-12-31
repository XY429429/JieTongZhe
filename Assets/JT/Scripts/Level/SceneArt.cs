using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    // 新构建从 Resources 读取，现有 Windows 试玩包可从同名松散文件读取。
    internal sealed class PaintedSet
    {
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Sprite> parts = new Dictionary<string, Sprite>();
        readonly List<Object> owned = new List<Object>();

        Texture2D Load(string key)
        {
            if (textures.TryGetValue(key, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("Painted/" + key);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (tex == null)
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "JTArt", key + ".png");
                if (!System.IO.File.Exists(path)) return null;
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                owned.Add(tex);
                if (!tex.LoadImage(System.IO.File.ReadAllBytes(path), true)) return null;
                tex.name = key;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Trilinear;
            }
#endif
            if (tex != null) textures[key] = tex;
            return tex;
        }

        Sprite Make(Texture2D tex, Rect rect, Vector2 pivot, float ppu, string name)
        {
            var sprite = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            owned.Add(sprite);
            return sprite;
        }

        public Sprite Picture(string key, float height = 10, Vector2? pivot = null)
        {
            var tex = Load(key);
            if (tex == null) return null;
            return Make(tex, new Rect(0, 0, tex.width, tex.height), pivot ?? Vector2.one * 0.5f, tex.height / height, key);
        }

        public Sprite Part(string name) => parts.TryGetValue(name, out var sprite) ? sprite : null;

        // 图集标注使用左上角坐标，锚点对应原骨架关节，独立于导入分辨率。
        public Sprite Garment(string name, int x, int y, int w, int h, int jointX, int jointY, float density)
        {
            if (parts.TryGetValue(name, out var sprite)) return sprite;
            var tex = Load("Wardrobe");
            if (tex == null) return null;
            float sx = tex.width / 1536f, sy = tex.height / 1024f;
            var rect = new Rect(x * sx, (1024 - y - h) * sy, w * sx, h * sy);
            var pivot = new Vector2((jointX - x) / (float)w, 1f - (jointY - y) / (float)h);
            return parts[name] = Make(tex, rect, pivot, density * sy, name);
        }

        public void Replace(Transform bone, string key)
        {
            if (bone == null || !bone.TryGetComponent<SpriteRenderer>(out var sr) || sr.sprite == null) return;
            var old = sr.sprite;
            if (parts.TryGetValue(old.name, out var reused)) { sr.sprite = reused; return; }
            var tex = Load(key);
            if (tex == null) return;
            float ppu = tex.height * old.pixelsPerUnit / old.rect.height;
            Vector2 pivot = old.pivot / old.rect.size;
            var rect = new Rect(0, 0, tex.width, tex.height);
            sr.sprite = parts[old.name] = Make(tex, rect, pivot, ppu, old.name);
            if (key != "Visage") return;
            // 两片仍以原面具中心旋转，沿用原解体轨迹和时间。
            rect.width *= 0.5f;
            parts["boss_head_l"] = Make(tex, rect, new Vector2(1, 0.5f), ppu, "boss_head_l");
            rect.x = rect.width;
            parts["boss_head_r"] = Make(tex, rect, new Vector2(0, 0.5f), ppu, "boss_head_r");
        }

        public void Release()
        {
            for (int i = owned.Count - 1; i >= 0; i--) Object.Destroy(owned[i]);
            owned.Clear();
            parts.Clear();
            textures.Clear();
        }
    }

    // 装饰放在背景与可交互物之间。独立随机种子，不影响关卡随机序列。
    [DefaultExecutionOrder(270)]
    public sealed class SceneArt : MonoBehaviour
    {
        readonly PaintedSet paintings = new PaintedSet();
        Transform scroll;
        PlayerController hero;
        SpriteRenderer contact, rim;
        readonly List<Transform> lamps = new List<Transform>();
        Color rimTint;
        float lampSpacing;
        float span, scrollRate;
        Mesh dial;
        Material dust;
        FXManager fx;

        public static void Build(Transform cameraRig, int act)
        {
            var art = new GameObject("SceneArt").AddComponent<SceneArt>();
            art.fx = FXManager.Get();
            art.Paint(cameraRig, act);
        }

        void Paint(Transform rig, int act)
        {
            bool court = act == 3, street = act == 2;
            Color key = court ? new Color(1f, 0.36f, 0.16f) :
                street ? new Color(0.3f, 0.88f, 1f) : new Color(1f, 0.70f, 0.36f);
            var sky = new GameObject("Atmosphere").transform;
            sky.SetParent(rig, false);
            sky.localPosition = Vector3.forward * 10f;
            bool mural = Backdrop(sky, act);
            DressCast();
            var bridge = paintings.Picture("Bridge", 3.65f, new Vector2(0.5f, 0.5f));
            var soft = fx.SoftSprite;
            if (court)
            {
                var center = new Vector2(0, 8.7f);
                Layer(transform, soft, center, new Vector2(19, 16), new Color(0.9f, 0.14f, 0.06f, mural ? 0.1f : 0.37f));
                Layer(transform, soft, center, new Vector2(7, 8), new Color(1f, 0.62f, 0.29f, mural ? 0.12f : 0.38f));
                if (!mural) ClockHalo(center);
            }
            else
            {
                // 拉开远处剪影与跑道的明度，保留近景的雾墙和遮挡。
                Layer(sky, soft, new Vector2(-2,-1.9f), new Vector2(35, 7),
                    street ? new Color(0.22f, 0.62f, 0.9f, 0.22f) : new Color(0.51f, 0.66f, 0.8f, 0.36f));
                Layer(sky, Art.Get("ui_rays"), new Vector2(2.5f, 4.4f), new Vector2(18, 15),
                    street ? new Color(0.31f, 0.68f, 1f, 0.23f) : new Color(1f, 0.79f, 0.54f, 0.26f));
                Layer(sky, soft, new Vector2(4, 5), new Vector2(16, 11),
                    street ? new Color(0.36f, 0.56f, 1f, 0.26f) : new Color(1f, 0.65f, 0.38f, 0.26f));
            }
            var world = GameObject.Find("World");
            if (world != null)
            {
                foreach (Transform part in world.transform)
                {
                    if (part.name != "Ground") continue;
                    var top = part.Find("top")?.GetComponent<SpriteRenderer>();
                    if (top == null) continue;
                    float width = top.size.x;
                    top.color *= court ? new Color(0.8f, 0.61f, 0.57f) :
                        street ? new Color(0.64f, 0.84f, 0.98f) : new Color(1f, 0.94f, 0.86f);
                    // 每段反光严格限制在实际地面内，不跨越深坑。
                    var body = part.Find("body")?.GetComponent<SpriteRenderer>();
                    if (bridge != null && body != null)
                    {
                        // 只替换地表绘制，沿用原地面的跨度和上沿。
                        top.enabled = false;
                        body.sprite = bridge;
                        body.drawMode = SpriteDrawMode.Tiled;
                        body.tileMode = SpriteTileMode.Continuous;
                        body.size = new Vector2(width, bridge.bounds.size.y);
                        body.transform.localPosition = new Vector3(0, -bridge.bounds.size.y * 0.5f, 0);
                        body.color = court ? new Color(0.96f, 0.7f, 0.69f) :
                            street ? new Color(0.69f, 0.94f, 1f) : Color.white;
                    }
                    int n = Mathf.Max(1, Mathf.CeilToInt(width / 7f));
                    float stride = width / n;
                    for (int i = 0; i < n; i++)
                    {
                        var p = new Vector2((i + 0.5f) * stride - width * 0.5f, -0.035f);
                        Color tint = street && i % 2 == 1 ? new Color(1f, 0.29f, 0.56f) : key;
                        tint.a = 0.68f;
                        Layer(part, soft, p, new Vector2(stride, 0.16f), tint, true);
                        tint.a = 0.19f;
                        Layer(part, soft, p, new Vector2(stride, 1.5f), tint, true);
                    }
                }
            }
            Air(sky, act, key);
            hero = LevelManager.I.player;
            if (hero != null)
            {
                contact = LightPool(transform, new Vector2(1.85f,.26f), new Color(.01f,.012f,.024f,.96f), "Ground", 5, false);
                rimTint = street ? new Color(.35f,.82f,1,.23f) : new Color(1,.56f,.26f,court ? .39f : .24f);
                rim = LightPool(transform, new Vector2(2.8f,3.1f), rimTint, "Player", -90, true);
            }
            if (!court && mural) HangLanterns(sky, street);
        }

        SpriteRenderer LightPool(Transform parent, Vector2 size, Color color, string layer, int order, bool additive)
        {
            var sr = new GameObject("Pool").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent,false);
            sr.sprite = fx.SoftSprite;
            sr.sharedMaterial = additive ? fx.AddMat : fx.AlphaMat;
            sr.transform.localScale = new Vector3(size.x/sr.sprite.bounds.size.x,size.y/sr.sprite.bounds.size.y,1);
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        // 灯串只在远景移动。使用固定数量的挂点，越过镜头边缘后循环。
        void HangLanterns(Transform sky, bool street)
        {
            var lamp = paintings.Picture("Lotus",1.18f);
            if (lamp == null) return;
            lampSpacing = street ? 7.6f : 11.2f;
            for (int i=0; i<8; i++)
            {
                var hook = new GameObject("Eaves").transform;
                hook.SetParent(sky,false);
                lamps.Add(hook);
                float drop = 2.2f + (i*7%5)*.43f;
                var cord = new GameObject("Cord").AddComponent<SpriteRenderer>();
                cord.transform.SetParent(hook,false);
                cord.sprite = Art.Get("ui_brush");
                cord.sharedMaterial = fx.AlphaMat;
                cord.sortingLayerName = "BG_Mid";
                cord.transform.localRotation = Quaternion.Euler(0,0,90);
                cord.transform.localScale = new Vector3(drop/cord.sprite.bounds.size.x,.065f/cord.sprite.bounds.size.y,1);
                cord.transform.localPosition = Vector3.down * (drop*.5f);
                cord.color = new Color(.13f,.08f,.06f,.9f);
                var body = new GameObject("Lamp").AddComponent<SpriteRenderer>();
                body.transform.SetParent(hook,false);
                body.transform.localPosition = Vector3.down*drop;
                body.sprite = lamp;
                body.sharedMaterial = fx.AlphaMat;
                body.sortingLayerName = "BG_Mid";
                body.sortingOrder = 1;
                body.color = new Color(.66f,.58f,.52f,.96f);
                Color light = street ? new Color(1,.21f,.08f,.84f) : new Color(1,.53f,.12f,.78f);
                LightPool(body.transform,new Vector2(.64f,.65f),light,"BG_Mid",2,true).transform.localPosition = Vector3.down*.06f;
                light.a = .36f;
                LightPool(body.transform,new Vector2(2.7f,2.7f),light,"BG_Mid",3,true);
            }
        }

        bool Backdrop(Transform sky, int act)
        {
            bool court = act == 3;
            var picture = paintings.Picture(court ? "Palace" : act == 1 ? "Gears" : "River", court ? 20.3f : 13.3f);
            if (picture == null) return false;
            var old = GameObject.Find("Background");
            if (old != null)
                foreach (var sr in old.GetComponentsInChildren<SpriteRenderer>())
                    if (sr.sortingLayerName.StartsWith("BG_")) sr.enabled = false;

            span = picture.bounds.size.x;
            scrollRate = court ? 0f : act == 1 ? 0.115f : 0.17f;
            scroll = new GameObject("Panorama").transform;
            scroll.SetParent(sky, false);
            // 镜像交替，卷轴以两个画幅为周期，边界贴图完全相同。
            for (int i = -2; i <= 2; i++)
            {
                var sr = new GameObject("Panel").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(scroll, false);
                sr.transform.localPosition = Vector3.right * (span * i);
                sr.sprite = picture;
                sr.flipX = (i & 1) != 0;
                sr.sharedMaterial = fx.AlphaMat;
                sr.sortingLayerName = "BG_Far";
                sr.color = court ? new Color(0.69f, 0.61f, 0.66f) :
                    act == 1 ? new Color(0.68f, 0.74f, 0.82f) : new Color(0.6f, 0.69f, 0.82f);
            }
            return true;
        }

        void LateUpdate()
        {
            if (hero != null)
            {
                contact.enabled = hero.Grounded && !hero.Dead;
                contact.transform.position = hero.transform.position;
                rim.enabled = !hero.Dead;
                rim.transform.position = hero.Center;
                rim.color = Color.Lerp(rimTint,new Color(.3f,.81f,1,.4f),EyeSystem.Level);
            }
            if (scroll == null) return;
            var p = scroll.parent.position;
            if (scrollRate == 0)
            {
                // 日蚀与无相共用庭院中轴，跟随镜头移动时仍保持对齐。
                scroll.localPosition = new Vector3(-p.x, 0.26f, 0);
                return;
            }
            float period = lampSpacing * lamps.Count;
            for (int i=0; i<lamps.Count; i++)
            {
                float lx = Mathf.Repeat(i*lampSpacing + 3.7f - p.x*.48f + period*.5f, period)-period*.5f;
                lamps[i].localPosition = new Vector3(lx,7.1f + Mathf.Clamp((2.4f-p.y)*.25f,-.65f,.65f),0);
                lamps[i].localRotation = Quaternion.Euler(0,0,3.2f*Mathf.Sin(Time.time*1.45f+i*2.1f));
            }
            float x = Mathf.Repeat(p.x * scrollRate + span, 2f * span) - span;
            scroll.localPosition = new Vector3(-x, Mathf.Clamp((2.4f - p.y) * 0.10f, -0.52f, 0.52f), 0);
        }

        void DressCast()
        {
            var player = LevelManager.I.player;
            var puppet = player != null ? player.puppet : null;
            if (puppet != null)
            {
                paintings.Replace(puppet.head, "Lan");
                if (!puppet.FitCostume(paintings)) paintings.Replace(puppet.torso, "Coat");
            }
            var arena = LevelManager.I as BossLevel;
            if (arena == null || arena.boss == null) return;
            var boss = arena.boss;
            paintings.Replace(boss.bodyVisual, "Vestige");
            paintings.Replace(boss.head.Find("v"), "Visage");
            foreach (var arm in boss.armUp) paintings.Replace(arm, "Chain");
            foreach (var arm in boss.armLow) paintings.Replace(arm, "Chain");
            foreach (var palm in boss.hand) paintings.Replace(palm, "Claw");
            boss.paintedParts = paintings;
        }

        void Layer(Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color color, bool floor = false)
        {
            if (sprite == null) return;
            var sr = new GameObject("Light").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = pos;
            sr.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
            sr.sprite = sprite;
            sr.sharedMaterial = fx.AddMat;
            sr.color = color;
            sr.sortingLayerName = floor ? "Ground" : "BG_Near";
            sr.sortingOrder = floor ? 3 : 10;
        }

        void Air(Transform sky, int act, Color key)
        {
            bool rain = act == 2;
            var ps = sky.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.randomSeed = 817u;
            var main = ps.main;
            main.maxParticles = rain ? 160 : 68;
            main.prewarm = true;
            main.startSpeed = 0;
            main.startLifetime = rain ? 1.7f : 7f;
            main.startSize = rain ? 0.036f : 0.10f;
            key.a = rain ? 0.32f : 0.78f;
            main.startColor = key;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36, rain ? 2 : 16, 0.1f);
            shape.position = new Vector3(0, rain ? 8 : -2, 0);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = rain ? -2.2f : -0.42f;
            velocity.y = rain ? -11.5f : 0.62f;
            var em = ps.emission;
            em.rateOverTime = rain ? 88 : 9;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.22f), new GradientAlphaKey(0.9f, 0.72f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            dust = new Material(fx.AddMat) { mainTexture = fx.SoftSprite.texture };
            r.sharedMaterial = dust;
            r.sortingLayerName = "Behind";
            if (rain) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.061f; }
            ps.Play();
        }

        // 表盘的双圈和六十道刻度合为一个静态网格，呼应第一幕。
        void ClockHalo(Vector2 center)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            Vector3 Point(float turn, float radius) => new Vector3(Mathf.Cos(turn * 2 * Mathf.PI), Mathf.Sin(turn * 2 * Mathf.PI)) * radius;
            void Arc(float a, float b, float inner, float outer, float opacity)
            {
                int j = vertices.Count;
                vertices.Add(Point(a, inner)); vertices.Add(Point(b, inner));
                vertices.Add(Point(b, outer)); vertices.Add(Point(a, outer));
                for (int k = 0; k < 4; k++) colors.Add(new Color(1f, 0.67f, 0.32f, opacity));
                indices.Add(j); indices.Add(j+1); indices.Add(j+2);
                indices.Add(j); indices.Add(j+2); indices.Add(j+3);
            }
            for (int i = 0; i < 180; i++)
            {
                float a = i / 180f, b = (i + 1) / 180f;
                Arc(a, b, 3.53f, 3.58f, 0.47f);
                Arc(a, b, 4.13f, 4.18f, 0.30f);
                if (i % 3 != 0) continue;
                bool major = i % 15 == 0;
                float w = major ? 0.0016f : 0.0009f;
                Arc(a-w, a+w, 3.69f, major ? 4.35f : 3.91f, major ? 0.85f : 0.58f);
            }
            var ring = new GameObject("Dial");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = center;
            dial = new Mesh { name = "Courtyard dial" };
            dial.SetVertices(vertices); dial.SetColors(colors); dial.SetTriangles(indices, 0);
            dial.UploadMeshData(true);
            ring.AddComponent<MeshFilter>().sharedMesh = dial;
            var renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fx.AddMat;
            renderer.sortingLayerName = "BG_Near";
            renderer.sortingOrder = 11;
        }

        void OnDestroy()
        {
            paintings.Release();
            if (dial != null) Destroy(dial);
            if (dust != null) Destroy(dust);
        }
    }
}
