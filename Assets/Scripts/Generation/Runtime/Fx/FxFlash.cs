using UnityEngine;

namespace Generation.Runtime
{
    [DisallowMultipleComponent]
    public sealed class FxFlash : MonoBehaviour
    {
        SpriteRenderer[] sprites;
        Color[] baseColors;
        Color? warning;
        Color hitColor;
        float hitUntil;

        void CacheSprites()
        {
            if (sprites != null) return;
            sprites = GetComponentsInChildren<SpriteRenderer>(true);
            baseColors = new Color[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
                baseColors[i] = sprites[i].color;
        }

        public void SetWarning(Color? tint)
        {
            warning = tint;
            ApplyTint();
        }

        public void Begin(Color tint, float duration)
        {
            hitColor = tint;
            hitUntil = Time.time + Mathf.Max(0f, duration);
            ApplyTint();
        }

        void Update()
        {
            if (Time.time >= hitUntil) ApplyTint();
        }

        void ApplyTint()
        {
            CacheSprites();
            bool flashing = Time.time < hitUntil;
            for (int i = 0; i < sprites.Length; i++)
            {
                var sprite = sprites[i];
                if (sprite == null) continue;
                Color next = warning ?? (flashing ? hitColor : baseColors[i]);
                next.a = sprite.color.a;
                sprite.color = next;
            }

            // Only run Update while waiting for a hit flash to end.
            enabled = flashing;
        }
    }
}