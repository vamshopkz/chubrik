using System.Collections.Generic;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Vector2 = UnityEngine.Vector2;

namespace Chubrik
{
    /// <summary>
    /// 29.11: the real admin. Only a device where the secret admin code was typed (promo window) is the admin: it gets
    /// the admin panel (copy / place things, flying) and can ban a player by name. A ban is a retained line on the relay
    /// signed with the admin's key (RSA): every game checks the signature with the public key, so nobody can fake a ban
    /// even reading this code — the private key is here only encrypted with the admin code itself.
    /// A banned device can't play (a window says so) until the admin unbans it.
    /// </summary>
    public static class Admin
    {
        const string Check = "f03b2e73d453d3df85eb14de495fddadfec99194e2fb73ed74ffc13af9f7f5a4";
        const string NHex = "a1150df774069d100bdcded3c81a569a868f7013a3314ff9ef0d4e5dca2fbe7d8ac4da762c5f05d77ded66addefe82a14d5f88caf0ba0c6fd091059ebeec9a08fd774b010d996c9223d163f8a7ffbc765f0fa5efd06b4d0c7276ac62809f5bdb4e14993f5f588987d1e5de50edf0f1415ab4c5d81e2bb32ee6c52f321609eddc3ee875b7629ea19897860b16ce95a2d23deac2d351d913340d1c7ee6d3970c10e250b70fe9121b6807abf7f2fa5e4d17102293cde220df65abef8dca5ec0d54e5ba992887602d10e0134921953032a543f21a5a5b9c72b6f44ead90554324b4ff17398262d640297a76b98d262050ad1589ea27a266f4e7ca9e71ec6ce9bf03d";
        const string EncD = "35cb177cff8f8e2e0a0f2dfb834dc5dbdd09e07b31b87ae3cb73531953e3f152c6996ad7bfa71cecbfb4459a130c5096511f14efb4f629fb7643bf522cb7e96d5b25e78fa605e434812d3ba2f3da99c1015554ad51309b81385b2d178ff30b882356d512f5f4ef75197f3e2550dbc4e4d62926400c4e8b9e8ca4e802fecab453e49c621903e4d934dad42c962e5b33f285012f061987310d87de65f0621677beaaa20889e9680b700070a75ac8ba38004f23028a4a8393f4e0428ea021f6a77a33667c9c5e0563c8f2816b6b3a4621b4dbe95006ed71d90f8bd80fa19b368d1d13c4b604a57557bca9d77de58c6573ffac39cf67a8d27a6c570bdafc395df1c9";
        public const string BanTopic = "chubrik/v1/ban";
        const string PrefCode = "chubrik_admin_code", PrefBanned = "chubrik_banned";

        static int isAdmin = -1;
        static BigInteger d;   // the private key, only once the code was typed on this device
        public static bool Is
        {
            get
            {
                if (isAdmin < 0) { var code = PlayerPrefs.GetString(PrefCode, ""); isAdmin = code != "" && TryCode(code) ? 1 : 0; }
                return isAdmin == 1;
            }
        }

        static byte[] Sha(byte[] b) { using (var s = SHA256.Create()) return s.ComputeHash(b); }
        static byte[] Sha(string t) => Sha(Encoding.UTF8.GetBytes(t));
        static string Hex(byte[] b) { var sb = new StringBuilder(); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); }
        static byte[] FromHex(string h) { if (h.Length % 2 == 1) h = "0" + h; var b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = System.Convert.ToByte(h.Substring(i * 2, 2), 16); return b; }
        /// <summary>A positive big number from big-endian bytes.</summary>
        static BigInteger Big(byte[] be) { var le = new byte[be.Length + 1]; for (int i = 0; i < be.Length; i++) le[i] = be[be.Length - 1 - i]; return new BigInteger(le); }
        static string BigHex(BigInteger v) { var le = v.ToByteArray(); var sb = new StringBuilder(); bool lead = true; for (int i = le.Length - 1; i >= 0; i--) { if (lead && le[i] == 0) continue; lead = false; sb.Append(le[i].ToString("x2")); } return sb.Length == 0 ? "0" : sb.ToString(); }
        static BigInteger N => Big(FromHex(NHex));

