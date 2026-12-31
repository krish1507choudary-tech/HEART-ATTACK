using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class HeartfireProjectile : MonoBehaviour
{
    [Min(0.1f)] public float moveSpeed = 12f;
    [Min(1)] public int damage = 1;
    [Min(0.2f)] public float lifetime = 4f;
    public bool IsFlying { get; private set; }

    private Rigidbody2D body;
    private HeartfirePhase owner;
    private Vector2 direction;
    private bool playerShot;
    private float age;

    private void Awake() { body = GetComponent<Rigidbody2D>(); }

    public void Launch(HeartfirePhase phase, Vector3 position, Vector2 heading, bool fromPlayer)
    {
        owner = phase;
        direction = heading.sqrMagnitude > 0f ? heading.normalized : Vector2.up;
        playerShot = fromPlayer;
        if (fromPlayer) CandyBolt.Attach(GetComponent<SpriteRenderer>());
        age = 0f;
        IsFlying = true;
        transform.SetPositionAndRotation(position,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        gameObject.SetActive(true);
        if (body == null) body = GetComponent<Rigidbody2D>();
        body.position = position;
        body.rotation = transform.eulerAngles.z;
    }

    private void FixedUpdate()
    {
        if (!IsFlying || owner == null || !owner.IsRunning) return;
        age += Time.fixedDeltaTime;
        Vector2 next = body.position + direction * (moveSpeed * Time.fixedDeltaTime);
        Rect bounds = owner.PlayBounds;
        if (age >= lifetime || next.x < bounds.xMin || next.x > bounds.xMax ||
            next.y < bounds.yMin || next.y > bounds.yMax)
        {
            Retire();
            return;
        }
        body.MovePosition(next);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsFlying || owner == null || !owner.IsRunning) return;
        if (playerShot)
        {
            HeartfireEnemy enemy = other.GetComponent<HeartfireEnemy>();
            if (enemy != null && enemy.IsAlive && enemy.Owner == owner)
            {
                enemy.TakeHit(damage);
                Retire();
                return;
            }
            HeartfireProjectile incoming = other.GetComponent<HeartfireProjectile>();
            if (incoming != null && incoming.IsFlying && !incoming.playerShot && incoming.owner == owner)
            {
                incoming.Retire();
                Retire();
                owner.InterceptedShot();
            }
        }
        else if (other.CompareTag("Heart") &&
                 other.GetComponentInParent<HeartHitEffect>() == owner.heartHealth)
        {
            owner.HitHeart();
            Retire();
        }
    }

    public void Retire()
    {
        IsFlying = false;
        gameObject.SetActive(false);
    }
}

/** Shared four-frame pixel art. The bright head stays on the original collider. */
public sealed class CandyBolt : MonoBehaviour
{
    private static Sprite[] frames;
    private SpriteRenderer visual;
    private float age;
    public static void Attach(SpriteRenderer target)
    {
        if (!target || target.GetComponent<CandyBolt>()) return;
        if (frames == null || !frames[0]) BuildFrames();
        target.sprite = frames[0];
        target.color = Color.white;
        target.gameObject.AddComponent<CandyBolt>();
    }

    private void Awake() => visual = GetComponent<SpriteRenderer>();
    private void OnEnable() { age = 0; visual.sprite = frames[0]; }
    private void Update()
    {
        age += Time.deltaTime;
        visual.sprite = frames[(int)(age * 24) % 4];
    }

    private static void BuildFrames()
    {
        frames = new Sprite[4];
        for (int f=0;f<4;f++)
        {
            var tex = new Texture2D(48,20,TextureFormat.RGBA32,false)
                { filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp, name="Candy spark" };
            var pixels = new Color32[48*20];
            for(int y=0;y<20;y++)
            for(int x=0;x<48;x++)
            {
                float dx = x-32, dy = Mathf.Abs(y-9.5f);
                float d = Mathf.Sqrt(dx*dx*.45f+dy*dy);
                Color32 c = new Color32(255,20,139,(byte)(110*Mathf.Clamp01(1-d/10)));
                if (x<31 && x>4+f*2 && dy < (x-3)*.16f)
                    c = new Color32(250,23,121,(byte)(x*8));
                if (x>10+f*3 && x<32 && dy<1) c = new Color32(255,143,212,255);
                if (d<6) c = new Color32(207,12,100,255);
                if (d<5) c = new Color32(255,57,157,255);
                if (d<3.6f) c = new Color32(255,154,208,255);
                if (d<2.4f || (x==33 && dy<4)) c = new Color32(255,255,244,255);
                if ((x==19-f*3 && y==14) || (x==13-f*3 && y==6) ||
                    (x==22-f*3 && y==5)) c = new Color32(255,155,219,245);
                pixels[y*48+x]=c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            frames[f]=Sprite.Create(tex,new Rect(0,0,48,20),new Vector2(32f/48f,.5f),86,0,SpriteMeshType.FullRect);
        }
    }
}
