using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using static Chubrik.Parts;

namespace Chubrik
{
    /// <summary>
    /// 05.12 «Следить за игроком» (the eye button in «Игроки онлайн»): our camera goes to the player and shows
    /// what they do; the joystick flies the camera around the map. Our chubrik is hidden and sends nothing,
    /// so the player does not see us — only an eye above their head that looks at where we are.
    /// Many watchers = many eyes. «WQ|myId|targetId|camX|camY|camZ» several times a second while watching.
    /// </summary>
    public static class Spy
    {
        public static string Target;              // the peer we watch (null = nobody)
        public static bool On => Target != null;
        public static bool Free;                  // flying around (not following the player)
        public static Vector3 CamPos;
        static float yaw, pitch = 22f, sendT;
        static Vector3 look;                      // the smoothed point we follow
        static bool lookInit;
        // where we were before watching
        static int homeWorld; static Vector3 homePos; static float homeYaw; static int homeKeys;
        static readonly List<string> homeHeld = new List<string>();
        static GameObject ui, followBtn;
        static TextMeshProUGUI label;
        static Runner runner;

        /// <summary>Those who watch us: their camera, and the eye above our head.</summary>
        public class Watcher { public float seen; public Vector3 cam; public Transform eye; public float blink; }
        public static readonly Dictionary<string, Watcher> Watchers = new Dictionary<string, Watcher>();
        public static bool Watched { get { foreach (var w in Watchers.Values) if (Time.unscaledTime - w.seen < 3f) return true; return false; } }
        public static int EyeCount { get { int n = 0; foreach (var w in Watchers.Values) if (w.eye) n++; return n; } }

        internal static void ResetStatics()
        {
            Target = null; Free = false; lookInit = false;
            foreach (var w in Watchers.Values) if (w.eye) Object.Destroy(w.eye.gameObject);
            Watchers.Clear();
            ui = null; followBtn = null; label = null; runner = null;
        }

        static void Ensure() { if (runner == null) runner = new GameObject("Spy").AddComponent<Runner>(); }

        public static void Start(Online.Peer p)
        {
            var on = Online.I; var pl = PlayerCtl.I;
            if (p == null || on == null || pl == null) return;
            if (!p.SameVersion) { AudioFx.Play("error"); Hud.Toast("У этого игрока другая версия игры — " + p.ver, UIKit.Orange); return; }
            Ensure();
            if (FootballFans.Watching != null) FootballFans.StopWatching();
            if (!On)
            {
                homeWorld = Worlds.Current; homePos = pl.transform.position; homeYaw = pl.yaw; homeKeys = Save.P.keys;
                homeHeld.Clear(); homeHeld.AddRange(Rescue.Held);
                CamPos = pl.Cam.transform.position;
            }
            Target = p.id; Free = false; lookInit = false;
            yaw = p.yaw; pitch = 22f;
            Window.Close();
            HideMe(true);
            if (p.world != Worlds.Current) Worlds.Enter(p.world);
            ShowUi(true);
            AudioFx.Play("magic");
        }

        public static void Stop(string why = null)
        {
            if (!On) return;
            Target = null; Free = false;
            ShowUi(false);
            if (why != null) Hud.Toast(why, UIKit.Orange);
            Ensure();
            runner.StartCoroutine(GoHome());
        }

        /// <summary>Stop watching right here (joining someone takes us to them anyway).</summary>
        public static void Quit()
        {
            if (!On) return;
            Target = null; Free = false;
            ShowUi(false);
            HideMe(false);
        }

        static System.Collections.IEnumerator GoHome()
        {
            var pl = PlayerCtl.I;
            if (pl == null) yield break;
            if (Worlds.Current != homeWorld)
            {
                Worlds.Enter(homeWorld);
                float t = 0;
                while ((Worlds.Current != homeWorld || pl.Frozen) && t < 8f && !On) { t += Time.unscaledDeltaTime; yield return null; }
            }
            if (On) yield break;   // started watching someone again meanwhile
            pl.Teleport(homePos + Vector3.up * 0.2f, homeYaw);
            pl.SafePos = pl.transform.position;
            Save.P.keys = homeKeys;
            Rescue.Held.Clear(); foreach (var k in homeHeld) Rescue.Held.Add(k);
            HideMe(false);
        }

        static string Nick(Online.Peer p) => string.IsNullOrEmpty(p.nick) ? "игрок" : p.nick;

        static void HideMe(bool hide)
        {
            var pl = PlayerCtl.I;
            if (pl == null) return;
            if (pl.Model && pl.Model.gameObject.activeSelf == hide) pl.Model.gameObject.SetActive(!hide);
            if (pl.PetNow && pl.PetNow.gameObject.activeSelf == hide) pl.PetNow.gameObject.SetActive(!hide);
        }

