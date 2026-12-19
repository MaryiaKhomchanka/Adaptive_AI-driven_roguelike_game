using TMPro;
using UnityEngine;

namespace Generation.Runtime
{
    public sealed class FxFloatingText : MonoBehaviour
    {
        public TMP_Text label;
        const float Life = 0.7f;
        float age;
        float startAlpha;

        public void Init(string text, Color color)
        {
            age = 0f;
            label.text = text;
            label.color = color;
            startAlpha = color.a;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life)
            {
                Fx.Recycle(this);
                return;
            }

            transform.position += Vector3.up * (1.2f * Time.deltaTime);
            var color = label.color;
            color.a = startAlpha * (1f - age / Life);
            label.color = color;
        }
    }
}
