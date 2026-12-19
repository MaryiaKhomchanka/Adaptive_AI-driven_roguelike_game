using UnityEngine;

namespace Generation.Runtime
{
    public sealed class FxParticle : MonoBehaviour, IPooledVisual
    {
        Vector2 velocity;
        Color color;
        float life;
        float age;
        float startScale;
        float drag;
        float startAlpha;
        SpriteRenderer sprite;

        public void Init(Vector2 startVelocity, Color tint, float lifetime, float scale, float damping, float alpha, int sortingOrder)
        {
            age = 0f;
            velocity = startVelocity;
            color = tint;
            life = Mathf.Max(0.01f, lifetime);
            startScale = scale;
            drag = damping;
            startAlpha = alpha;
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
            sprite.sortingOrder = sortingOrder;
            Apply(0f);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life)
            {
                Fx.Recycle(this);
                return;
            }

            transform.position += (Vector3)(velocity * Time.deltaTime);
            velocity *= Mathf.Max(0f, 1f - drag * Time.deltaTime);
            Apply(age / life);
        }

        void Apply(float t)
        {
            sprite.color = new Color(color.r, color.g, color.b, color.a * startAlpha * (1f - t));
            transform.localScale = Vector3.one * (startScale * (1f - 0.5f * t));
        }
    }
}