        static void ShowUi(bool on)
        {
            if (!on) { if (ui) Object.Destroy(ui); ui = null; followBtn = null; label = null; return; }
            if (ui) return;
            float top = UIRoot.Safe().w;
            ui = new GameObject("SpyUi", typeof(RectTransform));
            ui.transform.SetParent(UIRoot.HudLayer, false);
            UIKit.Fill((RectTransform)ui.transform, 0, 0, 0, 0);
            var bar = UIKit.Img(ui.transform, UIKit.Pill, new Color(0.22f, 0.08f, 0.42f, 0.92f), "SpyBar");
            UIKit.Place(bar.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -122 - top), new Vector2(900, 88));
            label = UIKit.Txt(bar.transform, "", 32, Color.white);
            UIKit.Place(label.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(860, 44));
            label.enableAutoSizing = true; label.fontSizeMin = 18; label.fontSizeMax = 32;
            var hint = UIKit.Txt(bar.transform, "Джойстик — летать по карте · прыжок — вверх · удар — вниз", 20, new Color(1, 1, 1, 0.8f));
            UIKit.Place(hint.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(860, 30));
            hint.enableAutoSizing = true; hint.fontSizeMin = 12; hint.fontSizeMax = 20;
            var stop = UIKit.Button(ui.transform, "ХВАТИТ СЛЕДИТЬ", UIKit.Red, () => Stop(), 24, "StopSpy");
            UIKit.Place(stop.Bg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(170, -222 - top), new Vector2(320, 66));
            var fb = UIKit.Button(ui.transform, "К ИГРОКУ", UIKit.Violet, () => { Free = false; lookInit = false; }, 24, "SpyFollow");
            UIKit.Place(fb.Bg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-170, -222 - top), new Vector2(300, 66));
            followBtn = fb.Bg.gameObject;
            followBtn.SetActive(false);
        }

        /// <summary>From PlayerCtl.Update while watching: the joystick flies, the drag turns the camera.</summary>
        public static void Input(Vector2 mv, Vector2 lookDelta, bool up, bool down)
        {
            yaw += lookDelta.x * 0.9f;
            pitch = Mathf.Clamp(pitch + lookDelta.y * 0.6f, Free ? -70f : -10f, 75f);
            if (mv.sqrMagnitude > 0.02f || up || down)
            {
                if (!Free) { Free = true; }
                var rot = Quaternion.Euler(pitch, yaw, 0);
                var move = rot * new Vector3(mv.x, 0, mv.y) + Vector3.up * ((up ? 1 : 0) - (down ? 1 : 0));
                CamPos += move * 16f * Mathf.Min(Time.deltaTime, 0.05f);
            }
        }

        /// <summary>From PlayerCtl.CameraUpdate: true = the camera is ours.</summary>
        public static bool CameraUpdate(Camera cam)
        {
            if (!On || Online.I == null) return false;
            if (!Online.I.Peers.TryGetValue(Target, out var p)) { Stop("Игрок вышел из игры"); return false; }
            var rot = Quaternion.Euler(pitch, yaw, 0);
            if (!Free)
            {
                var tgt = p.pos + Vector3.up * 1.2f;
                look = lookInit ? Vector3.Lerp(look, tgt, 1 - Mathf.Exp(-10 * Time.deltaTime)) : tgt;
                lookInit = true;
                var want = look - rot * Vector3.forward * 7f;
                CamPos = (cam.transform.position - want).sqrMagnitude > 900 ? want : Vector3.Lerp(cam.transform.position, want, 1 - Mathf.Exp(-12 * Time.deltaTime));
            }
            cam.transform.SetPositionAndRotation(CamPos, rot);
            if (label) label.text = (Free ? "Летаешь по карте · " : "Смотришь за ") + $"«{Nick(p)}»" + (Free ? "" : " · тебя не видно");
            if (followBtn && followBtn.activeSelf != Free) followBtn.SetActive(Free);
            return true;
        }

        /// <summary>«WQ|id|targetId|x|y|z» — somebody is watching us from (x,y,z).</summary>
        public static void OnNet(string[] f, string from, string myId)
        {
            if (f.Length < 6 || f[2] != myId || from == myId) return;
            var I = CultureInfo.InvariantCulture;
            if (!float.TryParse(f[3], NumberStyles.Float, I, out var x) || !float.TryParse(f[4], NumberStyles.Float, I, out var y) || !float.TryParse(f[5], NumberStyles.Float, I, out var z)) return;
            Ensure();
            if (!Watchers.TryGetValue(from, out var w)) { Watchers[from] = w = new Watcher { blink = Random.Range(1.5f, 4f) }; }
            w.seen = Time.unscaledTime; w.cam = new Vector3(x, y, z);
        }

        /// <summary>A round 3D eye: white ball, blue iris, black pupil (looks along +Z).</summary>
        static Transform MakeEye()
        {
            var root = new GameObject("WatchEye").transform;
            var white = M("FFFFFF", 0.7f); var iris = M("2E7BFF", 0.6f); var pupil = M("101018", 0.8f); var lid = M("F0C6A0", 0.3f);
            S(root, Vector3.zero, 0.5f, white);
            S(root, new Vector3(0, 0, 0.2f), new Vector3(0.26f, 0.26f, 0.12f), iris);
            S(root, new Vector3(0, 0, 0.245f), new Vector3(0.13f, 0.13f, 0.05f), pupil);
            S(root, new Vector3(0.05f, 0.05f, 0.262f), new Vector3(0.05f, 0.05f, 0.02f), white);
            var l = S(root, new Vector3(0, 0.05f, 0), new Vector3(0.54f, 0.54f, 0.54f), lid).transform;   // the lid, closed only when blinking
            l.name = "Lid"; l.gameObject.SetActive(false);
            return root;
        }

        class Runner : MonoBehaviour
        {
            void Update()
            {
                var on = Online.I; var pl = PlayerCtl.I;
                if (on == null || pl == null) return;
                float now = Time.unscaledTime;
                if (On)
                {
                    HideMe(true);
                    if (on.Peers.TryGetValue(Target, out var p))
                    {
                        if (p.world != Worlds.Current && !pl.Frozen) Worlds.Enter(p.world);   // the player went to another world: we go too
                        if ((sendT -= Time.unscaledDeltaTime) <= 0)
                        {
                            sendT = 0.25f;
                            var c = pl.Cam.transform.position;
                            on.Send(string.Format(CultureInfo.InvariantCulture, "WQ|{0}|{1}|{2:0.0}|{3:0.0}|{4:0.0}", on.Id, Target, c.x, c.y, c.z));
                        }
                    }
                }
                // eyes over our head: one for each player who watches us, looking at where they are
                var gone = new List<string>();
                foreach (var kv in Watchers) if (now - kv.Value.seen > 2f) gone.Add(kv.Key);
                foreach (var g in gone) { if (Watchers[g].eye) Destroy(Watchers[g].eye.gameObject); Watchers.Remove(g); }
                int n = Watchers.Count, i = 0;
                float s = pl.Model ? pl.Model.SizeScale : 1f;
                var head = pl.transform.position + Vector3.up * (2.15f * s + 0.75f);
                var right = pl.Cam.transform.right; right.y = 0; right = right.sqrMagnitude > 0.01f ? right.normalized : Vector3.right;
                foreach (var w in Watchers.Values)
                {
                    if (On) { if (w.eye) w.eye.gameObject.SetActive(false); i++; continue; }
                    if (w.eye == null) { w.eye = MakeEye(); w.eye.position = head; w.eye.localScale = Vector3.one * 0.01f; }
                    w.eye.gameObject.SetActive(true);
                    var pos = head + right * ((i - (n - 1) * 0.5f) * 0.62f) + Vector3.up * (Mathf.Sin(now * 2.4f + i) * 0.06f);
                    w.eye.position = Vector3.Lerp(w.eye.position, pos, 1 - Mathf.Exp(-12 * Time.deltaTime));
                    w.eye.localScale = Vector3.one * Mathf.MoveTowards(w.eye.localScale.x, 1f, Time.deltaTime * 4f);
                    var dir = w.cam - w.eye.position;
                    if (dir.sqrMagnitude > 0.01f) w.eye.rotation = Quaternion.Slerp(w.eye.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-8 * Time.deltaTime));
                    w.blink -= Time.deltaTime;
                    var lidT = w.eye.Find("Lid");
                    if (lidT) lidT.gameObject.SetActive(w.blink < 0.12f);
                    if (w.blink <= 0) w.blink = Random.Range(2f, 5f);
                    i++;
                }
            }
        }

        static Texture2D eyeTex;
        /// <summary>The picture on the eye button.</summary>
        public static Texture2D EyeTex()
        {
            if (eyeTex) return eyeTex;
            int S = 96;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color32[S * S];
            var ink = new Color32(30, 30, 50, 255); var wh = new Color32(255, 255, 255, 255);
            var ir = new Color32(46, 123, 255, 255); var pu = new Color32(16, 16, 24, 255);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f - S / 2f) / (S / 2f), v = (y + 0.5f - S / 2f) / (S / 2f);
                    // the almond: two arcs
                    float half = 0.62f * (1 - u * u);
                    float edge = Mathf.Abs(v) - half;
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (Mathf.Abs(u) < 0.97f && edge < 0.09f) c = ink;
                    if (Mathf.Abs(u) < 0.9f && edge < 0) c = wh;
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (edge < 0 && r < 0.36f) c = ir;
                    if (edge < 0 && r < 0.17f) c = pu;
                    if ((u - 0.1f) * (u - 0.1f) + (v - 0.1f) * (v - 0.1f) < 0.004f) c = wh;
                    px[y * S + x] = c;
                }
            t.SetPixels32(px); t.Apply();
            return eyeTex = t;
        }
    }
}
