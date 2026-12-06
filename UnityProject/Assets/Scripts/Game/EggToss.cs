using UnityEngine;
using static Chubrik.Parts;

namespace Chubrik
{
    /// <summary>
    /// 06.12 «Яйцеброс» — our other game (three.js, in the browser). A portal in the lobby and a menu button take
    /// the player there: in the browser the same tab goes to the game (Чубрик is left), on the phone the browser opens it.
    /// </summary>
    public static class EggToss
    {
        public const string Url = "https://vamshopkz.github.io/egg-toss/";
        public static readonly Vector3 PortalPos = new Vector3(-4.35f, 0, 20.4f);   // 06.12 the left top corner, behind the wardrobe (like the ruins portal in the right corner)
        public static int Went;   // tests: how many times we left for it

        /// <summary>«Перейти в Яйцеброс?» — then go.</summary>
        public static void Ask()
        {
            Window.Show("ЯЙЦЕБРОС", w =>
            {
                w.Text("Другая наша игра: бросай яйцо как можно выше, разбивай его и выводи питомцев — обычных, золотых, алмазных и даже «Админ Пэта»!", 28);
                w.Text("Чубрик сохранится — сюда можно вернуться в любой момент.", 24, UIKit.Muted);
                w.Row("Перейти в Яйцеброс", Application.platform == RuntimePlatform.WebGLPlayer ? "Откроется вместо Чубрика" : "Откроется в браузере телефона", "ПЕРЕЙТИ", UIKit.Gold, Go, true, UIKit.Gold);
                w.Footer.text = "vamshopkz.github.io/egg-toss";
            }, 980, 470);
        }

        public static void Go()
        {
            Save.Write();
            WebBridge.SyncFiles();
            Window.Close();
            Went++;
            AudioFx.Play("portal");
            Hud.Toast("Летим в Яйцеброс!", UIKit.Gold);
            if (Boot.Arg("-autotest") != null || Application.isEditor) return;   // tests: don't really leave
            WebBridge.Go(Url);   // WebGL: the same tab; elsewhere: the browser
        }

        /// <summary>The portal in the lobby: a golden arch with a big spotted egg on top.</summary>
        public static void BuildPortal(Transform root, Vector3 c, float yaw)
        {
            var t = Node("PortalEggToss", root, c, new Vector3(0, yaw, 0));
            var pillar = M("FFF4DC", 0.4f); var gold = M("FFC83A", 0.85f, 0.7f);
            foreach (var sd in new[] { -1, 1 })
            {
                Lobby.Solid(PrimitiveType.Cube, new Vector3(sd * 3, 3, 0), new Vector3(1.2f, 6, 1.4f), pillar, default, t);
                Cy(t, new Vector3(sd * 3, 6.05f, 0), new Vector3(1.5f, 0.12f, 1.7f), gold);
                Cy(t, new Vector3(sd * 3, 0.1f, 0), new Vector3(1.5f, 0.2f, 1.7f), gold);
            }
            Lobby.Solid(PrimitiveType.Cube, new Vector3(0, 6.5f, 0), new Vector3(7.6f, 1, 1.6f), gold, default, t);
            var surf = Cy(t, new Vector3(0, 3, 0), new Vector3(4.8f, 0.02f, 5.8f), Add("FFB52E", 0.55f), new Vector3(90, 0, 0));
            surf.AddComponent<Spin>().axis = Vector3.up;
            var s2 = Cy(t, new Vector3(0, 3, 0.05f), new Vector3(3.4f, 0.02f, 4f), Add("FFFFFF", 0.3f), new Vector3(90, 0, 0));
            s2.AddComponent<Pulse>();
            // the big egg on top, with coloured spots, slowly rocking
            var egg = Node("Egg", t, new Vector3(0, 8.7f, 0));
            S(egg, Vector3.zero, new Vector3(2.1f, 2.8f, 2.1f), M("FFF8EA", 0.5f));
            var spots = new[] { "FF5FA2", "3DB7FF", "6EDC3C", "B57CFF", "FF8A3D" };
            for (int k = 0; k < 9; k++)
            {
                float a = k * 2.4f, y = -0.7f + (k % 3) * 0.6f;
                float r = Mathf.Sqrt(Mathf.Max(0.05f, 1 - (y / 1.4f) * (y / 1.4f))) * 1.02f;
                S(egg, new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), new Vector3(0.42f, 0.42f, 0.12f), M(spots[k % spots.Length], 0.4f), new Vector3(0, a * Mathf.Rad2Deg, 0));
            }
            egg.gameObject.AddComponent<Bob>().amp = 0.25f;
            egg.gameObject.AddComponent<Spin>().speed = 25;
            var tx = Prim.Text(t, "ЯЙЦЕБРОС", new Vector3(0, 6.5f, -0.85f), 7, new Color(0.45f, 0.2f, 0.05f));
            tx.transform.localRotation = Quaternion.identity;
            var t2 = Prim.Text(t, "ДРУГАЯ ИГРА — ЗАХОДИ!", new Vector3(0, 0.6f, -1.2f), 3.4f, Hex("FFB52E"));
            t2.transform.localRotation = Quaternion.identity;
            Zones.Add(t.TransformPoint(new Vector3(0, 0, -1.2f)), 2.6f, "ЯЙЦЕБРОС — другая игра", Ask, () => Worlds.Current == 1);
        }
    }
}
