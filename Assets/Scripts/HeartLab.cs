using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A fresh lab belongs to one boss run. Keep the scene's tuning and save data intact.
internal sealed class HeartLab
{
    internal sealed class Wallet
    {
        internal int Shards { get; private set; }
        internal readonly int[] Levels = new int[3];
        internal static readonly int[] Prices = { 30, 40, 25 };
        internal float FireDelay => 1f - .1f * Levels[0];
        internal float Speed => 1f + .1f * Levels[2];
        internal void Reward() => Shards += 5;
        internal bool Buy(int slot)
        {
            if (Levels[slot] >= 3 || Shards < Prices[slot]) return false;
            Shards -= Prices[slot];
            Levels[slot]++;
            return true;
        }
    }

    internal readonly Wallet Funds = new Wallet();
    readonly HeartHitEffect heart;
    readonly TMP_FontAsset font;
    readonly RectTransform root, counter, gem;
    readonly TMP_Text balance;
    readonly Color pink = new Color32(255,100,192,255);
    readonly Color ice = new Color32(90,241,255,255);
    readonly Color muted = new Color32(185,186,223,255);
    readonly Color ink = new Color32(15,12,42,255);
    readonly Color panel = new Color32(30,24,65,255);
    readonly Sprite crystal, cross, spark, bolt, wing, frame, pulse;
    readonly Image glint;
    readonly System.Collections.Generic.List<Sprite> sprites = new System.Collections.Generic.List<Sprite>();
    int reserve, perfect;
    bool hit, available, earning, waveActive;
    const double SpawnChance = .75;
    readonly System.Random drops = new System.Random();
    readonly Camera view;
    float spawnDelay;
    Vector2 point;

    RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchoredPosition = new Vector2(x,y);
        r.sizeDelta = new Vector2(w,h);
        return r;
    }

    Image Block(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Box(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    TMP_Text Label(Transform parent, string value, float x, float y, float size, Color color)
    {
        float width = parent == root || ((RectTransform)parent).sizeDelta.x == 0
            ? 1020 : ((RectTransform)parent).sizeDelta.x - 20;
        var t = Box(parent,"Label",x,y,width,size*2).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = size*.65f;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.color = color;
        t.text = value;
        return t;
    }

    // Integer texels, no mipmaps or smoothed edges. All five shops reuse this set.
    Sprite Pixels(string name, string[] rows, Color accent, bool sliced = false)
    {
        int w = rows[0].Length, h = rows.Length;
        var tex = new Texture2D(w,h,TextureFormat.RGBA32,false)
            { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[w*h];
        for (int y=0; y<h; y++)
        for (int x=0; x<rows[y].Length; x++)
            pixels[(h-1-y)*w+x] = rows[y][x] switch
            {
                'K' => new Color32(27,9,53,255),
                'D' => Color.Lerp(ink,accent,.42f),
                'M' => Color.Lerp(ink,accent,.73f),
                'P' => accent,
                'H' => Color.Lerp(accent,Color.white,.55f),
                'W' => Color.white,
                'B' => new Color32(111,33,130,255),
                'R' => new Color32(218,27,113,255),
                'G' => new Color32(255,203,91,255),
                _ => Color.clear
            };
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        var sprite = Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,sliced ? 25 : 100,
            0,SpriteMeshType.FullRect,sliced ? Vector4.one*4 : Vector4.zero);
        sprite.name = name;
        sprites.Add(sprite);
        return sprite;
    }

    Image Icon(Transform parent, Sprite art, float x, float y, float unit)
    {
        var icon = Block(parent,art.name,x,y,art.rect.width*unit,art.rect.height*unit,Color.white);
        icon.sprite = art;
        return icon;
    }

    Image Plate(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var p = Block(parent,name,x,y,w,h,color);
        p.sprite = frame;
        p.type = Image.Type.Sliced;
        return p;
    }

    internal HeartLab(HeartHitEffect player, TMP_FontAsset face, Camera gameplayCamera)
    {
        heart = player;
        font = face;
        crystal = Pixels("Heart shard",new[]{
            "...KKKK...KKKK...", "..KHHHHK.KPPPPK..", ".KHWWHPHKHPHHHPK.",
            "KHWWHHPPHPPHHPPPK", "KHWHPPRRPRRPPPMMK", "KHHPPRRWHRRPPRRMK",
            "KPPPRRHWWHRRRMRDK", ".KPMRHHWWHHMRRDK.", "..KMRRHWWHMRRDK..",
            "...KMRRWGMRRDK...", "....KMRGGRRDK....", ".....KMPPRDK.....",
            "......KPMDK......", ".......KPK.......", "........K........"
        },pink);
        cross = Pixels("Vital heart",new[]{
            "..KKKK...KKKK..",".KHHHHK.KHHHHK.","KHWPPPPKPPPPPHK","KHPPRRWWWRRPPPK",
            "KPPPRRWWWRRPRRK","KPRRWWWWWWWRRRK","KPRRWWWWWWWRRBK",".KRRWWWWWWWRBK.",
            "..KRRRWWWRRBK..","...KRRWWWRBK...","....KRRRRBK....",".....KRRBK.....",
            "......KBK......",".......K......."
        },pink);
        bolt = Pixels("Rapid fire",new[]{
            ".........KKKKK.","........KWHHPK.",".......KWHPPK..","......KWHPPK...",
            "..PP.KWHPPK....","....KWHPPKKKKK.",".HHKWHHHHHHHPK.","..KPPPPPPPHMK..",
            "...KKKKKPHMK...","......KPHMK....","..PP.KPHMK.....","....KPHMK......",
            "...KPMKK.......","..KPKK.........","..KK..........."
        },ice);
        wing = Pixels("Speed wing",new[]{
            "...........KKKK","........KKKWHHK",".....KKKWHHPPK.","..KKKWHHPPPMK..",
            ".KWHHPPPMKKK...","KWHPPMKKKHHK...","KHPPKHHHPPK....","KHPKPPPMKK.....",
            "KPPKMMKHHK.....","KPMKKHPPK......",".KMMMPKK.......","..KMMK.........",
            ".KPPK..........","KPMK...........","KKK............"
        },new Color32(255,205,72,255));
        spark = Pixels("Spark",new[]{"..W..","..H..","WHWHW","..H..","..W.."},pink);
        frame = Pixels("Stepped edge",new[]{
            "...WWW...", "..WWWWW..", ".WWWWWWW.", "WWWWWWWWW","WWWWWWWWW",
            "WWWWWWWWW",".WWWWWWW.","..WWWWW..","...WWW..."
        },Color.white,true);
        pulse = Pixels("Pulse",new[]{
            "...........W.............","...........W.............","..........W.W............",
            "..........W.W............",".......W..W.W....W.......","......W.WW..W...W.W......",
            "WWWWWW......W..W...WWWWWW",".............W.W.........",".............WW..........",
            ".............W...........",".............W..........."
        },ice);
        root = (RectTransform)new GameObject("Heart Lab",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler)).transform;
        var canvas = root.GetComponent<Canvas>();
        // Render through the arena's PixelCRT and DreamyGlow passes.
        view = gameplayCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = view;
        canvas.planeDistance = view.nearClipPlane + .5f;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 31990;
        var scale = root.GetComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1100,680);
        scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        counter = Box(root,"Wallet",131,-75,244,36);
        counter.anchorMin = counter.anchorMax = Vector2.up;
        Plate(counter,"Plate",0,0,244,36,new Color(.04f,.03f,.14f,.86f));
        Icon(counter,crystal,-99,0,1.6f);
        balance = Label(counter,"",12,0,12,Color.white);
        gem = Icon(root,crystal,0,0,2).rectTransform;
        glint = Icon(gem,spark,15,13,2);
        Icon(gem,spark,-18,-6,1);
        counter.gameObject.SetActive(false);
        gem.gameObject.SetActive(false);
    }

    internal void Dispose()
    {
        foreach (var sprite in sprites)
            if (sprite) { Object.Destroy(sprite.texture); Object.Destroy(sprite); }
        sprites.Clear();
        if (!root) return;
        root.gameObject.SetActive(false);
        Object.Destroy(root.gameObject);
    }

    void RefreshCounter()
    {
        balance.text = reserve == 0 ? $"SHARDS  {Funds.Shards}" : $"SHARDS {Funds.Shards}   LIFE +{reserve}";
    }

    internal void BeginWave(Rect arena)
    {
        hit = false;
        waveActive = true;
        available = earning && drops.NextDouble() < SpawnChance;
        gem.gameObject.SetActive(false);
        counter.gameObject.SetActive(earning || reserve > 0);
        RefreshCounter();
        if (!available) return;
        // Count active gameplay ticks only, excluding dialogue and pauses.
        spawnDelay = .35f + 1.15f * (float)drops.NextDouble();
        float x = .18f + .64f * (float)drops.NextDouble();
        float y = .24f + .30f * (float)drops.NextDouble();
        point = Rect.NormalizedToPoint(arena,new Vector2(x,y));
    }

    internal void EndWave(bool cleared)
    {
        if (!waveActive) return;
        waveActive = false;
        if (cleared && ScoreManager.Instance)
            ScoreManager.Instance.AddScore(ScoreManager.WaveClear + (hit ? 0 : ScoreManager.PerfectWave));
        if (cleared && !hit && earning)
        {
            Funds.Reward();
            perfect++;
            RefreshCounter();
        }
        available = false;
        gem.gameObject.SetActive(false);
        counter.gameObject.SetActive(false);
    }

    internal void Tick(Camera camera, Vector2 from, Vector2 to)
    {
        if (!available) return;
        spawnDelay -= Time.deltaTime;
        if (spawnDelay > 0f) return;
        Vector2 step = to - from;
        float u = Mathf.Clamp01(Vector2.Dot(point-from,step)/Mathf.Max(.00001f,step.sqrMagnitude));
        if ((point - (from + step*u)).sqrMagnitude <= .36f*.36f)
        {
            available = false;
            gem.gameObject.SetActive(false);
            Funds.Reward();
            if (ScoreManager.Instance) ScoreManager.Instance.AddScore(ScoreManager.Shard);
            RefreshCounter();
            PrototypeAudio.Play(PrototypeAudio.Cue.PluckL);
            return;
        }
        if (!gem.gameObject.activeSelf) gem.gameObject.SetActive(true);
        Vector2 screen = camera.WorldToScreenPoint(point);
        PlaceAtScreenPoint(gem,screen);
        int phase = Mathf.FloorToInt(Time.time*6f)%8;
        glint.enabled = phase < 5;
        glint.rectTransform.anchoredPosition = new Vector2(15,11+phase*2);
    }

    void PlaceAtScreenPoint(RectTransform item, Vector2 screen)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,view,out var local))
            item.anchoredPosition = local;
    }

    internal void TakeHit()
    {
        hit = true;
        if (reserve == 0) { heart.PlayHitEffect(); return; }
        reserve--;
        RefreshCounter();
        PrototypeAudio.Play(PrototypeAudio.Cue.Block);
    }

    internal IEnumerator Shop(HeartBoss boss, int index)
    {
        earning = index < 4;
        var shade = Block(root,"Shop",0,0,0,0,new Color(.025f,.018f,.10f,.56f)).rectTransform;
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        var colors = new Color[] { ice, pink, new Color32(255,208,96,255) };
        Sprite[] icons = { bolt, cross, wing };
        string[] names = { "RAPID FIRE", "EXTRA LIFE", "SPEED BOOST" };
        string[] details = { "-10% shot delay", "+1 heart", "+10% move speed" };
        var cards = new Image[3];
        var costs = new TMP_Text[3];
        var bars = new Image[3,3];
        for (int side=-1; side<=1; side+=2)
        {
            Icon(shade,pulse,side*255,275,4).color = pink;
            Block(shade,"Monitor",side*346,271,84,4,pink);
            Icon(shade,spark,side*402,271,3);
        }
        Label(shade,"HEART LAB",0,269,40,new Color32(145,32,102,255));
        Label(shade,"HEART LAB",0,274,40,Color.white);
        Label(shade,$"BOSS {index+1:00}   /   {boss.displayName.ToUpperInvariant()}",0,227,16,muted);
        Plate(shade,"Bank",0,179,254,48,panel);
        Icon(shade,crystal,-98,179,2);
        var wallet = Label(shade,"",17,179,18,pink);
        for (int i=0;i<3;i++)
        {
            float x = (i-1)*318;
            Plate(shade,"Shadow",x,-6,300,272,Color.black);
            Plate(shade,"Rim",x,2,300,272,colors[i]);
            cards[i] = Plate(shade,names[i],x,2,292,264,panel);
            var card = cards[i].rectTransform;
            Label(card,$"[{i+1}]",-110,100,14,muted);
            Icon(card,icons[i],0,76,5);
            Icon(card,spark,50,90,2).color = colors[i];
            Icon(card,spark,-48,57,1.5f).color = colors[i];
            Label(card,names[i],0,14,19,colors[i]);
            Label(card,details[i],0,-19,16,Color.white);
            for (int j=0;j<3;j++) bars[i,j] = Block(card,"Level",(j-1)*55,-51,48,8,ink);
            Plate(card,"Price",0,-94,216,44,ink);
            costs[i] = Label(card,"",0,-94,17,Color.white);
        }
        var info = Label(shade,index==0 ? "Collect pink hearts to buy upgrades after this fight." :
            $"Perfect waves  {perfect}/5     +{perfect*5} shards",0,-166,15,Color.white);
        perfect = 0;
        Plate(shade,"Button edge",0,-224,420,54,new Color32(24,113,160,255));
        var go = Plate(shade,"Start fight",0,-218,420,54,ice);
        Label(go.transform,"ENTER   /   START FIGHT",0,0,16,ink);
        Plate(shade,"Instructions",0,-291,860,74,ink);
        Label(shade,earning ? "Pink heart  +5 shards / +10 pts     Perfect wave  +5 shards / +25 pts" :
            "Final fight. Spend your remaining shards.",0,-276,15,muted);
        Label(shade,"Click a card or press 1, 2, 3 to buy. Upgrades last this run.",0,-306,14,muted);
        var pointer = Icon(shade,spark,0,0,4).rectTransform;
        void Refresh()
        {
            wallet.text = $"{Funds.Shards} SHARDS";
            for (int i=0;i<3;i++)
            {
                int level = Funds.Levels[i];
                for (int j=0;j<3;j++) bars[i,j].color = j<level ? colors[i] : ink;
                costs[i].text = level==3 ? "MAX" : $"{Wallet.Prices[i]} SHARDS";
                costs[i].color = level==3 || Funds.Shards>=Wallet.Prices[i] ? colors[i] : muted;
            }
        }
        Refresh();
        yield return null;
        while (root && heart.RemainingLives>0)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 pos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            PlaceAtScreenPoint(pointer,pos);
            pointer.gameObject.SetActive(mouse != null);
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(go.rectTransform,pos,view);
            go.color = over ? Color.white : ice;
            if ((click && over) || (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))) break;
            int slot = -1;
            for (int i=0;i<3;i++)
            {
                bool hover = RectTransformUtility.RectangleContainsScreenPoint(cards[i].rectTransform,pos,view);
                cards[i].color = hover ? Color.Lerp(panel,colors[i],.18f) : panel;
                if (hover && click) slot = i;
            }
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) slot = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) slot = 1;
                if (keyboard.digit3Key.wasPressedThisFrame) slot = 2;
            }
            if (slot>=0)
            {
                if (Funds.Buy(slot))
                {
                    info.text = $"{names[slot]}   {Funds.Levels[slot]}/3";
                    if (slot==1)
                    {
                        if (heart.RemainingLives < heart.lifeHearts.Length) heart.RestoreLife();
                        else { reserve++; info.text = $"Reserve hearts   +{reserve}"; }
                    }
                    PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
                    Refresh();
                }
                else info.text = Funds.Levels[slot]==3 ? "Maximum level reached." :
                    $"You need {Wallet.Prices[slot]-Funds.Shards} more shards.";
            }
            yield return null;
        }
        Object.Destroy(shade.gameObject);
        yield return null;
    }
}
