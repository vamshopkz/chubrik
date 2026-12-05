using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chubrik
{
    /// <summary>
    /// Menu → «Игроки онлайн»: everyone playing right now — 04.12 each shown as their podhat + nickname (no skin).
    /// 18.11: nobody comes to you by themselves — under every picture there is «Пригласить»; the other player
    /// accepts or declines. «Выйти из комнаты» ends playing together.
    /// </summary>
    public static class PlayersUI
    {
        /// <summary>04.12: 0 everyone online (only hearts), 1 «Любимые» (connect to them), 2 «Кто добавил меня».</summary>
        static int mode;
        static string query = "";
        public static int Mode => mode;

        public static void Open() => Show(0);
        public static void OpenLoved() => Show(1);
        public static void OpenLovedBy() => Show(2);

        static void Show(int m)
        {
            mode = m;
            var win = Window.Show(m == 1 ? "ЛЮБИМЫЕ" : m == 2 ? "КТО ДОБАВИЛ МЕНЯ" : "ИГРОКИ ОНЛАЙН", Fill, 1100, 800);
            win.gameObject.AddComponent<Refresher>();
        }

        public static void Search(string q) { query = q ?? ""; if (UIRoot.Open != null) Window.Refresh(); }

        static bool Match(string nick) => query.Length == 0 || (nick ?? "").IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0;

        static void Fill(Window w)
        {
            var on = Online.I;
            if (on == null || !on.Connected)
            {
                w.Text("Подключаюсь к интернету…", 30, UIKit.Muted);
                w.Footer.text = "Нужен интернет";
                return;
            }
            if (mode != 2 && on.RoomWith != null)
            {
                var room = on.RoomPeer;
                w.Row(room != null && room.nick != "" ? "Ты в комнате с игроком «" + room.nick + "»" : "Ты в комнате с другом", room != null ? "Он сейчас: " + Online.WorldName(room.world) : null, "ВЫЙТИ ИЗ КОМНАТЫ", UIKit.Red, () => on.LeaveRoom());
            }
            if (mode == 1)
            {
                if (Online.Locked)
                    w.Row($"Комната заблокирована до {Online.LockTime(Save.P.roomLockUntil)}", "Никто не может прислать тебе приглашение", "ОТКРЫТЬ КОМНАТУ", UIKit.Green, () => { Online.LockRoom(0); Hud.Toast("Комната снова открыта", UIKit.Lime); Window.Refresh(); }, true, UIKit.Red);
                else
                    w.Row("Заблокировать комнату", "Пока закрыто, тебе не придут приглашения", "ЗАБЛОКИРОВАТЬ", UIKit.Red, LockUI.Open, true, UIKit.Red);
            }
            if (mode == 0) Podhats.SelfRow(w);
            // the three lists
            var tabs = UIKit.Rect("Tabs", w.Content);
            tabs.gameObject.AddComponent<LayoutElement>().minHeight = 80;
            void Tab(int m, string label, Color c, float x)
            {
                var b = UIKit.Button(tabs, label, mode == m ? UIKit.Gold : c, () => Show(m), 22, "Tab" + m);
                UIKit.Place(b.Bg.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(334, 74));
            }
            Tab(0, "ВСЕ ИГРОКИ", UIKit.Violet, 0);
            Tab(1, $"ЛЮБИМЫЕ ({Hearts.Count})", UIKit.Red, 348);
            Tab(2, $"КТО ДОБАВИЛ МЕНЯ ({Hearts.ByCount})", UIKit.Pink, 696);
            // search by nickname + the heart
            var bar = UIKit.Rect("Tools", w.Content);
            bar.gameObject.AddComponent<LayoutElement>().minHeight = 86;
            var input = UIKit.Input(bar, "Поиск по нику", 16, 28);
            input.text = query;
            UIKit.Place(input.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(420, 78));
            var find = UIKit.Button(bar, query.Length > 0 ? "СБРОС" : "НАЙТИ", UIKit.Blue, () => { if (query.Length > 0 && input.text == query) Search(""); else Search(Online.Clean(input.text)); }, 24, "Find");
            UIKit.Place(find.Bg.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(430, 0), new Vector2(180, 78));
            var call = UIKit.Button(bar, "ВЫЗВАТЬ СЕРДЕЧКО", UIKit.Pink, () => Hearts.Call(w), 24, "CallHeart");
            UIKit.Place(call.Bg.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(620, 0), new Vector2(410, 78));

            // who to show
            var items = new List<(string key, string nick, Online.Peer peer, string podhat)>();
            if (mode == 0)
            {
                foreach (var p in on.Peers.Values) if (Match(p.nick)) items.Add((p.Key, p.nick, p, p.podhat));
                items.Sort((a, b) => (b.peer.SameVersion ? 1 : 0) - (a.peer.SameVersion ? 1 : 0));
            }
            else
            {
                var src = mode == 1 ? Hearts.All() : Hearts.AllBy();
                var online = new List<(string, string, Online.Peer, string)>(); var away = new List<(string, string, Online.Peer, string)>();
                foreach (var e in src)
                {
                    var p = on.ByKey(e.key);
                    if (p != null) { if (mode == 1) Hearts.Seen(p); if (Match(p.nick)) online.Add((e.key, p.nick, p, p.podhat)); }
                    else if (Match(e.nick)) away.Add((e.key, e.nick, null, e.podhat));
                }
                items.AddRange(online); items.AddRange(away);
            }
            if (items.Count == 0)
            {
                if (query.Length > 0) w.Text($"Никого с ником «{query}» нет.", 30);
                else if (mode == 1) { w.Text("Пока никого нет.", 32); w.Text("Нажми «ВЫЗВАТЬ СЕРДЕЧКО» и отправь его игроку — он появится здесь, и к нему можно будет подключиться.", 26, UIKit.Muted); }
                else if (mode == 2) { w.Text("Тебе пока никто не поставил сердечко.", 32); w.Text("Когда игрок добавит тебя в любимые, он появится здесь.", 26, UIKit.Muted); }
                else { w.Text("Сейчас больше никто не играет.", 32); w.Text("Позови друга: когда он зайдёт в игру, он появится здесь.", 26, UIKit.Muted); }
                w.Footer.text = "Список обновляется сам";
                return;
            }
            w.Text(mode == 0 ? "Нажми «Сердечко» — игрок попадёт в «Любимые»"
                : mode == 1 ? "Твои любимые: нажми «Подключиться», когда игрок в игре"
                : "Эти игроки поставили тебе сердечко", 24, UIKit.Gold);
            var grid = UIKit.Rect("Players", w.Content);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(240, 286); gl.spacing = new Vector2(14, 14); gl.padding = new RectOffset(4, 4, 4, 4);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
            foreach (var it in items)
            {
                var pr = it.peer;
                var tex = pr != null ? Podhats.TexOf(pr) : Podhats.Tex(it.podhat);
                if (mode == 0)
                {
                    // 04.12 instead of «Пригласить» — the heart (it runs into the player's heart / runs away from it)
                    var k = it.key; var nk = it.nick;
                    bool lv = Hearts.Loved(k);
                    Tile(grid, k, nk, tex, pr.SameVersion, lv ? "УБРАТЬ СЕРДЕЧКО" : "СЕРДЕЧКО", lv ? new Color(0.55f, 0.35f, 0.5f) : UIKit.Pink,
                        () => { if (Hearts.Loved(k)) Hearts.Remove(k, nk); else Hearts.Send(k, nk, pr); }, lv ? 18 : 24, pr);
                    continue;
                }
                if (pr == null) { Tile(grid, it.key, it.nick, tex, false, "НЕ В ИГРЕ", new Color(0.4f, 0.4f, 0.5f), () => Hud.Toast("Этот игрок сейчас не в игре", UIKit.Orange), 22, null); continue; }
                bool ok = pr.SameVersion;
                bool inRoom = on.RoomWith == pr.id, waiting = on.Invitation(pr.id);
                System.Action act = !ok ? () => { AudioFx.Play("error"); Hud.Toast("У этого игрока другая версия игры — " + pr.ver, UIKit.Orange); }
                    : inRoom ? () => Hud.Toast("Вы уже играете вместе", UIKit.Lime)
                    : (System.Action)(() => { Online.I.Invite(pr); Window.Refresh(); });
                bool closed = pr.Locked && !inRoom;
                Tile(grid, it.key, it.nick, tex, ok,
                    inRoom ? "ВМЕСТЕ" : closed ? "ЗАКРЫТО до " + Online.LockTime(pr.lockUntil) : waiting ? "ЖДЁМ…" : "ПОДКЛЮЧИТЬСЯ",
                    inRoom ? UIKit.Lime : closed ? new Color(0.45f, 0.4f, 0.5f) : ok ? UIKit.Green : new Color(0.4f, 0.4f, 0.5f), act, closed ? 17 : 22, pr);
            }
            w.Footer.text = mode == 1 ? $"Любимых: {Hearts.Count}" : mode == 2 ? $"Добавили тебя: {Hearts.ByCount}" : $"Сейчас играют: {on.Peers.Count}";
        }

        /// <summary>A player: podhat square, the heart place + nickname, (in the lists of loved ones) the button.</summary>
        static void Tile(Transform grid, string key, string nick, Texture podhat, bool ok, string btn, Color btnColor, System.Action act, float btnFont, Online.Peer peer)
        {
            var tile = UIKit.Img(grid, UIKit.Btn, ok ? Color.white : new Color(1, 1, 1, 0.55f), "Player", true);
            Podhats.Square(tile.transform, podhat, new Vector2(0.5f, 1), new Vector2(0, -8), 150);
            var sq = tile.transform.Find("Podhat") as RectTransform; if (sq) sq.pivot = new Vector2(0.5f, 1);
            var slot = new GameObject("Heart_" + key, typeof(RectTransform)).AddComponent<RawImage>();
            slot.transform.SetParent(tile.transform, false);
            bool loved = Hearts.Loved(key);
            slot.texture = loved ? Podhats.HeartFull : Podhats.HeartEmpty;
            UIKit.Place(slot.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -164), new Vector2(54, 54));
            var hb = slot.gameObject.AddComponent<UIButton>();
            hb.OnClick = () => Hearts.SlotTapped(key, nick, slot.rectTransform, peer);
            var n = UIKit.Txt(tile.transform, string.IsNullOrEmpty(nick) ? "Игрок" : nick, 26, UIKit.Ink, TextAlignmentOptions.MidlineLeft, false);
            UIKit.Place(n.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(66, -164), new Vector2(168, 54));
            n.enableAutoSizing = true; n.fontSizeMin = 14; n.fontSizeMax = 26;
            if (peer != null && Online.I != null && Online.I.Peers.ContainsKey(peer.id))
            {
                // 05.12 the eye: watch this player (they don't see us — only an eye over their head)
                var pp = peer;
                var eb = UIKit.Button(tile.transform, "", UIKit.Violet, () => Spy.Start(pp), 20, "Eye_" + key);
                UIKit.Place(eb.Bg.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(62, 56));
                var ei = new GameObject("Icon", typeof(RectTransform)).AddComponent<RawImage>();
                ei.transform.SetParent(eb.Bg.transform, false);
                ei.texture = Spy.EyeTex(); ei.raycastTarget = false;
                UIKit.Fill(ei.rectTransform, 6, 4, 6, 4);
            }
            if (btn == null) return;
            var inv = UIKit.Button(tile.transform, btn, btnColor, act, btnFont, "Invite");
            UIKit.Place(inv.Bg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(222, 54));
        }

        /// <summary>Redraws the list when someone comes or goes (or moves to another world).</summary>
        class Refresher : MonoBehaviour
        {
            string last;
            float t;
            Window win;
            void Start() { win = GetComponent<Window>(); last = Signature(); }
            void Update()
            {
                if ((t += Time.unscaledDeltaTime) < 1f) return;
                t = 0;
                if (UIRoot.Open != win) return;
                var s = Signature();
                if (s != last) { last = s; Window.Refresh(); }
            }
            static string Signature()
            {
                var on = Online.I;
                if (on == null) return "";
                var sb = new StringBuilder(on.Connected ? "c" : "n");
                var keys = new List<string>(on.Peers.Keys); keys.Sort();
                foreach (var k in keys) { var p = on.Peers[k]; sb.Append(k).Append(p.nick).Append(p.podhat).Append(Podhats.Tex(p.podhat, p.look) != null); }
                sb.Append(Hearts.Count).Append(Hearts.ByCount);
                sb.Append(on.RoomWith);
                foreach (var k in keys) { if (on.Invitation(k)) sb.Append('i').Append(k); if (on.Peers[k].Locked) sb.Append('L').Append(k); }
                sb.Append(Online.Locked);
                return sb.ToString();
            }
        }
    }
}

