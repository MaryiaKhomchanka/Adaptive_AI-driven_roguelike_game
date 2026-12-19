using UnityEngine;

namespace Generation.Runtime
{
    [DisallowMultipleComponent]
    public sealed class LightPixelGrid : MonoBehaviour
    {
        private static readonly int OriginId =
            Shader.PropertyToID("_LightPixelOrigin");

        private static readonly int EnabledId =
            Shader.PropertyToID("_PixelTorchEnabled");

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetGlobals()
        {
            Shader.SetGlobalFloat(EnabledId, 0f);
        }

        private void OnEnable()
        {
            UpdateOrigin();
            Shader.SetGlobalFloat(EnabledId, 1f);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(EnabledId, 0f);
        }

        private void LateUpdate()
        {
            UpdateOrigin();
        }

        private void UpdateOrigin()
        {
            Vector3 position = transform.position;

            Shader.SetGlobalVector(
                OriginId,
                new Vector4(position.x, position.y, position.z, 0f));
        }
    }
}