        /// <summary>Is this the admin code? Then this device becomes the admin.</summary>
        public static bool TryCode(string code)
        {
            var nc = Promo.Norm(code);
            var h = Sha("chk|" + nc);
            for (int i = 1; i < 20000; i++) h = Sha(h);
            if (Hex(h) != Check) return false;
            var enc = FromHex(EncD);
            var ks = new List<byte>();
            for (int i = 0; ks.Count < enc.Length; i++) ks.AddRange(Sha("key|" + nc + "|" + i));
            var db = new byte[enc.Length];
            for (int i = 0; i < enc.Length; i++) db[i] = (byte)(enc[i] ^ ks[i]);
            d = Big(db);
            PlayerPrefs.SetString(PrefCode, code); PlayerPrefs.Save();
            isAdmin = 1;
            return true;
        }

        public static void Logout()
        {
            PlayerPrefs.DeleteKey(PrefCode); PlayerPrefs.Save();
            isAdmin = 0; d = BigInteger.Zero;
            Save.P.adminOn = false; Save.Write();
            AdminPanel.Close();
        }

        static string Sign(string body) => BigHex(BigInteger.ModPow(Big(Sha(body)), d, N));
        static bool Verify(string body, string sig)
        {
            try { return BigInteger.ModPow(Big(FromHex(sig)), 65537, N) == Big(Sha(body)); }
            catch { return false; }
        }

        /// <summary>For the autotest: a line signed here passes the check, a changed one does not.</summary>
        public static bool SelfTest() { if (!Is) return false; var b = "BAN|test|Вася|1"; var sig = Sign(b); return Verify(b, sig) && !Verify("BAN|test|Петя|1", sig); }

        // ---------------- bans ----------------

        /// <summary>What we know about bans from the relay: profile id → (nick, banned?).</summary>
        public static readonly Dictionary<string, (string nick, bool on)> Bans = new Dictionary<string, (string, bool)>();

        public static void Ban(string pid, string nick, bool on)
        {
            if (!Is || Online.I == null || string.IsNullOrEmpty(pid)) return;
            nick = Online.Clean(nick);
            string body = $"{(on ? "BAN" : "UNBAN")}|{pid}|{nick}|{Online.NowUnix}";
            Online.I.PublishAll(BanTopic + "/" + pid, body + "|" + Sign(body), true);
            Bans[pid] = (nick, on);
            Hud.Toast(on ? $"Игрок «{nick}» забанен" : $"Игрок «{nick}» разбанен", on ? UIKit.Red : UIKit.Lime);
            AudioFx.Play(on ? "zap" : "magic");
        }

        /// <summary>«BAN|pid|nick|time|sig» / «UNBAN|…» from the relay.</summary>
        public static void OnNet(string[] f)
        {
            if (f.Length < 5) return;
            string body = string.Join("|", f, 0, 4);
            if (!Verify(body, f[4])) return;
            bool on = f[0] == "BAN";
            Bans[f[1]] = (f[2], on);
            if (!Save.AllIds().Contains(f[1])) return;
            var list = new List<string>(PlayerPrefs.GetString(PrefBanned, "").Split(','));
            list.RemoveAll(s => s == "" || s == f[1]);
            if (on) list.Add(f[1]);
            PlayerPrefs.SetString(PrefBanned, string.Join(",", list)); PlayerPrefs.Save();
            if (on && !Is) ShowBanned();
            else if (!on) Hud.Toast("Админ тебя разбанил — можно играть!", UIKit.Lime);
        }

        /// <summary>This device is banned (and it is not the admin's).</summary>
        public static bool Banned => !Is && PlayerPrefs.GetString(PrefBanned, "").Trim(',') != "";

        public static void ShowBanned()
        {
            if (PlayerCtl.I != null && !PlayerCtl.I.MenuOrbit) Menus.Main();
            Window.Show("ТЫ ЗАБАНЕН", w =>
            {
                w.Text("Админ игры тебя забанил. Пока бан не снимут, играть нельзя.", 32, UIKit.Red);
                w.Text("Если это ошибка — попроси админа тебя разбанить.", 26);
            }, 900, 420);
        }

        /// <summary>The admin is the only one who may be called «Админ».</summary>
        public static bool NickAllowed(string nick)
        {
            if (Is) return true;
            var n = Promo.Norm(nick);
            foreach (var bad in new[] { "админ", "admin", "адмін", "администратор", "модератор" })
                if (n.Contains(Promo.Norm(bad))) return false;
            return true;
        }

