using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Chubrik.Parts;

namespace Chubrik
{
    /// <summary>
    /// 29.11 «Чубрик-Сити» (promo «GTA 6»): our own big sunny city far from the lobby — a grid of streets with tall
    /// houses, a beach with palms, traffic driving its rings, parked cars you get into with B and drive. Delivery jobs
    /// for coins with a mini-map, and if you keep crashing into cars the wanted stars come up and a police car chases
    /// you (kind: it only catches you, no shooting). It is our own city — nothing of another game is copied.
    /// </summary>
    public static class City
    {
        public static readonly Vector3 O = new Vector3(6000, 20, 0);
        const int N = 5;                      // blocks per side
        const float Road = 12, Pitch = 46;    // road width, block + road
        public static readonly float Size = N * Pitch + Road;   // 242 m
        static float Half => Size / 2;
        public const float Lane = 2.6f, Park = 4.9f;

        public static bool Active { get; private set; }
        public static Transform Root;
        public static Car Driving;
        public static readonly List<Car> Cars = new List<Car>();
        public static readonly List<Car> Traffic = new List<Car>();
        public static Car Police;
        public static int Stars, Deliveries, Crashes, Caught;
        /// <summary>For the autotest's photos: when set, the camera stands here and looks at <see cref="ShotLook"/>.</summary>
        public static Vector3? ShotCam; public static Vector3 ShotLook;

        static Vector3 backPos, backSafe, backCheck; static float backYaw, backWater;
        static GameObject hud;
        static TextMeshProUGUI infoTxt, starsTxt, jobTxt, carBtnTxt;
        static RectTransform mapRoot, meDot, jobDot, copDot;
        static Vector3 job; static float jobUntil = -1, jobPay;
        static GameObject jobMarker;
        static float starCd, farFor, nearFor, camYaw;
        static bool hornWas;
        static float fogS = 90, fogE = 260;

        internal static void ResetStatics()
        {
            Active = false; Root = null; Driving = null; Police = null; hud = null; jobMarker = null;
            Cars.Clear(); Traffic.Clear(); lights.Clear(); Stars = 0; Deliveries = 0; Crashes = 0; Caught = 0; ShotCam = null; jobUntil = -1;
        }

        // ---------------- the grid ----------------

        /// <summary>The centre line of road i (0..N), along x or z.</summary>
        public static float Line(int i) => -Half + Road / 2 + i * Pitch;
        static Vector3 W(float x, float z, float y = 0) => O + new Vector3(x, y, z);
        /// <summary>Is the local point on a block (not on a road)?</summary>
        static bool OnBlock(float x, float z, out Rect r)
        {
            r = default;
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    var b = BlockRect(i, j);
                    if (b.Contains(new Vector2(x, z))) { r = b; return true; }
                }
            return false;
        }
        static Rect BlockRect(int i, int j)
        {
            float x0 = Line(i) + Road / 2, z0 = Line(j) + Road / 2;
            return new Rect(x0, z0, Pitch - Road, Pitch - Road);
        }

        // ---------------- enter / leave ----------------

        public static void Enter()
        {
            var pl = PlayerCtl.I;
            if (pl == null || Active) return;
            Window.Close();
            Build();
            backPos = pl.transform.position; backYaw = pl.yaw; backWater = pl.WaterY; backSafe = pl.SafePos; backCheck = pl.Checkpoint;
            Active = true;
            fogS = RenderSettings.fogStartDistance; fogE = RenderSettings.fogEndDistance;
            RenderSettings.fogStartDistance = 220; RenderSettings.fogEndDistance = 700;   // a big city: see far
            var spawn = W(Line(2) + Park + 2.5f, Line(0) + 10, 0.3f);
            pl.Teleport(spawn, 0);
            pl.yaw = 0; pl.pitch = 14;
            pl.WaterY = O.y - 30; pl.SafePos = pl.Checkpoint = spawn;
            AudioFx.Play("portal");
            Effects.Emit("confetti", spawn + Vector3.up * 2, 50, 1f, Vector3.up * 4);
            ShowHud(true);
            NewJob();
            Hud.Toast("Добро пожаловать в Чубрик-Сити! Подойди к машине и нажми B — поехали", UIKit.Gold);
        }

        public static void Leave()
        {
            var pl = PlayerCtl.I;
            if (Driving) GetOut(pl, true);
            Active = false;
            RenderSettings.fogStartDistance = fogS; RenderSettings.fogEndDistance = fogE;
            ShowHud(false);
            SetStars(0);
            if (Police) { Object.Destroy(Police.gameObject); Police = null; }
            if (jobMarker) jobMarker.SetActive(false);
            jobUntil = -1;
            if (pl == null) return;
            pl.Teleport(backPos + Vector3.up * 0.2f, backYaw);
            pl.WaterY = backWater; pl.SafePos = backSafe; pl.Checkpoint = backCheck;
            AudioFx.Play("portal");
        }

        // ---------------- building ----------------

