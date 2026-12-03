using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadMansHand.Full
{
    // Original pixel artwork generated in code. All concealed cards share one back sprite.
    public static class ProceduralArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Color32 C(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString("#" + h, out c);
            return c;
        }

        public static Sprite SpriteFor(string key)
        {
            key = (key ?? "back").ToLowerInvariant();
            Sprite s;
            if (cache.TryGetValue(key, out s))
                return s;
            var preserved=ApprovedArt.Find(key);
            if(preserved!=null){cache[key]=preserved;return preserved;}
            P p = key == "room" ? Room() : key == "chair" || key == "prisoner" ? Person(key == "chair") : key == "coin" ? Coin() : Card(key);
            var t = new Texture2D(p.w, p.h, TextureFormat.RGBA32, false);
            t.name = "DMH original art / " + key;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(p.d);
            t.Apply(false, true);
            s = Sprite.Create(t, new Rect(0, 0, p.w, p.h), new Vector2(.5f, .5f), 100);
            s.name = key;
            cache[key] = s;
            return s;
        }

        static P Room()
        {
            var p = new P(640, 360);
            p.Box(0, 0, 640, 360, C("122328"));
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 12; c++)
                {
                    int x = c * 64 - r % 2 * 32, y = r * 31;
                    p.Line(x, y, x + 60, y, C("27373A"));
                    p.Line(x + 60, y, x + 60, y + 28, C("1B2D31"));
                }

            p.Box(0, 238, 640, 122, C("0D191D"));
            for (int x = -600; x < 1200; x += 90)
                p.Line(320 + (x - 320) / 3, 238, x, 359, C("26302E"));
            for (int y = 250; y < 360; y += 24)
                p.Line(0, y, 639, y, C("0A171C"));
            foreach (int x in new[]{35, 595})
            {
                p.Box(x, 0, 9, 245, C("101C20"));
                p.Box(x + 8, 0, 3, 245, C("3B4641"));
            }

            foreach (int x in new[]{58, 514})
            {
                p.Box(x - 3, 45, 74, 103, C("0B161A"));
                p.Box(x, 48, 68, 97, C("203438"));
                p.Box(x + 4, 52, 60, 89, C("15252B"));
                for (int i = 0; i < 4; i++)
                    p.Box(x + 9 + i * 15, 51, 3, 91, C("344449"));
            }

            p.Box(278, 34, 84, 54, C("3F4034"));
            p.Box(282, 38, 76, 46, C("17262B"));
            p.Box(300, 52, 40, 4, C("B18A50"));
            p.Box(307, 60, 26, 3, C("665E43"));
            foreach (int x in new[]{193, 447})
            {
                p.Box(x - 2, 0, 4, 51, C("646451"));
                p.Box(x - 9, 47, 18, 5, C("B89A5A"));
                p.Box(x - 13, 52, 26, 5, C("9F824E"));
                p.Box(x - 7, 57, 14, 4, C("ECD39B"));
                for (int y = 62; y < 127; y++)
                {
                    int half = 8 + (y - 62) / 3;
                    p.Line(x - half, y, x + half, y, C("303126"));
                }
            }

            for (int y = 188; y < 277; y++)
            {
                int l = 152 - (y - 188) / 2, r = 488 + (y - 188) / 2;
                p.Line(l, y, r, y, C(y < 193 ? "977247" : "67452E"));
            }

            p.Box(109, 276, 423, 9, C("342B25"));
            p.Box(116, 285, 410, 3, C("9B7446"));
            p.Box(126, 289, 20, 62, C("352C26"));
            p.Box(492, 289, 20, 62, C("352C26"));
            for (int y = 201; y < 272; y += 17)
            {
                p.Line(153 - (y - 188) / 2, y, 487 + (y - 188) / 2, y, C("493829"));
                p.Line(155 - (y - 188) / 2, y + 1, 485 + (y - 188) / 2, y + 1, C("795138"));
            }

            var rng = new System.Random(91);
            for (int i = 0; i < 70; i++)
            {
                int y = rng.Next(199, 271), x = rng.Next(167, 470);
                p.Line(x, y, x + rng.Next(5, 25), y, C("725039"));
            }

            return p;
        }

        static P Card(string kind)
        {
            var p = new P(72, 104);
            p.Box(1, 2, 70, 101, C("0B171A"));
            p.Box(2, 1, 68, 101, C("D6BD85"));
            p.Box(4, 3, 64, 97, C("E8D9AF"));
            p.Box(6, 5, 60, 93, C("C8B583"));
            p.Box(7, 6, 58, 91, C("E8D9AF"));
            if (kind == "back")
            {
                p.Box(7, 6, 58, 91, C("254446"));
                p.Box(10, 9, 52, 85, C("142D32"));
                for (int y = 12; y < 92; y += 8)
                    for (int x = 13; x < 61; x += 8)
                    {
                        p.Put(x, y, C("49625A"));
                        p.Put(x + 1, y + 1, C("49625A"));
                    }

                p.Diamond(36, 51, 22, 34, C("AC8B51"));
                p.Diamond(36, 51, 19, 30, C("355457"));
                p.Diamond(36, 51, 14, 22, C("192E32"));
                Crown(p, 23, 40);
                return p;
            }

            p.Box(11, 22, 50, 61, C("C4B286"));
            p.Box(13, 24, 46, 57, C("D9C698"));
            if (kind == "king" || kind == "crown")
            {
                p.Box(20, 57, 32, 22, C("304348"));
                p.Box(17, 66, 38, 13, C("26373B"));
                p.Box(30, 45, 12, 16, C("A87652"));
                p.Box(25, 34, 22, 18, C("BA8E61"));
                p.Box(22, 37, 5, 18, C("3D3230"));
                p.Box(45, 37, 5, 18, C("3D3230"));
                p.Box(26, 47, 20, 5, C("D7BE83"));
                p.Box(28, 52, 16, 8, C("6B513B"));
                p.Box(28, 40, 4, 3, C("17282B"));
                p.Box(40, 40, 4, 3, C("17282B"));
                Crown(p, 23, 23);
                p.Line(29, 61, 36, 78, C("CBAC68"));
                p.Line(43, 61, 36, 78, C("CBAC68"));
                p.Box(34, 64, 4, 4, C("BE6748"));
            }
            else if (kind == "slave")
            {
                p.Box(22, 57, 29, 22, C("6D4D44"));
                p.Box(28, 45, 15, 15, C("946C4D"));
                p.Box(23, 29, 26, 23, C("4A4137"));
                p.Box(27, 35, 18, 16, C("AF825B"));
                p.Box(28, 38, 4, 3, C("19292A"));
                p.Box(40, 38, 4, 3, C("19292A"));
                p.Box(21, 28, 30, 10, C("263B3D"));
                p.Box(24, 31, 24, 5, C("4B5A50"));
                p.Box(19, 63, 35, 5, C("7B8270"));
                p.Box(17, 62, 7, 8, C("34484A"));
                p.Box(49, 62, 7, 8, C("34484A"));
                for (int i = 0; i < 5; i++)
                    p.Box(24 + i * 5, 64 + i % 2, 4, 3, C("C0BE99"));
            }
            else
            {
                p.Box(20, 57, 33, 22, C("55706B"));
                p.Box(28, 46, 15, 15, C("B78459"));
                p.Box(24, 31, 24, 23, C("C59C69"));
                p.Box(23, 29, 26, 8, C("483E32"));
                p.Box(21, 34, 4, 14, C("483E32"));
                p.Box(29, 40, 4, 3, C("203235"));
                p.Box(40, 40, 4, 3, C("203235"));
                p.Box(31, 49, 11, 2, C("6F4C38"));
                p.Box(32, 62, 8, 17, C("D4BC87"));
            }

            p.Line(15, 88, 56, 88, C("A48B59"));
            p.Box(26, 92, 20, 2, C("AF9967"));
            return p;
        }

        static P Person(bool chair)
        {
            var p = new P(64, 96);
            p.Box(10, 8, 44, 69, C("241F1D"));
            p.Box(13, 11, 38, 62, C("6C4934"));
            p.Box(16, 14, 32, 55, C("3A3530"));
            for (int y = 17; y < 67; y += 12)
                p.Box(17, y, 30, 2, C("51412F"));
            p.Box(10, 71, 7, 25, C("5B4432"));
            p.Box(47, 71, 7, 25, C("5B4432"));
            p.Box(4, 51, 11, 8, C("7E5C3D"));
            p.Box(49, 51, 11, 8, C("7E5C3D"));
            p.Box(5, 59, 5, 26, C("433A2E"));
            p.Box(54, 59, 5, 26, C("433A2E"));
            p.Box(27, 0, 10, 8, C("71756A"));
            if (!chair)
            {
                p.Box(21, 40, 22, 28, C("546765"));
                p.Box(18, 48, 28, 17, C("455A58"));
                p.Box(24, 30, 16, 17, C("A27D57"));
                p.Box(21, 18, 22, 20, C("B28D65"));
                p.Box(20, 16, 24, 8, C("373532"));
                p.Box(26, 27, 3, 2, C("1C2F31"));
                p.Box(36, 27, 3, 2, C("1C2F31"));
                p.Box(28, 35, 8, 2, C("71533F"));
                p.Box(9, 52, 13, 5, C("A1815B"));
                p.Box(43, 52, 13, 5, C("A1815B"));
                p.Box(9, 53, 5, 6, C("3B4240"));
                p.Box(51, 53, 5, 6, C("3B4240"));
                p.Box(21, 67, 9, 23, C("253C40"));
                p.Box(35, 67, 9, 23, C("253C40"));
                p.Box(18, 88, 13, 7, C("182A30"));
                p.Box(34, 88, 14, 7, C("182A30"));
                p.Box(19, 62, 27, 5, C("947754"));
            }

            return p;
        }

        static P Coin()
        {
            var p = new P(24, 24);
            p.Ellipse(12, 12, 10, 10, C("6F4D28"));
            p.Ellipse(11, 11, 9, 9, C("D9AA58"));
            p.Ellipse(11, 11, 6, 6, C("B6843E"));
            p.Line(7, 5, 16, 5, C("F0D69A"));
            p.Box(10, 7, 2, 10, C("E8C57B"));
            p.Box(7, 9, 8, 2, C("E8C57B"));
            return p;
        }

        static void Crown(P p, int x, int y)
        {
            var c = C("B58B43");
            p.Box(x, y + 9, 26, 6, c);
            p.Box(x, y, 5, 11, c);
            p.Box(x + 10, y + 3, 6, 10, c);
            p.Box(x + 21, y, 5, 11, c);
            p.Box(x + 2, y + 11, 22, 2, C("E6C678"));
            p.Box(x + 11, y + 8, 4, 3, C("945047"));
        }

        sealed class P
        {
            public int w, h;
            public Color32[] d;
            public P(int a, int b)
            {
                w = a;
                h = b;
                d = new Color32[w * h];
            }

            public void Put(int x, int y, Color32 c)
            {
                if (x >= 0 && x < w && y >= 0 && y < h)
                    d[(h - 1 - y) * w + x] = c;
            }

            public void Box(int x, int y, int a, int b, Color32 c)
            {
                for (int yy = y; yy < y + b; yy++)
                    for (int xx = x; xx < x + a; xx++)
                        Put(xx, yy, c);
            }

            public void Line(int x, int y, int a, int b, Color32 c)
            {
                int dx = Math.Abs(a - x), sx = x < a ? 1 : -1, dy = -Math.Abs(b - y), sy = y < b ? 1 : -1, e = dx + dy;
                while (true)
                {
                    Put(x, y, c);
                    if (x == a && y == b)
                        break;
                    int z = 2 * e;
                    if (z >= dy)
                    {
                        e += dy;
                        x += sx;
                    }

                    if (z <= dx)
                    {
                        e += dx;
                        y += sy;
                    }
                }
            }

            public void Ellipse(int x, int y, int rx, int ry, Color32 c)
            {
                for (int yy = -ry; yy <= ry; yy++)
                    for (int xx = -rx; xx <= rx; xx++)
                        if (xx * xx / (float)(rx * rx) + yy * yy / (float)(ry * ry) <= 1)
                            Put(x + xx, y + yy, c);
            }

            public void Diamond(int x, int y, int rx, int ry, Color32 c)
            {
                for (int yy = -ry; yy <= ry; yy++)
                    for (int xx = -rx; xx <= rx; xx++)
                        if (Math.Abs(xx) / (float)rx + Math.Abs(yy) / (float)ry <= 1)
                            Put(x + xx, y + yy, c);
            }
        }
    }

    public sealed class MatchAudio : MonoBehaviour
    {
        public float volume = .55f;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource effects, ambient;
        void Ensure()
        {
            if (effects != null)
                return;
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.spatialBlend = 0;
            ambient = gameObject.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.spatialBlend = 0;
            ambient.loop = true;
            SetVolume(volume);
        }

        public void SetVolume(float v)
        {
            volume = Mathf.Clamp01(v);
            if (effects != null)
                effects.volume = volume;
            if (ambient != null)
                ambient.volume = volume * .55f;
        }

        public void StartAmbient()
        {
            Ensure();
            if (!ambient.isPlaying)
            {
                ambient.clip = Clip("ambient");
                ambient.Play();
            }
        }

        public void Play(string cue)
        {
            Ensure();
            if (cue == "ambient")
            {
                StartAmbient();
                return;
            }

            effects.PlayOneShot(Clip(cue));
        }

        AudioClip Clip(string cue)
        {
            AudioClip clip;
            if (clips.TryGetValue(cue, out clip))
                return clip;
            int rate = 22050;
            float duration = cue == "shock" ? .8f : cue == "ambient" ? 4f : cue == "win" ? .8f : cue == "lose" ? .9f : cue == "transform" ? .45f : cue == "reveal" ? .3f : cue == "coin" ? .45f : .18f;
            int count = Mathf.CeilToInt(rate * duration);
            var samples = new float[count];
            var noise = new System.Random(173);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate, u = t / duration, e = Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-3 * u), s = 0;
                switch (cue)
                {
                    case "ambient":
                        s = .025f * (Mathf.Sin(2 * Mathf.PI * 54 * t) + .4f * Mathf.Sin(2 * Mathf.PI * 83 * t)) * (.8f + .2f * Mathf.Sin(2 * Mathf.PI * .25f * t));
                        break;
                    case "shock":
                        s = (((float)noise.NextDouble()*2-1)*.12f + Mathf.Sin(2*Mathf.PI*70*t)*.12f)*e;
                        break;
                    case "coin":
                        s = (Mathf.Sin(2 * Mathf.PI * 1370 * t) + .45f * Mathf.Sin(2 * Mathf.PI * 2135 * t) + .25f * Mathf.Sin(2 * Mathf.PI * 3015 * t)) * .21f * Mathf.Exp(-12 * t) * Mathf.Min(1, t * 600);
                        break;
                    case "deal":
                        s = ((float)noise.NextDouble() * 2 - 1) * .23f * e;
                        break;
                    case "remove":
                        s = (((float)noise.NextDouble() * 2 - 1) * .15f + Mathf.Sin(2 * Mathf.PI * (300 * t - 350 * t * t)) * .12f) * e;
                        break;
                    case "transform":
                        s = (Mathf.Sin(2 * Mathf.PI * (440 + (int)(t / .11f) * 110) * t) + .3f * Mathf.Sin(2 * Mathf.PI * 880 * t)) * .22f * e;
                        break;
                    case "reveal":
                        s = Mathf.Sin(2 * Mathf.PI * (370 * t + 700 * t * t)) * .24f * e;
                        break;
                    case "lock":
                        s = (Mathf.Sin(2 * Mathf.PI * 180 * t) + .4f * Mathf.Sin(2 * Mathf.PI * 360 * t)) * .25f * e;
                        break;
                    case "win":
                        s = (Mathf.Sin(2 * Mathf.PI * 523.25f * t) + Mathf.Sin(2 * Mathf.PI * 659.25f * t) + Mathf.Sin(2 * Mathf.PI * 783.99f * t)) * .14f * e;
                        break;
                    case "lose":
                        s = (Mathf.Sin(2 * Mathf.PI * 98 * t) + .5f * Mathf.Sin(2 * Mathf.PI * 103.8f * t) + .2f * ((float)noise.NextDouble() * 2 - 1)) * .28f * e;
                        break;
                    default:
                        s = Mathf.Sin(2 * Mathf.PI * (640 * t + 500 * t * t)) * .2f * e;
                        break;
                }

                samples[i] = Mathf.Clamp(s, -.7f, .7f);
            }

            clip = AudioClip.Create("DMH original cue / " + cue, count, 1, rate, false);
            clip.SetData(samples, 0);
            clips[cue] = clip;
            return clip;
        }

        void OnDestroy()
        {
            foreach (var clip in clips.Values)
                if (clip != null)
                {
                    if (Application.isPlaying)
                        Destroy(clip);
                    else
                        DestroyImmediate(clip);
                }

            clips.Clear();
        }
    }

    // Coin contacts only animate the confirmed rule state. Each scale has an isolated 2D world.
    public sealed class CoinScale : MonoBehaviour
    {
        public float stiffness = 60, damping = 10, impulse = 210, restitution = .15f, friction = .3f;
        public float Angle
        {
            get;
            private set;
        }

        public float Speed
        {
            get;
            private set;
        }

        public float TargetAngle
        {
            get;
            private set;
        }

        public float CoinSpeed
        {
            get;
            private set;
        }

        public int CollisionCount
        {
            get;
            private set;
        }

        public bool Active
        {
            get;
            private set;
        }

        public bool reducedMotion;
        RectTransform beam;
        ScaleGraphic drawing;
        public Action CoinLanded;
        readonly List<int> seats = new List<int>();
        Scene scene;
        PhysicsScene2D world;
        GameObject simulation;
        PhysicsMaterial2D material;
        readonly List<Rigidbody2D> bodies = new List<Rigidbody2D>();
        readonly List<RectTransform> visuals = new List<RectTransform>();
        readonly List<Vector2> rests = new List<Vector2>();
        int ownCount, enemyCount;
        float elapsed, settled;
        bool initialized, disposed;
        public void Initialize(RectTransform parent)
        {
            if (initialized)
                return;
            initialized = true;
            var drawnObject=new GameObject("Scale drawing",typeof(RectTransform),typeof(ScaleGraphic));
            var visualRoot=drawnObject.GetComponent<RectTransform>();visualRoot.SetParent(parent,false);
            visualRoot.anchorMin=visualRoot.anchorMax=visualRoot.pivot=new Vector2(.5f,.5f);visualRoot.sizeDelta=new Vector2(320,180);
            drawing=drawnObject.GetComponent<ScaleGraphic>();drawing.raycastTarget=false;
            beam=Box(parent,"Scale coin positions",Vector2.zero,new Vector2(270,7),Color.clear);
            var audio=GetComponent<MatchAudio>(); if(audio!=null) CoinLanded=()=>audio.Play("coin");
            scene = SceneManager.CreateScene("DMH Coin Physics " + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            world = scene.GetPhysicsScene2D();
            simulation = new GameObject("Visual coin simulation (no game rules)");
            SceneManager.MoveGameObjectToScene(simulation, scene);
            material = new PhysicsMaterial2D("DMH coin material");
            ConfigureMaterial();
            Ground("Left pan", new Vector2(-1.05f, -.45f), new Vector2(.9f, .12f));
            Ground("Right pan", new Vector2(1.05f, -.45f), new Vector2(.9f, .12f));
            foreach (float x in new[]{-1.52f, -.58f, .58f, 1.52f})
                Ground("Pan rim", new Vector2(x, -.2f), new Vector2(.08f, .6f));
        }

        void ConfigureMaterial()
        {
            if (material != null)
            {
                material.friction = Mathf.Clamp(friction, 0, 1);
                material.bounciness = Mathf.Clamp(restitution, 0, .9f);
            }
        }

        void Ground(string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(simulation.transform);
            go.transform.position = pos;
            var c = go.AddComponent<BoxCollider2D>();
            c.size = size;
            c.sharedMaterial = material;
        }

        static RectTransform Box(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return r;
        }

        public void SetCoins(int own, int enemy, bool reduced)
        {
            int a = Mathf.Clamp(own, 0, 5), b = Mathf.Clamp(enemy, 0, 5);
            reducedMotion = reduced;
            TargetAngle = Mathf.Clamp((a - b) * 3f, -15, 15);
            if (a == ownCount && b == enemyCount)
            {
                if (reduced)
                {
                    Angle = TargetAngle;
                    Speed = 0;
                    RestCoins();
                    Apply();
                }

                return;
            }

            int oldOwn=ownCount,oldEnemy=enemyCount;
            ownCount = a;
            enemyCount = b;
            RebuildCoins(true,oldOwn,oldEnemy);
        }

        public void LaunchDemo()
        {
            if (!initialized)
                return;
            ownCount = 2;
            enemyCount = 1;
            TargetAngle = 3;
            RebuildCoins(true);
        }

        public void ResetDemo()
        {
            ownCount = enemyCount = 0;
            TargetAngle = Angle = Speed = 0;
            RebuildCoins(false);
            Apply();
        }

        static void Kill(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                Destroy(value);
            else
                DestroyImmediate(value);
        }

        void RebuildCoins(bool launch, int oldOwn=0, int oldEnemy=0)
        {
            if (!initialized)
                return;
            foreach (var b in bodies)
                if (b != null)
                {
                    b.simulated = false;
                    Kill(b.gameObject);
                }

            bodies.Clear();
            foreach (var v in visuals)
                if (v != null)
                    Kill(v.gameObject);
            visuals.Clear();
            rests.Clear();
            seats.Clear();
            ConfigureMaterial();
            elapsed = settled = 0;
            CollisionCount = 0;
            CoinSpeed = 0;
            for (int seat = 0; seat < 2; seat++)
                for (int i = 0; i < (seat == 0 ? ownCount : enemyCount); i++)
                {
                    bool newlyAdded=i >= (seat==0?oldOwn:oldEnemy);
                    bool falling=launch && !reducedMotion && newlyAdded;
                    float center = seat == 0 ? -1.05f : 1.05f;
                    var rest = new Vector2(center + (i % 3 - 1) * .22f, -.285f + (i / 3) * .21f);
                    rests.Add(rest);
                    var go = new GameObject("Visual coin " + seat + "/" + i);
                    go.transform.SetParent(simulation.transform);
                    go.transform.position = falling ? new Vector2(center + (i % 2 == 0 ? -.17f : .17f), .45f + (i-(seat==0?oldOwn:oldEnemy))*.17f) : rest;
                    var body = go.AddComponent<Rigidbody2D>();
                    body.mass = 1;
                    body.gravityScale = 0;
                    body.linearDamping = 2;
                    body.angularDamping = 4;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    var circle = go.AddComponent<CircleCollider2D>();
                    circle.radius = .095f;
                    circle.sharedMaterial = material;
                    var hit = go.AddComponent<VisualCoinContact>();
                    hit.owner = this;
                    hit.seat = seat;
                    var visual = Box(beam, "Coin", rest * 100, new Vector2(21, 21), Color.white);
                    visual.GetComponent<Image>().sprite = ProceduralArt.SpriteFor("coin");
                    bodies.Add(body);
                    seats.Add(seat);
                    visuals.Add(visual);
                    if (falling)
                    {
                        body.AddForce(new Vector2((seat == 0 ? 1 : -1) * Mathf.Clamp(impulse, 0, 500) / 100f, .3f), ForceMode2D.Impulse);
                        body.angularVelocity = .8f * Mathf.Rad2Deg;
                    }
                    else
                        body.bodyType = RigidbodyType2D.Static;
                }

            Active = launch && !reducedMotion && bodies.Count > 0;
            if (reducedMotion)
            {
                Angle = TargetAngle;
                Speed = 0;
            }

            Apply();
        }

        void FixedUpdate()
        {
            Simulate(Time.fixedDeltaTime);
        }

        public void Simulate(float duration)
        {
            if (disposed || !initialized || duration <= 0 || float.IsNaN(duration) || float.IsInfinity(duration))
                return;
            float dt = Mathf.Min(duration, .1f);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / (1f / 120)), 1, 12);
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                if (reducedMotion)
                {
                    Angle = TargetAngle;
                    Speed = 0;
                }
                else
                {
                    float acceleration = -Mathf.Clamp(stiffness, 1, 200) * (Angle - TargetAngle) - Mathf.Clamp(damping, .1f, 40) * Speed;
                    Speed = Mathf.Clamp(Speed + acceleration * step, -120, 120);
                    Angle = Mathf.Clamp(Angle + Speed * step, -18, 18);
                }

                if (Active && world.IsValid())
                {
                    ConfigureMaterial();
                    foreach (var b in bodies)
                        if (b != null && b.simulated && b.bodyType==RigidbodyType2D.Dynamic)
                            b.AddForce(new Vector2(0, -7.5f) * b.mass);
                    world.Simulate(step);
                    elapsed += step;
                    float maxSpeed = 0;
                    bool atRest = true;
                    foreach (var b in bodies)
                        if (b != null)
                        {
                            maxSpeed = Mathf.Max(maxSpeed, b.linearVelocity.magnitude * 100);
                            if (b.linearVelocity.magnitude > .05f || Mathf.Abs(b.angularVelocity) > .05f * Mathf.Rad2Deg)
                                atRest = false;
                        }

                    CoinSpeed = maxSpeed;
                    settled = atRest ? settled + step : 0;
                    if (elapsed >= 1.5f || settled >= .25f)
                        RestCoins();
                }
            }

            Apply();
        }

        void RestCoins()
        {
            Active = false;
            for (int k = 0; k < bodies.Count; k++)
                if (bodies[k] != null)
                {
                    bodies[k].simulated = false;
                    bodies[k].position = rests[k];
                    bodies[k].rotation = 0;
                }

            CoinSpeed = 0;
        }

        void Apply()
        {
            if (beam == null)
                return;
            beam.localRotation = Quaternion.Euler(0, 0, Angle);
            if(drawing!=null)drawing.SetAngle(Angle);
            for (int i = 0; i < bodies.Count; i++)
                if (bodies[i] != null && visuals[i] != null)
                {
                    visuals[i].anchoredPosition = bodies[i].position * 100;
                    visuals[i].localRotation = Quaternion.Euler(0, 0, bodies[i].rotation);
                }
        }

        // Runs synchronously inside the player smoke test, where private PhysicsScene2D creation is supported.
        public static int VerifyPhysics()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Coin physics verification requires Play Mode or a built player.");
            int count = 0;
            Action<bool, string> check = (condition, message) =>
            {
                count++;
                if (!condition)
                    throw new InvalidOperationException("Coin physics check: " + message);
            }

            ;
            var owner = new GameObject("Coin physics verification", typeof(RectTransform));
            var scale = owner.AddComponent<CoinScale>();
            try
            {
                scale.Initialize(owner.GetComponent<RectTransform>());
                check(scale.world.IsValid() && !scale.world.Equals(Physics2D.defaultPhysicsScene), "private physics world isolates gameplay");
                scale.SetCoins(4, 1, false);
                check(Mathf.Approximately(scale.TargetAngle, 9), "coin imbalance determines target tilt");
                scale.Simulate(.1f);
                check(scale.Angle > 0 && scale.Angle < scale.TargetAngle, "scale spring approaches target");
                float regular = scale.Angle;
                scale.ResetDemo();
                scale.stiffness = 10;
                scale.SetCoins(4, 1, false);
                scale.Simulate(.1f);
                check(scale.Angle < regular, "lower stiffness changes response");
                scale.ResetDemo();
                scale.stiffness = 60;
                scale.impulse = 0;
                scale.LaunchDemo();
                scale.Simulate(1f / 60);
                float slow = scale.CoinSpeed;
                scale.impulse = 240;
                scale.LaunchDemo();
                scale.Simulate(1f / 60);
                check(scale.CoinSpeed > slow + 40, "coin impulse changes rigidbody velocity");
                scale.restitution = .8f;
                scale.friction = .8f;
                for (int i = 0; i < 120; i++)
                    scale.Simulate(1f / 60);
                check(!scale.Active && Mathf.Approximately(scale.CoinSpeed, 0), "collision animation has bounded fallback");
                check(scale.CollisionCount>0, "falling coins actually contact physical pans");
                scale.SetCoins(3,1,false);
                check(scale.bodies.FindAll(b=>b.bodyType==RigidbodyType2D.Dynamic).Count==1,"only new debt coin is launched");
                check(Mathf.Approximately(scale.TargetAngle, 6), "physics settings do not alter confirmed score target");
                scale.SetCoins(5, 0, false);
                for (int i = 0; i < 120; i++)
                    scale.Simulate(10f);
                check(!float.IsNaN(scale.Angle) && !float.IsInfinity(scale.Angle) && Mathf.Abs(scale.Angle) <= 18, "slow frames remain bounded");
                scale.SetCoins(5, 0, true);
                check(!scale.Active && Mathf.Approximately(scale.Angle, 15) && Mathf.Approximately(scale.Speed, 0), "reduced motion preserves result and stops motion");
                scale.SetCoins(0, 5, true);
                check(Mathf.Approximately(scale.Angle, -15), "opposite seat is symmetric");
                scale.SetCoins(3, 3, true);
                check(Mathf.Approximately(scale.TargetAngle, 0) && Mathf.Approximately(scale.Angle, 0), "equal coins balance");
                scale.ResetDemo();
                check(!scale.Active && Mathf.Approximately(scale.TargetAngle, 0), "reset clears demo state");
            }
            finally
            {
                Kill(owner);
            }

            Debug.Log("DEAD MANS HAND COIN PHYSICS CHECKS PASSED: " + count + " assertions in Play Mode.");
            return count;
        }

        public void NoteContact(int seat, float impact)
        {
            CollisionCount++;
            if(!reducedMotion){Speed=Mathf.Clamp(Speed+(seat==0?1:-1)*Mathf.Clamp(impact*5,1,18),-120,120);CoinLanded?.Invoke();}
        }

        void OnDestroy()
        {
            disposed = true;
            Kill(simulation);
            Kill(material);
            if (!scene.IsValid() || !scene.isLoaded)
                return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                return;
            }

#endif
            SceneManager.UnloadSceneAsync(scene);
        }
    }

    public sealed class VisualCoinContact : MonoBehaviour
    {
        public CoinScale owner;
        public int seat;
        bool landed;
        void OnCollisionEnter2D(Collision2D collision)
        {
            if (owner != null && !landed)
            { landed=true; owner.NoteContact(seat,collision.relativeVelocity.magnitude); }
        }
    }
}