namespace Chubrik
{
    /// <summary>18.11: «X зовёт тебя играть вместе» — accept or decline (it goes away by itself after 30 s).</summary>
    public static class InviteUI
    {
        static GameObject root;
        public static bool IsOpen => root != null;
        static string from;

        public static void Show(string id, string nick)
        {
            Close();
            from = id;
            var panel = UIKit.Img(UIRoot.TopLayer, UIKit.Panel, Color.white, "Invite", true);
            UIKit.Place(panel.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(820, 250));
            root = panel.gameObject;
            var t = UIKit.Txt(panel.transform, $"«{nick}» зовёт тебя играть вместе!", 34, UIKit.Gold);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(780, 60));
            t.enableAutoSizing = true; t.fontSizeMin = 20; t.fontSizeMax = 34;
            var yes = UIKit.Button(panel.transform, "ПРИНЯТЬ", UIKit.Green, () => { var f = from; Close(); Window.Close(); Online.I?.Accept(f); }, 30, "Accept");
            UIKit.Place(yes.Bg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 26), new Vector2(340, 90));
            var no = UIKit.Button(panel.transform, "ОТКАЗАТЬСЯ", UIKit.Red, () => { var f = from; Close(); Online.I?.Decline(f); }, 30, "Decline");
            UIKit.Place(no.Bg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(190, 26), new Vector2(340, 90));
            root.AddComponent<Timeout>();
            AudioFx.Play("token");
            Menus.Unlock();
        }

        public static void Close()
        {
            if (root) Object.Destroy(root);
            root = null;
        }

        class Timeout : MonoBehaviour
        {
            float t;
            void Update() { if ((t += Time.unscaledDeltaTime) > 30f) { var f = from; Close(); Online.I?.Decline(f); } }
        }
    }
}