        // ---------------- 06.12 the admin renames a player ----------------

        public const string NickTopic = "chubrik/v1/nick";
        /// <summary>Profile id → the nickname the admin gave (signed «NICK|pid|nick|time|sig», kept on the relay).</summary>
        public static readonly Dictionary<string, string> Renames = new Dictionary<string, string>();

        public static void Rename(string pid, string nick)
        {
            if (!Is || Online.I == null || string.IsNullOrEmpty(pid)) return;
            nick = Online.Clean(nick);
            if (nick == "") return;
            string body = $"NICK|{pid}|{nick}|{Online.NowUnix}";
            Online.I.PublishAll(NickTopic + "/" + pid, body + "|" + Sign(body), true);
            ApplyNick(pid, nick);
            Hud.Toast($"Ник поменян на «{nick}»", UIKit.Lime);
        }

        public static void OnNick(string[] f)
        {
            if (f.Length < 5 || string.IsNullOrEmpty(f[1]) || string.IsNullOrEmpty(f[2])) return;
            if (!Verify(string.Join("|", f, 0, 4), f[4])) return;
            ApplyNick(f[1], f[2]);
        }

        static void ApplyNick(string pid, string nick)
        {
            Renames[pid] = nick;
            var on = Online.I;
            if (on != null)
            {
                if (on.Records.TryGetValue(pid, out var r)) r.nick = nick;
                foreach (var p in on.Peers.Values) if (p.pid == pid) p.nick = nick;
            }
            // it is us: our nickname changes
            if (Save.P != null && Save.P.id == pid && Save.P.nick != nick)
            {
                Save.P.nick = nick; Save.Write();
                on?.HelloSoon();
                Hud.Toast($"Админ поменял тебе ник на «{nick}»", UIKit.Orange);
            }
        }

        /// <summary>The nickname to show for a profile (the admin's one wins).</summary>
        public static string NickFor(string pid, string nick) => pid != null && Renames.TryGetValue(pid, out var n) ? n : nick;

        // ---------------- the ban window ----------------

        static string filter = "";

        public static void BanWindow()
        {
            if (!Is) return;
            Window.Show("БАН ИГРОКА", w =>
            {
                w.Text("Напиши имя игрока или выбери из списка", 26);
                var holder = UIKit.Rect("BanSearch", w.Content);
                holder.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 92;
                var input = UIKit.Input(holder, "Имя игрока", 30, 32);
                UIKit.Place(input.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(620, 84));
                var find = UIKit.Button(holder, "НАЙТИ", UIKit.Blue, () => { filter = input.text; Window.Refresh(); }, 28);
                UIKit.Place(find.Bg.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(260, 84));
                input.text = filter;
                input.onEndEdit.AddListener(t => { filter = t; Window.Refresh(); });
                int shown = 0;
                var on = Online.I;
                var f = Promo.Norm(filter);
                if (on != null)
                    foreach (var r in on.Records.Values)
                    {
                        if (r.old || string.IsNullOrEmpty(r.pid) || r.pid == Save.P.id) continue;
                        if (f != "" && !Promo.Norm(r.nick).Contains(f)) continue;
                        bool banned = Bans.TryGetValue(r.pid, out var b) && b.on;
                        string pid = r.pid, nick = string.IsNullOrEmpty(r.nick) ? "Игрок" : r.nick;
                        w.Row((banned ? "⛔ " : "") + nick, banned ? "Забанен" : $"Монеты {UIKit.Num(r.coins)} · миров {r.worlds}", banned ? "РАЗБАНИТЬ" : "ЗАБАНИТЬ", banned ? UIKit.Green : UIKit.Red,
                            () => { Ban(pid, nick, !banned); Window.Refresh(); });
                        if (++shown >= 60) break;
                    }
                if (shown == 0) w.Text(on == null || !on.Connected ? "Нет связи с сетью — список игроков пуст" : "Никого не нашли", 26, UIKit.Muted);
                w.Row("Выйти из админа", "На этом устройстве больше не будет админ-панели", "ВЫЙТИ", UIKit.Blue, () => { Logout(); Window.Close(); Hud.Toast("Ты больше не админ на этом устройстве", UIKit.Muted); });
            }, 1000, 680);
        }
    }
}
