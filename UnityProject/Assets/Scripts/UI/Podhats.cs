using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Chubrik
{
    /// <summary>
    /// 04.12 «Подхат»: a small square picture next to the nickname (in «Игроки онлайн» instead of the skin).
    /// A podhat is a ready picture (some open only with Снежная долина, Джунгли, all worlds…), a photo taken in
    /// Чубрик (the «ФОТО» button) or a picture from the phone's gallery. Codes: «p:id» (ready), «c:hash» (own photo —
    /// the others ask for it once: PQ|myId|theirId|hash → PH|id|hash|jpg-base64).
    /// </summary>
    public static class Podhats
    {
        public class Preset
        {
            public string id, name, lockText;
            public Func<bool> open = () => true;
            public Action<Transform> build;
            public Color bg = Color.white;
            public Vector3 target;
            public float dist = 4.6f;
        }

        public static readonly List<Preset> All = new List<Preset>();
        static readonly Dictionary<string, Texture> cache = new Dictionary<string, Texture>();
        static readonly Dictionary<string, Texture2D> photoTex = new Dictionary<string, Texture2D>();
        public static string PhotosDir => Path.Combine(Application.persistentDataPath, "photos");
        static string PodhatDir => Path.Combine(Application.persistentDataPath, "podhats");
        static string CustomPath(string hash) => Path.Combine(PodhatDir, hash + ".jpg");
        public static string Mine => Save.P.podhat ?? "";

        static bool W(int w) => Lobby.Open(w);
        static bool D(int w) => Save.P.done.Contains(w);
        static bool AllOpen() { foreach (var w in new[] { 2, 3, 4, 5, 6, 8 }) if (!W(w)) return false; return true; }
        static bool AllDone() { foreach (var w in new[] { 2, 3, 4, 5, 6, 7, 8 }) if (!D(w)) return false; return true; }

        static Podhats()
        {
            Add("phone18", "Айфон 18", null, null, "BFE3FF", Phone, new Vector3(0, 0, 0), 5.2f);
            Add("skin", "Мой скин", null, null, "8FD3FF", null, default);
            Add("hands", "Руки", null, null, "FFE29A", Hands, new Vector3(0, 0.1f, 0), 4.6f);
            Add("portal", "Портал", null, null, "1B1240", Portal, Vector3.zero, 4.8f);
            Add("naked", "Чубрик без одежды", null, null, "A8F0C0", Naked, new Vector3(0, 0.8f, 0), 4.4f);
            Add("curtain", "Шторка", null, null, "FFF4E0", Curtain, Vector3.zero, 5f);
            Add("coin", "Монета", null, null, "FFF0B0", Coin, Vector3.zero, 4.4f);
            Add("chest", "Сундук", null, null, "C9F2FF", Chest, new Vector3(0, -0.1f, 0), 4.6f);
            Add("egg", "Яйцо", null, null, "FFD6EC", Egg, Vector3.zero, 4.2f);
            Add("heart", "Сердечко", null, null, "FFE0E8", r => HeartPart(r, Vector3.zero, 1.5f, Parts.M("FF3355", 0.8f), new Vector3(0, -15, 0)), Vector3.zero, 4.4f);
            Add("ruins", "Руины", () => W(2), "Откроется с миром «Парящие руины»", "BDEBFF", Ruins, new Vector3(0, 0.2f, 0), 5.4f);
            Add("snowman", "Снеговик", () => W(4), "Откроется, когда откроешь Снежную долину", "CDEBFF", Snowman, new Vector3(0, 0.1f, 0), 5.2f);
            Add("ice", "Ледяной кристалл", () => D(4), "Откроется, когда пройдёшь Снежную долину", "E6F7FF", Ice, Vector3.zero, 4.6f);
            Add("palm", "Пальма", () => W(5), "Откроется, когда откроешь Джунгли", "BFF2C8", Palm, new Vector3(0, 0.3f, 0), 5.6f);
            Add("pyramid", "Пирамида", () => D(5), "Откроется, когда пройдёшь Джунгли", "FFE7B0", Pyramid, new Vector3(0, 0.1f, 0), 5.4f);
            Add("crystal", "Кристаллы", () => W(3), "Откроется с Кристальными пещерами", "2A1747", Crystals, new Vector3(0, 0.1f, 0), 4.8f);
            Add("glitch", "Глюк", () => W(6), "Откроется с Глюк-миром", "101010", Glitch, Vector3.zero, 5f);
            Add("n67", "67", () => D(7), "Откроется, когда пройдёшь Мир 67", "FFE14D", N67, Vector3.zero, 4.6f);
            Add("robot", "Мемный робот", () => W(8), "Откроется с Самым мемным миром", "FF9CE0", Robot, new Vector3(0, 0.1f, 0), 4.8f);
            Add("crown", "Золотая корона", AllOpen, "Откроется, когда откроешь все миры", "6A2DB5", Crown, new Vector3(0, 0.1f, 0), 4.4f);
            Add("cup", "Кубок чемпиона", AllDone, "Откроется, когда пройдёшь все миры", "0E3B7A", Cup, new Vector3(0, 0.1f, 0), 5f);
        }

        static void Add(string id, string name, Func<bool> open, string lockText, string bg, Action<Transform> build, Vector3 target, float dist = 4.6f)
            => All.Add(new Preset { id = id, name = name, open = open ?? (() => true), lockText = lockText, bg = Parts.Hex(bg), build = build, target = target, dist = dist });

        public static Preset Find(string id) { foreach (var p in All) if (p.id == id) return p; return null; }

        public static string NameOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return "нет";
            if (code.StartsWith("p:")) return Find(code.Substring(2))?.name ?? "картинка";
            return "своё фото";
        }

        // ---------------- pictures ----------------

        /// <summary>The picture for a podhat code (null = none / still coming over the internet).</summary>
        public static Texture Tex(string code, Look look = null)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (code == "p:skin")
            {
                var l = look ?? Save.CurrentLook();
                return Preview.I != null ? Preview.I.Portrait(l, "podhat|" + Online.LookString(l), 256) : null;
            }
            if (cache.TryGetValue(code, out var t) && t) return t;
            if (code.StartsWith("p:"))
            {
                var p = Find(code.Substring(2));
                if (p == null || p.build == null) return null;
                t = Render(p.build, p.bg, p.target, p.dist, false);
                cache[code] = t;
                return t;
            }
            if (code.StartsWith("c:"))
            {
                var path = CustomPath(code.Substring(2));
                if (!File.Exists(path)) return null;
                var tx = Load(File.ReadAllBytes(path));
                if (tx) cache[code] = tx;
                return tx;
            }
            return null;
        }

        public static Texture2D Load(byte[] data)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!t.LoadImage(data)) { Object.Destroy(t); return null; }
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        static Camera cam;
        static Light light;
        static RenderTexture rt;
        static readonly Vector3 Studio = new Vector3(0, -900, 0);

        /// <summary>Builds a little scene far below the world, takes its picture (256×256) and removes it.</summary>
        public static Texture2D Render(Action<Transform> build, Color bg, Vector3 target, float dist, bool alpha)
        {
            if (cam == null)
            {
                var g = new GameObject("PodhatCam");
                Object.DontDestroyOnLoad(g);
                cam = g.AddComponent<Camera>();
                cam.enabled = false;
                cam.cullingMask = 1 << Layers.Preview;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.fieldOfView = 30; cam.nearClipPlane = 0.1f; cam.farClipPlane = 40;
                rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32) { name = "PodhatRT", antiAliasing = Application.isMobilePlatform ? 2 : 4 };
                cam.targetTexture = rt;
                var lg = new GameObject("PodhatLight");
                Object.DontDestroyOnLoad(lg);
                lg.transform.rotation = Quaternion.Euler(32, 25, 0);
                light = lg.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.15f; light.color = new Color(1, 0.97f, 0.92f);
                light.cullingMask = 1 << Layers.Preview; light.shadows = LightShadows.None;
                light.enabled = false;
            }
            var root = new GameObject("PodhatStage").transform;
            root.position = Studio;
            int was = Parts.Layer;
            Parts.Layer = Layers.Preview;
            try { build(root); }
            catch (Exception e) { Debug.LogWarning("[Podhat] " + e.Message); }
            finally { Parts.Layer = was; }
            Prim.SetLayer(root.gameObject, Layers.Preview);
            bg.a = alpha ? 0 : 1;
            cam.backgroundColor = bg;
            cam.transform.position = Studio + target + new Vector3(0, 0, -dist);
            cam.transform.LookAt(Studio + target);
            light.enabled = true;
            cam.Render();
            light.enabled = false;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(256, 256, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            RenderTexture.active = prev;
            Object.DestroyImmediate(root.gameObject);
            return t;
        }

        // ---------------- the ready pictures ----------------

        static Material M(string h, float s = 0.45f, float m = 0) => Parts.M(h, s, m);

        static void Phone(Transform r)
        {
            var ph = Parts.Node("Phone", r, Vector3.zero, new Vector3(4, -16, -7));
            Parts.B(ph, Vector3.zero, new Vector3(1.15f, 2.3f, 0.13f), M("3D4A66", 0.85f, 0.55f));
            Parts.B(ph, new Vector3(0, 0, 0.0f), new Vector3(1.19f, 2.26f, 0.1f), M("9AA6BC", 0.9f, 0.8f));   // the metal frame
            Parts.B(ph, new Vector3(-0.22f, 0.72f, -0.08f), new Vector3(0.6f, 0.64f, 0.05f), M("2E3850", 0.9f, 0.5f));
            foreach (var p in new[] { new Vector2(-0.37f, 0.87f), new Vector2(-0.37f, 0.57f), new Vector2(-0.08f, 0.72f) })
            {
                Parts.Cy(ph, new Vector3(p.x, p.y, -0.11f), new Vector3(0.27f, 0.03f, 0.27f), M("C9D1DE", 0.9f, 0.9f), new Vector3(90, 0, 0));
                Parts.Cy(ph, new Vector3(p.x, p.y, -0.125f), new Vector3(0.2f, 0.03f, 0.2f), M("0B0E16", 0.97f, 0.2f), new Vector3(90, 0, 0));
                Parts.S(ph, new Vector3(p.x + 0.03f, p.y + 0.03f, -0.14f), 0.05f, Parts.G("7FA8FF", 1.2f));
            }
            Parts.S(ph, new Vector3(-0.08f, 0.95f, -0.11f), 0.07f, Parts.G("FFF3C0", 1.5f));
            var t = Prim.Text(ph, "18", new Vector3(0, -0.4f, -0.075f), 9, Color.white, false);
            t.fontStyle = FontStyles.Bold;
        }

        static void Hands(Transform r)
        {
            var skin = M("FFC08A", 0.35f);
            for (int s = -1; s <= 1; s += 2)
            {
                var h = Parts.Node("Hand", r, new Vector3(0.62f * s, -0.15f, 0), new Vector3(0, 0, -12 * s));
                Parts.Ls(h, Vector3.zero, new Vector3(0.78f, 0.86f, 0.32f), skin);
                for (int f = 0; f < 4; f++)
                {
                    float x = (-0.27f + f * 0.18f) * s;
                    float len = f == 1 || f == 2 ? 0.62f : 0.5f;
                    Parts.Ca(h, new Vector3(x, 0.4f + len * 0.42f, 0), new Vector3(0.15f, len * 0.5f, 0.15f), skin, new Vector3(0, 0, (f - 1.5f) * -6 * s));
                }
                Parts.Ca(h, new Vector3(0.46f * s, 0.02f, 0), new Vector3(0.16f, 0.26f, 0.16f), skin, new Vector3(0, 0, 50 * s));
                Parts.S(h, new Vector3(0, -0.52f, 0), new Vector3(0.62f, 0.3f, 0.36f), M("4A8CFF", 0.3f));   // a sleeve
            }
        }

        static void Portal(Transform r)
        {
            Parts.Ring(r, Vector3.zero, 1.05f, 0.16f, M("7A5BC0", 0.4f), new Vector3(90, 0, 0));
            Parts.Cy(r, new Vector3(0, 0, 0.02f), new Vector3(2.1f, 0.01f, 2.1f), Parts.G("9B4DFF", 1.4f), new Vector3(90, 0, 0));
            Parts.Cy(r, new Vector3(0, 0, -0.0f), new Vector3(1.4f, 0.01f, 1.4f), Parts.G("D58CFF", 1.6f), new Vector3(90, 0, 0));
            Parts.Cy(r, new Vector3(0, 0, -0.02f), new Vector3(0.7f, 0.01f, 0.7f), Parts.G("FFFFFF", 1.4f), new Vector3(90, 0, 0));
            var rng = new System.Random(4);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14, d = 1.3f + (float)rng.NextDouble() * 0.25f;
                Parts.S(r, new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, -0.1f), 0.07f + (float)rng.NextDouble() * 0.06f, Parts.G("FFE14D", 1.8f));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2 / 8;
                Parts.B(r, new Vector3(Mathf.Cos(a) * 1.05f, Mathf.Sin(a) * 1.05f, -0.12f), new Vector3(0.22f, 0.22f, 0.1f), M("5A3D99", 0.3f), new Vector3(0, 0, a * Mathf.Rad2Deg + 45));
            }
        }

        static void Naked(Transform r)
        {
            var l = new Look();
            foreach (var d in Catalog.Depts) l[d.id] = "";
            var m = ChubrikModel.Create("Naked", r, l, Layers.Preview);
            m.transform.localRotation = Quaternion.Euler(0, 200, 0);
        }

        static void Curtain(Transform r)
        {
            Parts.B(r, new Vector3(0, 0, 0.3f), new Vector3(2.4f, 2.4f, 0.05f), Parts.G("8FD8FF", 1.0f));   // the window behind
            Parts.B(r, new Vector3(0, 0, 0.27f), new Vector3(0.06f, 2.4f, 0.06f), M("FFFFFF"));
            Parts.B(r, new Vector3(0, 0, 0.27f), new Vector3(2.4f, 0.06f, 0.06f), M("FFFFFF"));
            Parts.Cy(r, new Vector3(0, 1.3f, 0), new Vector3(0.08f, 1.6f, 0.08f), M("C9A44A", 0.8f, 0.8f), new Vector3(0, 0, 90));
            var red = M("C4203E", 0.3f);
            var dark = M("8E1430", 0.3f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 6; i++)
                {
                    float x = s * (1.45f - i * 0.15f);
                    float h = 2.6f - Mathf.Abs(i - 2.5f) * 0.03f;
                    Parts.Ca(r, new Vector3(x, 0, -0.05f + (i % 2) * 0.05f), new Vector3(0.2f, h * 0.5f, 0.16f), i % 2 == 0 ? red : dark, new Vector3(0, 0, s * (i * 2.2f)));
                }
            for (int s = -1; s <= 1; s += 2) Parts.S(r, new Vector3(s * 1.2f, -0.2f, -0.2f), new Vector3(0.6f, 0.12f, 0.12f), M("FFD24A", 0.7f, 0.7f));
        }

        static void Coin(Transform r)
        {
            var c = Parts.Node("Coin", r, Vector3.zero, new Vector3(0, -22, 0));
            Parts.Cy(c, Vector3.zero, new Vector3(1.8f, 0.12f, 1.8f), M("FFC83A", 0.85f, 0.85f), new Vector3(90, 0, 0));
            Parts.Cy(c, new Vector3(0, 0, -0.07f), new Vector3(1.5f, 0.04f, 1.5f), M("FFB300", 0.85f, 0.8f), new Vector3(90, 0, 0));
            var t = Prim.Text(c, "Ч", new Vector3(0, -0.05f, -0.1f), 12, Parts.Hex("FFF1B8"), false);
            t.fontStyle = FontStyles.Bold;
            for (int i = 0; i < 4; i++) Parts.S(r, new Vector3(-1.1f + i * 0.75f, 1.1f - (i % 2) * 0.3f, -0.4f), 0.09f, Parts.G("FFFFFF", 2f));
        }

        static void Chest(Transform r)
        {
            var c = Parts.Node("Chest", r, Vector3.zero, new Vector3(12, -28, 0));
            var wood = M("A8622A", 0.3f); var gold = M("FFC83A", 0.85f, 0.85f);
            Parts.B(c, new Vector3(0, -0.35f, 0), new Vector3(1.8f, 0.9f, 1.1f), wood);
            Parts.Cy(c, new Vector3(0, 0.12f, 0.0f), new Vector3(1.1f, 0.9f, 1.1f), M("B86E30", 0.3f), new Vector3(0, 0, 90));
            Parts.B(c, new Vector3(0, -0.35f, -0.56f), new Vector3(1.82f, 0.12f, 0.04f), gold);
            foreach (float x in new[] { -0.75f, 0.75f }) Parts.B(c, new Vector3(x, -0.15f, -0.56f), new Vector3(0.14f, 1.3f, 0.05f), gold);
            Parts.B(c, new Vector3(0, -0.15f, -0.6f), new Vector3(0.3f, 0.36f, 0.08f), gold);
            Parts.S(c, new Vector3(0, -0.2f, -0.65f), 0.09f, M("2A1A08"));
            for (int i = 0; i < 6; i++) Parts.Cy(r, new Vector3(-0.9f + i * 0.36f, 0.75f + (i % 2) * 0.1f, -0.2f), new Vector3(0.28f, 0.03f, 0.28f), gold, new Vector3(70, i * 30, 0));
        }

        static void Egg(Transform r)
        {
            Parts.Ls(r, Vector3.zero, new Vector3(1.4f, 1.8f, 1.4f), M("FFF7E8", 0.5f));
            var cols = new[] { "FF5FA2", "5FD3FF", "6EDC3C", "FFC83A", "B266FF" };
            var rng = new System.Random(7);
            for (int i = 0; i < 16; i++)
            {
                float a = (float)rng.NextDouble() * 2.4f - 1.2f, y = (float)rng.NextDouble() * 1.4f - 0.7f;
                float k = Mathf.Sqrt(Mathf.Max(0.05f, 1 - (y / 0.9f) * (y / 0.9f)));
                var p = new Vector3(Mathf.Sin(a) * 0.7f * k, y, -Mathf.Cos(a) * 0.7f * k);
                Parts.S(r, p, 0.2f, M(cols[i % cols.Length], 0.4f));
            }
            Parts.Ring(r, new Vector3(0, 0.2f, 0), 0.7f, 0.05f, M("FF5FA2", 0.4f), new Vector3(0, 0, 0), new Vector3(1, 1, 1));
        }

        static void Ruins(Transform r)
        {
            var st = M("D9D2C4", 0.2f); var moss = M("6EBE4A", 0.2f);
            Parts.S(r, new Vector3(0, -1.0f, 0), new Vector3(2.8f, 0.7f, 1.6f), M("8A6A4A", 0.2f));
            Parts.B(r, new Vector3(0, -0.72f, 0), new Vector3(2.6f, 0.16f, 1.4f), moss);
            foreach (float x in new[] { -0.7f, 0.7f }) Parts.Cy(r, new Vector3(x, 0.05f, 0), new Vector3(0.36f, 0.75f, 0.36f), st);
            Parts.B(r, new Vector3(0, 0.88f, 0), new Vector3(1.9f, 0.26f, 0.48f), st, new Vector3(0, 0, -4));
            Parts.B(r, new Vector3(0.95f, -0.45f, -0.4f), new Vector3(0.4f, 0.3f, 0.4f), st, new Vector3(10, 30, 15));
            for (int i = 0; i < 3; i++) Parts.S(r, new Vector3(-1.2f + i * 1.2f, 1.25f + (i % 2) * 0.12f, 0.8f), new Vector3(0.9f, 0.35f, 0.3f), M("FFFFFF", 0.1f));
        }

        static void Snowman(Transform r)
        {
            var snow = M("FFFFFF", 0.3f); var coal = M("1C1C22");
            Parts.S(r, new Vector3(0, -0.85f, 0), 1.3f, snow);
            Parts.S(r, new Vector3(0, 0.05f, 0), 0.95f, snow);
            Parts.S(r, new Vector3(0, 0.78f, 0), 0.7f, snow);
            Parts.Cy(r, new Vector3(0, 1.22f, 0), new Vector3(0.62f, 0.03f, 0.62f), coal);
            Parts.Cy(r, new Vector3(0, 1.4f, 0), new Vector3(0.42f, 0.18f, 0.42f), coal);
            Parts.Cy(r, new Vector3(0, 1.27f, 0), new Vector3(0.44f, 0.04f, 0.44f), M("E53935"));
            foreach (float x in new[] { -0.13f, 0.13f }) Parts.S(r, new Vector3(x, 0.86f, -0.31f), 0.08f, coal);
            Parts.Cone(r, new Vector3(0, 0.76f, -0.4f), new Vector3(0.1f, 0.32f, 0.1f), M("FF8A1E"), new Vector3(-90, 0, 0));
            for (int i = 0; i < 3; i++) Parts.S(r, new Vector3(0, 0.25f - i * 0.2f, -0.46f), 0.08f, coal);
            Parts.B(r, new Vector3(0, 0.42f, -0.06f), new Vector3(0.85f, 0.14f, 0.82f), M("2E7DFF"));   // a scarf
            for (int s = -1; s <= 1; s += 2) Parts.Rod(r, new Vector3(0.45f * s, 0.15f, 0), new Vector3(0.95f * s, 0.55f, 0), 0.05f, M("6B4226"));
        }

        static void Ice(Transform r)
        {
            var ice = Parts.Glass("8FE3FF", 0.75f);
            Parts.Cone(r, new Vector3(0, -0.1f, 0), new Vector3(0.8f, 1.9f, 0.8f), Parts.G("9FE8FF", 1.0f), new Vector3(0, 0, 0));
            Parts.Cone(r, new Vector3(-0.65f, -0.5f, 0.1f), new Vector3(0.5f, 1.1f, 0.5f), ice, new Vector3(0, 0, 18));
            Parts.Cone(r, new Vector3(0.65f, -0.55f, 0.1f), new Vector3(0.45f, 1.0f, 0.45f), ice, new Vector3(0, 0, -20));
            Parts.S(r, new Vector3(0, -1.1f, 0), new Vector3(2.4f, 0.4f, 1.2f), M("FFFFFF", 0.5f));
            for (int i = 0; i < 10; i++) Parts.S(r, new Vector3(-1.3f + i * 0.3f, 1.1f - (i * 37 % 10) * 0.12f, -0.4f), 0.06f, Parts.G("FFFFFF", 2f));
        }

        static void Palm(Transform r)
        {
            var bark = M("9B6B3A", 0.2f);
            for (int i = 0; i < 7; i++) Parts.Cy(r, new Vector3(-0.3f + i * 0.06f, -1.4f + i * 0.33f, 0), new Vector3(0.34f - i * 0.02f, 0.17f, 0.34f - i * 0.02f), i % 2 == 0 ? bark : M("8A5C30", 0.2f), new Vector3(0, 0, -5));
            var leaf = M("3BBE4A", 0.3f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 360f / 7;
                var n = Parts.Node("Leaf", r, new Vector3(0.1f, 0.95f, 0), new Vector3(0, a, 0));
                Parts.S(n, new Vector3(0.62f, -0.12f, 0), new Vector3(1.35f, 0.08f, 0.42f), leaf, new Vector3(0, 0, -18));
            }
            foreach (var p in new[] { new Vector3(0, 0.78f, -0.18f), new Vector3(0.22f, 0.8f, -0.05f), new Vector3(-0.1f, 0.76f, 0.15f) }) Parts.S(r, p, 0.22f, M("6B4226", 0.4f));
            Parts.S(r, new Vector3(0, -1.55f, 0), new Vector3(2.6f, 0.4f, 1.4f), M("F5DC8A", 0.2f));
        }

        static void Pyramid(Transform r)
        {
            var sand = M("E8C26A", 0.2f);
            for (int i = 0; i < 5; i++) Parts.B(r, new Vector3(0, -1.0f + i * 0.42f, 0), new Vector3(2.4f - i * 0.48f, 0.42f, 2.4f - i * 0.48f), i % 2 == 0 ? sand : M("D9AE55", 0.2f), new Vector3(0, 45, 0));
            Parts.B(r, new Vector3(0, -0.62f, -1.2f), new Vector3(0.3f, 0.4f, 0.1f), M("3A2A12"));
            Parts.S(r, new Vector3(0.9f, 1.0f, 1f), 0.5f, Parts.G("FFE14D", 1.6f));
        }

        static void Crystals(Transform r)
        {
            var cols = new[] { "B266FF", "5FD3FF", "FF5FA2", "8F6BFF" };
            var rng = new System.Random(3);
            for (int i = 0; i < 7; i++)
            {
                float x = -0.9f + i * 0.3f, h = 0.8f + (float)rng.NextDouble() * 1.0f;
                Parts.B(r, new Vector3(x, -0.9f + h * 0.5f, (i % 2) * 0.3f), new Vector3(0.28f, h, 0.28f), Parts.G(cols[i % cols.Length], 1.3f), new Vector3(0, 45, (x) * -22));
            }
            Parts.S(r, new Vector3(0, -1.0f, 0), new Vector3(2.4f, 0.4f, 1.2f), M("3A2E4A", 0.2f));
        }

        static void Glitch(Transform r)
        {
            var rng = new System.Random(66);
            var cols = new[] { "FF00FF", "00FFFF", "FFFF00", "00FF66", "FF3355" };
            for (int i = 0; i < 26; i++)
            {
                var p = new Vector3((float)rng.NextDouble() * 2.6f - 1.3f, (float)rng.NextDouble() * 2.6f - 1.3f, (float)rng.NextDouble() * 0.6f);
                float s = 0.12f + (float)rng.NextDouble() * 0.4f;
                Parts.B(r, p, new Vector3(s * (1 + (float)rng.NextDouble() * 2), s, s), Parts.G(cols[i % cols.Length], 1.3f), new Vector3(0, 0, rng.Next(0, 4) * 90));
            }
            Prim.Text(r, "ERROR", new Vector3(0, 0, -0.5f), 8, Color.white).fontStyle = FontStyles.Bold;
        }

        static void N67(Transform r)
        {
            var t = Prim.Text(r, "67", new Vector3(0, -0.15f, 0), 22, Parts.Hex("FF3D7F"));
            t.fontStyle = FontStyles.Bold;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2 / 12;
                Parts.S(r, new Vector3(Mathf.Cos(a) * 1.35f, Mathf.Sin(a) * 1.35f, 0.3f), 0.16f, Parts.G(i % 2 == 0 ? "5FD3FF" : "6EDC3C", 1.5f));
            }
        }

        static void Robot(Transform r)
        {
            var body = M("C9D1DE", 0.8f, 0.6f);
            Parts.B(r, new Vector3(0, 0.1f, 0), new Vector3(1.6f, 1.3f, 1.2f), body, new Vector3(0, -12, 0));
            Parts.B(r, new Vector3(0, 0.1f, -0.55f), new Vector3(1.3f, 0.95f, 0.1f), M("12161F", 0.9f), new Vector3(0, -12, 0));
            foreach (float x in new[] { -0.32f, 0.32f }) Parts.S(r, new Vector3(x, 0.25f, -0.66f + x * 0.2f), new Vector3(0.32f, 0.32f, 0.05f), Parts.G("5FFFD0", 2f));
            Parts.B(r, new Vector3(0.02f, -0.15f, -0.66f), new Vector3(0.5f, 0.08f, 0.04f), Parts.G("FF5FA2", 2f), new Vector3(0, -12, 0));
            Parts.Cy(r, new Vector3(0, 0.95f, 0), new Vector3(0.06f, 0.25f, 0.06f), body);
            Parts.S(r, new Vector3(0, 1.25f, 0), 0.22f, Parts.G("FF3355", 2f));
            foreach (float x in new[] { -0.9f, 0.9f }) Parts.S(r, new Vector3(x, 0.1f, 0), new Vector3(0.22f, 0.5f, 0.5f), M("FF9C2A", 0.5f));
        }

        static void Crown(Transform r)
        {
            var gold = M("FFC83A", 0.9f, 0.9f);
            var c = Parts.Node("Crown", r, Vector3.zero, new Vector3(12, 0, 0));
            Parts.Lc(c, new Vector3(0, -0.4f, 0), new Vector3(1.9f, 0.32f, 1.9f), gold);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2 / 8;
                var p = new Vector3(Mathf.Sin(a) * 0.9f, 0.1f, -Mathf.Cos(a) * 0.9f);
                Parts.Cone(c, p, new Vector3(0.36f, 0.75f, 0.36f), gold);
                Parts.S(c, p + Vector3.up * 0.42f, 0.16f, M("FFFFFF", 0.9f));
                Parts.S(c, new Vector3(p.x, -0.4f, p.z) * 1.06f + new Vector3(0, 0, 0), 0.2f, Parts.G(i % 2 == 0 ? "FF3355" : "3DB2FF", 1.4f));
            }
        }

        static void Cup(Transform r)
        {
            var gold = M("FFC83A", 0.9f, 0.9f);
            Parts.B(r, new Vector3(0, -1.1f, 0), new Vector3(1.1f, 0.3f, 0.8f), M("3A2A12", 0.6f));
            Parts.Cy(r, new Vector3(0, -0.8f, 0), new Vector3(0.6f, 0.08f, 0.6f), gold);
            Parts.Cy(r, new Vector3(0, -0.5f, 0), new Vector3(0.18f, 0.28f, 0.18f), gold);
            Parts.Cone(r, new Vector3(0, 0.25f, 0), new Vector3(1.3f, 0.95f, 1.3f), gold, new Vector3(180, 0, 0));
            Parts.Cy(r, new Vector3(0, 0.72f, 0), new Vector3(1.32f, 0.05f, 1.32f), gold);
            for (int s = -1; s <= 1; s += 2) Parts.Ring(r, new Vector3(0.72f * s, 0.3f, 0), 0.28f, 0.06f, gold, new Vector3(90, 0, 0));
            var star = Prim.Text(r, "1", new Vector3(0, 0.25f, -0.62f), 7, Parts.Hex("FFFFFF"));
            star.fontStyle = FontStyles.Bold;
        }

        // ---------------- a puffy 3D heart (podhat picture, the slot next to the nickname, the walking heart) ----------------

        static Mesh heartMesh;
        public static Mesh HeartMesh()
        {
            if (heartMesh != null) return heartMesh;
            const int N = 72, K = 9;
            var outline = new Vector2[N];
            for (int i = 0; i < N; i++)
            {
                float t = i * Mathf.PI * 2 / N;
                float x = 16 * Mathf.Pow(Mathf.Sin(t), 3);
                float y = 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
                outline[i] = new Vector2(x, y + 2.5f) / 34f;
            }
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                float sz = side == 0 ? -1 : 1;
                int baseIdx = v.Count;
                v.Add(new Vector3(0, 0, sz * 0.24f));
                for (int k = 1; k <= K; k++)
                {
                    float f = (float)k / K;
                    float z = sz * 0.24f * Mathf.Sqrt(Mathf.Max(0, 1 - f * f));
                    for (int i = 0; i < N; i++) v.Add(new Vector3(outline[i].x * f, outline[i].y * f, z));
                }
                for (int i = 0; i < N; i++)
                {
                    int a = baseIdx + 1 + i, b = baseIdx + 1 + (i + 1) % N;
                    if (side == 0) { tri.Add(baseIdx); tri.Add(b); tri.Add(a); } else { tri.Add(baseIdx); tri.Add(a); tri.Add(b); }
                }
                for (int k = 1; k < K; k++)
                    for (int i = 0; i < N; i++)
                    {
                        int a = baseIdx + 1 + (k - 1) * N + i, b = baseIdx + 1 + (k - 1) * N + (i + 1) % N;
                        int c = a + N, d = b + N;
                        if (side == 0) { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(c); tri.Add(b); tri.Add(d); }
                        else { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(c); tri.Add(d); tri.Add(b); }
                    }
            }
            heartMesh = new Mesh { name = "PuffyHeart" };
            heartMesh.SetVertices(v); heartMesh.SetTriangles(tri, 0);
            heartMesh.RecalculateNormals(); heartMesh.RecalculateBounds();
            return heartMesh;
        }

        public static GameObject HeartPart(Transform r, Vector3 pos, float size, Material m, Vector3 euler)
            => Parts.Msh(HeartMesh(), r, pos, Vector3.one * size, m, euler);

        static Texture2D heartFull, heartEmpty;
        /// <summary>The red 3D heart (transparent around).</summary>
        public static Texture2D HeartFull => heartFull ? heartFull : heartFull = Render(r => HeartPart(r, Vector3.zero, 2.3f, Parts.M("FF2D55", 0.85f), new Vector3(0, -12, 0)), Color.white, Vector3.zero, 4.4f, true);
        /// <summary>The empty place for a heart: a pale see-through 3D heart.</summary>
        public static Texture2D HeartEmpty => heartEmpty ? heartEmpty : heartEmpty = Render(r =>
        {
            HeartPart(r, Vector3.zero, 2.3f, Parts.M("E9EEF7", 0.6f), new Vector3(0, -12, 0));
            HeartPart(r, new Vector3(0, 0, -0.12f), 1.7f, Parts.M("B9C3D6", 0.3f), new Vector3(0, -12, 0));
        }, Color.white, Vector3.zero, 4.4f, true);

        // ---------------- choosing ----------------

        public static void Set(string code)
        {
            Save.P.podhat = code ?? "";
            Save.Write();
            Online.I?.HelloSoon();
        }

        /// <summary>A picture (any size) becomes our podhat: the middle square, 128×128, JPG.</summary>
        public static bool SetFromImage(Texture2D src)
        {
            if (src == null) return false;
            var bytes = Square(src, 128).EncodeToJPG(80);
            var hash = Hash(bytes);
            Directory.CreateDirectory(PodhatDir);
            File.WriteAllBytes(CustomPath(hash), bytes);
            cache.Remove("c:" + hash);
            Set("c:" + hash);
            WebBridge.SyncFiles();
            return true;
        }

        public static Texture2D Square(Texture2D src, int size)
        {
            int s = Mathf.Min(src.width, src.height);
            var tmp = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            float sx = (float)s / src.width, sy = (float)s / src.height;
            Graphics.Blit(src, tmp, new Vector2(sx, sy), new Vector2((1 - sx) / 2, (1 - sy) / 2));
            var prev = RenderTexture.active;
            RenderTexture.active = tmp;
            var t = new Texture2D(size, size, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);
            return t;
        }

        static string Hash(byte[] b)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                var h = md5.ComputeHash(b);
                return BitConverter.ToString(h, 0, 6).Replace("-", "").ToLowerInvariant();
            }
        }

        // ---------------- over the internet ----------------

        static readonly Dictionary<string, float> asked = new Dictionary<string, float>();
        static float answeredAt = -9;

        /// <summary>The picture of another player's podhat; asks them for their own photo if we don't have it yet.</summary>
        public static Texture TexOf(Online.Peer peer)
        {
            var code = peer.podhat;
            if (string.IsNullOrEmpty(code)) return null;
            var t = Tex(code, peer.look);
            if (t == null && code.StartsWith("c:") && Online.I != null)
            {
                if (!asked.TryGetValue(code, out var at) || Time.unscaledTime - at > 8f)
                {
                    asked[code] = Time.unscaledTime;
                    Online.I.Send($"PQ|{Online.I.Id}|{peer.id}|{code.Substring(2)}");
                }
            }
            return t;
        }

        /// <summary>PQ (someone wants our photo) / PH (a photo came).</summary>
        public static void OnNet(string[] f)
        {
            var on = Online.I;
            if (on == null) return;
            if (f[0] == "PQ" && f.Length >= 4 && f[2] == on.Id && Mine == "c:" + f[3])
            {
                if (Time.unscaledTime - answeredAt < 2f) return;
                answeredAt = Time.unscaledTime;
                var path = CustomPath(f[3]);
                if (File.Exists(path)) on.Send($"PH|{on.Id}|{f[3]}|{Convert.ToBase64String(File.ReadAllBytes(path))}");
            }
            else if (f[0] == "PH" && f.Length >= 4)
            {
                var hash = f[2];
                if (hash.Length != 12 || cache.ContainsKey("c:" + hash)) return;
                try
                {
                    var bytes = Convert.FromBase64String(f[3]);
                    if (bytes.Length > 60000 || Hash(bytes) != hash) return;
                    var t = Load(bytes);
                    if (t == null) return;
                    cache["c:" + hash] = t;
                    Directory.CreateDirectory(PodhatDir);
                    File.WriteAllBytes(CustomPath(hash), bytes);
                }
                catch (Exception e) { Debug.Log("[Podhat] " + e.Message); }
            }
        }

        // ---------------- photos taken in Чубрик ----------------

        public static List<string> Photos()
        {
            var list = new List<string>();
            try { if (Directory.Exists(PhotosDir)) list.AddRange(Directory.GetFiles(PhotosDir, "*.jpg")); } catch { }
            list.Sort((a, b) => string.CompareOrdinal(b, a));   // the newest first
            return list;
        }

        public static Texture2D PhotoTex(string path)
        {
            if (photoTex.TryGetValue(path, out var t) && t) return t;
            try { t = Load(File.ReadAllBytes(path)); } catch { t = null; }
            if (t) photoTex[path] = t;
            return t;
        }

        static Runner runner;
        static Runner R { get { if (runner == null) { var g = new GameObject("PodhatBridge"); Object.DontDestroyOnLoad(g); runner = g.AddComponent<Runner>(); } return runner; } }

        /// <summary>«ФОТО»: a picture of the screen without the buttons, kept in «Подхаты → Мои фото».</summary>
        public static void TakePhoto(Action<string> done = null) => R.StartCoroutine(Shoot(done));
        public static string LastPhoto;

        static IEnumerator Shoot(Action<string> done)
        {
            var canvas = UIRoot.Canvas;
            bool was = canvas != null && canvas.enabled;
            if (canvas) canvas.enabled = false;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (canvas) canvas.enabled = was;
            string path = null;
            try
            {
                Directory.CreateDirectory(PhotosDir);
                path = Path.Combine(PhotosDir, "chubrik_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jpg");
                var rgb = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false);
                rgb.SetPixels32(tex.GetPixels32());
                rgb.Apply();
                File.WriteAllBytes(path, rgb.EncodeToJPG(88));
                Object.Destroy(rgb);
                var all = Photos();
                for (int i = 60; i < all.Count; i++) { try { File.Delete(all[i]); } catch { } }
                WebBridge.SyncFiles();
                LastPhoto = path;
            }
            catch (Exception e) { Debug.LogWarning("[Podhat] photo: " + e.Message); path = null; }
            Object.Destroy(tex);
            Hud.Flash(new Color(1, 1, 1, 0.85f));
            AudioFx.Play("click");
            if (path != null) Hud.Toast("Фото в Галерее Чубрика! «Меню → Подхаты»: можно в подхат или в галерею телефона", UIKit.Lime);
            done?.Invoke(path);
        }

        /// <summary>Puts a Чубрик photo into the phone's gallery (in the browser: downloads it).</summary>
        public static void ToGallery(string path)
        {
            bool ok = false;
            var name = Path.GetFileName(path);
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var g = new AndroidJavaClass("kz.chubrik.gallery.ChubrikGallery"))
                    ok = g.CallStatic<bool>("saveToGallery", act, path, name);
