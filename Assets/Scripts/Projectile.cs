using System.Collections.Generic;
using Generation.Runtime;
using UnityEngine;

public class Projectile : MonoBehaviour, IPooledVisual
{
    [SerializeField] private float livingTime = 3f;
    [SerializeField] private LayerMask obstacleLayers;
    [SerializeField] private float rotation = 180f;

    private static readonly Dictionary<Projectile, ScenePool<Projectile>> pools =
        new Dictionary<Projectile, ScenePool<Projectile>>();

    private ScenePool<Projectile> owner;
    private Rigidbody2D rb;
    private LayerMask targetLayers;
    private int damage;
    private bool hit;
    private float nextTrail;
    private float expiresAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPools() => pools.Clear();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        PixelLit.World(gameObject);
    }

    private static ScenePool<Projectile> CreatePool(Projectile prefab)
    {
        return new ScenePool<Projectile>(() => Instantiate(prefab), 64);
    }

    public static void Fire(Projectile prefab, Vector2 position, Vector2 direction,
        float speed, int damage, LayerMask targets, Transform parent = null)
    {
        if (!pools.TryGetValue(prefab, out var pool))
        {
            pool = CreatePool(prefab);
            pools.Add(prefab, pool);
        }

        var shot = pool.Rent(parent, position);
        shot.owner = pool;
        shot.hit = false;
        shot.damage = damage;
        shot.targetLayers = targets;
        shot.nextTrail = Time.time;
        shot.expiresAt = Time.time + shot.livingTime;
        shot.gameObject.SetActive(true);
        shot.rb.position = position;
        shot.rb.rotation = 0f;
        shot.rb.angularVelocity = 0f;
        shot.rb.linearVelocity = direction.normalized * speed;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hit || Time.time >= expiresAt) return;
        int layer = 1 << other.gameObject.layer;
        if ((obstacleLayers.value & layer) != 0)
        {
            hit = true;
            Fx.Burst(transform.position, new Color(0.85f, 0.85f, 0.9f), 6, 3f, 0.3f);
            Recycle();
            return;
        }

        if ((targetLayers.value & layer) == 0) return;
        var target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;

        hit = true;
        target.TakeDamage(damage);
        Fx.Burst(transform.position, new Color(1f, 0.9f, 0.5f), 5, 3f, 0.3f);
        Recycle();
    }

    private void Recycle()
    {
        hit = true;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        owner.Return(this);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (Time.time >= expiresAt)
        {
            Recycle();
            return;
        }

        transform.Rotate(0f, 0f, rotation * Time.deltaTime);
        if (Time.time < nextTrail) return;
        nextTrail = Time.time + 0.05f;
        Fx.Spawn(transform.position, Vector2.zero, new Color(1f, 0.9f, 0.6f),
            0.25f, 1f, DungeonBuilder.ActorSortingOrder + 1);
    }
}