namespace Chubrik
{
    /// <summary>19.11 «Заблокировать комнату»: ready times or an exact one (hours and minutes) — shows until when.</summary>
    public static class LockUI
    {
        static int hours, minutes = 30;

        public static void Open()
        {
            Window.Show("ЗАБЛОКИРОВАТЬ КОМНАТУ", w =>
            {
                w.Text("Пока комната закрыта, никто не сможет прислать тебе приглашение.", 26, UIKit.Muted);
                var presets = new (string, int)[] { ("5 мин", 5), ("15 мин", 15), ("30 мин", 30), ("1 час", 60), ("2 часа", 120), ("6 часов", 360), ("1 день", 1440) };
                var chips = new System.Collections.Generic.List<(string, Color, bool, System.Action)>();
                foreach (var (label, m) in presets) { int mm = m; chips.Add((label, UIKit.Blue, hours * 60 + minutes == mm, () => { hours = mm / 60; minutes = mm % 60; Window.Refresh(); })); }
                w.Chips("Быстро выбрать", chips);
                w.Chips($"Часы: {hours}", new (string, Color, bool, System.Action)[]
                {
                    ("−1 ч", UIKit.Orange, false, () => { hours = Mathf.Max(0, hours - 1); Window.Refresh(); }), ("+1 ч", UIKit.Green, false, () => { hours = Mathf.Min(48, hours + 1); Window.Refresh(); }),
                    ("−5 ч", UIKit.Orange, false, () => { hours = Mathf.Max(0, hours - 5); Window.Refresh(); }), ("+5 ч", UIKit.Green, false, () => { hours = Mathf.Min(48, hours + 5); Window.Refresh(); }),
                });
                w.Chips($"Минуты: {minutes}", new (string, Color, bool, System.Action)[]
                {
                    ("−1", UIKit.Orange, false, () => { minutes = Mathf.Max(0, minutes - 1); Window.Refresh(); }), ("+1", UIKit.Green, false, () => { minutes = Mathf.Min(59, minutes + 1); Window.Refresh(); }),
                    ("−10", UIKit.Orange, false, () => { minutes = Mathf.Max(0, minutes - 10); Window.Refresh(); }), ("+10", UIKit.Green, false, () => { minutes = Mathf.Min(59, minutes + 10); Window.Refresh(); }),
                });
                int total = hours * 60 + minutes;
                string until = total > 0 ? Online.LockTime(Online.NowUnix + total * 60L) : "—";
                w.Row(total > 0 ? $"Закрыть на {(hours > 0 ? hours + " ч " : "")}{minutes} мин — до {until}" : "Выбери время", null, "ЗАБЛОКИРОВАТЬ", UIKit.Red, () =>
                {
                    Online.LockRoom(total);
                    AudioFx.Play("click");
                    Hud.Toast($"Комната заблокирована до {until}", UIKit.Orange);
                    PlayersUI.Open();
                }, total > 0, UIKit.Red);
                w.Row("Назад", null, "НАЗАД", UIKit.Blue, PlayersUI.Open);
            }, 1100, 760);
        }

        /// <summary>Tests: set the chosen time.</summary>
        public static void Set(int h, int m) { hours = h; minutes = m; }
    }
}