#else
                if (WebBridge.IsWeb) { WebBridge.Download(name, File.ReadAllBytes(path)); ok = true; }
                else
                {
                    var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Chubrik");
                    Directory.CreateDirectory(dir);
                    File.Copy(path, Path.Combine(dir, name), true);
                    ok = true;
                }
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Podhat] gallery: " + e.Message); }
            AudioFx.Play(ok ? "buy" : "error");
            Hud.Toast(ok ? "Фото сохранено в галерею (альбом Chubrik)" : "Не получилось сохранить в галерею", ok ? UIKit.Lime : UIKit.Orange);
        }

        /// <summary>A picture from the phone's gallery becomes the podhat.</summary>
        public static void FromGallery()
        {
            var r = R;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var outPath = Path.Combine(Application.temporaryCachePath, "picked.jpg");
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var g = new AndroidJavaClass("kz.chubrik.gallery.ChubrikGallery"))
                    g.CallStatic("pick", act, r.gameObject.name, "OnPicked", outPath);
            }
            catch (Exception e) { Debug.LogWarning("[Podhat] pick: " + e.Message); Hud.Toast("Галерея не открылась", UIKit.Orange); }
#else
            if (WebBridge.IsWeb) WebBridge.PickImage(r.gameObject.name, "OnPicked");
            else Hud.Toast("Выбрать из галереи можно на телефоне или в браузере", UIKit.Orange);
