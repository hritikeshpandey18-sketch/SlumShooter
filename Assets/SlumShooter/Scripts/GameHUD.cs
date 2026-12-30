using System.Collections.Generic;
using UnityEngine;

// In-game HUD: crosshair, hit marker, damage flash, health, ammo, zone progress,
// zone banners, pick-up messages, prompts, train warning and a minimap.
public class GameHUD : MonoBehaviour
{
    [Header("Minimap world bounds (x, z)")]
    public Vector2 worldMin = new Vector2(-120f, -125f);
    public Vector2 worldMax = new Vector2(120f, 205f);

    static GameHUD instance;
    PlayerShooter shooter;
    PlayerController controller;
    Health playerHealth;
    Zone currentZone;
    GUIStyle label, centered, big, small;
    float lastHealth;
    float damageFlash;

    readonly List<(string text, float until)> notes = new List<(string, float)>();
    string banner;
    float bannerUntil;

    public static void Notify(string text)
    {
        if (instance == null) return;
        instance.notes.Add((text, Time.unscaledTime + 3f));
        if (instance.notes.Count > 4) instance.notes.RemoveAt(0);
    }

    static void Banner(string text)
    {
        if (instance == null) return;
        instance.banner = text;
        instance.bannerUntil = Time.unscaledTime + 3.5f;
    }

    void Awake() => instance = this;
    void OnEnable() => Zone.AnyLiberated += OnLiberated;
    void OnDisable() => Zone.AnyLiberated -= OnLiberated;

    void OnLiberated(Zone z) => Banner(z.displayName.ToUpper() + " LIBERATED");

    void Start()
    {
        shooter = FindAnyObjectByType<PlayerShooter>();
        if (shooter != null)
        {
            playerHealth = shooter.GetComponent<Health>();
            controller = shooter.GetComponent<PlayerController>();
            lastHealth = playerHealth.Current;
        }
    }

    void Update()
    {
        if (playerHealth == null) return;
        if (playerHealth.Current < lastHealth - 0.5f) damageFlash = 0.5f;
        lastHealth = playerHealth.Current;
        damageFlash = Mathf.Max(0f, damageFlash - Time.deltaTime);

        var z = Zone.At(shooter.transform.position);
        if (z != currentZone)
        {
            currentZone = z;
            if (z != null)
            {
                string state = z.IsLiberated ? "liberated" : z.AliveCount + " gang members";
                if (z.isFinalZone && ZoneGate.Instance != null && !ZoneGate.Instance.IsOpen) state = "locked";
                Banner(z.displayName.ToUpper() + "\n" + state);
            }
        }
    }

    GUIStyle tiny;
    static Texture2D scopeTex;

    static string ShortName(WeaponType t)
    {
        switch (t)
        {
            case WeaponType.Rifle: return "RIFLE";
            case WeaponType.Shotgun: return "SHOTGUN";
            case WeaponType.Sniper: return "SNIPER";
            default: return t.ToString().ToUpper();
        }
    }

    // A circular window: transparent inside, black outside, with a soft dark rim.
    static Texture2D MakeScopeTexture()
    {
        const int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                px[y * n + x] = new Color(0, 0, 0, Mathf.Clamp01((d - 0.9f) * 12f));
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    static void Fill(Rect r, Color c) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0);

    static void Round(Rect r, Color c, float radius) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

