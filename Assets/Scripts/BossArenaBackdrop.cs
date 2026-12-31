using UnityEngine;

// Camera-local layers use the prototype's 1280 x 720 design coordinates.
public sealed class BossArenaBackdrop : MonoBehaviour
{
    private static readonly string[] Names = {
        "01 The Clogger", "02 Thrombus", "03 Arrhythmia", "04 Ischemia", "05 Cardiac Arrest"
    };
    private static readonly Color[] Accent = {
        new Color32(255,206,89,255), new Color32(248,47,86,255), new Color32(87,255,242,255),
        new Color32(132,223,255,255), new Color32(250,22,94,255)
    };
    private static Sprite Load(string name) => Resources.Load<Sprite>("BossArenas/" + name);
    private readonly Sprite[] skies = new Sprite[5];
    private Sprite amber, cell, arc, trace, oxygen, plasma, ripple, segments, dust;
    private Camera view;
    private float clock, blendAge;
    private const float Duration = 1.25f;
    private Layer front, back;
    private SpriteRenderer wave, echo;

    private sealed class Layer
    {
        internal readonly SpriteRenderer sky;
        internal readonly SpriteRenderer[] parts = new SpriteRenderer[66];
        internal int index = -1;
        internal Layer(BossArenaBackdrop owner)
        {
            sky = owner.Make("Arena");
            for (int i = 0; i < parts.Length; i++) parts[i] = owner.Make("Atmosphere");
        }

        internal void SetOrder(int order)
        {
            sky.sortingOrder = order;
            foreach (var part in parts) part.sortingOrder = order + 1;
        }

        internal void Clear()
        {
            sky.enabled = false;
            foreach (var part in parts) part.enabled = false;
            index = -1;
        }
    }

    private SpriteRenderer Make(string label)
    {
        var sr = new GameObject(label).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.enabled = false;
        return sr;
    }

    public static BossArenaBackdrop Create(Camera camera)
    {
        var bg = new GameObject("Boss arena backgrounds").AddComponent<BossArenaBackdrop>();
        bg.view = camera;
        bg.transform.SetParent(camera.transform, false);
        bg.transform.localPosition = Vector3.forward * 12f;
        for (int i = 0; i < Names.Length; i++) bg.skies[i] = Load(Names[i]);
        bg.amber = Load("Amber");
        bg.cell = Load("RedCell");
        bg.arc = Load("Arc");
        bg.trace = Load("Heartbeat");
        bg.oxygen = Load("Oxygen");
        bg.plasma = Load("Plasma");
        bg.ripple = Load("Ripple");
        bg.segments = Load("Segments");
        bg.dust = Load("Dust");
        bg.front = new Layer(bg);
        bg.back = new Layer(bg);
        bg.wave = bg.Make("Pulse");
        bg.echo = bg.Make("Echo");
        bg.wave.sortingOrder = bg.echo.sortingOrder = -74;
        return bg;
    }

    public void Show(int index)
    {
        if (index == front.index || !skies[index]) return;
        (front, back) = (back, front);
        front.Clear();
        front.index = index;
        front.sky.sprite = skies[index];
        front.sky.name = Names[index];
        back.SetOrder(-84);
        front.SetOrder(-80);
        blendAge = 0f;
    }

    private void LateUpdate()
    {
        if (front == null || front.index < 0) return;
        float scale = view.orthographicSize * 2f * Mathf.Max(1f / 720f, view.aspect / 1280f);
        transform.localScale = Vector3.one * scale;
        clock += Time.deltaTime;
        blendAge += Time.deltaTime;
        float t = Mathf.Clamp01(blendAge / Duration);
        float mix = Mathf.SmoothStep(0f, 1f, t);
        // Keep the outgoing plate opaque underneath the incoming one to avoid a dark dip.
        if (back.index >= 0)
        {
            if (t >= 1f) back.Clear();
            else RenderLayer(back, 1f, 1f + .045f * mix);
        }
        RenderLayer(front, mix, 1f + .065f * (1f - mix));
        Pulse(wave, t);
        Pulse(echo, (t - .16f) / .84f);
    }

