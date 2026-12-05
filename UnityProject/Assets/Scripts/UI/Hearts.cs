using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Chubrik
{
    /// <summary>
    /// 04.12 «Сердечко»: in «Игроки онлайн» every nickname has an empty 3D heart. «ВЫЗВАТЬ СЕРДЕЧКО» — a heart jumps
    /// out of the window's X, grows legs, arms, eyes and a mouth; tap (or drag it to) someone's empty heart and it
    /// walks there and jumps in. Players with our heart are in «Любимые» (kept as «pid|nick|podhat»).
    /// The other player gets «HT|ourId|theirId|ourNick» — «X поставил тебе сердечко!».
    /// </summary>
    public static class Hearts
    {
        static Buddy buddy;
        public static bool Called => buddy != null;
        public static int Count => Save.P.loved.Count;

        public static bool Loved(string key) => Index(key) >= 0;

        static int Index(string key)
        {
            var l = Save.P.loved;
            for (int i = 0; i < l.Count; i++) if (l[i].StartsWith(key + "|")) return i;
            return -1;
        }

        public const string Topic = "chubrik/v1/heart";
        public static int ByCount => Save.P.lovedBy.Count;

        static IEnumerable<(string key, string nick, string podhat)> Lines(List<string> l)
        {
            foreach (var e in l.ToArray())
            {
                var f = e.Split('|');
                yield return (f[0], f.Length > 1 && f[1] != "" ? f[1] : "Игрок", f.Length > 2 ? f[2] : "");
            }
        }
        public static IEnumerable<(string key, string nick, string podhat)> All() => Lines(Save.P.loved);
        public static IEnumerable<(string key, string nick, string podhat)> AllBy() => Lines(Save.P.lovedBy);

        /// <summary>A loved player is online: remember their newest nickname and podhat.</summary>
        public static void Seen(Online.Peer p)
        {
            int i = Index(p.Key);
            if (i < 0) return;
            var line = p.Key + "|" + Online.Clean(p.nick) + "|" + Online.Clean(p.podhat);
            if (Save.P.loved[i] != line) { Save.P.loved[i] = line; Save.Write(); }
        }

        /// <summary>Into «Любимые» (from the walking heart or the records table); the player learns about it
        /// even later — the line is kept on the relay (HT, or UHT when taken back).</summary>
        public static void Give(string key, string nick, string podhat)
        {
            if (Loved(key)) return;
            Save.P.loved.Add(key + "|" + Online.Clean(nick) + "|" + Online.Clean(podhat ?? ""));
            Save.Write();
            Publish(key, true);
        }

        public static void Take(string key)
        {
            int i = Index(key);
            if (i >= 0) { Save.P.loved.RemoveAt(i); Save.Write(); Publish(key, false); }
        }

        static void Publish(string toPid, bool on)
        {
            var o = Online.I;
            if (o == null || string.IsNullOrEmpty(toPid) || toPid.StartsWith("s:")) return;
            var topic = Topic + "/" + toPid + "/" + Save.P.id;
            o.PublishAll(topic, on ? $"HT|{o.Id}|{toPid}|{Online.Clean(Online.Nick)}|{Save.P.id}|{Online.Clean(Save.P.podhat)}|{Online.NowUnix}" : $"UHT|{o.Id}|{toPid}|{Save.P.id}", true);
        }

        /// <summary>HT: someone added us to their «Любимые» (a toast if it is happening now); UHT: took us out.</summary>
        public static void OnNet(string[] f)
        {
            if (f.Length < 4 || f[2] != Save.P.id) return;
            var by = Save.P.lovedBy;
            if (f[0] == "HT" && f.Length >= 7)
            {
                string pid = f[4], line = pid + "|" + f[3] + "|" + f[5];
                int i = by.FindIndex(e => e.StartsWith(pid + "|"));
                if (i >= 0) { if (by[i] != line) { by[i] = line; Save.Write(); } }
                else { by.Add(line); Save.Write(); }
                if (long.TryParse(f[6], out var at) && Online.NowUnix - at < 90 && i < 0)
                {
                    AudioFx.Play("magic");
                    Hud.Toast($"«{(string.IsNullOrEmpty(f[3]) ? "Игрок" : f[3])}» поставил тебе сердечко!", UIKit.Pink);
                }
            }
            else if (f[0] == "UHT")
            {
                int i = by.FindIndex(e => e.StartsWith(f[3] + "|"));
                if (i >= 0) { by.RemoveAt(i); Save.Write(); }
            }
        }

        /// <summary>«ВЫЗВАТЬ СЕРДЕЧКО».</summary>
        public static void Call(Window w)
        {
            if (w == null) return;
            if (buddy != null) { buddy.Hop(); return; }
            var panel = (RectTransform)w.Title.transform.parent;
            var close = panel.Find("Close") as RectTransform;
            var go = new GameObject("HeartBuddy", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            buddy = go.AddComponent<Buddy>();
            buddy.Init(panel, close);
            AudioFx.Play("token");
        }

        public static void SlotTapped(string key, string nick, RectTransform slot, Online.Peer peer)
        {
            if (buddy != null)
            {
                if (Loved(key)) { AudioFx.Play("error"); Hud.Toast($"У «{nick}» уже есть твоё сердечко", UIKit.Orange); return; }
                buddy.GoTo(key, nick, peer);
                return;
            }
            if (Loved(key)) { Remove(key, nick); return; }
            Send(key, nick, peer);
        }

        /// <summary>«СЕРДЕЧКО» under a player: the heart jumps out of the X, grows legs, arms, eyes and a mouth
        /// and runs into that player's heart.</summary>
        public static void Send(string key, string nick, Online.Peer peer)
        {
            if (Loved(key)) { AudioFx.Play("error"); Hud.Toast($"У «{nick}» уже есть твоё сердечко", UIKit.Orange); return; }
            if (buddy == null) Call(UIRoot.Open);
            buddy?.GoTo(key, nick, peer);
        }

        /// <summary>«УБРАТЬ СЕРДЕЧКО»: the heart jumps out of the player's heart, grows legs, arms, eyes and a mouth
        /// again and runs away into the game; the player leaves «Любимые».</summary>
        public static void Remove(string key, string nick)
        {
            var w = UIRoot.Open;
            Take(key);
            AudioFx.Play("boing");
            if (w == null) return;
            var panel = (RectTransform)w.Title.transform.parent;
            RectTransform slot = null;
            foreach (var r in panel.GetComponentsInChildren<RectTransform>()) if (r.name == "Heart_" + key) slot = r;
            if (slot == null) { Window.Refresh(); return; }
            var raw = slot.GetComponent<RawImage>(); if (raw) raw.texture = Podhats.HeartEmpty;
            var go = new GameObject("HeartLeaving", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            var b = go.AddComponent<Buddy>();
            b.Init(panel, null, slot);
            b.nick = nick;
            Leaving++;
        }

        public static int Leaving;

        /// <summary>Tests: send the called heart to that player.</summary>
        public static void TestGo(string key, string nick, Online.Peer peer) => buddy?.GoTo(key, nick, peer);
        public static bool Walking => buddy != null && buddy.Walking;

        static Texture2D smile;
        static Texture2D Smile()
        {
            if (smile) return smile;
            smile = new Texture2D(64, 40, TextureFormat.RGBA32, false);
            var px = new Color32[64 * 40];
            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = x - 32, dy = y - 40, d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool mouth = d < 28 && y < 34;   // the open smile (the lower half of a circle)
                    bool tongue = mouth && Mathf.Sqrt(dx * dx + (y - 2) * (y - 2) * 4) < 14;
                    px[y * 64 + x] = tongue ? new Color32(255, 120, 150, 255) : mouth ? new Color32(90, 10, 30, 255) : new Color32(0, 0, 0, 0);
                }
            smile.SetPixels32(px);
            smile.Apply();
            return smile;
        }

        /// <summary>The living heart.</summary>
        class Buddy : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            RectTransform panel, rt, body, legL, legR, armL, armR, face;
            TextMeshProUGUI prompt;
            Vector2 home, from;
            float t;
            int state;             // 0 jumps out of the X, 1 grows legs/arms/face, 2 waits, 3 walks, 4 jumps in
            string key;
            public string nick;
            Online.Peer peer;
            bool dragging;
            public bool Walking => state == 3 || state == 4;

            public void Init(RectTransform panel, RectTransform close, RectTransform outOf = null)
            {
                this.panel = panel;
                rt = (RectTransform)transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(150, 190);
                from = close != null ? (Vector2)panel.InverseTransformPoint(close.TransformPoint(close.rect.center)) : new Vector2(panel.rect.width / 2 - 60, panel.rect.height / 2 - 50);
                home = new Vector2(panel.rect.width / 2 - 130, -panel.rect.height / 2 + 150);
                rt.anchoredPosition = from;
                var hit = UIKit.Img(rt, UIKit.White, new Color(0, 0, 0, 0.001f), "Hit", true);
                UIKit.Fill(hit.rectTransform);
                var dark = UIKit.Hex("B0103A");
                legL = Limb("LegL", new Vector2(-24, -40), new Vector2(20, 58), dark);
                legR = Limb("LegR", new Vector2(24, -40), new Vector2(20, 58), dark);
                Foot(legL); Foot(legR);
                armL = Limb("ArmL", new Vector2(-58, 10), new Vector2(18, 54), dark);
                armR = Limb("ArmR", new Vector2(58, 10), new Vector2(18, 54), dark);
                Hand(armL); Hand(armR);
                var b = new GameObject("Body", typeof(RectTransform)).AddComponent<RawImage>();
                b.transform.SetParent(rt, false);
                b.raycastTarget = false;
                b.texture = Podhats.HeartFull;
                body = b.rectTransform;
                UIKit.Place(body, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(150, 150));
                face = UIKit.Rect("Face", body);
                UIKit.Place(face, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(100, 70));
                for (int s = -1; s <= 1; s += 2)
                {
                    var eye = UIKit.Img(face, UIKit.Circle, Color.white, "Eye");
                    UIKit.Place(eye.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20 * s, 14), new Vector2(30, 34));
                    var pupil = UIKit.Img(eye.transform, UIKit.Circle, UIKit.Hex("1A1020"), "Pupil");
                    UIKit.Place(pupil.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2, -2), new Vector2(15, 17));
                    var glint = UIKit.Img(pupil.transform, UIKit.Circle, Color.white, "Glint");
                    UIKit.Place(glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(3, 3), new Vector2(5, 5));
                }
                var m = new GameObject("Mouth", typeof(RectTransform)).AddComponent<RawImage>();
                m.transform.SetParent(face, false);
                m.raycastTarget = false;
                m.texture = Smile();
                UIKit.Place(m.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(38, 24));
                prompt = UIKit.Txt(panel, "Направь сердечко туда, кому хочешь поставить сердечко", 30, UIKit.Pink);
                UIKit.Place(prompt.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(150, 30), new Vector2(720, 44));
                prompt.enableAutoSizing = true; prompt.fontSizeMin = 18; prompt.fontSizeMax = 30;
                prompt.gameObject.SetActive(false);
                Grow(0);
                rt.localScale = Vector3.one * 0.2f;
                if (outOf != null)
                {
                    // leaving: out of the player's heart
                    from = SlotPos(outOf);
                    rt.anchoredPosition = from;
                    rt.localScale = Vector3.one * 0.42f;
                    home = from + new Vector2(0, 110);
                    state = 5;
                }
            }

            RectTransform Limb(string name, Vector2 pos, Vector2 size, Color c)
            {
                var l = UIKit.Img(rt, UIKit.Pill, c, name);
                UIKit.Place(l.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), pos, size);
                return l.rectTransform;
            }

            void Foot(RectTransform leg)
            {
                var f = UIKit.Img(leg, UIKit.Pill, UIKit.Hex("FF5C86"), "Foot");
                UIKit.Place(f.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(6, 0), new Vector2(36, 18));
            }

            void Hand(RectTransform arm)
            {
                var h = UIKit.Img(arm, UIKit.Circle, UIKit.Hex("FF5C86"), "Hand");
                UIKit.Place(h.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
            }

            void Grow(float k)
            {
                foreach (var l in new[] { legL, legR }) l.localScale = new Vector3(1, k, 1);
                foreach (var a in new[] { armL, armR }) a.localScale = new Vector3(1, k, 1);
                face.localScale = Vector3.one * k;
            }

            public void Hop() { if (state == 2) { t = 0; AudioFx.Play("flip"); } }

            RectTransform Slot()
            {
                if (key == null) return null;
                foreach (var r in panel.GetComponentsInChildren<RectTransform>()) if (r.name == "Heart_" + key) return r;
                return null;
            }

            Vector2 SlotPos(RectTransform s) => panel.InverseTransformPoint(s.TransformPoint(s.rect.center));

            public void GoTo(string key, string nick, Online.Peer peer)
            {
                if (state == 4 || state >= 5) return;
                this.key = key; this.nick = nick; this.peer = peer;
                if (state < 2) { prompt.text = $"Сердечко идёт к «{nick}»!"; return; }   // first it jumps out and grows
                state = 3; t = 0;
                Grow(1); rt.localScale = Vector3.one;
                prompt.text = $"Сердечко идёт к «{nick}»!";
                AudioFx.Play("click");
            }

            void Update()
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                switch (state)
                {
                    case 0:   // out of the X: a jump with a bounce
                    {
                        float k = Mathf.Clamp01(t / 0.55f);
                        var p = Vector2.Lerp(from, home, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 160;
                        rt.anchoredPosition = p;
                        float sc = k < 0.8f ? Mathf.Lerp(0.2f, 1.15f, k / 0.8f) : Mathf.Lerp(1.15f, 1f, (k - 0.8f) / 0.2f);
                        rt.localScale = Vector3.one * sc;
                        rt.localEulerAngles = new Vector3(0, 0, (1 - k) * 360);
                        if (k >= 1) { state = 1; t = 0; rt.localEulerAngles = Vector3.zero; AudioFx.Play("boing"); }
                        break;
                    }
                    case 1:   // legs, arms, eyes and a mouth come out
                    {
                        float k = Mathf.Clamp01(t / 0.5f);
                        Grow(k < 0.85f ? k / 0.85f * 1.15f : Mathf.Lerp(1.15f, 1f, (k - 0.85f) / 0.15f));
                        if (k >= 1) { state = key != null ? 3 : 2; t = 0; prompt.gameObject.SetActive(true); AudioFx.Play("magic"); }
                        break;
                    }
                    case 2:   // waiting: hops a little and waves
                    {
                        float hop = Mathf.Abs(Mathf.Sin(t * 4f)) * 12;
                        body.anchoredPosition = new Vector2(0, 14 + hop);
                        armL.localEulerAngles = new Vector3(0, 0, -150 + Mathf.Sin(t * 9) * 30);
                        armR.localEulerAngles = new Vector3(0, 0, 20 + Mathf.Sin(t * 3) * 8);
                        legL.localEulerAngles = legR.localEulerAngles = Vector3.zero;
                        face.anchoredPosition = new Vector2(Mathf.Sin(t * 1.3f) * 6, 4);
                        prompt.color = Color.Lerp(UIKit.Pink, Color.white, Mathf.PingPong(t, 0.6f));
                        break;
                    }
                    case 3:   // walking to the chosen heart
                    {
                        var s = Slot();
                        if (s == null) { state = 2; t = 0; break; }
                        var target = SlotPos(s) + new Vector2(0, 40);
                        var d = target - rt.anchoredPosition;
                        float step = 460 * dt;
                        if (d.magnitude <= step) { rt.anchoredPosition = target; state = 4; t = 0; from = target; AudioFx.Play("flip"); break; }
                        rt.anchoredPosition += d.normalized * step;
                        float face1 = d.x < 0 ? -1 : 1;
                        rt.localScale = new Vector3(face1, 1, 1);
                        float sw = Mathf.Sin(t * 16);
                        legL.localEulerAngles = new Vector3(0, 0, sw * 32);
                        legR.localEulerAngles = new Vector3(0, 0, -sw * 32);
                        armL.localEulerAngles = new Vector3(0, 0, -sw * 40);
                        armR.localEulerAngles = new Vector3(0, 0, sw * 40);
                        body.anchoredPosition = new Vector2(0, 14 + Mathf.Abs(sw) * 10);
                        face.anchoredPosition = new Vector2(8, 4);
                        break;
                    }
                    case 4:   // a jump into the heart
                    {
                        var s = Slot();
                        float k = Mathf.Clamp01(t / 0.45f);
                        var target = s != null ? SlotPos(s) : from;
                        rt.anchoredPosition = Vector2.Lerp(from, target + new Vector2(0, 14), k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 90;
                        float sc = Mathf.Lerp(1f, 0.42f, k);
                        rt.localScale = new Vector3(Mathf.Sign(rt.localScale.x) * sc, sc, 1);
                        Grow(1 - k);
                        if (k >= 1) Done();
                        break;
                    }
                    case 5:   // leaving: jumps out of the player's heart
                    {
                        float k = Mathf.Clamp01(t / 0.5f);
                        rt.anchoredPosition = Vector2.Lerp(from, home, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 70;
                        rt.localScale = Vector3.one * Mathf.Lerp(0.42f, 1f, k);
                        rt.localEulerAngles = new Vector3(0, 0, Mathf.Sin(k * Mathf.PI) * 25);
                        if (k >= 1) { state = 6; t = 0; rt.localEulerAngles = Vector3.zero; AudioFx.Play("boing"); }
                        break;
                    }
                    case 6:   // legs, arms, eyes and a mouth again
                    {
                        float k = Mathf.Clamp01(t / 0.45f);
                        Grow(k < 0.85f ? k / 0.85f * 1.15f : Mathf.Lerp(1.15f, 1f, (k - 0.85f) / 0.15f));
                        if (k >= 1)
                        {
                            state = 7; t = 0;
                            prompt.text = "Сердечко убежало в Чубрик!";
                            prompt.gameObject.SetActive(true);
                            // runs out of the window, into the game (to the nearer side)
                            from = rt.anchoredPosition;
                            home = new Vector2((from.x < 0 ? -1 : 1) * (panel.rect.width / 2 + 160), from.y - 120);
                        }
                        break;
                    }
                    case 7:   // running away into the game, then gone
                    {
                        var d = home - rt.anchoredPosition;
                        float step = 620 * dt;
                        float sw = Mathf.Sin(t * 20);
                        legL.localEulerAngles = new Vector3(0, 0, sw * 38);
                        legR.localEulerAngles = new Vector3(0, 0, -sw * 38);
                        armL.localEulerAngles = new Vector3(0, 0, -sw * 50);
                        armR.localEulerAngles = new Vector3(0, 0, sw * 50);
                        body.anchoredPosition = new Vector2(0, 14 + Mathf.Abs(sw) * 12);
                        face.anchoredPosition = new Vector2(8, 4);
                        float dir = d.x < 0 ? -1 : 1;
                        float fade = Mathf.Clamp01(d.magnitude / 220f);
                        rt.localScale = new Vector3(dir * Mathf.Lerp(0.2f, 1f, fade), Mathf.Lerp(0.2f, 1f, fade), 1);
                        if (d.magnitude <= step)
                        {
                            Leaving = Mathf.Max(0, Leaving - 1);
                            Destroy(gameObject);
                            Window.Refresh();
                            break;
                        }
                        rt.anchoredPosition += d.normalized * step;
                        break;
                    }
                }
            }

            void Done()
            {
                Give(key, nick, peer?.podhat);
                AudioFx.Play("coin");
                Hud.Toast($"Сердечко у «{nick}»! Он теперь в «Любимых»", UIKit.Pink);
                Burst(rt.anchoredPosition);
                if (prompt) Destroy(prompt.gameObject);
                buddy = null;
                Destroy(gameObject);
                Window.Refresh();
            }

            void Burst(Vector2 at)
            {
                for (int i = 0; i < 8; i++)
                {
                    var h = new GameObject("Spark", typeof(RectTransform)).AddComponent<RawImage>();
                    h.transform.SetParent(panel, false);
                    h.raycastTarget = false;
                    h.texture = Podhats.HeartFull;
                    UIKit.Place(h.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(34, 34));
                    h.gameObject.AddComponent<Spark>().dir = Quaternion.Euler(0, 0, i * 45) * Vector2.up * 260;
                }
            }

            void OnDestroy()
            {
                if (buddy == this) buddy = null;
                if (prompt) Destroy(prompt.gameObject);
            }

            public void OnBeginDrag(PointerEventData e) { if (state == 2) dragging = true; }
            public void OnDrag(PointerEventData e)
            {
                if (!dragging) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, e.position, null, out var lp)) rt.anchoredPosition = lp;
            }
            public void OnEndDrag(PointerEventData e)
            {
                if (!dragging) return;
                dragging = false;
                home = rt.anchoredPosition;
                foreach (var r in panel.GetComponentsInChildren<RectTransform>())
                {
                    if (!r.name.StartsWith("Heart_")) continue;
                    var c = r.TransformPoint(r.rect.center);
                    var sp = RectTransformUtility.WorldToScreenPoint(null, c);
                    if ((sp - e.position).magnitude > 110) continue;
                    var b = r.GetComponent<UIButton>();
                    b?.OnClick?.Invoke();
                    return;
                }
            }
        }

        class Spark : MonoBehaviour
        {
            public Vector2 dir;
            float t;
            void Update()
            {
                t += Time.unscaledDeltaTime;
                var r = (RectTransform)transform;
                r.anchoredPosition += dir * Time.unscaledDeltaTime;
                dir *= 0.94f;
                r.localScale = Vector3.one * (1 - t / 0.8f);
                if (t > 0.8f) Destroy(gameObject);
            }
        }
    }
}