    // A dark glassy panel with a thin light edge, like modern shooter HUDs.
    static void Panel(Rect r, float s, float alpha = 0.55f)
    {
        Round(r, new Color(0.03f, 0.03f, 0.04f, alpha), 10 * s);
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1f, 1f, 1f, 0.08f), 1.2f * s, 10 * s);
    }

    // Text with a soft drop shadow so it reads on bright dusty backgrounds.
    // Cached copies of a base style at a given size/alignment, so the HUD doesn't create
    // new styles (garbage) every frame; garbage collection pauses were a source of stutter.
    static readonly System.Collections.Generic.Dictionary<long, GUIStyle> styleCache = new System.Collections.Generic.Dictionary<long, GUIStyle>();
    static GUIStyle Sz(GUIStyle baseStyle, float px, TextAnchor? align = null)
    {
        int size = Mathf.RoundToInt(px);
        long key = ((long)baseStyle.GetHashCode() << 20) ^ ((long)size << 4) ^ (align.HasValue ? (int)align.Value + 1 : 0);
        if (!styleCache.TryGetValue(key, out var st))
        {
            st = new GUIStyle(baseStyle);
            if (size > 0) st.fontSize = size;
            if (align.HasValue) st.alignment = align.Value;
            styleCache[key] = st;
        }
        return st;
    }

    static void Shadowed(Rect r, string text, GUIStyle st, float s, Color? color = null)
    {
        var c = st.normal.textColor;
        st.normal.textColor = new Color(0, 0, 0, 0.75f);
        GUI.Label(new Rect(r.x + 2 * s, r.y + 2 * s, r.width, r.height), text, st);
        st.normal.textColor = color ?? c;
        GUI.Label(r, text, st);
        st.normal.textColor = c;
    }

    static Texture2D vignetteTex;
    static Texture2D MakeVignette()
    {
        const int n = 128;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
                px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01((d - 0.55f) * 1.8f));
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    GUIStyle huge, rightBig, rightSmall, leftSmall;

    void OnGUI()
    {
        if (GameFlow.Current == GameFlow.State.Title || shooter == null) return;

        float s = Screen.height / 1080f;
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            centered = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(centered);
            small = new GUIStyle(GUI.skin.label);
            huge = new GUIStyle(label) { alignment = TextAnchor.LowerRight };
            rightBig = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            rightSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            leftSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            tiny = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        label.fontSize = Mathf.RoundToInt(24 * s);
        centered.fontSize = Mathf.RoundToInt(26 * s);
        big.fontSize = Mathf.RoundToInt(54 * s);
        small.fontSize = Mathf.RoundToInt(19 * s);
        huge.fontSize = Mathf.RoundToInt(58 * s);
        rightBig.fontSize = Mathf.RoundToInt(22 * s);
        rightSmall.fontSize = Mathf.RoundToInt(22 * s);
        leftSmall.fontSize = Mathf.RoundToInt(16 * s);
        tiny.fontSize = Mathf.RoundToInt(15 * s);
        foreach (var st in new[] { label, centered, big, small, huge, rightBig, leftSmall }) st.normal.textColor = Color.white;
        rightSmall.normal.textColor = new Color(1, 1, 1, 0.6f);
        Color accent = new Color(1f, 0.72f, 0.25f);

        float cx = Screen.width / 2f, cy = Screen.height / 2f;

        // Damage: red at the screen edges, stronger when health is low.
        float lowHp = Mathf.Clamp01((0.35f - playerHealth.Fraction) / 0.35f);
        float red = Mathf.Max(damageFlash * 1.4f, lowHp * (0.35f + 0.15f * Mathf.Sin(Time.time * 5f)));
        if (red > 0.01f)
        {
            if (vignetteTex == null) vignetteTex = MakeVignette();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignetteTex, ScaleMode.StretchToFill, true, 0, new Color(0.75f, 0f, 0f, Mathf.Clamp01(red)), 0, 0);
        }

        bool driving = controller != null && controller.InVehicle;

        // Sniper scope: black surround with a thin reticle.
        bool scoped = !driving && GameInput.AimHeld && shooter.Current != null && shooter.Current.type == WeaponType.Sniper;
        if (scoped)
        {
            if (scopeTex == null) scopeTex = MakeScopeTexture();
            float d = Screen.height * 0.92f;
            GUI.DrawTexture(new Rect(cx - d / 2, cy - d / 2, d, d), scopeTex);
            Fill(new Rect(0, 0, cx - d / 2 + 1, Screen.height), Color.black);
            Fill(new Rect(cx + d / 2 - 1, 0, Screen.width, Screen.height), Color.black);
            Fill(new Rect(cx - d / 2, cy - 0.6f * s, d, 1.2f * s), new Color(0, 0, 0, 0.85f));
            Fill(new Rect(cx - 0.6f * s, cy - d / 2, 1.2f * s, d), new Color(0, 0, 0, 0.85f));
        }

        // Crosshair (with a dark outline) and hit marker.
        if (!driving && !scoped)
        {
            float gap = (GameInput.AimHeld ? 5 : 12) * s, len = 9 * s, th = 2f * s, o = 1.2f * s;
            void Bar(Rect r) { Fill(new Rect(r.x - o, r.y - o, r.width + 2 * o, r.height + 2 * o), new Color(0, 0, 0, 0.45f)); Fill(r, new Color(1, 1, 1, 0.92f)); }
            Bar(new Rect(cx - th / 2, cy - gap - len, th, len));
            Bar(new Rect(cx - th / 2, cy + gap, th, len));
            Bar(new Rect(cx - gap - len, cy - th / 2, len, th));
            Bar(new Rect(cx + gap, cy - th / 2, len, th));
            Bar(new Rect(cx - th / 2, cy - th / 2, th, th));
            if (Time.time < shooter.HitMarkerUntil)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
                Color hit = new Color(1f, 0.3f, 0.22f);
                float a = 18 * s, b = 8 * s;
                Fill(new Rect(cx - th / 2, cy - a, th, b), hit); Fill(new Rect(cx - th / 2, cy + a - b, th, b), hit);
                Fill(new Rect(cx - a, cy - th / 2, b, th), hit); Fill(new Rect(cx + a - b, cy - th / 2, b, th), hit);
                GUI.matrix = m;
            }
        }

        // Health panel, bottom left: cross icon, number and a segmented bar.
        {
            var pr = new Rect(32 * s, Screen.height - 104 * s, 380 * s, 72 * s);
            Panel(pr, s);
            float ix = pr.x + 18 * s, iy = pr.y + 20 * s, isz = 32 * s;
            Fill(new Rect(ix + isz * 0.36f, iy, isz * 0.28f, isz), accent);
            Fill(new Rect(ix, iy + isz * 0.36f, isz, isz * 0.28f), accent);
            Shadowed(new Rect(pr.x + 62 * s, pr.y + 8 * s, 120 * s, 56 * s), Mathf.CeilToInt(playerHealth.Current).ToString(), Sz(label, 38 * s, TextAnchor.MiddleLeft), s);
            float bx = pr.x + 150 * s, by = pr.y + 30 * s, bw = 210 * s, bh = 12 * s;
            int segs = 10;
            float sg = 3 * s, segW = (bw - sg * (segs - 1)) / segs;
            float frac = playerHealth.Fraction;
            Color hp = frac > 0.35f ? new Color(0.92f, 0.94f, 0.9f) : new Color(0.95f, 0.3f, 0.22f);
            for (int i = 0; i < segs; i++)
            {
                var r = new Rect(bx + i * (segW + sg), by, segW, bh);
                Round(r, new Color(1, 1, 1, 0.12f), 2 * s);
                float f = Mathf.Clamp01(frac * segs - i);
                if (f > 0) Round(new Rect(r.x, r.y, r.width * f, r.height), hp, 2 * s);
            }
        }

        // Street weapons row above the health panel: melee, Molotovs, smoke.
        var sw = PlayerStreetWeapons.Instance;
        if (sw != null && !driving)
        {
            var pr = new Rect(32 * s, Screen.height - 146 * s, 470 * s, 34 * s);
            Panel(pr, s, 0.45f);
            string key(string k) => MobileControls.Active ? "" : "[" + k + "] ";
            var st = Sz(leftSmall, 15 * s); st.wordWrap = false; st.clipping = TextClipping.Overflow;
            Shadowed(new Rect(pr.x + 14 * s, pr.y, 170 * s, pr.height), key("F") + sw.MeleeName, st, s);
            Shadowed(new Rect(pr.x + 186 * s, pr.y, 150 * s, pr.height), key("G") + "MOLOTOV " + sw.molotovs, st, s, sw.molotovs > 0 ? new Color(1f, 0.62f, 0.3f) : new Color(1, 1, 1, 0.35f));
            Shadowed(new Rect(pr.x + 340 * s, pr.y, 130 * s, pr.height), key("T") + "SMOKE " + sw.smokes, st, s, sw.smokes > 0 ? Color.white : new Color(1, 1, 1, 0.35f));
        }

        // Ammo panel, bottom right: weapon name, big magazine count, reserve, reload bar.
        {
            var pr = new Rect(Screen.width - 352 * s, Screen.height - 104 * s, 320 * s, 72 * s);
            Panel(pr, s);
            if (driving)
            {
                Shadowed(new Rect(pr.x + 18 * s, pr.y, pr.width - 36 * s, pr.height), controller.CurrentVehicle.displayName.ToUpper(), Sz(leftSmall, 20 * s), s, accent);
                Shadowed(new Rect(pr.x, pr.y, pr.width - 18 * s, pr.height), Mathf.RoundToInt(controller.CurrentVehicle.SpeedKmh) + " km/h", Sz(rightBig, 34 * s), s);
            }
            else if (shooter.Current != null)
            {
                var gun = shooter.Current;
                Shadowed(new Rect(pr.x + 18 * s, pr.y + 4 * s, 160 * s, 30 * s), gun.displayName.ToUpper(), leftSmall, s, accent);
                Shadowed(new Rect(pr.x + 18 * s, pr.y + 34 * s, 160 * s, 30 * s), gun.automatic ? "AUTO" : "SEMI", leftSmall, s, new Color(1, 1, 1, 0.5f));
                var magStyle = Sz(huge, 46 * s, TextAnchor.MiddleRight);
                Color magColor = gun.InMagazine <= Mathf.Max(1, gun.magazineSize / 5) ? new Color(1f, 0.4f, 0.3f) : Color.white;
                Shadowed(new Rect(pr.x, pr.y + 4 * s, pr.width - 96 * s, pr.height - 8 * s), gun.InMagazine.ToString(), magStyle, s, magColor);
                Shadowed(new Rect(pr.x, pr.y + 4 * s, pr.width - 20 * s, pr.height - 8 * s), "/ " + gun.reserveAmmo, rightSmall, s);
                if (gun.IsReloading)
                {
                    Round(new Rect(pr.x + 12 * s, pr.yMax - 9 * s, pr.width - 24 * s, 4 * s), new Color(1, 1, 1, 0.15f), 2 * s);
                    Round(new Rect(pr.x + 12 * s, pr.yMax - 9 * s, (pr.width - 24 * s) * gun.ReloadProgress, 4 * s), accent, 2 * s);
                    Shadowed(new Rect(0, cy + 60 * s, Screen.width, 30 * s), "RELOADING", Sz(centered, 18 * s), s, accent);
                }
            }
        }

        // Weapon slots above the ammo panel.
        if (!driving && shooter.Guns != null)
        {
            float bw = 48 * s, bh = 34 * s, gap = 6 * s;
            int n = shooter.Guns.Length;
            float x0 = Screen.width - 32 * s - (bw + gap) * n + gap, y0 = Screen.height - 148 * s;
            for (int i = 0; i < n; i++)
            {
                var g = shooter.Guns[i];
                bool own = shooter.Owns(g.type), cur = shooter.Current == g;
                var r = new Rect(x0 + i * (bw + gap), y0, bw, bh);
                Round(r, cur ? new Color(accent.r, accent.g, accent.b, 0.92f) : new Color(0.03f, 0.03f, 0.04f, own ? 0.55f : 0.25f), 6 * s);
                tiny.normal.textColor = cur ? Color.black : (own ? Color.white : new Color(1, 1, 1, 0.25f));
                GUI.Label(r, (i + 1).ToString(), tiny);
            }
            if (shooter.Current != null)
                Shadowed(new Rect(x0 - 220 * s, y0, 210 * s, bh), ShortName(shooter.Current.type), Sz(rightSmall, 15 * s), s, new Color(1, 1, 1, 0.7f));
        }

        // Objective panel, top left: zones liberated as pips, current zone status.
        {
            var pr = new Rect(32 * s, 24 * s, 400 * s, currentZone != null && !currentZone.IsLiberated ? 86 * s : 58 * s);
            Panel(pr, s, 0.45f);
            Shadowed(new Rect(pr.x + 18 * s, pr.y + 8 * s, 220 * s, 26 * s), "LIBERATE THE SLUM", leftSmall, s, accent);
            int total = Zone.All.Count, done = Zone.LiberatedCount(false);
            for (int i = 0; i < total; i++)
            {
                var r = new Rect(pr.x + 18 * s + i * 22 * s, pr.y + 38 * s, 16 * s, 8 * s);
                Round(r, i < done ? accent : new Color(1, 1, 1, 0.2f), 3 * s);
            }
            Shadowed(new Rect(pr.x + 18 * s + total * 22 * s + 6 * s, pr.y + 30 * s, 100 * s, 24 * s), done + " / " + total, leftSmall, s);
            if (currentZone != null && !currentZone.IsLiberated)
                Shadowed(new Rect(pr.x + 18 * s, pr.y + 56 * s, pr.width - 30 * s, 26 * s),
                    currentZone.displayName.ToUpper() + "  ·  " + currentZone.AliveCount + " gang left", leftSmall, s, new Color(1, 1, 1, 0.85f));
        }

        // Prompts.
        string prompt = null;
        string useKey = MobileControls.Active ? "USE" : "E";
        if (driving) prompt = "[" + useKey + "]  Get out";
        else if (controller != null && controller.NearbyVehicle != null) prompt = "[" + useKey + "]  Drive " + controller.NearbyVehicle.displayName;
        bool trainWarn = Train.Instance != null && Train.Instance.HornSounding && Mathf.Abs(shooter.transform.position.x - Train.Instance.TrackX) < 30f;
        if (trainWarn) prompt = "TRAIN COMING  -  GET OFF THE TRACKS";
        if (prompt != null)
        {
            var pst = Sz(centered, 22 * s);
            float w = pst.CalcSize(new GUIContent(prompt)).x + 48 * s;
            var r = new Rect(cx - w / 2, cy + 110 * s, w, 44 * s);
            Panel(r, s, 0.6f);
            Shadowed(r, prompt, pst, s, trainWarn ? new Color(1f, 0.4f, 0.3f) : Color.white);
        }

        // Zone banner: big title with a thin accent line, fading out.
        if (Time.unscaledTime < bannerUntil && !string.IsNullOrEmpty(banner))
        {
            float t = bannerUntil - Time.unscaledTime;
            float a = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((3.5f - t) / 0.3f);
            var lines = banner.Split('\n');
            var bst = Sz(big, 56 * s);
            Shadowed(new Rect(0, cy - 330 * s, Screen.width, 80 * s), lines[0], bst, s, new Color(1, 1, 1, a));
            Fill(new Rect(cx - 140 * s, cy - 248 * s, 280 * s, 2 * s), new Color(accent.r, accent.g, accent.b, a));
            if (lines.Length > 1)
                Shadowed(new Rect(0, cy - 240 * s, Screen.width, 40 * s), lines[1].ToUpper(), Sz(centered, 22 * s), s, new Color(1, 1, 1, 0.85f * a));
        }

        // Notifications, stacked above the health panel.
        float ny = Screen.height - 190 * s;
        for (int i = notes.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime > notes[i].until) { notes.RemoveAt(i); continue; }
            float left = notes[i].until - Time.unscaledTime;
            Shadowed(new Rect(40 * s, ny, 900 * s, 30 * s), notes[i].text, Sz(label, 20 * s), s, new Color(1, 1, 1, Mathf.Clamp01(left / 0.5f)));
            ny -= 32 * s;
        }

        DrawMinimap(s);
    }

    void DrawMinimap(float s)
    {
        float size = 250 * s;
        float worldW = worldMax.x - worldMin.x, worldH = worldMax.y - worldMin.y;
        float h = size, w = size * worldW / worldH;
        var area = new Rect(Screen.width - w - 30 * s, 24 * s, w, h);
        if (MobileControls.Active) area.y = 24 * s;
        Fill(new Rect(area.x - 3 * s, area.y - 3 * s, area.width + 6 * s, area.height + 6 * s), new Color(0, 0, 0, 0.55f));
        Fill(area, new Color(0.45f, 0.4f, 0.32f, 0.6f));

        Rect ToMap(Vector2 min, Vector2 max)
        {
            Vector2 a = Map(min, area), b = Map(max, area);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        foreach (var z in Zone.All)
        {
            Color c = z.IsLiberated ? new Color(0.35f, 0.8f, 0.4f, 0.45f) : new Color(z.mapColor.r, z.mapColor.g, z.mapColor.b, 0.45f);
            Fill(ToMap(z.min, z.max), c);
        }
        Fill(ToMap(new Vector2(-6, -112), new Vector2(6, 118)), new Color(0.85f, 0.78f, 0.62f, 0.8f)); // main road

        var enemies = EnemyAI.All;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e.IsDead) continue;
            if (!e.Alerted && (e.transform.position - shooter.transform.position).sqrMagnitude > 45f * 45f) continue;
            Vector2 p = Map(new Vector2(e.transform.position.x, e.transform.position.z), area);
            Fill(new Rect(p.x - 3 * s, p.y - 3 * s, 6 * s, 6 * s), new Color(1f, 0.2f, 0.15f));
        }

        Vector3 pp = shooter.transform.position;
        Vector2 mp = Map(new Vector2(pp.x, pp.z), area);
        float yaw = (controller != null && controller.InVehicle ? controller.CurrentVehicle.transform : shooter.transform).eulerAngles.y;
        var old = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, mp);
        Fill(new Rect(mp.x - 1.5f * s, mp.y - 10 * s, 3 * s, 10 * s), Color.white);
        GUI.matrix = old;
        Fill(new Rect(mp.x - 4 * s, mp.y - 4 * s, 8 * s, 8 * s), Color.white);
    }

    Vector2 Map(Vector2 world, Rect area)
    {
        float u = Mathf.InverseLerp(worldMin.x, worldMax.x, world.x);
        float v = Mathf.InverseLerp(worldMin.y, worldMax.y, world.y);
        return new Vector2(area.x + u * area.width, area.y + (1f - v) * area.height);
    }
}