    private void Pulse(SpriteRenderer sr, float t)
    {
        if (t <= 0 || t >= 1) { sr.enabled = false; return; }
        float size = 85f + 1710f * (1f - (1f-t)*(1f-t));
        Draw(sr, ripple, 640, 200, size, size, 0f, Accent[front.index],
            Mathf.Sin(t * Mathf.PI) * (sr == wave ? .38f : .16f));
    }

    private static void Draw(SpriteRenderer sr, Sprite art, float x, float y, float w, float h,
        float angle, Color tint, float opacity)
    {
        if (!art) { sr.enabled = false; return; }
        if (sr.sprite != art) sr.sprite = art;
        sr.enabled = true;
        tint.a = opacity;
        sr.color = tint;
        var tr = sr.transform;
        tr.SetLocalPositionAndRotation(new Vector3(x - 640f, 360f - y, 0), Quaternion.Euler(0,0,angle));
        Vector2 size = art.bounds.size;
        tr.localScale = new Vector3(w / size.x, h / size.y, 1);
    }

    private void RenderLayer(Layer layer, float alpha, float zoom)
    {
        int id = layer.index, count = 0;
        float t = clock;
        Color color = Accent[id];
        float beat = Mathf.Pow(.5f + .5f * Mathf.Cos(t * 4f), 8);
        Draw(layer.sky, skies[id], 640, 360, 1280 * zoom, 720 * zoom, 0, Color.white, alpha);
        void Part(Sprite sprite, float x, float y, float w, float h, float angle, float opacity)
        {
            Draw(layer.parts[count++], sprite, x, y, w, h, angle, color, opacity * alpha);
        }
        switch (id)
        {
            case 0:
                for (int i = 0; i < 35; i++)
                {
                    float s = 8 + i % 12 * 2;
                    Part(amber, i*157%1310, (i*219+t*(14+i%5*8))%790-34, s,s,i*57-t*14,.15f);
                }
                for (int i = 0; i < 3; i++)
                {
                    float s = 294 + i*38 + beat*4;
                    Part(segments,640,148,s,s,t*(i==1?6:-8)+i*15,.27f);
                }
                break;
            case 1:
                for (int i = 0; i < 46; i++)
                {
                    float x = (i*481+t*(26+i%6*7))%1480-100;
                    float y = 350+Mathf.Sin(x*.005f+i*10)*225+Mathf.Cos(i*8)*154;
                    float d = 20+i%9*8;
                    Part(cell,x,y,d,d*(.54f+.22f*Mathf.Cos(i+t*.6f)),i*57+52*Mathf.Sin(t*.5f+i),.32f);
                }
                break;
            case 2:
                for (int i = -1; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        Part(trace,i*440+220+(t*105)%440,159+j*187,440,170,0,.24f+beat*.16f);
                for (int i = 0; i < 2; i++)
                    Part(arc,100+i*1080+Mathf.Sin(t*3+i)*24,360,160+Mathf.Sin(t*7)*35,740,i*180,.19f+beat*.23f);
                break;
            case 3:
                for (int i = 0; i < 2; i++)
                    Part(plasma,640+Mathf.Sin(t*.53f+i)*125,360+Mathf.Sin(t*.8f+i)*42,1630,400,i*180,.14f);
                for (int i = 0; i < 42; i++)
                {
                    float s = 10+i%8*8;
                    Part(oxygen,i*319%1290+Mathf.Sin(t+i)*18,780-(i*419+t*(14+i%4*7))%850,s,s,0,.3f);
                }
                break;
            case 4:
                Part(ripple,640,300,312,312,0,.33f+beat*.36f);
                for (int i = 0; i < 14; i++)
                {
                    float f = Mathf.Repeat(i*35-t*27,490)/490;
                    float s = 300+1030*f;
                    Part(segments,640,300,s,s,i*67+t*(i%2==0?10:-10),
                        (.18f+beat*.09f)*Mathf.Clamp01(Mathf.Min(f,1-f)*15));
                }
                break;
        }
        for (int i = 0; i < 20; i++)
        {
            float s = 6+4*Mathf.Sin(i+t*2);
            Draw(layer.parts[count++],dust,(i*571+t*4)%1290,(i*371+t*6)%720,s,s,0,Color.white,alpha*.58f);
        }
    }
}