        static void Build()
        {
            if (Root != null) { Root.gameObject.SetActive(true); return; }
            Root = new GameObject("City").transform;
            Parts.Layer = Layers.World;
            var rng = new System.Random(2026);
            float R() => (float)rng.NextDouble();
            var asphalt = Mats.Tex(Tex.Asphalt(), Color.white, 0.15f); asphalt.mainTextureScale = new Vector2(Size / 8, Size / 8);
            var walk = Mats.Tex(Tex.Concrete(), Hex("D8D4CC"), 0.1f); walk.mainTextureScale = new Vector2(8, 8);
            var grass = Mats.Tex(Tex.Grass(), Color.white, 0.1f); grass.mainTextureScale = new Vector2(6, 6);
            var sand = Mats.Tex(Tex.Sand(), Color.white, 0.05f); sand.mainTextureScale = new Vector2(30, 4);
            var white = M("F2F2F2", 0.2f); var yellow = M("FFC83A", 0.2f);
            // the ground (asphalt everywhere) and the beach + the sea on the south side
            Lobby.Solid(PrimitiveType.Cube, O + new Vector3(0, -0.5f, 0), new Vector3(Size + 4, 1, Size + 4), asphalt, default, Root);
            Lobby.Solid(PrimitiveType.Cube, O + new Vector3(0, -0.45f, -Half - 14), new Vector3(Size + 60, 1, 24), sand, default, Root);
            var sea = Prim.Make(PrimitiveType.Cube, Root, O + new Vector3(0, -0.6f, -Half - 140), new Vector3(Size + 900, 0.2f, 232), Mats.Lit(Hex("2E9BD6"), 0.85f), "Sea", Layers.World);
            Prim.Make(PrimitiveType.Cube, Root, O + new Vector3(0, -0.7f, 0), new Vector3(Size + 900, 0.2f, Size + 900), Mats.Lit(Hex("2E9BD6"), 0.85f), "SeaFar", Layers.World);
            // invisible walls round the city and the beach
            foreach (var (c, s) in new[] { (new Vector3(0, 6, Half + 1), new Vector3(Size + 4, 14, 1)), (new Vector3(0, 6, -Half - 27), new Vector3(Size + 60, 14, 1)),
                                           (new Vector3(Half + 1, 6, -12), new Vector3(1, 14, Size + 30)), (new Vector3(-Half - 1, 6, -12), new Vector3(1, 14, Size + 30)) })
            {
                var b = Prim.Make(PrimitiveType.Cube, Root, O + c, s, null, "CityWall", Layers.World);
                b.GetComponent<MeshRenderer>().enabled = false; b.AddComponent<BoxCollider>();
            }
            // road markings: a yellow middle line along every road, white stop lines near the crossings
            for (int i = 0; i <= N; i++)
            {
                float l = Line(i);
                B(Root, O + new Vector3(l, 0.015f, 0), new Vector3(0.25f, 0.02f, Size), yellow);
                B(Root, O + new Vector3(0, 0.016f, l), new Vector3(Size, 0.02f, 0.25f), yellow);
                for (int j = 0; j < N; j++)
                {
                    float m = Line(j) + Pitch / 2;
                    for (int d = -3; d <= 3; d++)
                    {
                        if (d == 0) continue;
                        B(Root, O + new Vector3(l + d * 0.6f * 1.5f, 0.017f, Line(j) + Road / 2 + 1.2f), new Vector3(0.5f, 0.02f, 2f), white);   // a zebra
                    }
                    { B(Root, O + new Vector3(l - 3.9f, 0.017f, m), new Vector3(0.14f, 0.02f, Pitch - Road - 6), white); B(Root, O + new Vector3(l + 3.9f, 0.017f, m), new Vector3(0.14f, 0.02f, Pitch - Road - 6), white);
                      B(Root, O + new Vector3(m, 0.017f, l - 3.9f), new Vector3(Pitch - Road - 6, 0.02f, 0.14f), white); B(Root, O + new Vector3(m, 0.017f, l + 3.9f), new Vector3(Pitch - Road - 6, 0.02f, 0.14f), white); }
                }
            }
            // the blocks
            string[] walls = { "E8D9C4", "F2B880", "BFD7EA", "E6A57E", "D9D9D9", "F6E3A1", "C9B6E4", "A8D5BA", "F4C2C2", "9FB7C9" };
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    var r = BlockRect(i, j);
                    var c = W(r.center.x, r.center.y);
                    Lobby.Solid(PrimitiveType.Cube, c + new Vector3(0, 0.12f, 0), new Vector3(r.width, 0.25f, r.height), walk, default, Root);
                    bool park = (i == 2 && j == 2) || (i == 0 && j == 3) || (i == 4 && j == 1);
                    if (park) { ParkBlock(c, r.width - 4, grass, rng); continue; }
                    // 2×2 houses (sometimes one big tower)
                    float inner = r.width - 5;
                    bool tower = R() < 0.25f;
                    int n = tower ? 1 : 2;
                    float cell = inner / n;
                    for (int a = 0; a < n; a++)
                        for (int b = 0; b < n; b++)
                        {
                            var p = c + new Vector3(-inner / 2 + cell * (a + 0.5f), 0.25f, -inner / 2 + cell * (b + 0.5f));
                            float w = cell - 2 - R() * 2, d = cell - 2 - R() * 2;
                            float h = tower ? 40 + R() * 30 : (j == 0 ? 6 + R() * 6 : 10 + R() * 26);
                            House(p, w, h, d, walls[rng.Next(walls.Length)], rng);
                        }
                    // corner lamps and trees on the pavement
                    foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                        Lamp(c + new Vector3(sx * (r.width / 2 - 0.8f), 0.25f, sz * (r.height / 2 - 0.8f)));
                }
            // traffic lights at the crossings (one pole per crossing corner, the inside ones)
            for (int i = 1; i < N; i++)
                for (int j = 1; j < N; j++)
                    TrafficLight(W(Line(i) + Road / 2 + 0.6f, Line(j) - Road / 2 - 0.6f, 0.25f));
            // palms on the beach and some umbrellas
            for (int k = 0; k < 18; k++)
            {
                var p = W(-Half + 8 + k * (Size - 16) / 17f, -Half - 8 - R() * 8);
                if (k % 3 == 1) Umbrella(p + new Vector3(2, 0, -3), k); else Palm(p, 7 + R() * 3);
            }
            // parked cars on the kerbs (these you can drive) and the traffic
            string[] cols = { "E53935", "1E88E5", "FDD835", "43A047", "FB8C00", "8E24AA", "212121", "ECEFF1", "00ACC1", "F06292" };
            var spots = new List<(Vector3 p, float yaw)>();
            for (int i = 0; i <= N; i++)
                for (int j = 0; j < N; j++)
                {
                    float m = Line(j) + Pitch / 2;
                    spots.Add((W(Line(i) + Park, m + 6), 0)); spots.Add((W(Line(i) - Park, m - 6), 180));
                    spots.Add((W(m - 6, Line(i) + Park), 90)); spots.Add((W(m + 6, Line(i) - Park), 270));
                }
            for (int k = 0; k < spots.Count; k++)
            {
                if (rng.NextDouble() > 0.33) continue;
                var s = spots[k];
                var kind = rng.NextDouble() < 0.18 ? Car.Kind.Sport : rng.NextDouble() < 0.15 ? Car.Kind.Van : Car.Kind.Sedan;
                var car = Car.Make(Root, kind, cols[rng.Next(cols.Length)], s.p, s.yaw);
                Cars.Add(car);
            }
            // a shiny gold sports car right by the spawn
            Cars.Add(Car.Make(Root, Car.Kind.Sport, "FFC83A", W(Line(2) + Park, Line(0) + 16), 0));
            // traffic: cars driving the rings round the blocks (counter-clockwise = outer lane, clockwise = inner)
            for (int k = 0; k < 14; k++)
            {
                int i0 = rng.Next(0, N), j0 = rng.Next(0, N);
                int i1 = Mathf.Min(N, i0 + 1 + rng.Next(0, 3)), j1 = Mathf.Min(N, j0 + 1 + rng.Next(0, 3));
                bool ccw = rng.NextDouble() < 0.5;
                float e = ccw ? Lane : -Lane;
                float x0 = Line(i0) - e, x1 = Line(i1) + e, z0 = Line(j0) - e, z1 = Line(j1) + e;
                var path = ccw ? new[] { W(x0, z0), W(x1, z0), W(x1, z1), W(x0, z1) } : new[] { W(x0, z0), W(x0, z1), W(x1, z1), W(x1, z0) };
                int start = rng.Next(0, 4);
                var a = path[start]; var b = path[(start + 1) % 4];
                var pos = Vector3.Lerp(a, b, 0.3f + (float)rng.NextDouble() * 0.4f);
                var car = Car.Make(Root, rng.NextDouble() < 0.12 ? Car.Kind.Van : Car.Kind.Sedan, cols[rng.Next(cols.Length)], pos, Quaternion.LookRotation(b - a).eulerAngles.y);
                car.path = path; car.next = (start + 1) % 4; car.ai = true;
                Traffic.Add(car);
            }
            // the delivery marker
            jobMarker = new GameObject("JobMarker");
            jobMarker.transform.SetParent(Root, false);
            Cy(jobMarker.transform, new Vector3(0, 3, 0), new Vector3(3.2f, 3, 3.2f), Add("FFD54A", 0.22f));
            var arrow = Node("Arrow", jobMarker.transform, new Vector3(0, 7.5f, 0));
            Cone(arrow, Vector3.zero, new Vector3(1.4f, 1.6f, 1.4f), G("FFC83A", 1.8f), new Vector3(180, 0, 0));
            jobMarker.AddComponent<Spin>();
            Root.gameObject.AddComponent<Runner>();
        }

        class Spin : MonoBehaviour { void Update() { transform.GetChild(1).localRotation = Quaternion.Euler(0, Time.time * 120, 0); transform.GetChild(1).localPosition = new Vector3(0, 7.5f + Mathf.Sin(Time.time * 3) * 0.4f, 0); } }

        static void House(Vector3 p, float w, float h, float d, string wall, System.Random rng)
        {
            var m = Mats.Tex(Tex.Facade(wall), Color.white, 0.12f);
            m.mainTextureScale = new Vector2(Mathf.Max(1, Mathf.Round(w / 7)), Mathf.Max(1, Mathf.Round(h / 7)));
            Lobby.Solid(PrimitiveType.Cube, p + new Vector3(0, h / 2, 0), new Vector3(w, h, d), m, default, Root);
            // the roof edge, a few boxes and a water tank on top
            B(Root, p + new Vector3(0, h + 0.25f, 0), new Vector3(w + 0.4f, 0.5f, d + 0.4f), M("6D6F73", 0.2f));
            var roof = M("9A9CA0", 0.2f);
            B(Root, p + new Vector3(w * 0.2f, h + 1, -d * 0.15f), new Vector3(2.4f, 1.5f, 1.8f), roof);
            if (rng.NextDouble() < 0.5) Cy(Root, p + new Vector3(-w * 0.22f, h + 1.6f, d * 0.2f), new Vector3(2.2f, 1.3f, 2.2f), M("8B5A2B", 0.2f));
            if (h > 30 && rng.NextDouble() < 0.6) { Cy(Root, p + new Vector3(0, h + 3.5f, 0), new Vector3(0.15f, 3, 0.15f), M("C0C0C0", 0.6f, 0.6f)); S(Root, p + new Vector3(0, h + 6.6f, 0), 0.4f, G("FF3B3B", 2f)); }
            // shop awnings at the street level
            string[] aw = { "E53935", "1E88E5", "43A047", "FB8C00", "8E24AA" };
            var awn = M(aw[rng.Next(aw.Length)], 0.2f);
            B(Root, p + new Vector3(0, 3.2f, -d / 2 - 0.6f), new Vector3(w * 0.8f, 0.15f, 1.2f), awn, new Vector3(-12, 0, 0));
            B(Root, p + new Vector3(0, 3.2f, d / 2 + 0.6f), new Vector3(w * 0.8f, 0.15f, 1.2f), awn, new Vector3(12, 0, 0));
        }

        static void ParkBlock(Vector3 c, float s, Material grass, System.Random rng)
        {
            Lobby.Solid(PrimitiveType.Cube, c + new Vector3(0, 0.3f, 0), new Vector3(s, 0.1f, s), grass, default, Root);
            // a fountain in the middle
            var stone = M("D7D2C8", 0.2f);
            Lobby.Solid(PrimitiveType.Cylinder, c + new Vector3(0, 0.7f, 0), new Vector3(7, 0.4f, 7), stone, default, Root);
            Cy(Root, c + new Vector3(0, 1.12f, 0), new Vector3(6.2f, 0.02f, 6.2f), Mats.Lit(Hex("4FC3F7"), 0.9f));
            Cy(Root, c + new Vector3(0, 2, 0), new Vector3(0.7f, 1, 0.7f), stone);
            S(Root, c + new Vector3(0, 3.2f, 0), new Vector3(1.6f, 0.6f, 1.6f), Mats.Lit(Hex("81D4FA"), 0.9f));
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4 + 0.3f;
                Tree(c + new Vector3(Mathf.Cos(a) * s * 0.36f, 0.35f, Mathf.Sin(a) * s * 0.36f), 0.9f + (float)rng.NextDouble() * 0.5f);
            }
        }

        static void Tree(Vector3 p, float k)
        {
            Lobby.Solid(PrimitiveType.Cylinder, p + new Vector3(0, 1.4f * k, 0), new Vector3(0.5f * k, 1.4f * k, 0.5f * k), M("7A4A24", 0.2f), default, Root);
            S(Root, p + new Vector3(0, 3.6f * k, 0), 3.2f * k, Mats.Tex(Tex.Leaves(), Color.white, 0.1f));
            S(Root, p + new Vector3(0.8f * k, 3.0f * k, 0.4f * k), 2.2f * k, Mats.Tex(Tex.Leaves(), Color.white, 0.1f));
        }

        static void Palm(Vector3 p, float h)
        {
            var bark = M("A07A4E", 0.2f); var leaf = M("2E9D3E", 0.25f);
            Lobby.Solid(PrimitiveType.Cylinder, p + new Vector3(0, 1, 0), new Vector3(0.45f, 1, 0.45f), bark, default, Root);
            for (int k = 1; k < 5; k++) Cy(Root, p + new Vector3(k * 0.12f, 1 + k * (h - 2) / 4.5f, 0), new Vector3(0.38f, (h - 2) / 8, 0.38f), bark, new Vector3(0, 0, -4));
            var top = p + new Vector3(0.6f, h, 0);
            for (int k = 0; k < 7; k++) B(Root, top + Quaternion.Euler(0, k * 51, 0) * new Vector3(0, -0.3f, 1.4f), new Vector3(0.7f, 0.08f, 3f), leaf, new Vector3(28, k * 51, 0));
            S(Root, top + new Vector3(0, -0.4f, 0), 0.7f, M("6B4A2A", 0.2f));
        }

        static void Umbrella(Vector3 p, int k)
        {
            Cy(Root, p + new Vector3(0, 1.2f, 0), new Vector3(0.08f, 1.2f, 0.08f), M("EEEEEE", 0.3f));
            Cone(Root, p + new Vector3(0, 2.5f, 0), new Vector3(3, 0.7f, 3), M(k % 2 == 0 ? "FF5252" : "29B6F6", 0.3f));
            B(Root, p + new Vector3(1.4f, 0.1f, 0.4f), new Vector3(0.8f, 0.05f, 1.9f), M(k % 2 == 0 ? "FFEB3B" : "F48FB1", 0.2f));
        }

        static void Lamp(Vector3 p)
        {
            Lobby.Solid(PrimitiveType.Cylinder, p + new Vector3(0, 2.5f, 0), new Vector3(0.18f, 2.5f, 0.18f), M("3C4046", 0.5f, 0.5f), default, Root);
            S(Root, p + new Vector3(0, 5.1f, 0), 0.5f, G("FFF1C1", 1.4f));
        }

        static readonly List<Renderer[]> lights = new List<Renderer[]>();
        static Material red, yel, grn, off;
        static void TrafficLight(Vector3 p)
        {
            if (red == null) { red = G("FF3030", 2.2f); yel = G("FFC83A", 2.2f); grn = G("3CFF6A", 2.2f); off = M("202020", 0.3f); }
            Lobby.Solid(PrimitiveType.Cylinder, p + new Vector3(0, 2, 0), new Vector3(0.16f, 2, 0.16f), M("2C2F33", 0.5f, 0.5f), default, Root);
            var box = Node("Light", Root, p + new Vector3(0, 4.6f, 0));
            B(box, Vector3.zero, new Vector3(0.5f, 1.3f, 0.45f), M("23262A", 0.4f));
            var rs = new Renderer[3];
            for (int k = 0; k < 3; k++) rs[k] = S(box, new Vector3(0, 0.4f - k * 0.4f, -0.24f), 0.3f, off).GetComponent<Renderer>();
            lights.Add(rs);
        }

        static void TickLights()
        {
            int phase = Mathf.FloorToInt(Time.time / 4f) % 3;
            foreach (var rs in lights)
            {
                if (rs[0] == null) continue;
                rs[0].sharedMaterial = phase == 0 ? red : off; rs[1].sharedMaterial = phase == 1 ? yel : off; rs[2].sharedMaterial = phase == 2 ? grn : off;
            }
        }

        // ---------------- driving ----------------

        /// <summary>B on foot next to a car: get in. B while driving: get out.</summary>
        public static bool UseB(PlayerCtl pl)
        {
            if (!Active || pl == null) return false;
            if (Driving) { GetOut(pl, false); return true; }
            var c = NearCar(pl.transform.position, 3.4f);
            if (c == null) return false;
            GetIn(pl, c);
            return true;
        }

        public static Car NearCar(Vector3 p, float max)
        {
            Car best = null; float bd = max;
            foreach (var c in Cars)
            {
                if (c == null) continue;
                float d = Vector3.Distance(c.transform.position, p);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public static void GetIn(PlayerCtl pl, Car c)
        {
            Driving = c;
            c.speed = 0;
            pl.Model.gameObject.SetActive(false);
            pl.CC.enabled = false;
            camYaw = c.transform.eulerAngles.y;
            AudioFx.Play("open");
            c.Honk(false);
            Hud.Toast(c.kind == Car.Kind.Sport ? "Спорткар! Газ — вперёд, назад — тормоз, B — выйти" : "Поехали! Газ — вперёд, назад — тормоз, B — выйти", UIKit.Lime);
        }

        public static void GetOut(PlayerCtl pl, bool quiet)
        {
            var c = Driving; Driving = null;
            if (pl == null || c == null) return;
            c.speed = 0;
            var t = c.transform;
            Vector3 at = t.position - t.right * 2.2f + Vector3.up * 0.3f;
            if (Physics.CheckSphere(at + Vector3.up * 0.6f, 0.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) at = t.position + t.right * 2.2f + Vector3.up * 0.3f;
            pl.Model.gameObject.SetActive(true);
            pl.Teleport(at, t.eulerAngles.y);
            pl.yaw = t.eulerAngles.y;
            if (!quiet) AudioFx.Play("open");
        }

        /// <summary>Called from PlayerCtl.Update: while driving the chubrik sits in the car (true = skip the walking).</summary>
        public static bool Drive(PlayerCtl pl, float dt)
        {
            if (!Active || Driving == null) return false;
            var c = Driving;
            Vector2 mv = pl.MoveInput;
            bool horn = false;
            if (!Menus.AnyOpen && !UIRoot.TypingText)
            {
                var k = new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                                    (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0));
                if (k.sqrMagnitude > 0) mv = k;
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)) { GetOut(pl, false); return true; }
                horn = Input.GetKey(KeyCode.Space) || Hud.JumpButtonHeld || Input.GetKey(KeyCode.H);
            }
            else mv = Vector2.zero;
            if (horn && !hornWas) c.Honk(true);
            hornWas = horn;
            c.Steer(mv.y, mv.x, dt, true);
            pl.transform.position = c.transform.position + Vector3.up * 0.6f;
            pl.transform.rotation = c.transform.rotation;
            pl.yaw = c.transform.eulerAngles.y;
            pl.Anim.speed01 = 0; pl.Anim.grounded = true;
            return true;
        }

        /// <summary>The player's car hit something: a traffic car = a crash (the wanted stars come up).</summary>
        public static void Crashed(Car me, Collider what, float speed)
        {
            if (me != Driving) return;
            Effects.Emit("dust", me.transform.position + me.transform.forward * 2 + Vector3.up * 0.5f, 18, 0.6f);
            AudioFx.Play(speed > 14 ? "crate" : "bonk");
            var other = what.GetComponentInParent<Car>();
            if (other == null || other == Police) return;
            if (other.ai) other.Bump();
            if (speed < 7 || Time.time < starCd) return;
            Crashes++;
            starCd = Time.time + 1.5f;
            SetStars(Mathf.Min(5, Stars + 1));
            Hud.Toast(Stars == 1 ? "Ой! Ты врезался в машину — полиция тебя ищет ★" : $"Ещё авария! Розыск {new string('★', Stars)}", UIKit.Orange);
        }

        static void SetStars(int s)
        {
            Stars = s;
            farFor = 0; nearFor = 0;
            if (Stars > 0 && Police == null && Root != null)
            {
                var me = Driving ? Driving.transform.position : PlayerCtl.I.transform.position;
                // the police car comes from the farthest crossing
                Vector3 best = me; float bd = 0;
                for (int i = 0; i <= N; i += N)
                    for (int j = 0; j <= N; j += N) { var p = W(Line(i), Line(j)); float d = (p - me).sqrMagnitude; if (d > bd) { bd = d; best = p; } }
                Police = Car.Make(Root, Car.Kind.Police, "F5F5F5", best, 0);
                AudioFx.Play("zap");
            }
            if (Stars == 0 && Police != null) { Object.Destroy(Police.gameObject); Police = null; }
        }

        static void TickPolice(float dt)
        {
            if (Police == null) return;
            var target = Driving ? Driving.transform.position : PlayerCtl.I.transform.position;
            var p = Police.transform.position;
            var to = target - p; to.y = 0;
            float dist = to.magnitude;
            // drive at him along the streets: aim at the target, never into a block
            Police.Chase(target, dt, 18 + Stars * 2.5f);
            if (dist < 4.2f) nearFor += dt; else nearFor = Mathf.Max(0, nearFor - dt);
            if (dist > 75) farFor += dt; else farFor = 0;
            if (nearFor > 1.3f)
            {
                Caught++;
                long fine = System.Math.Max(0L, System.Math.Min(50L * Stars, Save.P.coins));
                Save.P.coins -= fine; Save.Write();
                Hud.Toast(fine > 0 ? $"Попался! Полиция забрала {fine} монет. Езди аккуратнее!" : "Попался! В этот раз отпустили — езди аккуратнее!", UIKit.Blue);
                AudioFx.Play("error");
                SetStars(0);
            }
            else if (farFor > 9)
            {
                SetStars(Stars - 1);
                Hud.Toast(Stars == 0 ? "Ты оторвался от полиции!" : $"Полиция отстаёт… розыск {new string('★', Stars)}", UIKit.Lime);
            }
        }

        // ---------------- deliveries ----------------

        static void NewJob()
        {
            var me = PlayerCtl.I.transform.position;
            var rng = new System.Random(Deliveries * 977 + (int)(Time.time * 10));
            for (int tries = 0; tries < 40; tries++)
            {
                int i = rng.Next(0, N + 1), j = rng.Next(0, N);
                float m = Line(j) + Pitch / 2 + (float)(rng.NextDouble() * 20 - 10);
                var p = rng.Next(2) == 0 ? W(Line(i) + Park * (rng.Next(2) * 2 - 1), m) : W(m, Line(i) + Park * (rng.Next(2) * 2 - 1));
                float d = Vector3.Distance(p, me);
                if (d < 60 || d > 190) continue;
                job = p;
                jobPay = 100 + Mathf.Round(d / 10) * 10;
                jobUntil = Time.time + d / 8f + 25;
                jobMarker.SetActive(true);
                jobMarker.transform.position = job;
                Hud.Toast($"Доставка! Отвези посылку к жёлтому кругу — {jobPay:0} монет", UIKit.Gold);
                return;
            }
        }

        static void TickJob()
        {
            if (jobUntil < 0) return;
            var me = Driving ? Driving.transform.position : PlayerCtl.I.transform.position;
            var d = me - job; d.y = 0;
            if (d.magnitude < 4.2f)
            {
                Deliveries++;
                Save.P.coins += (long)jobPay; Save.Write();
                AudioFx.Play("coin"); AudioFx.Play("token");
                Effects.Emit("gold", job + Vector3.up * 2, 40, 1f, Vector3.up * 4);
                Hud.Toast($"Доставлено! +{jobPay:0} монет (доставок: {Deliveries})", UIKit.Gold);
                NewJob();
            }
            else if (Time.time > jobUntil)
            {
                Hud.Toast("Не успел… вот новая доставка", UIKit.Orange);
                NewJob();
            }
        }

        public static void Teleport(Vector3 local, float yaw)   // for the autotest
        {
            var pl = PlayerCtl.I; if (pl) pl.Teleport(O + local, yaw);
        }

        public static Vector3 JobPos => job;

        // ---------------- the camera ----------------

        public static bool CameraUpdate(Camera cam)
        {
            if (!Active) return false;
            if (ShotCam.HasValue) { cam.transform.position = ShotCam.Value; cam.transform.LookAt(ShotLook); return true; }
            if (Driving == null) return false;
            var c = Driving.transform;
            camYaw = Mathf.LerpAngle(camYaw, c.eulerAngles.y + (Driving.speed < -1 ? 0 : 0), Time.deltaTime * 4f);
            var pl = PlayerCtl.I;
            float extra = pl ? pl.LookDelta.x : 0;
            if (pl) pl.LookDelta = Vector2.zero;
            camYaw += extra;
            var look = c.position + Vector3.up * 1.4f;
            var dir = Quaternion.Euler(13, camYaw, 0) * Vector3.back;
            float dist = 8.5f + Mathf.Abs(Driving.speed) * 0.05f;
            if (Physics.SphereCast(look, 0.3f, dir, out var hit, dist, Layers.SolidMask, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Car>() != Driving)
                dist = Mathf.Max(2.5f, hit.distance - 0.2f);
            cam.transform.position = look + dir * dist + Vector3.up * 1.2f;
            cam.transform.LookAt(look + c.forward * 3);
            return true;
        }

        // ---------------- HUD ----------------

        static void ShowHud(bool on)
        {
            if (!on) { if (hud) Object.Destroy(hud); hud = null; return; }
            if (hud) return;
            var root = UIKit.Rect("CityHud", UIRoot.HudLayer);
            UIKit.Fill(root);
            hud = root.gameObject;
            var safe = UIRoot.Safe();
            var quit = UIKit.Button(root, "ВЫЙТИ ИЗ ГОРОДА", UIKit.Blue, Leave, 22, "CityQuit");
            UIKit.Place(quit.Bg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -88 - safe.w), new Vector2(300, 56));
            starsTxt = UIKit.Txt(root, "", 44, UIKit.Gold);
            UIKit.Place(starsTxt.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150 - safe.w), new Vector2(400, 56));
            jobTxt = UIKit.Txt(root, "", 26, Color.white);
            UIKit.Place(jobTxt.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -200 - safe.w), new Vector2(900, 40));
            // the mini-map on the right
            var map = UIKit.Img(root, UIKit.Panel, new Color(0.08f, 0.12f, 0.16f, 0.82f), "MiniMap");
            UIKit.Place(map.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24 - safe.z, 110), new Vector2(230, 260));
            mapRoot = UIKit.Rect("Map", map.transform);
            UIKit.Place(mapRoot, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(210, 210));
            var mbg = UIKit.Img(mapRoot, UIKit.White, new Color(0.62f, 0.66f, 0.7f, 1), "Blocks"); UIKit.Fill(mbg.rectTransform);
            var sea = UIKit.Img(mapRoot, UIKit.White, new Color(0.18f, 0.6f, 0.84f, 1), "Sea");
            UIKit.Place(sea.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(210, 8));
            for (int i = 0; i <= N; i++)
            {
                float u = (Line(i) + Half) / Size * 210 - 105;
                var a = UIKit.Img(mapRoot, UIKit.White, new Color(0.2f, 0.22f, 0.25f, 1), "Rx"); UIKit.Place(a.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(u, 0), new Vector2(Road / Size * 210, 210));
                var b = UIKit.Img(mapRoot, UIKit.White, new Color(0.2f, 0.22f, 0.25f, 1), "Rz"); UIKit.Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, u), new Vector2(210, Road / Size * 210));
            }
            jobDot = Dot(UIKit.Gold, 16); copDot = Dot(new Color(0.3f, 0.5f, 1f), 14); meDot = Dot(Color.white, 14);
            infoTxt = UIKit.Txt(map.transform, "", 20, Color.white);
            UIKit.Place(infoTxt.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(220, 30));
            // the car button (for the phone: the same as B)
            var carBtn = UIKit.Button(root, "СЕСТЬ В МАШИНУ", UIKit.Green, () => UseB(PlayerCtl.I), 22, "CityCar");
            UIKit.Place(carBtn.Bg.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24 - safe.z, -80), new Vector2(230, 64));
            carBtnTxt = carBtn.Label;
        }

        static RectTransform Dot(Color c, float s)
        {
            var d = UIKit.Img(mapRoot, UIKit.Circle, c, "Dot");
            d.rectTransform.sizeDelta = new Vector2(s, s);
            return d.rectTransform;
        }

        static Vector2 MapPos(Vector3 w) => new Vector2((w.x - O.x) / Size * 210, (w.z - O.z) / Size * 210);

        static void TickHud()
        {
            if (hud == null) return;
            var pl = PlayerCtl.I;
            var me = Driving ? Driving.transform.position : pl.transform.position;
            meDot.anchoredPosition = MapPos(me);
            meDot.localEulerAngles = new Vector3(0, 0, -pl.yaw);
            jobDot.gameObject.SetActive(jobUntil > 0);
            var jp = MapPos(job); jobDot.anchoredPosition = new Vector2(Mathf.Clamp(jp.x, -105, 105), Mathf.Clamp(jp.y, -105, 105));
            copDot.gameObject.SetActive(Police != null);
            if (Police) { copDot.anchoredPosition = MapPos(Police.transform.position); copDot.GetComponent<Image>().color = Time.time % 0.5f < 0.25f ? new Color(1, 0.25f, 0.25f) : new Color(0.3f, 0.5f, 1f); }
            starsTxt.text = Stars > 0 ? "<color=#FFC83A>" + new string('★', Stars) + "</color><color=#FFFFFF55>" + new string('★', 5 - Stars) + "</color>" : "";
            jobTxt.text = jobUntil > 0 ? $"Доставка: {Mathf.CeilToInt(Mathf.Max(0, jobUntil - Time.time))} с · {Mathf.RoundToInt(Vector3.Distance(me, job))} м · {jobPay:0} монет" : "";
            infoTxt.text = Driving ? $"{Mathf.RoundToInt(Mathf.Abs(Driving.speed) * 3.6f)} км/ч · {UIKit.Num(Save.P.coins)} мон." : $"Монеты: {UIKit.Num(Save.P.coins)}";
            bool near = Driving == null && NearCar(pl.transform.position, 3.4f) != null;
            carBtnTxt.text = Driving ? "ВЫЙТИ ИЗ МАШИНЫ" : "СЕСТЬ В МАШИНУ";
            carBtnTxt.transform.parent.gameObject.SetActive(Driving || near);
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (!Active) return;
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                TickLights();
                foreach (var c in Traffic) if (c) c.TickAI(dt);
                TickPolice(dt);
                TickJob();
                TickHud();
            }
        }

        /// <summary>The police car may not cut through a block: push it out to the nearest road.</summary>
        public static Vector3 KeepOnRoads(Vector3 w)
        {
            float x = w.x - O.x, z = w.z - O.z;
            if (!OnBlock(x, z, out var r)) return w;
            float l = x - r.xMin, rr = r.xMax - x, b = z - r.yMin, t = r.yMax - z;
            float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(b, t));
            if (m == l) x = r.xMin - 1; else if (m == rr) x = r.xMax + 1; else if (m == b) z = r.yMin - 1; else z = r.yMax + 1;
            return new Vector3(O.x + x, w.y, O.z + z);
        }
    }

    /// <summary>A car of Чубрик-Сити: parked ones you can drive, the traffic drives its ring, the police chases.</summary>
    public class Car : MonoBehaviour
    {
        public enum Kind { Sedan, Sport, Van, Police }
        public Kind kind;
        public float speed;
        public bool ai;
        public Vector3[] path; public int next;
        readonly List<Transform> wheels = new List<Transform>();
        Transform front;
        BoxCollider box;
        float spin, bumpUntil, steerVis, waitT, ghostUntil;
        Vector3 castHalf; float castY;
        Renderer[] siren;
        Material sirenR, sirenB, sirenOff;

        public static Car Make(Transform parent, Kind kind, string color, Vector3 pos, float yaw)
        {
            var go = new GameObject(kind + " car");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.layer = Layers.World;
            var c = go.AddComponent<Car>();
            c.kind = kind;
            c.Build(color);
            return c;
        }

        void Build(string color)
        {
            Parts.Layer = Layers.World;
            var t = transform;
            bool sport = kind == Kind.Sport, van = kind == Kind.Van, cop = kind == Kind.Police;
            float L = sport ? 4.4f : van ? 4.8f : 4.2f, Wd = 2.0f, Hb = sport ? 0.55f : 0.7f;
            var paint = M(color, 0.75f, 0.2f); var dark = M("1C1D20", 0.3f); var glass = Glass("9FD3F5", 0.55f); var chrome = M("D0D4D8", 0.8f, 0.8f);
            float by = 0.35f + Hb / 2 + 0.05f;
            B(t, new Vector3(0, by, 0), new Vector3(Wd, Hb, L), paint);
            if (cop) { B(t, new Vector3(0, by, 0.3f), new Vector3(Wd + 0.01f, Hb * 0.5f, 1.6f), M("1E3A8A", 0.6f)); }
            // the cabin
            if (van) B(t, new Vector3(0, by + Hb / 2 + 0.6f, -0.5f), new Vector3(Wd - 0.05f, 1.2f, L - 1.6f), paint);
            float cy = by + Hb / 2 + (sport ? 0.25f : 0.33f);
            var cab = new Vector3(Wd - (sport ? 0.25f : 0.15f), sport ? 0.5f : 0.66f, sport ? 1.7f : 2.1f);
            if (!van) B(t, new Vector3(0, cy, sport ? -0.35f : -0.2f), cab, glass);
            if (!van) B(t, new Vector3(0, cy + cab.y / 2, sport ? -0.4f : -0.25f), new Vector3(cab.x - 0.06f, 0.07f, cab.z - 0.3f), paint);
            if (van) B(t, new Vector3(0, by + Hb / 2 + 0.55f, L / 2 - 1.05f), new Vector3(Wd - 0.15f, 0.8f, 0.06f), glass);
            // bumpers, lights, mirrors
            B(t, new Vector3(0, 0.45f, L / 2 + 0.03f), new Vector3(Wd + 0.04f, 0.22f, 0.12f), chrome);
            B(t, new Vector3(0, 0.45f, -L / 2 - 0.03f), new Vector3(Wd + 0.04f, 0.22f, 0.12f), chrome);
            foreach (var x in new[] { -0.7f, 0.7f })
            {
                B(t, new Vector3(x, by + 0.08f, L / 2 + 0.01f), new Vector3(0.42f, 0.16f, 0.04f), G("FFF6C8", 1.6f));
                B(t, new Vector3(x, by + 0.08f, -L / 2 - 0.01f), new Vector3(0.42f, 0.14f, 0.04f), G("FF2A2A", 1.5f));
                B(t, new Vector3(x * 1.48f, cy - 0.05f, 0.75f), new Vector3(0.12f, 0.12f, 0.22f), paint);
            }
            B(t, new Vector3(0, by + 0.05f, L / 2 + 0.02f), new Vector3(0.7f, 0.2f, 0.03f), dark);   // the grille
            if (sport) B(t, new Vector3(0, by + Hb / 2 + 0.25f, -L / 2 + 0.25f), new Vector3(Wd - 0.2f, 0.06f, 0.4f), dark);   // the spoiler
            if (cop)
            {
                var bar = Node("Siren", t, new Vector3(0, cy + cab.y / 2 + 0.12f, -0.2f));
                sirenR = G("FF2020", 2.6f); sirenB = G("2E6BFF", 2.6f); sirenOff = M("333333", 0.4f);
                siren = new[] { B(bar, new Vector3(-0.35f, 0, 0), new Vector3(0.6f, 0.16f, 0.3f), sirenR).GetComponent<Renderer>(), B(bar, new Vector3(0.35f, 0, 0), new Vector3(0.6f, 0.16f, 0.3f), sirenB).GetComponent<Renderer>() };
                var label = Prim.Text(t, "ПОЛИЦИЯ", new Vector3(Wd / 2 + 0.02f, by, 0.1f), 0.5f, Color.white, false);
                label.transform.localRotation = Quaternion.Euler(0, -90, 0);
                var label2 = Prim.Text(t, "ПОЛИЦИЯ", new Vector3(-Wd / 2 - 0.02f, by, 0.1f), 0.5f, Color.white, false);
                label2.transform.localRotation = Quaternion.Euler(0, 90, 0);
            }
            // wheels
            float wz = L / 2 - 0.8f;
            foreach (var x in new[] { -Wd / 2 + 0.05f, Wd / 2 - 0.05f })
                foreach (var z in new[] { wz, -wz })
                {
                    var n = Node("Wheel", t, new Vector3(x, 0.36f, z));
                    var hub = Node("Spin", n, Vector3.zero);
                    Cy(hub, Vector3.zero, new Vector3(0.72f, 0.14f, 0.72f), dark, new Vector3(0, 0, 90));
                    Cy(hub, new Vector3(x > 0 ? 0.08f : -0.08f, 0, 0), new Vector3(0.4f, 0.02f, 0.4f), chrome, new Vector3(0, 0, 90));
                    B(hub, new Vector3(x > 0 ? 0.09f : -0.09f, 0, 0), new Vector3(0.02f, 0.36f, 0.08f), dark);
                    wheels.Add(hub);
                    if (z > 0) { if (front == null) front = n; }
                }
            box = gameObject.AddComponent<BoxCollider>();
            float top = van ? by + Hb / 2 + 1.2f : cy + cab.y / 2;
            box.center = new Vector3(0, (0.15f + top) / 2, 0);
            box.size = new Vector3(Wd, top - 0.15f, L + 0.1f);
            castHalf = new Vector3(Wd / 2 - 0.05f, (top - 0.45f) / 2, L / 2);
            castY = (0.45f + top) / 2;   // the cast starts above the kerbs (0.25 m) so the car drives up on them
        }

        void Update()
        {
            spin += speed * Time.deltaTime / 0.36f * Mathf.Rad2Deg;
            for (int i = 0; i < wheels.Count; i++)
            {
                wheels[i].localRotation = Quaternion.Euler(spin, 0, 0);
                if (wheels[i].parent.localPosition.z > 0) wheels[i].parent.localRotation = Quaternion.Euler(0, steerVis * 28, 0);
            }
            if (siren != null)
            {
                bool a = Time.time % 0.4f < 0.2f;
                siren[0].sharedMaterial = a ? sirenR : sirenOff; siren[1].sharedMaterial = a ? sirenOff : sirenB;
            }
        }

        public void Honk(bool loud) { AudioFx.Play(loud ? "note4" : "note", loud ? 1f : 0.5f); }

        public void Bump() { bumpUntil = Time.time + 2.5f; speed = 0; }

        float MaxSpeed => kind == Kind.Sport ? 34 : kind == Kind.Van ? 20 : kind == Kind.Police ? 30 : 26;

        /// <summary>The player drives: gas / brake (back) and steering, with collisions.</summary>
        public void Steer(float gas, float steer, float dt, bool player)
        {
            float acc = kind == Kind.Sport ? 16 : 11;
            if (gas > 0.1f) speed += (speed < 0 ? 26 : acc) * gas * dt;
            else if (gas < -0.1f) speed -= (speed > 0 ? 28 : 8) * -gas * dt;
            else speed = Mathf.MoveTowards(speed, 0, 6 * dt);
            speed = Mathf.Clamp(speed, -9, MaxSpeed);
            steerVis = Mathf.MoveTowards(steerVis, steer, dt * 4);
            float turn = steer * (kind == Kind.Sport ? 105 : 85) * Mathf.Clamp01(Mathf.Abs(speed) / 7f) * Mathf.Sign(speed) * (1 - Mathf.Clamp01(Mathf.Abs(speed) / 60f));
            transform.Rotate(0, turn * dt, 0);
            Move(speed * dt, player);
        }

        void Move(float d, bool player)
        {
            if (Mathf.Abs(d) < 0.0001f) return;
            var dir = transform.forward * Mathf.Sign(d);
            var c = transform.position + Vector3.up * castY;
            var half = castHalf;
            float dist = Mathf.Abs(d);
            RaycastHit best = default; bool hitSomething = false; float bd = dist + 0.05f;
            foreach (var h in Physics.BoxCastAll(c, half, dir, transform.rotation, dist + 0.05f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == box || h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance <= 0) continue;   // already touching at the start: let it drive away
                if (h.collider.GetComponentInParent<PlayerCtl>() != null) continue;
                if (h.distance < bd) { bd = h.distance; best = h; hitSomething = true; }
            }
            if (hitSomething)
            {
                float go = Mathf.Max(0, bd - 0.05f);
                transform.position += dir * go;
                float was = Mathf.Abs(speed);
                speed = -speed * 0.25f;
                if (player) City.Crashed(this, best.collider, was);
                return;
            }
            transform.position += dir * dist;
            // ride over the kerbs: stand on whatever ground is under the middle of the car
            var p = transform.position; float gy = City.O.y;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform) && h.collider.GetComponentInParent<Car>() == null && h.point.y > gy && h.point.y < p.y + 0.5f) gy = h.point.y;
            p.y = Mathf.MoveTowards(p.y, gy, Time.deltaTime * 4); transform.position = p;
        }

        /// <summary>Traffic: drive the ring, slow down behind someone, stop for a moment after a bump.</summary>
        public void TickAI(float dt)
        {
            if (this == City.Driving || path == null) return;
            if (Time.time < bumpUntil) { speed = 0; return; }
            var target = path[next];
            var to = target - transform.position; to.y = 0;
            if (to.magnitude < 3.2f) { next = (next + 1) % path.Length; target = path[next]; to = target - transform.position; to.y = 0; }
            var want = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 70 * dt);
            float cruise = 9;
            // someone in front? slow down / stop
            var c = transform.position + Vector3.up * 0.8f + transform.forward * (box.size.z / 2 + 0.2f);
            if (Time.time > ghostUntil && Physics.SphereCast(c, 0.8f, transform.forward, out var hit, 7f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform))
                cruise = hit.distance < 2.5f ? 0 : cruise * (hit.distance - 2.5f) / 4.5f;
            var pl = PlayerCtl.I;
            if (pl && City.Driving == null)
            {
                var d = pl.transform.position - transform.position; d.y = 0;
                if (d.magnitude < 7 && Vector3.Dot(d.normalized, transform.forward) > 0.7f) cruise = 0;   // a chubrik on the road: stop and honk
            }
            float angle = Vector3.Angle(transform.forward, to);
            if (angle > 30) cruise = Mathf.Min(cruise, 5);
            // two cars waiting for each other on a crossing: after a while one just goes
            if (cruise < 0.5f) { waitT += dt; if (waitT > 3 + (GetInstanceID() & 3)) { ghostUntil = Time.time + 1.6f; waitT = 0; } } else waitT = 0;
            speed = Mathf.MoveTowards(speed, cruise, 8 * dt);
            transform.position += transform.forward * speed * dt;
        }

        /// <summary>The police car drives at the target, slides along the streets.</summary>
        public void Chase(Vector3 target, float dt, float max)
        {
            var to = target - transform.position; to.y = 0;
            if (to.sqrMagnitude < 0.01f) return;
            var want = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 120 * dt);
            float want_s = to.magnitude < 6 ? Mathf.Min(max, to.magnitude * 2.5f) : max;
            speed = Mathf.MoveTowards(speed, want_s, 14 * dt);
            var p = transform.position + transform.forward * speed * dt;
            transform.position = City.KeepOnRoads(p);
        }
    }
}