#endif
        }

        class Runner : MonoBehaviour
        {
            /// <summary>The picker's answer: a file path, «b64:…» (browser) or "" (nothing chosen).</summary>
            public void OnPicked(string v)
            {
                if (string.IsNullOrEmpty(v)) return;
                byte[] bytes = null;
                try { bytes = v.StartsWith("b64:") ? Convert.FromBase64String(v.Substring(4)) : File.ReadAllBytes(v); } catch { }
                var t = bytes != null ? Load(bytes) : null;
                if (t == null) { AudioFx.Play("error"); Hud.Toast("Эту картинку не получилось открыть", UIKit.Orange); return; }
                // it goes into the Чубрик gallery too
                try
                {
                    Directory.CreateDirectory(PhotosDir);
                    File.WriteAllBytes(Path.Combine(PhotosDir, "chubrik_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_g.jpg"), t.EncodeToJPG(88));
                }
                catch { }
                SetFromImage(t);
                Object.Destroy(t);
                AudioFx.Play("magic");
                Hud.Toast("Подхат поставлен!", UIKit.Lime);
                if (UIRoot.Open != null) Window.Refresh();
            }
        }

        // ---------------- UI ----------------

        /// <summary>A square with the podhat (or «игрок не поставил подхат») inside <paramref name="parent"/>.</summary>
        public static RawImage Square(Transform parent, Texture tex, Vector2 anchor, Vector2 pos, float size, string emptyText = "Игрок не поставил подхат")
        {
            var frame = UIKit.Img(parent, UIKit.White, UIKit.Hex("1A2340"), "Podhat");
            UIKit.Place(frame.rectTransform, anchor, anchor, pos, new Vector2(size, size));
            var raw = new GameObject("Pic", typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(frame.transform, false);
            raw.raycastTarget = false;
            UIKit.Fill(raw.rectTransform, 4, 4, 4, 4);
            if (tex != null) raw.texture = tex;
            else
            {
                raw.color = UIKit.Hex("2B3555");
                var t = UIKit.Txt(frame.transform, emptyText, size * 0.12f, UIKit.Muted, TextAlignmentOptions.Center, false);
                UIKit.Fill(t.rectTransform, 10, 10, 10, 10);
                t.enableAutoSizing = true; t.fontSizeMin = 12; t.fontSizeMax = Mathf.Max(14, size * 0.12f);
            }
            return raw;
        }

        /// <summary>«Твой подхат» row (Settings, Игроки онлайн).</summary>
        public static void SelfRow(Window w)
        {
            var row = w.Row("Твой подхат: " + NameOf(Mine), "Картинка в квадратике рядом с твоим ником", "ПОМЕНЯТЬ", UIKit.Pink, Open);
            var bg = row.Bg.transform.parent;
            foreach (Transform c in bg) if (c.GetComponent<TextMeshProUGUI>() != null) { var rt = (RectTransform)c; rt.offsetMin = new Vector2(rt.offsetMin.x + 96, rt.offsetMin.y); }
            Square(bg, Tex(Mine), new Vector2(0, 0.5f), new Vector2(12 + 44, 0), 88, "нет");
            var sq = bg.Find("Podhat") as RectTransform;
            if (sq) { sq.pivot = new Vector2(0.5f, 0.5f); sq.anchoredPosition = new Vector2(60, 0); }
        }

        public static void Open()
        {
            Window.Show("ПОДХАТЫ", Fill, 1180, 800);
        }

        static void Fill(Window w)
        {
            w.Text("Подхат — картинка в квадратике рядом с твоим ником. Её видят все в «Игроки онлайн».", 24, UIKit.Muted);
            // the current one, big
            var top = UIKit.Img(w.Content, UIKit.Glass, Color.white, "Current");
            top.gameObject.AddComponent<LayoutElement>().minHeight = 200;
            Square(top.transform, Tex(Mine), new Vector2(0, 0.5f), new Vector2(18, 0), 172, "Подхат не поставлен");
            var sq = top.transform.Find("Podhat") as RectTransform; if (sq) sq.pivot = new Vector2(0, 0.5f);
            var nick = UIKit.Txt(top.transform, Online.Nick, 34, UIKit.Gold, TextAlignmentOptions.TopLeft, false);
            UIKit.Place(nick.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(212, -24), new Vector2(560, 50));
            var what = UIKit.Txt(top.transform, string.IsNullOrEmpty(Mine) ? "Подхат не поставлен — у ника пустой квадратик" : "Подхат: " + NameOf(Mine), 24, Color.white, TextAlignmentOptions.TopLeft, false);
            UIKit.Place(what.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(212, -80), new Vector2(560, 40));
            if (!string.IsNullOrEmpty(Mine))
            {
                var off = UIKit.Button(top.transform, "УБРАТЬ", UIKit.Red, () => { Set(""); Hud.Toast("Подхат убран", UIKit.Orange); Window.Refresh(); }, 24);
                UIKit.Place(off.Bg.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(220, 72));
            }
            w.Row("Галерея телефона", "Выбери любую картинку или фото, которое есть на самом телефоне", "ОТКРЫТЬ", UIKit.Blue, FromGallery);
            w.Row("Сфоткать в Чубрике", "Кнопка «ФОТО» вверху экрана делает снимок игры", "ФОТКАТЬ", UIKit.Green, () => { Window.Close(); Menus.LockCursor(); R.StartCoroutine(Later(0.35f, () => TakePhoto())); });

            // photos taken in the game
            var photos = Photos();
            w.Text(photos.Count > 0 ? $"Галерея Чубрика ({photos.Count}) — нажми на фото, чтобы поставить в подхат" : "Галерея Чубрика: пока пусто. Нажми «ФОТО» в игре — снимок появится здесь.", 28, UIKit.Gold);
            if (photos.Count > 0)
            {
                var grid = Grid(w, new Vector2(204, 152), 5);
                foreach (var path in photos)
                {
                    var p = path;
                    var tile = UIKit.Img(grid, UIKit.Btn, Color.white, "Photo", true);
                    var b = tile.gameObject.AddComponent<UIButton>(); b.Bg = tile; b.OnClick = () => PhotoWindow(p);
                    var raw = new GameObject("Pic", typeof(RectTransform)).AddComponent<RawImage>();
                    raw.transform.SetParent(tile.transform, false); raw.raycastTarget = false;
                    UIKit.Fill(raw.rectTransform, 6, 6, 6, 6);
                    var t = PhotoTex(p);
                    if (t) { raw.texture = t; raw.uvRect = Fit(t, 196f / 144f); }
                }
            }

            // the ready ones
            w.Text("Готовые подхаты", 28, UIKit.Gold);
            var g2 = Grid(w, new Vector2(204, 262), 5);
            foreach (var pr in All)
            {
                var p = pr;
                bool open = p.open(), on = Mine == "p:" + p.id;
                var tile = UIKit.Img(g2, UIKit.Btn, on ? UIKit.Gold : Color.white, "Preset", true);
                var b = tile.gameObject.AddComponent<UIButton>(); b.Bg = tile;
                b.OnClick = () =>
                {
                    if (!p.open()) { AudioFx.Play("error"); Hud.Toast(p.lockText, UIKit.Orange); return; }
                    Set("p:" + p.id); AudioFx.Play("buy"); Hud.Toast("Подхат «" + p.name + "» поставлен!", UIKit.Lime); Window.Refresh();
                };
                var raw = new GameObject("Pic", typeof(RectTransform)).AddComponent<RawImage>();
                raw.transform.SetParent(tile.transform, false); raw.raycastTarget = false;
                UIKit.Place(raw.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(186, 186));
                raw.texture = Tex("p:" + p.id);
                if (!open) raw.color = new Color(0.3f, 0.3f, 0.35f);
                var name = UIKit.Txt(tile.transform, p.name, 20, on ? UIKit.Ink : Color.white, TextAlignmentOptions.Center, !on);
                UIKit.Place(name.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(194, 60));
                name.enableAutoSizing = true; name.fontSizeMin = 13; name.fontSizeMax = 20;
                if (!open)
                {
                    name.text = p.name;
                    var lk = UIKit.Txt(raw.transform, p.lockText, 18, Color.white, TextAlignmentOptions.Center);
                    UIKit.Fill(lk.rectTransform, 8, 8, 8, 8);
                    lk.enableAutoSizing = true; lk.fontSizeMin = 12; lk.fontSizeMax = 20;
                }
            }
            w.Footer.text = "Подхаты открываются, когда открываешь новые миры";
        }

        static IEnumerator Later(float t, Action a) { yield return new WaitForSecondsRealtime(t); a(); }

        static Transform Grid(Window w, Vector2 cell, int cols)
        {
            var grid = UIKit.Rect("Grid", w.Content);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = cell; gl.spacing = new Vector2(12, 12); gl.padding = new RectOffset(4, 4, 4, 4);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols;
            return grid;
        }

        /// <summary>The middle part of a picture that fills a frame of this width/height.</summary>
        public static Rect Fit(Texture t, float aspect)
        {
            float ta = (float)t.width / t.height;
            if (ta > aspect) { float w = aspect / ta; return new Rect((1 - w) / 2, 0, w, 1); }
            float h = ta / aspect; return new Rect(0, (1 - h) / 2, 1, h);
        }

        static void PhotoWindow(string path)
        {
            Window.Show("ФОТО", w =>
            {
                var t = PhotoTex(path);
                var holder = UIKit.Rect("Big", w.Content);
                holder.gameObject.AddComponent<LayoutElement>().minHeight = 420;
                var raw = new GameObject("Pic", typeof(RectTransform)).AddComponent<RawImage>();
                raw.transform.SetParent(holder, false);
                float a = t ? (float)t.width / t.height : 16f / 9f;
                float h = 410, wd = Mathf.Min(1000, h * a); h = wd / a;
                UIKit.Place(raw.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(wd, h));
                raw.texture = t;
                w.Row("Поставить в подхат", "В квадратик пойдёт середина фото", "В ПОДХАТ", UIKit.Pink, () =>
                {
                    if (SetFromImage(t)) { AudioFx.Play("magic"); Hud.Toast("Подхат поставлен!", UIKit.Lime); Open(); }
                });
                w.Row("Сохранить в галерею телефона", WebBridge.IsWeb ? "Фото скачается на устройство" : "Фото появится в галерее телефона, альбом Chubrik", "НА ТЕЛЕФОН", UIKit.Green, () => ToGallery(path));
                w.Row("Удалить из Галереи Чубрика", null, "УДАЛИТЬ", UIKit.Red, () =>
                {
                    try { File.Delete(path); } catch { }
                    if (photoTex.TryGetValue(path, out var pt) && pt) Object.Destroy(pt);
                    photoTex.Remove(path);
                    WebBridge.SyncFiles();
                    Hud.Toast("Фото удалено", UIKit.Orange);
                    Open();
                });
                w.Row("Назад", null, "НАЗАД", UIKit.Blue, Open);
            }, 1100, 800);
        }

        /// <summary>Tests: a fake «gallery» answer.</summary>
        public static void TestPicked(string v) => R.OnPicked(v);
        public static void ResetStatics() { asked.Clear(); }
    }
}
